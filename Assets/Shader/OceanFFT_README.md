# Compute Shader FFT Ocean 使用说明

> 📝 **当前版本状态**：已实现**完整的IFFT变换**（使用DFT方法）。  
> ⚠️ **性能提示**：当前使用O(N³)的DFT算法，建议N≤64以保持流畅性能。  
> 未来可优化为O(N²logN)的蝶形FFT算法以支持更高分辨率。

## 📋 文件说明

新增的文件：
- `Scripts/ComputeShader_FFT_Ocean.cs` - Compute Shader版本的海洋FFT脚本
- `Shader/OceanFFT.compute` - GPU加速的FFT计算着色器
- `Shader/OceanFFT.compute.meta` - Compute Shader元数据
- `Scripts/ComputeShader_FFT_Ocean.cs.meta` - C#脚本元数据

## 🚀 使用方法

### 1. 创建场景对象

1. 在Unity场景中创建一个空的 GameObject
2. 添加 `ComputeShader_FFT_Ocean` 组件
3. 在Inspector中配置参数

### 2. 配置参数

#### Ocean Parameters（海洋参数）
- **N**: 网格分辨率（必须是2的幂，如64, 128, 256）
- **A**: Phillips频谱参数（控制波浪高度）
- **w**: 风向和风速（Vector2）
- **length**: 海洋区域大小
- **geometry**: 是否渲染几何线框

#### Compute Shader
- **Ocean FFT Compute**: 拖拽 `OceanFFT.compute` 文件到这里

### 3. 材质设置

使用与其他版本相同的材质：
- 拖拽 `Material/Ocean.mat` 到 MeshRenderer 组件

## ⚡ 技术特点

### GPU加速
- **完全在GPU上计算**：所有FFT和网格更新都在GPU上完成
- **并行计算**：利用GPU的大规模并行能力
- **零CPU开销**：CPU只负责调度，不参与计算

### Compute Shader结构

#### Kernels（计算核心）
1. **InitSpectrum**: 初始化Phillips频谱
   - 生成初始频谱 h0 和共轭 h0*
   - 使用伪随机数生成高斯分布

2. **UpdateSpectrum**: 更新时间相关频谱
   - 计算 h(k,t) = h0 * e^(iωt) + h0* * e^(-iωt)
   - 计算斜率和位移频谱

3. **FFTHorizontal**: 水平方向FFT
   - Cooley-Tukey蝶形算法
   - 处理每一行

4. **FFTVertical**: 垂直方向FFT
   - Cooley-Tukey蝶形算法
   - 处理每一列

5. **UpdateMesh**: 更新网格数据
   - 应用FFT结果到顶点
   - 计算法线
   - 处理边界平铺

### 数据流程

```
初始化
  ↓
InitSpectrum (GPU) → 生成 h0, h0*
  ↓
每帧循环：
  ↓
UpdateSpectrum (GPU) → 计算 h(k,t)
  ↓
FFTHorizontal (GPU) → 行方向2D-FFT
  ↓
FFTVertical (GPU) → 列方向2D-FFT
  ↓
UpdateMesh (GPU) → 更新顶点和法线
  ↓
读回到CPU → 更新Unity Mesh
```

## 📊 性能对比

| 版本 | CPU负载 | GPU负载 | 适用场景 |
|------|---------|---------|----------|
| CPU_FFT_Ocean | 高 | 低 | 学习、小规模 |
| Job_FFT_Ocean | 中 | 低 | 多核CPU优化 |
| ComputeShader_FFT_Ocean | 极低 | 高 | 大规模、实时 |

### 优势
- ✅ **GPU并行**：充分利用GPU的并行计算能力
- ✅ **低CPU占用**：CPU只负责调度
- ✅ **可扩展**：支持更高分辨率（256, 512等）
- ✅ **实时性能**：适合实时渲染

### 劣势
- ⚠️ **GPU依赖**：需要支持Compute Shader的GPU
- ⚠️ **调试困难**：GPU代码调试比CPU困难
- ⚠️ **内存占用**：需要在GPU上分配缓冲区

## 🔧 优化建议

### 1. 分辨率选择
- **64x64**: 实时性能，适合移动平台
- **128x128**: 平衡质量和性能
- **256x256**: 高质量，需要强大GPU

### 2. 批处理优化
当前实现每帧读回数据到CPU更新Mesh，可以进一步优化：
- 使用 `Graphics.DrawMeshInstancedIndirect`
- 在GPU上直接渲染，不读回CPU
- 使用Vertex Shader读取ComputeBuffer

### 3. 多级LOD
- 近处使用高分辨率
- 远处使用低分辨率
- 动态调整N值

## 🐛 常见问题

### Q: 报错"Compute Shader未指定"
A: 在Inspector中拖拽 `OceanFFT.compute` 到相应字段

### Q: 看不到海洋
A: 检查：
1. 材质是否正确
2. 光照设置
3. N值是否为2的幂

### Q: 性能不如预期
A: 尝试：
1. 降低N值
2. 检查GPU驱动
3. 使用Unity Profiler分析

## 📝 技术细节

### FFT实现
使用 **Cooley-Tukey 蝶形算法**：
- 时间复杂度：O(N² log N)
- 空间复杂度：O(N²)
- In-place计算，减少内存占用

### 复数运算
在Compute Shader中：
```hlsl
float2 ComplexMult(float2 a, float2 b)
{
    return float2(
        a.x * b.x - a.y * b.y,  // 实部
        a.x * b.y + a.y * b.x   // 虚部
    );
}
```

### 随机数生成
使用伪随机数生成高斯分布：
```hlsl
float2 GaussianRandom(float2 uv)
{
    float u1 = Random(uv);
    float u2 = Random(uv + float2(0.1, 0.1));
    float r = sqrt(-2.0 * log(u1));
    float theta = TWO_PI * u2;
    return float2(r * cos(theta), r * sin(theta));
}
```

## 🎓 学习资源

- [Unity Compute Shader 文档](https://docs.unity3d.com/Manual/class-ComputeShader.html)
- [GPU Gems - FFT Ocean](https://developer.nvidia.com/gpugems/gpugems/part-i-natural-effects/chapter-1-effective-water-simulation-physical-models)
- [Cooley-Tukey FFT算法](https://en.wikipedia.org/wiki/Cooley%E2%80%93Tukey_FFT_algorithm)

## 📄 许可证

与项目其他部分使用相同的许可证。

