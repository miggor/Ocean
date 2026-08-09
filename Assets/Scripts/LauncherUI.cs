using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

public class LauncherUI : MonoBehaviour
{
    [Header("Sub Scene Names")]
    [SerializeField] private string cpuFFTScene = "CPU_FFT_OCEAN";
    [SerializeField] private string jobFFTScene = "Job_FFT_OCEAN";
    [SerializeField] private string pluginFFTScene = "Plugin_FFT_OCEAN";
    [SerializeField] private string computerFFTScene = "Computer_FFT_OCEAN";

    [Header("UI Elements")]
    [SerializeField] private Button cpuFFTButton;
    [SerializeField] private Button jobFFTButton;
    [SerializeField] private Button pluginFFTButton;
    [SerializeField] private Button computerFFTButton;
    [SerializeField] private Text statusText;

    [Header("N Selection")]
    [SerializeField] private Button nButton64;
    [SerializeField] private Button nButton128;
    [SerializeField] private Button nButton256;
    [SerializeField] private Text nStatusText;

    private string currentSubScene = "";
    private bool isLoading = false;
    private int selectedN = 64;

    void Start()
    {
        selectedN = OceanBase.GlobalN;
        SetupButtons();
        UpdateStatusText("选择要加载的海洋场景");
        UpdateNStatusText();
    }

    void SetupButtons()
    {
        if (cpuFFTButton != null) { cpuFFTButton.onClick.RemoveAllListeners(); cpuFFTButton.onClick.AddListener(() => LoadSubScene(cpuFFTScene, "CPU FFT Ocean")); }
        if (jobFFTButton != null) { jobFFTButton.onClick.RemoveAllListeners(); jobFFTButton.onClick.AddListener(() => LoadSubScene(jobFFTScene, "Job FFT Ocean")); }
        if (pluginFFTButton != null) { pluginFFTButton.onClick.RemoveAllListeners(); pluginFFTButton.onClick.AddListener(() => LoadSubScene(pluginFFTScene, "Plugin FFT Ocean")); }
        if (computerFFTButton != null) { computerFFTButton.onClick.RemoveAllListeners(); computerFFTButton.onClick.AddListener(() => LoadSubScene(computerFFTScene, "Computer FFT Ocean")); }

        if (nButton64 != null) { nButton64.onClick.RemoveAllListeners(); nButton64.onClick.AddListener(() => SetN(64)); }
        if (nButton128 != null) { nButton128.onClick.RemoveAllListeners(); nButton128.onClick.AddListener(() => SetN(128)); }
        if (nButton256 != null) { nButton256.onClick.RemoveAllListeners(); nButton256.onClick.AddListener(() => SetN(256)); }
    }

    void SetN(int n)
    {
        if (isLoading) return;
        if (selectedN == n) return;
        selectedN = n;
        OceanBase.GlobalN = n;
        UpdateNStatusText();

        if (!string.IsNullOrEmpty(currentSubScene))
        {
            string savedScene = currentSubScene;
            LoadSubScene(savedScene, savedScene, true);
        }
    }

    void UpdateNStatusText()
    {
        if (nStatusText != null)
            nStatusText.text = $"N = {selectedN}";
    }

    void LoadSubScene(string sceneName, string displayName, bool forceReload = false)
    {
        if (isLoading)
        {
            UpdateStatusText("正在加载中，请稍候...");
            return;
        }

        if (string.IsNullOrEmpty(sceneName))
        {
            UpdateStatusText("错误：场景名称为空！");
            return;
        }

        if (!forceReload && currentSubScene == sceneName)
        {
            UpdateStatusText($"{displayName} 已经加载");
            return;
        }

        UpdateStatusText($"正在切换到 {displayName} (N={selectedN})...");

        if (!SceneExists(sceneName))
        {
            UpdateStatusText($"错误：场景 '{sceneName}' 不存在！");
            return;
        }

        StartCoroutine(LoadSubSceneCoroutine(sceneName, displayName));
    }

    IEnumerator LoadSubSceneCoroutine(string newSceneName, string displayName)
    {
        isLoading = true;

        UpdateStatusText("正在卸载当前场景...");
        yield return StartCoroutine(UnloadAllSubScenes());

        ClearStaticVariables();
        yield return null;

        OceanBase.GlobalN = selectedN;

        UpdateStatusText($"正在加载 {displayName} (N={selectedN})...");
        yield return StartCoroutine(LoadNewSubScene(newSceneName, displayName));

        isLoading = false;
    }

    void ClearStaticVariables()
    {
        try
        {
            System.Type complexType = typeof(complex);
            FieldInfo additionsField = complexType.GetField("additions", BindingFlags.NonPublic | BindingFlags.Static);
            FieldInfo multiplicationsField = complexType.GetField("multiplications", BindingFlags.NonPublic | BindingFlags.Static);
            if (additionsField != null) additionsField.SetValue(null, 0u);
            if (multiplicationsField != null) multiplicationsField.SetValue(null, 0u);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"清理complex静态变量失败: {e.Message}");
        }

        System.GC.Collect();
        System.GC.WaitForPendingFinalizers();
        System.GC.Collect();
    }

    IEnumerator UnloadAllSubScenes()
    {
        List<AsyncOperation> unloadOperations = new List<AsyncOperation>();

        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (scene.name != "Launcher" && scene.isLoaded)
            {
                AsyncOperation unloadOp = SceneManager.UnloadSceneAsync(scene);
                unloadOperations.Add(unloadOp);
            }
        }

        foreach (var unloadOp in unloadOperations)
        {
            while (!unloadOp.isDone)
                yield return null;
        }

        currentSubScene = "";
    }

    IEnumerator LoadNewSubScene(string sceneName, string displayName)
    {
        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);

        while (!asyncLoad.isDone)
        {
            float progress = Mathf.Clamp01(asyncLoad.progress / 0.9f);
            UpdateStatusText($"正在加载 {displayName}... {Mathf.Round(progress * 100)}%");
            yield return null;
        }

        Scene newScene = SceneManager.GetSceneByName(sceneName);
        if (newScene.IsValid())
        {
            currentSubScene = sceneName;
            UpdateStatusText($"{displayName} (N={selectedN}) 加载完成");
        }
        else
        {
            UpdateStatusText($"错误：无法加载 {displayName}");
        }
    }

    bool SceneExists(string sceneName)
    {
        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            string scenePath = SceneUtility.GetScenePathByBuildIndex(i);
            string sceneNameFromPath = System.IO.Path.GetFileNameWithoutExtension(scenePath);
            if (sceneNameFromPath == sceneName)
                return true;
        }
        return false;
    }

    void UpdateStatusText(string message)
    {
        if (statusText != null)
            statusText.text = message;
        Debug.Log($"[LauncherUI] {message}");
    }

    public void UnloadCurrentSubScene()
    {
        if (!isLoading)
            StartCoroutine(UnloadAllSubScenes());
    }

    public string GetCurrentSubScene() => currentSubScene;
    public bool IsSubSceneLoaded(string sceneName) => currentSubScene == sceneName;
}
