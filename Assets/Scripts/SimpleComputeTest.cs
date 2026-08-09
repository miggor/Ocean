using UnityEngine;

/// <summary>
/// 简单测试：验证Compute Shader基本功能
/// </summary>
[RequireComponent(typeof(MeshRenderer), typeof(MeshFilter))]
public class SimpleComputeTest : MonoBehaviour
{
    public ComputeShader testCompute;
    public int N = 64;
    
    private ComputeBuffer bufferTest;
    private Mesh mesh;
    private Vector3[] vertices;
    
    void Start()
    {
        // 创建简单的平面网格
        int Nplus1 = N + 1;
        vertices = new Vector3[Nplus1 * Nplus1];
        Vector3[] normals = new Vector3[Nplus1 * Nplus1];
        int[] indices = new int[N * N * 6];
        
        for (int m = 0; m < Nplus1; m++)
        {
            for (int n = 0; n < Nplus1; n++)
            {
                int idx = m * Nplus1 + n;
                vertices[idx] = new Vector3(n, 0, m);
                normals[idx] = Vector3.up;
            }
        }
        
        int indexCount = 0;
        for (int m = 0; m < N; m++)
        {
            for (int n = 0; n < N; n++)
            {
                int idx = m * Nplus1 + n;
                indices[indexCount++] = idx;
                indices[indexCount++] = idx + Nplus1;
                indices[indexCount++] = idx + Nplus1 + 1;
                indices[indexCount++] = idx;
                indices[indexCount++] = idx + Nplus1 + 1;
                indices[indexCount++] = idx + 1;
            }
        }
        
        mesh = new Mesh();
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.SetIndices(indices, 0, indexCount, MeshTopology.Triangles, 0);
        GetComponent<MeshFilter>().mesh = mesh;
        
        // 创建buffer并设置简单的sin波高度
        bufferTest = new ComputeBuffer(Nplus1 * Nplus1, sizeof(float) * 3);
        bufferTest.SetData(vertices);
        
        Debug.Log("[SimpleTest] 网格初始化完成");
    }
    
    void Update()
    {
        if (testCompute != null && bufferTest != null)
        {
            int kernelSimpleWave = testCompute.FindKernel("SimpleWave");
            testCompute.SetFloat("time", Time.time);
            testCompute.SetInt("N", N);
            testCompute.SetBuffer(kernelSimpleWave, "Vertices", bufferTest);
            
            int threadGroups = Mathf.CeilToInt((N + 1) / 8.0f);
            testCompute.Dispatch(kernelSimpleWave, threadGroups, threadGroups, 1);
            
            bufferTest.GetData(vertices);
            mesh.vertices = vertices;
        }
    }
    
    void OnDestroy()
    {
        bufferTest?.Release();
    }
}


