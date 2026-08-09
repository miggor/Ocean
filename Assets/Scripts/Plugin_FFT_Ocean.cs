using System;
using System.Runtime.InteropServices;
using UnityEngine;

public class Plugin_FFT_Ocean : OceanBase
{
    private GCHandle verticesHandle;
    private GCHandle normalsHandle;
    private GCHandle texturesHandle;
    private GCHandle indicesHandle;

    private Vector2[] textures;

    [DllImport("Ocean")]
    private static extern IntPtr GetRenderEventFunc();
    [DllImport("Ocean")]
    private static extern void SetOceanParameters(int N, float A, float windX, float windY, float length, bool geometry);
    [DllImport("Ocean")]
    private static extern void SetVertexDataPointer(IntPtr verticesPtr, IntPtr normalsPtr, IntPtr texturesPtr, IntPtr indicesPtr, int vertexCount);
    [DllImport("Ocean")]
    private static extern void SetTime(float time);
    [DllImport("Ocean")]
    private static extern double GetLastUpdateTime();

    private const int INITIALIZE_EVENT = 0;
    private const int UPDATE_VERTICES_EVENT = 1;
    private const int DESTROY_EVENT = 2;

    protected override void OnOceanInit()
    {
        textures = new Vector2[Nplus1 * Nplus1];

        SetOceanParameters(N, A, w.x, w.y, length, geometry);

        verticesHandle = GCHandle.Alloc(vertices, GCHandleType.Pinned);
        normalsHandle = GCHandle.Alloc(normals, GCHandleType.Pinned);
        texturesHandle = GCHandle.Alloc(textures, GCHandleType.Pinned);
        indicesHandle = GCHandle.Alloc(indices, GCHandleType.Pinned);

        SetVertexDataPointer(
            verticesHandle.AddrOfPinnedObject(),
            normalsHandle.AddrOfPinnedObject(),
            texturesHandle.AddrOfPinnedObject(),
            indicesHandle.AddrOfPinnedObject(),
            vertices.Length);

        GL.IssuePluginEvent(GetRenderEventFunc(), INITIALIZE_EVENT);
    }

    protected override void UpdateFFT()
    {
        SetTime(Time.time);
        GL.IssuePluginEvent(GetRenderEventFunc(), UPDATE_VERTICES_EVENT);
        fftTime = GetLastUpdateTime();
    }

    protected override void OnOceanDestroy()
    {
        GL.IssuePluginEvent(GetRenderEventFunc(), DESTROY_EVENT);
        if (verticesHandle.IsAllocated) verticesHandle.Free();
        if (normalsHandle.IsAllocated) normalsHandle.Free();
        if (texturesHandle.IsAllocated) texturesHandle.Free();
        if (indicesHandle.IsAllocated) indicesHandle.Free();
    }
}
