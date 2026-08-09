using UnityEngine;
using System.Diagnostics;

public class ComputeShader_FFT_Ocean : OceanBase
{
    [Header("Compute Shader")]
    public ComputeShader oceanFFTCompute;

    private int kernelInitSpectrum;
    private int kernelUpdateSpectrum;
    private int kernelFFTHorizontal;
    private int kernelFFTVertical;
    private int kernelUpdateMesh;
    private int kernelCopyBuffer;

    private ComputeBuffer bufferH0;
    private ComputeBuffer bufferH0Conj;
    private ComputeBuffer bufferHt;
    private ComputeBuffer bufferHtSlopeX;
    private ComputeBuffer bufferHtSlopeZ;
    private ComputeBuffer bufferHtDX;
    private ComputeBuffer bufferHtDZ;
    private ComputeBuffer bufferFFTTemp;
    private ComputeBuffer bufferBitReverse;
    private int log2N;

    protected override void OnOceanInit()
    {
        log2N = (int)Mathf.Log(N, 2);

        if (oceanFFTCompute == null)
        {
            UnityEngine.Debug.LogError("[ComputeShader Ocean] Compute Shader 未指定！");
            enabled = false;
            return;
        }

        kernelInitSpectrum = oceanFFTCompute.FindKernel("InitSpectrum");
        kernelUpdateSpectrum = oceanFFTCompute.FindKernel("UpdateSpectrum");
        kernelFFTHorizontal = oceanFFTCompute.FindKernel("FFTHorizontal");
        kernelFFTVertical = oceanFFTCompute.FindKernel("FFTVertical");
        kernelUpdateMesh = oceanFFTCompute.FindKernel("UpdateMesh");
        kernelCopyBuffer = oceanFFTCompute.FindKernel("CopyBuffer");

        int totalSize = N * N;
        bufferH0 = new ComputeBuffer(totalSize, sizeof(float) * 2);
        bufferH0Conj = new ComputeBuffer(totalSize, sizeof(float) * 2);
        bufferHt = new ComputeBuffer(totalSize, sizeof(float) * 2);
        bufferHtSlopeX = new ComputeBuffer(totalSize, sizeof(float) * 2);
        bufferHtSlopeZ = new ComputeBuffer(totalSize, sizeof(float) * 2);
        bufferHtDX = new ComputeBuffer(totalSize, sizeof(float) * 2);
        bufferHtDZ = new ComputeBuffer(totalSize, sizeof(float) * 2);
        bufferFFTTemp = new ComputeBuffer(totalSize, sizeof(float) * 2);

        uint[] bitReverse = new uint[N];
        for (uint i = 0; i < N; i++)
            bitReverse[i] = ReverseBits(i, log2N);
        bufferBitReverse = new ComputeBuffer(N, sizeof(uint));
        bufferBitReverse.SetData(bitReverse);

        ComputeInitialSpectrum();
    }

    protected override void UpdateFFT()
    {
        stopwatch.Restart();
        UpdateSpectrum();
        PerformFFT();
        stopwatch.Stop();
        fftTime = (stopwatch.ElapsedTicks / (double)Stopwatch.Frequency) * 1000.0;
        UpdateMeshData();
    }

    // Compute 已直接写入 drawVertices/drawNormals，不需要 CPU 上传
    protected override void UploadVertexData() { }

    protected override void OnOceanDestroy()
    {
        bufferH0?.Release();
        bufferH0Conj?.Release();
        bufferHt?.Release();
        bufferHtSlopeX?.Release();
        bufferHtSlopeZ?.Release();
        bufferHtDX?.Release();
        bufferHtDZ?.Release();
        bufferFFTTemp?.Release();
        bufferBitReverse?.Release();
    }

    uint ReverseBits(uint i, int bits)
    {
        uint res = 0;
        for (int j = 0; j < bits; j++)
        {
            res = (res << 1) + (i & 1);
            i >>= 1;
        }
        return res;
    }

    void ComputeInitialSpectrum()
    {
        oceanFFTCompute.SetInt("N", N);
        oceanFFTCompute.SetFloat("oceanLength", length);
        oceanFFTCompute.SetFloat("A", A);
        oceanFFTCompute.SetVector("w", w);
        oceanFFTCompute.SetFloat("g", 9.81f);
        oceanFFTCompute.SetFloat("time", Time.time);
        oceanFFTCompute.SetInt("randomSeed", (int)(Time.realtimeSinceStartup * 1000));
        oceanFFTCompute.SetBuffer(kernelInitSpectrum, "H0", bufferH0);
        oceanFFTCompute.SetBuffer(kernelInitSpectrum, "H0Conj", bufferH0Conj);
        int tg = Mathf.CeilToInt(N / 8.0f);
        oceanFFTCompute.Dispatch(kernelInitSpectrum, tg, tg, 1);
    }

    void UpdateSpectrum()
    {
        oceanFFTCompute.SetFloat("time", Time.time);
        oceanFFTCompute.SetInt("N", N);
        oceanFFTCompute.SetFloat("oceanLength", length);
        oceanFFTCompute.SetBuffer(kernelUpdateSpectrum, "H0", bufferH0);
        oceanFFTCompute.SetBuffer(kernelUpdateSpectrum, "H0Conj", bufferH0Conj);
        oceanFFTCompute.SetBuffer(kernelUpdateSpectrum, "Ht", bufferHt);
        oceanFFTCompute.SetBuffer(kernelUpdateSpectrum, "HtSlopeX", bufferHtSlopeX);
        oceanFFTCompute.SetBuffer(kernelUpdateSpectrum, "HtSlopeZ", bufferHtSlopeZ);
        oceanFFTCompute.SetBuffer(kernelUpdateSpectrum, "HtDX", bufferHtDX);
        oceanFFTCompute.SetBuffer(kernelUpdateSpectrum, "HtDZ", bufferHtDZ);
        int tg = Mathf.CeilToInt(N / 8.0f);
        oceanFFTCompute.Dispatch(kernelUpdateSpectrum, tg, tg, 1);
    }

    void PerformFFT()
    {
        oceanFFTCompute.SetInt("N", N);
        int tg = Mathf.CeilToInt(N / 8.0f);
        PerformIFFT2D(bufferHt, tg);
        PerformIFFT2D(bufferHtSlopeX, tg);
        PerformIFFT2D(bufferHtSlopeZ, tg);
        PerformIFFT2D(bufferHtDX, tg);
        PerformIFFT2D(bufferHtDZ, tg);
    }

    void PerformIFFT2D(ComputeBuffer buffer, int tg)
    {
        oceanFFTCompute.SetBuffer(kernelFFTHorizontal, "Input", buffer);
        oceanFFTCompute.SetBuffer(kernelFFTHorizontal, "Output", bufferFFTTemp);
        oceanFFTCompute.Dispatch(kernelFFTHorizontal, tg, tg, 1);

        oceanFFTCompute.SetBuffer(kernelCopyBuffer, "Input", bufferFFTTemp);
        oceanFFTCompute.SetBuffer(kernelCopyBuffer, "Output", buffer);
        oceanFFTCompute.Dispatch(kernelCopyBuffer, tg, tg, 1);

        oceanFFTCompute.SetBuffer(kernelFFTVertical, "Input", buffer);
        oceanFFTCompute.SetBuffer(kernelFFTVertical, "Output", bufferFFTTemp);
        oceanFFTCompute.Dispatch(kernelFFTVertical, tg, tg, 1);

        oceanFFTCompute.SetBuffer(kernelCopyBuffer, "Input", bufferFFTTemp);
        oceanFFTCompute.SetBuffer(kernelCopyBuffer, "Output", buffer);
        oceanFFTCompute.Dispatch(kernelCopyBuffer, tg, tg, 1);
    }

    void UpdateMeshData()
    {
        oceanFFTCompute.SetInt("N", N);
        oceanFFTCompute.SetInt("Nplus1", Nplus1);
        oceanFFTCompute.SetFloat("lambda", -1.0f);
        oceanFFTCompute.SetBuffer(kernelUpdateMesh, "Ht", bufferHt);
        oceanFFTCompute.SetBuffer(kernelUpdateMesh, "HtSlopeX", bufferHtSlopeX);
        oceanFFTCompute.SetBuffer(kernelUpdateMesh, "HtSlopeZ", bufferHtSlopeZ);
        oceanFFTCompute.SetBuffer(kernelUpdateMesh, "HtDX", bufferHtDX);
        oceanFFTCompute.SetBuffer(kernelUpdateMesh, "HtDZ", bufferHtDZ);
        oceanFFTCompute.SetBuffer(kernelUpdateMesh, "Vertices", drawVertices);
        oceanFFTCompute.SetBuffer(kernelUpdateMesh, "Normals", drawNormals);
        int tg = Mathf.CeilToInt(N / 8.0f);
        oceanFFTCompute.Dispatch(kernelUpdateMesh, tg, tg, 1);
    }
}
