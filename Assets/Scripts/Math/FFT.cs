using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FFT
{
    private uint N;
    private uint which;
    private uint log_2_N;
    private float pi2;
    private uint[] reversed;
    private complex[][] T;
    private complex[][] c = new complex[2][];

    public FFT(uint N)
    {
        this.N = N;
        this.T = null;
        this.pi2 = 2 * Mathf.PI;
        this.log_2_N = (uint)(Mathf.Log(N) / Mathf.Log(2));

        this.reversed = new uint[N];     // prep bit reversals
        for (uint i = 0; i < N; i++) 
            reversed[i] = reverse(i);

        uint pow2 = 1;
        T = new complex[log_2_N][];      // prep T
        for (uint i = 0; i < log_2_N; i++)
        {
            T[i] = new complex[pow2];
            for (uint j = 0; j < pow2; j++) T[i][j] = t(j, pow2 * 2);
            pow2 *= 2;
        }

        c[0] = new complex[N];
        c[1] = new complex[N];
        which = 0;

    }
    public uint reverse(uint i)
    {
        uint res = 0;
        for (int j = 0; j < log_2_N; j++)
        {
            res = (res << 1) + (i & 1);
            i >>= 1;
        }
        return res;
    }
    public complex t(uint x, uint N)
    {
        return new complex(Mathf.Cos(pi2 * x / N), Mathf.Sin(pi2 * x / N));
    }
    public void fft(complex[] input, complex[] output, int stride, int offset)
    {
        for (int i = 0; i < N; i++) c[which][i] = input[reversed[i] * stride + offset];

        uint loops = N >> 1;
        int size = 1 << 1;
        int size_over_2 = 1;
        int w_ = 0;
        for (int i = 1; i <= log_2_N; i++)
        {
            which ^= 1;
            for (int j = 0; j < loops; j++)
            {
                for (int k = 0; k < size_over_2; k++)
                {
                    c[which][size * j + k] = c[which ^ 1][size * j + k] +
                                  c[which ^ 1][size * j + size_over_2 + k] * T[w_][k];
                }

                for (int k = size_over_2; k < size; k++)
                {
                    c[which][size * j + k] = c[which ^ 1][size * j - size_over_2 + k] -
                                  c[which ^ 1][size * j + k] * T[w_][k - size_over_2];
                }
            }
            loops >>= 1;
            size <<= 1;
            size_over_2 <<= 1;
            w_++;
        }

        for (int i = 0; i < N; i++) output[i * stride + offset] = c[which][i];
    }


}
