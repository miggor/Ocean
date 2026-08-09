#include "Ocean.h"
#include "src/complex.h"
#include "src/vector.h"
#include "src/fft.h"
#include <cmath>
#include <vector>
#include <random>
#include <algorithm>
#include <chrono>

#ifndef M_PI
#define M_PI 3.14159265358979323846
#endif

// Unity插件接口约定
#define UNITY_INTERFACE_API __stdcall
#define UNITY_INTERFACE_EXPORT __declspec(dllexport)

// 海洋模拟类
class cOcean {
private:
    bool geometry;                // flag to render geometry or surface
    float g;                      // gravity constant
    int N, Nplus1;               // dimension -- N should be a power of 2
    float A;                      // phillips spectrum parameter -- affects heights of waves
    vector2 w;                    // wind parameter
    float length;                 // length parameter
    
    complex *h_tilde,             // for fast fourier transform
            *h_tilde_slopex, *h_tilde_slopez,
            *h_tilde_dx, *h_tilde_dz;
    cFFT *fft;                    // fast fourier transform

    // 存储初始的htilde0数据（用于时间演化）
    complex *htilde0;             // htilde0 for time evolution
    complex *htilde0mk_conj;      // htilde0mk conjugate for time evolution

    // 随机数生成器
    std::random_device rd;
    std::mt19937 gen;
    std::uniform_real_distribution<float> dis;

public:
    cOcean(const int N, const float A, const vector2 w, const float length, const bool geometry);
    ~cOcean();
    
    float dispersion(int n_prime, int m_prime);
    float phillips(int n_prime, int m_prime);
    complex hTilde_0(int n_prime, int m_prime);
    complex hTilde(float t, int n_prime, int m_prime);
    void evaluateWavesFFT(float t, float* verticesPtr, float* normalsPtr);
    
    int getNplus1() { return Nplus1; }
    bool getGeometry() { return geometry; }
    float getLength() { return length; }
};

// 全局海洋实例
static cOcean* g_ocean = nullptr;
static float g_time = 0.0f;
static bool g_initialized = false;

// 顶点数据指针（来自Unity）
static float* g_verticesPtr = nullptr;
static float* g_normalsPtr = nullptr;
static float* g_texturesPtr = nullptr;
static int* g_indicesPtr = nullptr;
static int g_vertexCount = 0;

// 存储上一次 UpdateVertices 的执行时间（毫秒）
static double g_lastUpdateTime = 0.0;

// 事件ID定义
const int INITIALIZE_EVENT = 0;
const int UPDATE_VERTICES_EVENT = 1;
const int DESTROY_EVENT = 2;



// 随机数生成函数
static float uniformRandomVariable() {
    static std::random_device rd;
    static std::mt19937 gen(rd());
    static std::uniform_real_distribution<float> dis(0.0f, 1.0f);
    return dis(gen);
}

static complex gaussianRandomVariable() {
    float x1, x2, w;
    do {
        x1 = 2.0f * uniformRandomVariable() - 1.0f;
        x2 = 2.0f * uniformRandomVariable() - 1.0f;
        w = x1 * x1 + x2 * x2;
    } while (w >= 1.0f);
    w = sqrt((-2.0f * log(w)) / w);
    return complex(x1 * w, x2 * w);
}

// cOcean构造函数
cOcean::cOcean(const int N, const float A, const vector2 w, const float length, const bool geometry) :
    g(9.81f), geometry(geometry), N(N), Nplus1(N+1), A(A), w(w), length(length),
    h_tilde(0), h_tilde_slopex(0), h_tilde_slopez(0), h_tilde_dx(0), h_tilde_dz(0), fft(0),
    htilde0(0), htilde0mk_conj(0), gen(rd()), dis(0.0f, 1.0f)
{
    h_tilde        = new complex[N*N];
    h_tilde_slopex = new complex[N*N];
    h_tilde_slopez = new complex[N*N];
    h_tilde_dx     = new complex[N*N];
    h_tilde_dz     = new complex[N*N];
    fft            = new cFFT((unsigned int)N);
    htilde0        = new complex[Nplus1*Nplus1];
    htilde0mk_conj = new complex[Nplus1*Nplus1];

    // 初始化htilde0数据
    for (int m_prime = 0; m_prime < Nplus1; m_prime++) {
        for (int n_prime = 0; n_prime < Nplus1; n_prime++) {
            int index = m_prime * Nplus1 + n_prime;
            htilde0[index] = hTilde_0(n_prime, m_prime);
            htilde0mk_conj[index] = hTilde_0(-n_prime, -m_prime).conj();
        }
    }
}

cOcean::~cOcean() {
    if (h_tilde)        delete [] h_tilde;
    if (h_tilde_slopex) delete [] h_tilde_slopex;
    if (h_tilde_slopez) delete [] h_tilde_slopez;
    if (h_tilde_dx)     delete [] h_tilde_dx;
    if (h_tilde_dz)     delete [] h_tilde_dz;
    if (fft)            delete fft;
    if (htilde0)        delete [] htilde0;
    if (htilde0mk_conj) delete [] htilde0mk_conj;
}

float cOcean::dispersion(int n_prime, int m_prime) {
    float w_0 = 2.0f * M_PI / 200.0f;
    float kx = M_PI * (2 * n_prime - N) / length;
    float kz = M_PI * (2 * m_prime - N) / length;
    return floor(sqrt(g * sqrt(kx * kx + kz * kz)) / w_0) * w_0;
}

float cOcean::phillips(int n_prime, int m_prime) {
    vector2 k(M_PI * (2 * n_prime - N) / length,
              M_PI * (2 * m_prime - N) / length);
    float k_length  = k.length();
    if (k_length < 0.000001) return 0.0f;

    float k_length2 = k_length  * k_length;
    float k_length4 = k_length2 * k_length2;

    float k_dot_w   = k.unit() * w.unit();
    float k_dot_w2  = k_dot_w * k_dot_w * k_dot_w * k_dot_w * k_dot_w * k_dot_w;

    float w_length  = w.length();
    float L         = w_length * w_length / g;
    float L2        = L * L;
    
    float damping   = 0.001f;
    float l2        = L2 * damping * damping;

    return A * exp(-1.0f / (k_length2 * L2)) / k_length4 * k_dot_w2 * exp(-k_length2 * l2);
}

complex cOcean::hTilde_0(int n_prime, int m_prime) {
    complex r = gaussianRandomVariable();
    return r * sqrt(phillips(n_prime, m_prime) / 2.0f);
}

complex cOcean::hTilde(float t, int n_prime, int m_prime) {
    int index = m_prime * Nplus1 + n_prime;

    complex htilde0_val = htilde0[index];
    complex htilde0mkconj = htilde0mk_conj[index];

    float omegat = dispersion(n_prime, m_prime) * t;

    float cos_ = cos(omegat);
    float sin_ = sin(omegat);

    complex c0(cos_,  sin_);
    complex c1(cos_, -sin_);

    return htilde0_val * c0 + htilde0mkconj * c1;
}



void cOcean::evaluateWavesFFT(float t, float* verticesPtr, float* normalsPtr) {
    float kx, kz, len, lambda = -1.0f;
    int index, index1;

    // 计算FFT数据
    for (int m_prime = 0; m_prime < N; m_prime++) {
        kz = M_PI * (2.0f * m_prime - N) / length;
        for (int n_prime = 0; n_prime < N; n_prime++) {
            kx = M_PI*(2 * n_prime - N) / length;
            len = sqrt(kx * kx + kz * kz);
            index = m_prime * N + n_prime;

            h_tilde[index] = hTilde(t, n_prime, m_prime);
            h_tilde_slopex[index] = h_tilde[index] * complex(0, kx);
            h_tilde_slopez[index] = h_tilde[index] * complex(0, kz);
            if (len < 0.000001f) {
                h_tilde_dx[index]     = complex(0.0f, 0.0f);
                h_tilde_dz[index]     = complex(0.0f, 0.0f);
            } else {
                h_tilde_dx[index]     = h_tilde[index] * complex(0, -kx/len);
                h_tilde_dz[index]     = h_tilde[index] * complex(0, -kz/len);
            }
        }
    }

    // 执行FFT变换
    for (int m_prime = 0; m_prime < N; m_prime++) {
        fft->fft(h_tilde, h_tilde, 1, m_prime * N);
        fft->fft(h_tilde_slopex, h_tilde_slopex, 1, m_prime * N);
        fft->fft(h_tilde_slopez, h_tilde_slopez, 1, m_prime * N);
        fft->fft(h_tilde_dx, h_tilde_dx, 1, m_prime * N);
        fft->fft(h_tilde_dz, h_tilde_dz, 1, m_prime * N);
    }
    for (int n_prime = 0; n_prime < N; n_prime++) {
        fft->fft(h_tilde, h_tilde, N, n_prime);
        fft->fft(h_tilde_slopex, h_tilde_slopex, N, n_prime);
        fft->fft(h_tilde_slopez, h_tilde_slopez, N, n_prime);
        fft->fft(h_tilde_dx, h_tilde_dx, N, n_prime);
        fft->fft(h_tilde_dz, h_tilde_dz, N, n_prime);
    }

    // 直接写入Unity的顶点数据
    int sign;
    float signs[] = { 1.0f, -1.0f };
    vector3 n;
    for (int m_prime = 0; m_prime < N; m_prime++) {
        for (int n_prime = 0; n_prime < N; n_prime++) {
            index  = m_prime * N + n_prime;        // index into h_tilde..
            index1 = m_prime * Nplus1 + n_prime;   // index into vertices

            sign = signs[(n_prime + m_prime) & 1];

            h_tilde[index]     = h_tilde[index] * sign;

            // 计算原始位置
            float ox = (n_prime - N / 2.0f) * length / N;
            float oz = (m_prime - N / 2.0f) * length / N;

            // 应用sign到位移数据
            h_tilde_dx[index] = h_tilde_dx[index] * sign;
            h_tilde_dz[index] = h_tilde_dz[index] * sign;

            // 写入顶点位置 (x, y, z)
            verticesPtr[index1 * 3] = ox + h_tilde_dx[index].a * lambda;     // x
            verticesPtr[index1 * 3 + 1] = h_tilde[index].a;                  // y (height)
            verticesPtr[index1 * 3 + 2] = oz + h_tilde_dz[index].a * lambda; // z
            
            // 计算法线
            h_tilde_slopex[index] = h_tilde_slopex[index] * sign;
            h_tilde_slopez[index] = h_tilde_slopez[index] * sign;
            n = vector3(0.0f - h_tilde_slopex[index].a, 1.0f, 0.0f - h_tilde_slopez[index].a).unit();
            
            // 写入法线 (nx, ny, nz)
            normalsPtr[index1 * 3] = n.x;     // nx
            normalsPtr[index1 * 3 + 1] = n.y; // ny
            normalsPtr[index1 * 3 + 2] = n.z; // nz

            // 处理边界顶点（参考CPU版本的实现）
            if (n_prime == 0 && m_prime == 0) {
                // 右下角边界点
                int borderIndex = index1 + N + Nplus1 * N;
                // 边界顶点的实际位置应该是 (N, N)
                float baseX = (N - N / 2.0f) * length / N;
                float baseZ = (N - N / 2.0f) * length / N;
                
                verticesPtr[borderIndex * 3] = baseX + h_tilde_dx[index].a * lambda;     // x
                verticesPtr[borderIndex * 3 + 1] = h_tilde[index].a;                     // y
                verticesPtr[borderIndex * 3 + 2] = baseZ + h_tilde_dz[index].a * lambda; // z
                
                normalsPtr[borderIndex * 3] = n.x;     // nx
                normalsPtr[borderIndex * 3 + 1] = n.y; // ny
                normalsPtr[borderIndex * 3 + 2] = n.z; // nz
            }
            if (n_prime == 0) {
                // 右边界点
                int borderIndex = index1 + N;
                // 边界顶点的实际位置应该是 (N, m_prime)
                float baseX = (N - N / 2.0f) * length / N;
                float baseZ = (m_prime - N / 2.0f) * length / N;
                
                verticesPtr[borderIndex * 3] = baseX + h_tilde_dx[index].a * lambda;     // x
                verticesPtr[borderIndex * 3 + 1] = h_tilde[index].a;                     // y
                verticesPtr[borderIndex * 3 + 2] = baseZ + h_tilde_dz[index].a * lambda; // z
                
                normalsPtr[borderIndex * 3] = n.x;     // nx
                normalsPtr[borderIndex * 3 + 1] = n.y; // ny
                normalsPtr[borderIndex * 3 + 2] = n.z; // nz
            }
            if (m_prime == 0) {
                // 下边界点
                int borderIndex = index1 + Nplus1 * N;
                // 边界顶点的实际位置应该是 (n_prime, N)
                float baseX = (n_prime - N / 2.0f) * length / N;
                float baseZ = (N - N / 2.0f) * length / N;
                
                verticesPtr[borderIndex * 3] = baseX + h_tilde_dx[index].a * lambda;     // x
                verticesPtr[borderIndex * 3 + 1] = h_tilde[index].a;                     // y
                verticesPtr[borderIndex * 3 + 2] = baseZ + h_tilde_dz[index].a * lambda; // z
                
                normalsPtr[borderIndex * 3] = n.x;     // nx
                normalsPtr[borderIndex * 3 + 1] = n.y; // ny
                normalsPtr[borderIndex * 3 + 2] = n.z; // nz
            }
        }
    }
}

// Unity接口函数实现
EXPORT void SetOceanParameters(int N, float A, float windX, float windY, float length, bool geometry) {
    if (g_ocean) {
        delete g_ocean;
    }
    g_ocean = new cOcean(N, A, vector2(windX, windY), length, geometry);
    g_initialized = true;
}

EXPORT void SetVertexDataPointer(void* verticesPtr, void* normalsPtr, void* texturesPtr, void* indicesPtr, int vertexCount) {
    g_verticesPtr = (float*)verticesPtr;
    g_normalsPtr = (float*)normalsPtr;
    g_texturesPtr = (float*)texturesPtr;
    g_indicesPtr = (int*)indicesPtr;
    g_vertexCount = vertexCount;
}

EXPORT void SetTime(float time) {
    g_time = time;
}

EXPORT double GetLastUpdateTime() {
    return g_lastUpdateTime;
}



// 初始化海洋
void InitializeOcean() {
    if (!g_ocean || !g_initialized) {
        return;
    }
    
    // 初始化所有顶点的基础位置（静态网格结构）
    if (g_verticesPtr && g_normalsPtr) {
        float* vertices = (float*)g_verticesPtr;
        float* normals = (float*)g_normalsPtr;
        int N = g_ocean->getNplus1() - 1;
        int Nplus1 = N + 1;
        float length = g_ocean->getLength();
        
        // 初始化所有 (N+1) x (N+1) 个顶点的基础位置
        for (int m_prime = 0; m_prime < Nplus1; m_prime++) {
            for (int n_prime = 0; n_prime < Nplus1; n_prime++) {
                int index = m_prime * Nplus1 + n_prime;
                
                // 计算基础位置（参考CPU版本的实现）
                float x = (n_prime - N / 2.0f) * length / N;
                float y = 0.0f;
                float z = (m_prime - N / 2.0f) * length / N;
                
                // 设置顶点位置
                vertices[index * 3] = x;     // x
                vertices[index * 3 + 1] = y; // y
                vertices[index * 3 + 2] = z; // z
                
                // 设置默认法线（向上）
                normals[index * 3] = 0.0f;     // nx
                normals[index * 3 + 1] = 1.0f; // ny
                normals[index * 3 + 2] = 0.0f; // nz
            }
        }
    }
    
    // 生成索引
    if (g_indicesPtr) {
        int* indices = (int*)g_indicesPtr;
        int N = g_ocean->getNplus1() - 1;
        int Nplus1 = N + 1;
        bool geometry = g_ocean->getGeometry();
        int indicesCount = 0;
        
        for (int m_prime = 0; m_prime < N; m_prime++) {
            for (int n_prime = 0; n_prime < N; n_prime++) {
                int index = m_prime * Nplus1 + n_prime;

                if (geometry) {
                    // 线框模式
                    indices[indicesCount++] = index;
                    indices[indicesCount++] = index + 1;
                    indices[indicesCount++] = index;
                    indices[indicesCount++] = index + Nplus1;
                    indices[indicesCount++] = index;
                    indices[indicesCount++] = index + Nplus1 + 1;
                    
                    if (n_prime == N - 1) {
                        indices[indicesCount++] = index + 1;
                        indices[indicesCount++] = index + Nplus1 + 1;
                    }
                    if (m_prime == N - 1) {
                        indices[indicesCount++] = index + Nplus1;
                        indices[indicesCount++] = index + Nplus1 + 1;
                    }
                } else {
                    // 三角形模式 - 两个三角形组成一个四边形
                    indices[indicesCount++] = index;               // 第一个三角形
                    indices[indicesCount++] = index + Nplus1;
                    indices[indicesCount++] = index + Nplus1 + 1;
                    indices[indicesCount++] = index;               // 第二个三角形
                    indices[indicesCount++] = index + Nplus1 + 1;
                    indices[indicesCount++] = index + 1;
                }
            }
        }
    }
}

// 更新顶点数据
void UpdateVertices() {
    if (!g_ocean || !g_initialized || !g_verticesPtr || !g_normalsPtr) {
        g_lastUpdateTime = 0.0;
        return;
    }
    
    // 开始计时（使用高精度计时器）
    auto start = std::chrono::high_resolution_clock::now();
    
    // 直接执行FFT海洋模拟并写入Unity的顶点数据
    g_ocean->evaluateWavesFFT(g_time, g_verticesPtr, g_normalsPtr);
    
    // 停止计时并计算耗时（毫秒）
    auto end = std::chrono::high_resolution_clock::now();
    std::chrono::duration<double, std::milli> elapsed = end - start;
    g_lastUpdateTime = elapsed.count();
}

// 销毁海洋
void DestroyOcean() {
    if (g_ocean) {
        delete g_ocean;
        g_ocean = nullptr;
    }
    g_initialized = false;
    g_verticesPtr = nullptr;
    g_normalsPtr = nullptr;
    g_texturesPtr = nullptr;
    g_indicesPtr = nullptr;
    g_vertexCount = 0;
}

// Unity图形设备设置
EXPORT void UnitySetGraphicsDevice(void* device, int deviceType, int eventType) {
    // Unity会设置图形设备，但在这个示例中我们不需要特别处理
}

// 渲染事件处理函数
static void UNITY_INTERFACE_API OnRenderEvent(int eventID) {
    switch (eventID) {
        case INITIALIZE_EVENT:
            InitializeOcean();
            break;
            
        case UPDATE_VERTICES_EVENT:
            UpdateVertices();
            break;
            
        case DESTROY_EVENT:
            DestroyOcean();
            break;
            
        default:
            break;
    }
}

// 获取渲染事件函数指针
EXPORT void* GetRenderEventFunc() {
    return (void*)OnRenderEvent;
} 