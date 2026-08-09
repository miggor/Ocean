# Compute Shader FFT Ocean 修复说明

## 问题
用户反馈："computer shader版本效果不对，只有中心处几个顶点有扰动，其他的都是静止的"

## 根本原因分析
通过对比CPU版本(`CPU_FFT_Ocean.cs`)和Compute Shader版本，发现了以下关键问题：

### 1. 共轭频谱计算错误
**位置**: `OceanFFT.compute` - `InitSpectrum` kernel

**问题**:
```hlsl
// 错误的实现
float2 k_neg = -k;  // 简单取负
float ph_neg = Phillips(k_neg);
```

**CPU版本的正确逻辑**:
```csharp
htilde0mk_conj = hTilde_0(-n_prime, -m_prime).conj();
// 其中phillips内部计算: k = PI * (2 * n_prime - N) / length
```

对于`(-n, -m)`，波数应该是`k(-n, -m) = PI * (2*(-n) - N) / length`，而不是简单的`-k(n, m)`。

**修复**:
```hlsl
// 正确实现：重新计算k(-n, -m)的Phillips谱
float2 k_neg = float2(
    PI * (2.0 * (-n) - N) / oceanLength,
    PI * (2.0 * (-m) - N) / oceanLength
);
float ph_neg = Phillips(k_neg);
```

### 2. CPU-GPU数据传输导致的性能和正确性问题
**位置**: `ComputeShader_FFT_Ocean.cs` - `PerformIFFT2D` 方法

**问题**:
```csharp
// 错误：通过CPU中转复制buffer
buffer.SetData(GetBufferData(bufferFFTTemp));
// 这会导致：
// 1. GPU -> CPU -> GPU的双重数据传输，严重影响性能
// 2. 可能的数据同步问题和精度损失
```

**修复**:
添加专门的`CopyBuffer` kernel在GPU端完成复制（兼容所有Unity版本）：
```hlsl
// Kernel 6: 复制Buffer（GPU端操作，避免CPU-GPU数据传输）
[numthreads(8, 8, 1)]
void CopyBuffer(uint3 id : SV_DispatchThreadID)
{
    if (id.x >= (uint)N || id.y >= (uint)N)
        return;
    
    int index = id.y * N + id.x;
    Input[index] = Output[index];
}
```

C#端调用：
```csharp
// 使用CopyBuffer kernel复制结果
oceanFFTCompute.SetBuffer(kernelCopyBuffer, "Input", buffer);
oceanFFTCompute.SetBuffer(kernelCopyBuffer, "Output", bufferFFTTemp);
oceanFFTCompute.Dispatch(kernelCopyBuffer, threadGroups, threadGroups, 1);
```

### 3. UpdateSpectrum 精确对齐CPU版本
**位置**: `OceanFFT.compute` - `UpdateSpectrum` kernel

**改进**: 将波数计算分解为`kx`和`kz`，与CPU版本的`evaluateWavesFFT`中的step1完全一致：
```hlsl
float kx = PI * (2.0 * n - N) / oceanLength;
float kz = PI * (2.0 * m - N) / oceanLength;
```

## 修复的文件
1. `Shader/OceanFFT.compute`
   - `InitSpectrum` kernel：修复共轭频谱计算
   - `UpdateSpectrum` kernel：重构以完全匹配CPU版本逻辑

2. `Scripts/ComputeShader_FFT_Ocean.cs`
   - `PerformIFFT2D` 方法：使用`CopyBuffer` kernel在GPU端复制buffer，替代CPU中转
   - 添加调试代码以验证频谱数据正确性

3. `Shader/OceanFFT.compute`
   - 新增`CopyBuffer` kernel：专门用于GPU端buffer复制，避免API兼容性问题

## 验证方法
运行场景时，控制台会输出：
- 初始频谱的统计信息（非零元素数量、最大幅度）
- 前3帧的Ht频谱统计信息

如果修复成功，应该看到：
- 初始频谱有大量非零元素（不是只有几个）
- Ht频谱随时间变化
- 海洋网格所有顶点都有动画效果（不仅仅是中心几个）

## 与CPU版本的对应关系
| CPU版本 | Compute Shader版本 | 说明 |
|---------|-------------------|------|
| `Start()` 中的初始化 | `InitSpectrum` kernel | 计算h0和h0_conj |
| `evaluateWavesFFT` Step1 | `UpdateSpectrum` kernel | 计算Ht及其衍生频谱 |
| `evaluateWavesFFT` Step2+3 | `PerformFFT` (DFT) | 2D IFFT变换 |
| `evaluateWavesFFT` Step4 | `UpdateMesh` kernel | 更新顶点和法线 |

## 性能说明
当前实现使用DFT（O(N³)复杂度）而非真正的FFT（O(N²logN)复杂度）。这是为了保证正确性优先。
如果性能不满足需求，后续可以优化为Butterfly FFT算法。

## 日期
2025-10-21

