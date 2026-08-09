using UnityEngine;
using UnityEngine.Rendering;
using System.Diagnostics;

[RequireComponent(typeof(MeshRenderer))]
[RequireComponent(typeof(MeshFilter))]
public abstract class OceanBase : MonoBehaviour
{
    public static int GlobalN = 64;

    [Header("Ocean Parameters")]
    public int N = 64;
    public float A = 4.0f;
    public Vector2 w = new Vector2(32, 32);
    public float length = 64.0f;
    public bool geometry = false;

    protected Stopwatch stopwatch = new Stopwatch();
    protected double fftTime = 0;
    protected int Nplus1;

    protected Vector3[] vertices;
    protected Vector3[] normals;
    protected int[] indices;
    protected int indices_count;

    // GPU 直绘
    protected ComputeBuffer drawVertices;
    protected ComputeBuffer drawNormals;
    private ComputeBuffer drawIndices;
    private Material cachedProceduralMaterial;
    private CommandBuffer cmdOcean;
    private Camera cameraMain;
    private bool cmdBufferAdded;

    private static readonly string[] materialFloatProps = {
        "_FogDistance", "_EmissiveContribution", "_AmbientContribution",
        "_DiffuseContribution", "_SpecularContribution", "_Shininess"
    };
    private static readonly string[] materialColorProps = {
        "_FogColor", "_EmissiveColor", "_AmbientColor", "_DiffuseColor", "_SpecularColor"
    };
    private static readonly string[] materialVectorProps = { "_LightPosition" };

    protected virtual void Start()
    {
        N = GlobalN;
        Nplus1 = N + 1;
        InitializeMeshData();
        InitializeGPURendering();
        OnOceanInit();
    }

    void InitializeMeshData()
    {
        vertices = new Vector3[Nplus1 * Nplus1];
        normals = new Vector3[Nplus1 * Nplus1];
        indices = new int[Nplus1 * Nplus1 * 6];

        for (int m = 0; m < Nplus1; m++)
        {
            for (int n = 0; n < Nplus1; n++)
            {
                int index = m * Nplus1 + n;
                vertices[index] = new Vector3(
                    (n - N / 2.0f) * length / N,
                    0.0f,
                    (m - N / 2.0f) * length / N
                );
                normals[index] = Vector3.up;
            }
        }

        indices_count = 0;
        for (int m = 0; m < N; m++)
        {
            for (int n = 0; n < N; n++)
            {
                int index = m * Nplus1 + n;
                if (geometry)
                {
                    indices[indices_count++] = index;
                    indices[indices_count++] = index + 1;
                    indices[indices_count++] = index;
                    indices[indices_count++] = index + Nplus1;
                    indices[indices_count++] = index;
                    indices[indices_count++] = index + Nplus1 + 1;
                    if (n == N - 1)
                    {
                        indices[indices_count++] = index + 1;
                        indices[indices_count++] = index + Nplus1 + 1;
                    }
                    if (m == N - 1)
                    {
                        indices[indices_count++] = index + Nplus1;
                        indices[indices_count++] = index + Nplus1 + 1;
                    }
                }
                else
                {
                    indices[indices_count++] = index;
                    indices[indices_count++] = index + Nplus1;
                    indices[indices_count++] = index + Nplus1 + 1;
                    indices[indices_count++] = index;
                    indices[indices_count++] = index + Nplus1 + 1;
                    indices[indices_count++] = index + 1;
                }
            }
        }
    }

    void InitializeGPURendering()
    {
        int vertCount = Nplus1 * Nplus1;
        drawVertices = new ComputeBuffer(vertCount, sizeof(float) * 3);
        drawNormals = new ComputeBuffer(vertCount, sizeof(float) * 3);
        drawVertices.SetData(vertices);
        drawNormals.SetData(normals);

        drawIndices = new ComputeBuffer(indices_count, sizeof(int));
        drawIndices.SetData(indices, 0, 0, indices_count);

        var shader = Shader.Find("Custom/OceanProcedural");
        if (shader != null)
            cachedProceduralMaterial = new Material(shader);

        cmdOcean = new CommandBuffer { name = "Ocean Procedural" };
        GetComponent<MeshFilter>().sharedMesh = null;
    }

    protected abstract void OnOceanInit();
    protected abstract void UpdateFFT();
    protected virtual void OnOceanDestroy() { }

    protected virtual void UploadVertexData()
    {
        drawVertices.SetData(vertices);
        drawNormals.SetData(normals);
    }

    void Update()
    {
        UpdateFFT();
    }

    void LateUpdate()
    {
        UploadVertexData();
        SubmitProceduralDraw();
    }

    void SubmitProceduralDraw()
    {
        if (cachedProceduralMaterial == null || drawVertices == null || drawNormals == null ||
            drawIndices == null || cmdOcean == null) return;

        Material mat = cachedProceduralMaterial;
        var sourceMat = GetComponent<MeshRenderer>().sharedMaterial;
        if (sourceMat != null)
        {
            foreach (var p in materialVectorProps)
                if (sourceMat.HasProperty(p)) mat.SetVector(p, sourceMat.GetVector(p));
            foreach (var p in materialFloatProps)
                if (sourceMat.HasProperty(p)) mat.SetFloat(p, sourceMat.GetFloat(p));
            foreach (var p in materialColorProps)
                if (sourceMat.HasProperty(p)) mat.SetColor(p, sourceMat.GetColor(p));
            if (sourceMat.HasProperty("_MainTex") && sourceMat.GetTexture("_MainTex") != null)
                mat.SetTexture("_MainTex", sourceMat.GetTexture("_MainTex"));
        }

        mat.SetBuffer("_Vertices", drawVertices);
        mat.SetBuffer("_Normals", drawNormals);
        mat.SetBuffer("_Indices", drawIndices);
        mat.SetFloat("_Nplus1", Nplus1);

        if (cameraMain == null)
            cameraMain = Camera.main;
        if (cameraMain == null) return;

        if (!cmdBufferAdded)
        {
            cameraMain.AddCommandBuffer(CameraEvent.BeforeForwardOpaque, cmdOcean);
            cmdBufferAdded = true;
        }
        cmdOcean.Clear();
        cmdOcean.DrawProcedural(transform.localToWorldMatrix, mat, 0, MeshTopology.Triangles, indices_count, 1);
    }

    void OnDestroy()
    {
        OnOceanDestroy();

        if (cmdBufferAdded && cameraMain != null && cmdOcean != null)
        {
            cameraMain.RemoveCommandBuffer(CameraEvent.BeforeForwardOpaque, cmdOcean);
            cmdBufferAdded = false;
        }
        cmdOcean?.Release();
        drawVertices?.Release();
        drawNormals?.Release();
        drawIndices?.Release();
        if (cachedProceduralMaterial != null)
            DestroyImmediate(cachedProceduralMaterial);
    }

    void OnGUI()
    {
        GUI.color = Color.white;
        GUI.Label(new Rect(Screen.width - 200, 10, 200, 100),
                 $"{gameObject.name}\nFFT: {fftTime:F2}ms");
    }
}
