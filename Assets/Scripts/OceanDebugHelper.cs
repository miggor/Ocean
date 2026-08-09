using UnityEngine;

public class OceanDebugHelper : MonoBehaviour
{
    public OceanBase oceanA;
    public OceanBase oceanB;

    void OnGUI()
    {
        if (GUI.Button(new Rect(10, 100, 200, 30), "对比参数"))
        {
            if (oceanA == null || oceanB == null)
            {
                Debug.LogError("请指定两个 Ocean 对象！");
                return;
            }
            Debug.Log($"Ocean A: N={oceanA.N}, A={oceanA.A}, w={oceanA.w}, length={oceanA.length}");
            Debug.Log($"Ocean B: N={oceanB.N}, A={oceanB.A}, w={oceanB.w}, length={oceanB.length}");
        }
    }
}
