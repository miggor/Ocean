using UnityEngine;

public class FrameRateController : MonoBehaviour
{
    [Header("Frame Rate Settings")]
    [SerializeField] private int targetFrameRate = 60;
    [SerializeField] private bool useVSync = false;
    
    void Start()
    {
        // 设置目标帧率
        Application.targetFrameRate = targetFrameRate;
        
        // 设置垂直同步
        QualitySettings.vSyncCount = useVSync ? 1 : 0;
        
        Debug.Log($"目标帧率设置为: {targetFrameRate}");
        Debug.Log($"垂直同步: {(useVSync ? "开启" : "关闭")}");
    }
    
    // 运行时修改帧率
    public void SetTargetFrameRate(int frameRate)
    {
        targetFrameRate = frameRate;
        Application.targetFrameRate = frameRate;
    }
    
    // 切换垂直同步
    public void ToggleVSync()
    {
        useVSync = !useVSync;
        QualitySettings.vSyncCount = useVSync ? 1 : 0;
    }
}