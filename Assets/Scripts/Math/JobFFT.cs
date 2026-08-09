using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Burst;

// 完整的FFT Job - 包含整个FFT计算过程
[BurstCompile]
public struct FFTJob : IJob
{
    [ReadOnly] public NativeArray<BurstComplex> input;
    public NativeArray<BurstComplex> output;
    [ReadOnly] public NativeArray<uint> reversed;
    [ReadOnly] public NativeArray<BurstComplex> T;
    [ReadOnly] public NativeArray<int> T_offsets;
    
    public int stride;
    public int offset;
    public uint N;
    public uint log_2_N;
    
    [DeallocateOnJobCompletion] public NativeArray<BurstComplex> c0;
    [DeallocateOnJobCompletion] public NativeArray<BurstComplex> c1;
    private uint which;

    public void Execute()
    {
        which = 0;

        // 初始化c[which]数组
        for (int i = 0; i < N; i++) 
        {
            if (which == 0)
                c0[i] = input[(int)reversed[i] * stride + offset];
            else
                c1[i] = input[(int)reversed[i] * stride + offset];
        }

        uint loops = N >> 1;
        int size = 1 << 1;
        int size_over_2 = 1;
        int w_ = 0;
        
        for (int i = 1; i <= log_2_N; i++)
        {
            which ^= 1;
            
            // 串行执行j循环，避免数据竞争
            for (int j = 0; j < loops; j++)
            {
                // 直接执行蝶形运算，不使用Job分割
                for (int k = 0; k < size; k++)
                {
                    if (k < size_over_2)
                    {
                        // 对应FFT.cs第69-70行
                        if (which == 0)
                            c0[size * j + k] = c1[size * j + k] +
                                              c1[size * j + size_over_2 + k] * T[T_offsets[w_] + k];
                        else
                            c1[size * j + k] = c0[size * j + k] +
                                              c0[size * j + size_over_2 + k] * T[T_offsets[w_] + k];
                    }
                    else
                    {
                        // 对应FFT.cs第75-76行
                        if (which == 0)
                            c0[size * j + k] = c1[size * j - size_over_2 + k] -
                                              c1[size * j + k] * T[T_offsets[w_] + (k - size_over_2)];
                        else
                            c1[size * j + k] = c0[size * j - size_over_2 + k] -
                                              c0[size * j + k] * T[T_offsets[w_] + (k - size_over_2)];
                    }
                }
            }
 
            loops >>= 1;
            size <<= 1;
            size_over_2 <<= 1;
            w_++;
        }

        // 赋值output
        for (int i = 0; i < N; i++) 
            output[i * stride + offset] = (which == 0) ? c0[i] : c1[i];
    }
}

// Job版本的FFT类
public class JobFFT
{
    private uint N;
    private uint log_2_N;
    private float pi2;
    private NativeArray<uint> reversed;
    private NativeArray<BurstComplex> T;
    private NativeArray<int> T_offsets; // 每层T数组的偏移量

    public JobFFT(uint N)
    {
        this.N = N;
        this.pi2 = 2 * math.PI;
        this.log_2_N = (uint)(math.log(N) / math.log(2));

        // 初始化reversed数组
        reversed = new NativeArray<uint>((int)N, Allocator.Persistent);
        for (uint i = 0; i < N; i++) 
            reversed[(int)i] = reverse(i);

        // 计算T数组的总大小和每层偏移量
        int totalTSize = 0;
        T_offsets = new NativeArray<int>((int)log_2_N, Allocator.Persistent);
        
        uint pow2 = 1;
        for (uint i = 0; i < log_2_N; i++)
        {
            T_offsets[(int)i] = totalTSize;
            totalTSize += (int)pow2;
            pow2 *= 2;
        }
        
        T = new NativeArray<BurstComplex>(totalTSize, Allocator.Persistent);
        
        // 初始化T数组
        pow2 = 1;
        for (uint i = 0; i < log_2_N; i++)
        {
            for (uint j = 0; j < pow2; j++) 
                T[T_offsets[(int)i] + (int)j] = t(j, pow2 * 2);
            pow2 *= 2;
        }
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

    public BurstComplex t(uint x, uint N)
    {
        return new BurstComplex(math.cos(pi2 * x / N), math.sin(pi2 * x / N));
    }

    // 返回FFT Job，由调用侧进行Schedule
    public FFTJob fft(NativeArray<BurstComplex> input, NativeArray<BurstComplex> output, int stride, int offset)
    {
        return new FFTJob
        {
            input = input,
            output = output,
            reversed = reversed,
            T = T,
            T_offsets = T_offsets,
            stride = stride,
            offset = offset,
            N = N,
            log_2_N = log_2_N,
            c0 = new NativeArray<BurstComplex>((int)N, Allocator.TempJob),
            c1 = new NativeArray<BurstComplex>((int)N, Allocator.TempJob)
        };
    }

    public void Dispose()
    {
        if (reversed.IsCreated) reversed.Dispose();
        if (T.IsCreated) T.Dispose();
        if (T_offsets.IsCreated) T_offsets.Dispose();
    }
} 