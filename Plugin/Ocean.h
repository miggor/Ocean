#ifndef OCEAN_H
#define OCEAN_H

#ifdef _WIN32
    #define EXPORT __declspec(dllexport)
#else
    #define EXPORT
#endif

#ifdef __cplusplus
extern "C" {
#endif

// GL.IssuePluginEvent 相关接口
EXPORT void* GetRenderEventFunc();

// 海洋模拟参数设置接口
EXPORT void SetOceanParameters(int N, float A, float windX, float windY, float length, bool geometry);
EXPORT void SetVertexDataPointer(void* verticesPtr, void* normalsPtr, void* texturesPtr, void* indicesPtr, int vertexCount);
EXPORT void SetTime(float time);

// 获取上一次 UpdateVertices 的执行时间（毫秒）
EXPORT double GetLastUpdateTime();

// Unity图形设备接口
EXPORT void UnitySetGraphicsDevice(void* device, int deviceType, int eventType);

#ifdef __cplusplus
}
#endif

#endif // OCEAN_H 