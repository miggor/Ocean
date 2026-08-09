using UnityEngine;
using Unity.Collections;
using Unity.Jobs;
using System.Diagnostics;

public class Job_FFT_Ocean : OceanBase
{
    private float g = 9.81f;

    private Vector2[] texture;
    private Vector2[] _texture;
    private Vector3[] _vertex;

    private NativeArray<BurstComplex> h_tilde;
    private NativeArray<BurstComplex> h_tilde_slopex;
    private NativeArray<BurstComplex> h_tilde_slopez;
    private NativeArray<BurstComplex> h_tilde_dx;
    private NativeArray<BurstComplex> h_tilde_dz;
    private NativeArray<BurstComplex> temp_h_tilde;
    private NativeArray<BurstComplex> temp_h_tilde_slopex;
    private NativeArray<BurstComplex> temp_h_tilde_slopez;
    private NativeArray<BurstComplex> temp_h_tilde_dx;
    private NativeArray<BurstComplex> temp_h_tilde_dz;
    private JobFFT jobFFT;

    private static System.Random random = new System.Random();
    private static readonly int[] signs = new int[2] { 1, -1 };
    private static readonly BurstComplex ZERO = new BurstComplex(0, 0);

    private static float uniformRandomVariable() => (float)random.NextDouble();

    private static complex gaussianRandomVariable()
    {
        float x1, x2, w;
        do
        {
            x1 = 2.0f * uniformRandomVariable() - 1.0f;
            x2 = 2.0f * uniformRandomVariable() - 1.0f;
            w = x1 * x1 + x2 * x2;
        } while (w >= 1.0f);
        w = Mathf.Sqrt((-2.0f * Mathf.Log(w)) / w);
        return new complex(x1 * w, x2 * w);
    }

    protected override void OnOceanInit()
    {
        texture = new Vector2[Nplus1 * Nplus1];
        _texture = new Vector2[Nplus1 * Nplus1];
        _vertex = new Vector3[Nplus1 * Nplus1];
        System.Array.Copy(vertices, _vertex, vertices.Length);

        h_tilde = new NativeArray<BurstComplex>(N * N, Allocator.Persistent);
        h_tilde_slopex = new NativeArray<BurstComplex>(N * N, Allocator.Persistent);
        h_tilde_slopez = new NativeArray<BurstComplex>(N * N, Allocator.Persistent);
        h_tilde_dx = new NativeArray<BurstComplex>(N * N, Allocator.Persistent);
        h_tilde_dz = new NativeArray<BurstComplex>(N * N, Allocator.Persistent);
        temp_h_tilde = new NativeArray<BurstComplex>(N * N, Allocator.Persistent);
        temp_h_tilde_slopex = new NativeArray<BurstComplex>(N * N, Allocator.Persistent);
        temp_h_tilde_slopez = new NativeArray<BurstComplex>(N * N, Allocator.Persistent);
        temp_h_tilde_dx = new NativeArray<BurstComplex>(N * N, Allocator.Persistent);
        temp_h_tilde_dz = new NativeArray<BurstComplex>(N * N, Allocator.Persistent);
        jobFFT = new JobFFT((uint)N);

        for (int m = 0; m < Nplus1; m++)
        {
            for (int n = 0; n < Nplus1; n++)
            {
                int index = m * Nplus1 + n;
                complex htilde0 = hTilde_0(n, m);
                complex htilde0mk_conj = hTilde_0(-n, -m).conj();
                texture[index] = new Vector2(htilde0.a, htilde0.b);
                _texture[index] = new Vector2(htilde0mk_conj.a, htilde0mk_conj.b);
            }
        }
    }

    protected override void UpdateFFT()
    {
        float t = Time.time;
        stopwatch.Restart();
        prepareAndFFT(t);
        stopwatch.Stop();
        fftTime = (stopwatch.ElapsedTicks / (double)Stopwatch.Frequency) * 1000.0;
        applyFFTToVertices();
    }

    protected override void OnOceanDestroy()
    {
        jobFFT?.Dispose();
        if (h_tilde.IsCreated) h_tilde.Dispose();
        if (h_tilde_slopex.IsCreated) h_tilde_slopex.Dispose();
        if (h_tilde_slopez.IsCreated) h_tilde_slopez.Dispose();
        if (h_tilde_dx.IsCreated) h_tilde_dx.Dispose();
        if (h_tilde_dz.IsCreated) h_tilde_dz.Dispose();
        if (temp_h_tilde.IsCreated) temp_h_tilde.Dispose();
        if (temp_h_tilde_slopex.IsCreated) temp_h_tilde_slopex.Dispose();
        if (temp_h_tilde_slopez.IsCreated) temp_h_tilde_slopez.Dispose();
        if (temp_h_tilde_dx.IsCreated) temp_h_tilde_dx.Dispose();
        if (temp_h_tilde_dz.IsCreated) temp_h_tilde_dz.Dispose();
    }

    public float dispersion(int n_prime, int m_prime)
    {
        float w_0 = 2.0f * Mathf.PI / 200.0f;
        float kx = Mathf.PI * (2 * n_prime - N) / length;
        float kz = Mathf.PI * (2 * m_prime - N) / length;
        return Mathf.Floor(Mathf.Sqrt(g * Mathf.Sqrt(kx * kx + kz * kz)) / w_0) * w_0;
    }

    public float phillips(int n_prime, int m_prime)
    {
        Vector2 k = new Vector2(Mathf.PI * (2 * n_prime - N) / length,
                                Mathf.PI * (2 * m_prime - N) / length);
        float k_length = k.magnitude;
        if (k_length < 0.000001f) return 0.0f;

        float k_length2 = k_length * k_length;
        float k_length4 = k_length2 * k_length2;
        float k_dot_w = Vector2.Dot(k.normalized, w.normalized);
        float k_dot_w2 = k_dot_w * k_dot_w * k_dot_w * k_dot_w * k_dot_w * k_dot_w;
        float w_length = w.magnitude;
        float L = w_length * w_length / g;
        float L2 = L * L;
        float damping = 0.001f;
        float l2 = L2 * damping * damping;
        return A * Mathf.Exp(-1.0f / (k_length2 * L2)) / k_length4 * k_dot_w2 * Mathf.Exp(-k_length2 * l2);
    }

    public complex hTilde_0(int n_prime, int m_prime)
    {
        return gaussianRandomVariable() * Mathf.Sqrt(phillips(n_prime, m_prime) / 2.0f);
    }

    public BurstComplex hTildeBurst(float t, int n_prime, int m_prime)
    {
        int index = m_prime * Nplus1 + n_prime;
        BurstComplex htilde0 = new BurstComplex(texture[index].x, texture[index].y);
        BurstComplex htilde0mkconj = new BurstComplex(_texture[index].x, _texture[index].y);
        float omegat = dispersion(n_prime, m_prime) * t;
        float cos_ = Mathf.Cos(omegat);
        float sin_ = Mathf.Sin(omegat);
        return htilde0 * new BurstComplex(cos_, sin_) + htilde0mkconj * new BurstComplex(cos_, -sin_);
    }

    private void prepareAndFFT(float t)
    {
        float kx, kz, len;
        int index;

        for (int m_prime = 0; m_prime < N; m_prime++)
        {
            kz = Mathf.PI * (2.0f * m_prime - N) / length;
            for (int n_prime = 0; n_prime < N; n_prime++)
            {
                kx = Mathf.PI * (2 * n_prime - N) / length;
                len = Mathf.Sqrt(kx * kx + kz * kz);
                index = m_prime * N + n_prime;

                h_tilde[index] = hTildeBurst(t, n_prime, m_prime);
                h_tilde_slopex[index] = h_tilde[index] * new BurstComplex(0, kx);
                h_tilde_slopez[index] = h_tilde[index] * new BurstComplex(0, kz);
                if (len < 0.000001f)
                {
                    h_tilde_dx[index] = ZERO;
                    h_tilde_dz[index] = ZERO;
                }
                else
                {
                    h_tilde_dx[index] = h_tilde[index] * new BurstComplex(0, -kx / len);
                    h_tilde_dz[index] = h_tilde[index] * new BurstComplex(0, -kz / len);
                }
            }
        }

        for (int m_prime = 0; m_prime < N; m_prime++)
        {
            JobHandle h0 = jobFFT.fft(h_tilde, temp_h_tilde, 1, m_prime * N).Schedule();
            JobHandle h1 = jobFFT.fft(h_tilde_slopex, temp_h_tilde_slopex, 1, m_prime * N).Schedule();
            JobHandle h2 = jobFFT.fft(h_tilde_slopez, temp_h_tilde_slopez, 1, m_prime * N).Schedule();
            JobHandle h3 = jobFFT.fft(h_tilde_dx, temp_h_tilde_dx, 1, m_prime * N).Schedule();
            JobHandle h4 = jobFFT.fft(h_tilde_dz, temp_h_tilde_dz, 1, m_prime * N).Schedule();
            JobHandle combined = JobHandle.CombineDependencies(
                JobHandle.CombineDependencies(h0, h1),
                JobHandle.CombineDependencies(h2, h3));
            JobHandle.CombineDependencies(combined, h4).Complete();
        }
        h_tilde.CopyFrom(temp_h_tilde);
        h_tilde_slopex.CopyFrom(temp_h_tilde_slopex);
        h_tilde_slopez.CopyFrom(temp_h_tilde_slopez);
        h_tilde_dx.CopyFrom(temp_h_tilde_dx);
        h_tilde_dz.CopyFrom(temp_h_tilde_dz);

        for (int n_prime = 0; n_prime < N; n_prime++)
        {
            JobHandle h0 = jobFFT.fft(h_tilde, temp_h_tilde, N, n_prime).Schedule();
            JobHandle h1 = jobFFT.fft(h_tilde_slopex, temp_h_tilde_slopex, N, n_prime).Schedule();
            JobHandle h2 = jobFFT.fft(h_tilde_slopez, temp_h_tilde_slopez, N, n_prime).Schedule();
            JobHandle h3 = jobFFT.fft(h_tilde_dx, temp_h_tilde_dx, N, n_prime).Schedule();
            JobHandle h4 = jobFFT.fft(h_tilde_dz, temp_h_tilde_dz, N, n_prime).Schedule();
            JobHandle combined = JobHandle.CombineDependencies(
                JobHandle.CombineDependencies(h0, h1),
                JobHandle.CombineDependencies(h2, h3));
            JobHandle.CombineDependencies(combined, h4).Complete();
        }
        h_tilde.CopyFrom(temp_h_tilde);
        h_tilde_slopex.CopyFrom(temp_h_tilde_slopex);
        h_tilde_slopez.CopyFrom(temp_h_tilde_slopez);
        h_tilde_dx.CopyFrom(temp_h_tilde_dx);
        h_tilde_dz.CopyFrom(temp_h_tilde_dz);
    }

    private void applyFFTToVertices()
    {
        float lambda = -1.0f;
        int sign;
        int index, index1;
        Vector3 n;
        for (int m_prime = 0; m_prime < N; m_prime++)
        {
            for (int n_prime = 0; n_prime < N; n_prime++)
            {
                index = m_prime * N + n_prime;
                index1 = m_prime * Nplus1 + n_prime;
                sign = signs[(n_prime + m_prime) & 1];

                h_tilde[index] = h_tilde[index] * sign;
                vertices[index1].y = h_tilde[index].a;

                h_tilde_dx[index] = h_tilde_dx[index] * sign;
                h_tilde_dz[index] = h_tilde_dz[index] * sign;
                vertices[index1].x = _vertex[index1].x + h_tilde_dx[index].a * lambda;
                vertices[index1].z = _vertex[index1].z + h_tilde_dz[index].a * lambda;

                h_tilde_slopex[index] = h_tilde_slopex[index] * sign;
                h_tilde_slopez[index] = h_tilde_slopez[index] * sign;
                n = new Vector3(0.0f - h_tilde_slopex[index].a, 1.0f, 0.0f - h_tilde_slopez[index].a).normalized;
                normals[index1] = n;

                if (n_prime == 0 && m_prime == 0)
                {
                    int idx = index1 + N + Nplus1 * N;
                    vertices[idx].y = h_tilde[index].a;
                    vertices[idx].x = _vertex[idx].x + h_tilde_dx[index].a * lambda;
                    vertices[idx].z = _vertex[idx].z + h_tilde_dz[index].a * lambda;
                    normals[idx] = n;
                }
                if (n_prime == 0)
                {
                    int idx = index1 + N;
                    vertices[idx].y = h_tilde[index].a;
                    vertices[idx].x = _vertex[idx].x + h_tilde_dx[index].a * lambda;
                    vertices[idx].z = _vertex[idx].z + h_tilde_dz[index].a * lambda;
                    normals[idx] = n;
                }
                if (m_prime == 0)
                {
                    int idx = index1 + Nplus1 * N;
                    vertices[idx].y = h_tilde[index].a;
                    vertices[idx].x = _vertex[idx].x + h_tilde_dx[index].a * lambda;
                    vertices[idx].z = _vertex[idx].z + h_tilde_dz[index].a * lambda;
                    normals[idx] = n;
                }
            }
        }
    }
}
