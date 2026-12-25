using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using TMPro;

public class CountdownFogSpeedManager : MonoBehaviour
{
    public static CountdownFogSpeedManager Instance { get; private set; }

    [Header("倒計時設定")]
    [Tooltip("總倒計時秒數")]
    public float totalTime = 180f;
    public bool startOnPlay = true;

    [Header("右上角倒計時 UI")]
    public TMP_Text pcTimerText;
    public TMP_Text vrTimerText;
    [Tooltip("PC 計時器面板根物件")]
    public GameObject pcTimerRoot;
    [Tooltip("VR 計時器面板根物件")]
    public GameObject vrTimerRoot;
    [Tooltip("VR 字幕畫布，用於切關診斷是否被停用或遺失")]
    public Canvas vrSubtitleCanvas;
    [Tooltip("剩餘幾秒以下時文字變紅提示")]
    public float warningThresholdSeconds = 30f;
    public Color normalColor = Color.white;
    public Color warningColor = new Color(1f, 0.3f, 0.3f);

    [Header("玩家移動速度隨時間變慢")]
    public float baseMoveSpeed = 3.0f;
    public float minMoveSpeed = 1.0f;
    public float CurrentMoveSpeed { get; private set; }
    public float CurrentSpeedMultiplier { get; private set; } = 1f;

    [Header("場景 Fog 隨時間再加深")]
    public bool controlFog = true;
    [Tooltip("勾選後，遊戲開始時自動讀取 Lighting 視窗原本的 Start/End 數值作為起點")]
    public bool useSceneInitialFog = true;

    [Header("Linear Fog 加深目標")]
    public float customStartFogStart = 0f;
    public float finalFogStartDistance = -3f;
    public float customStartFogEnd = 11f;
    public float finalFogEndDistance = 2.5f;

    [Header("通關 / 下一關 UI")]
    public GameObject stageClearPanel;
    public Button nextLevelButton;
    [Tooltip("留空則自動載入 Build Settings 中的下一個場景")]
    public string nextSceneName = "";

    [Header("倒計時歸零 / 通關失敗 UI")]
    public GameObject gameOverPanel;
    public Button retryButton;

    [Header("VR 結算顯示與跟隨設定")]
    [Tooltip("VR 模式下結算面板距離相機的公尺數")]
    public float vrResultDistance = 1.2f;
    [Tooltip("VR 模式下結算畫布的 World Space 縮放")]
    public float vrResultScale = 0.001f;
    [Tooltip("VR 模式下結算面板是否跟隨玩家頭部移動")]
    public bool followHeadInVR = true;
    [Tooltip("跟隨平滑度")]
    public float vrResultFollowSpeed = 18f;

    [Header("結算設定")]
    public bool pauseTimeWhenEnded = false;
    public KeyCode gamepadConfirmKey = KeyCode.JoystickButton1;

    [Header("時間歸零時額外事件（選填）")]
    public UnityEvent onTimerFinished;

    private float remainingTime;
    private bool isRunning = false;
    private bool hasFinished = false;
    private bool isStageClearShown = false;
    private bool isGameOverShown = false;
    private bool isTransitioningLevel = false;

    private float initialFogStart;
    private float initialFogEnd;
    private Canvas activeResultCanvas;
    private Material alwaysOnTopMaterial;
    private readonly System.Collections.Generic.List<Material> clonedFontMaterials = new System.Collections.Generic.List<Material>();
    private static readonly int ZTestPropertyID = Shader.PropertyToID("_ZTest");

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        Time.timeScale = 1f;
        remainingTime = totalTime;
        CurrentMoveSpeed = baseMoveSpeed;
        CurrentSpeedMultiplier = 1f;

        Shader customShader = Shader.Find("UI/AlwaysOnTop");
        if (customShader != null)
        {
            alwaysOnTopMaterial = new Material(customShader);
        }

        SetPanelVisible(stageClearPanel, false);
        SetPanelVisible(gameOverPanel, false);

        BindButtonListeners();
    }

    private void BindButtonListeners()
    {
        if (nextLevelButton != null)
        {
            nextLevelButton.interactable = true;
            nextLevelButton.onClick.RemoveAllListeners();
            nextLevelButton.onClick.AddListener(GoToNextLevel);
        }

        if (retryButton != null)
        {
            retryButton.interactable = true;
            retryButton.onClick.RemoveAllListeners();
            retryButton.onClick.AddListener(RetryCurrentLevel);
        }
    }

    private void Start()
    {
        Time.timeScale = 1f;

        if (controlFog)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;

            if (useSceneInitialFog)
            {
                initialFogStart = RenderSettings.fogStartDistance;
                initialFogEnd = RenderSettings.fogEndDistance;
            }
            else
            {
                initialFogStart = customStartFogStart;
                initialFogEnd = customStartFogEnd;
            }
        }

        ApplyEffectsByRemainingTime();
        ApplyTimerPlatformVisibility();
        UpdateTimerUI();

        if (startOnPlay)
        {
            isRunning = true;
        }

        StartCoroutine(LogLevel2VrUiAfterDelay(0.5f));
    }

    private IEnumerator LogLevel2VrUiAfterDelay(float delay)
    {
        yield return new WaitForSecondsRealtime(delay);

        Camera cam = Camera.main;
        GameObject vrGo = vrTimerText != null ? vrTimerText.gameObject : null;
        Canvas timerCanvas = vrGo != null ? vrGo.GetComponentInParent<Canvas>(true) : null;
        Canvas targetCanvas = vrSubtitleCanvas != null ? vrSubtitleCanvas : timerCanvas;
        CanvasGroup cg = targetCanvas != null ? targetCanvas.GetComponent<CanvasGroup>() : null;

        string canvasInfo = targetCanvas != null
            ? $"{targetCanvas.name}(active={targetCanvas.gameObject.activeInHierarchy},mode={targetCanvas.renderMode},alpha={(cg != null ? cg.alpha : 1f)})"
            : "NULL";

        Debug.Log(
            $"[LV2_VR_UI] scene={SceneManager.GetActiveScene().name}, " +
            $"xr={XRSettings.isDeviceActive}, " +
            $"vrTimer={(vrGo != null ? vrGo.activeInHierarchy.ToString() : "NULL")}, " +
            $"canvas={canvasInfo}, " +
            $"cam={(cam != null ? cam.name : "NULL")}"
        );
    }

    private void Update()
    {
        if (isTransitioningLevel) return;

        if (isStageClearShown && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(gamepadConfirmKey)))
        {
            GoToNextLevel();
            return;
        }

        if (isGameOverShown && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(gamepadConfirmKey)))
        {
            RetryCurrentLevel();
            return;
        }

        if (!isRunning || hasFinished || isStageClearShown)
        {
            return;
        }

        remainingTime -= Time.deltaTime;
        if (remainingTime <= 0f)
        {
            remainingTime = 0f;
            hasFinished = true;
            isRunning = false;
            ApplyEffectsByRemainingTime();
            UpdateTimerUI();
            onTimerFinished?.Invoke();
            ShowGameOverPanel();
            return;
        }

        ApplyEffectsByRemainingTime();
        UpdateTimerUI();
    }

    private void LateUpdate()
    {
        if (isTransitioningLevel) return;
        if (!XRSettings.isDeviceActive || !followHeadInVR) return;
        if (!isGameOverShown && !isStageClearShown) return;
        if (activeResultCanvas == null || !activeResultCanvas.gameObject.activeInHierarchy) return;

        FollowCameraTransform(activeResultCanvas.transform, instant: false);
    }

    private void FollowCameraTransform(Transform targetTr, bool instant)
    {
        Camera cam = Camera.main;
        if (cam == null || targetTr == null) return;

        Vector3 targetPos = cam.transform.position + cam.transform.forward * vrResultDistance;
        Quaternion targetRot = Quaternion.LookRotation(targetPos - cam.transform.position, Vector3.up);

        if (instant || vrResultFollowSpeed <= 0f)
        {
            targetTr.position = targetPos;
            targetTr.rotation = targetRot;
        }
        else
        {
            float t = 1f - Mathf.Exp(-vrResultFollowSpeed * Time.unscaledDeltaTime);
            targetTr.position = Vector3.Lerp(targetTr.position, targetPos, t);
            targetTr.rotation = Quaternion.Slerp(targetTr.rotation, targetRot, t);
        }
    }

    private void ApplyEffectsByRemainingTime()
    {
        float elapsedRatio = totalTime > 0f
            ? Mathf.Clamp01(1f - (remainingTime / totalTime))
            : 1f;

        CurrentMoveSpeed = Mathf.Lerp(baseMoveSpeed, minMoveSpeed, elapsedRatio);
        CurrentSpeedMultiplier = baseMoveSpeed > 0f
            ? Mathf.Clamp01(CurrentMoveSpeed / baseMoveSpeed)
            : 1f;

        if (controlFog)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = Mathf.Lerp(initialFogStart, finalFogStartDistance, elapsedRatio);
            RenderSettings.fogEndDistance = Mathf.Lerp(initialFogEnd, finalFogEndDistance, elapsedRatio);
        }
    }

    private void ApplyTimerPlatformVisibility()
    {
        bool isVR = XRSettings.isDeviceActive;

        GameObject pcTarget = pcTimerRoot != null
            ? pcTimerRoot
            : (pcTimerText != null ? pcTimerText.gameObject : null);

        GameObject vrTarget = vrTimerRoot != null
            ? vrTimerRoot
            : (vrTimerText != null ? vrTimerText.gameObject : null);

        if (pcTarget != null && pcTarget != vrTarget && pcTarget.activeSelf != !isVR)
        {
            pcTarget.SetActive(!isVR);
        }

        if (vrTarget != null && vrTarget != pcTarget && vrTarget.activeSelf != isVR)
        {
            vrTarget.SetActive(isVR);
        }
    }

    private void UpdateTimerUI()
    {
        ApplyTimerPlatformVisibility();

        int totalSeconds = Mathf.CeilToInt(remainingTime);
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        string formatted = $"{minutes:00}:{seconds:00}";

        Color targetColor = (remainingTime <= warningThresholdSeconds) ? warningColor : normalColor;

        if (!XRSettings.isDeviceActive && pcTimerText != null)
        {
            pcTimerText.text = formatted;
            pcTimerText.color = targetColor;
        }

        if (XRSettings.isDeviceActive && vrTimerText != null)
        {
            vrTimerText.text = formatted;
            vrTimerText.color = targetColor;
        }
    }

    public void ShowStageClearPanel()
    {
        if (isTransitioningLevel || isGameOverShown || isStageClearShown) return;

        isStageClearShown = true;
        isRunning = false;

        SetPanelVisible(gameOverPanel, false);

        if (stageClearPanel != null)
        {
            SetPanelVisible(stageClearPanel, true);
            AdaptPanelForVR(stageClearPanel);
            BindButtonListeners();
            Debug.Log("已顯示 StageClearPanel（含 CanvasGroup Alpha=1）：" + stageClearPanel.name);
        }
        else
        {
            Debug.LogWarning("CountdownFogSpeedManager 的 Stage Clear Panel 欄位為空（None），請在 Inspector 拖入！");
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (pauseTimeWhenEnded)
        {
            Time.timeScale = 0f;
        }
    }

    public void ShowGameOverPanel()
    {
        if (isTransitioningLevel || isStageClearShown || isGameOverShown) return;

        isGameOverShown = true;
        isRunning = false;

        SetPanelVisible(stageClearPanel, false);

        if (gameOverPanel != null)
        {
            SetPanelVisible(gameOverPanel, true);
            AdaptPanelForVR(gameOverPanel);
            BindButtonListeners();
            Debug.Log("已顯示 GameOverPanel（含 CanvasGroup Alpha=1）：" + gameOverPanel.name);
        }
        else
        {
            Debug.LogWarning("CountdownFogSpeedManager 的 Game Over Panel 欄位為空（None），請在 Inspector 拖入！");
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (pauseTimeWhenEnded)
        {
            Time.timeScale = 0f;
        }
    }

    private void AdaptPanelForVR(GameObject panel)
    {
        if (!XRSettings.isDeviceActive || panel == null) return;

        Canvas canvas = panel.GetComponentInParent<Canvas>(true);
        Camera cam = Camera.main;
        activeResultCanvas = canvas;

        if (canvas != null && cam != null)
        {
            canvas.transform.SetParent(null);
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = cam;

            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler != null) scaler.enabled = false;

            Transform canvasTr = canvas.transform;
            canvasTr.localScale = Vector3.one * vrResultScale;
            FollowCameraTransform(canvasTr, instant: true);
        }

        RectTransform panelRect = panel.GetComponent<RectTransform>();
        if (panelRect != null)
        {
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;
            panelRect.localScale = Vector3.one;
        }

        if (alwaysOnTopMaterial != null)
        {
            foreach (Graphic g in panel.GetComponentsInChildren<Graphic>(true))
            {
                if (!(g is TMP_Text))
                {
                    g.material = alwaysOnTopMaterial;
                }
            }
        }

        foreach (TMP_Text tmp in panel.GetComponentsInChildren<TMP_Text>(true))
        {
            if (tmp.fontSharedMaterial != null)
            {
                Material matInstance = new Material(tmp.fontSharedMaterial);
                matInstance.SetFloat(ZTestPropertyID, (float)UnityEngine.Rendering.CompareFunction.Always);
                tmp.fontMaterial = matInstance;
                clonedFontMaterials.Add(matInstance);
            }
        }
    }

    private void SetPanelVisible(GameObject panel, bool visible)
    {
        if (panel == null) return;

        if (visible)
        {
            Transform current = panel.transform.parent;
            while (current != null)
            {
                if (!current.gameObject.activeSelf)
                {
                    current.gameObject.SetActive(true);
                }

                CanvasGroup parentCg = current.GetComponent<CanvasGroup>();
                if (parentCg != null)
                {
                    parentCg.alpha = 1f;
                    parentCg.interactable = true;
                    parentCg.blocksRaycasts = true;
                }

                current = current.parent;
            }
        }

        panel.SetActive(visible);

        CanvasGroup cg = panel.GetComponent<CanvasGroup>();
        if (cg != null)
        {
            cg.alpha = visible ? 1f : 0f;
            cg.interactable = visible;
            cg.blocksRaycasts = visible;
        }
    }

    public void GoToNextLevel()
    {
        if (isTransitioningLevel)
        {
            Debug.LogWarning("[GoToNextLevel] 已在切換場景中，略過重複點擊。");
            return;
        }

        isTransitioningLevel = true;
        isRunning = false;
        isStageClearShown = false;
        isGameOverShown = false;
        activeResultCanvas = null;

        Time.timeScale = 1f;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        Scene activeScene = SceneManager.GetActiveScene();
        int currentIndex = activeScene.buildIndex;
        string trimmedSceneName = nextSceneName != null ? nextSceneName.Trim() : "";

        Debug.Log(
            "[GoToNextLevel] 觸發跳關 | Current=" + activeScene.name +
            " (idx=" + currentIndex + ") | nextSceneName='" + trimmedSceneName +
            "' | buildSettingsCount=" + SceneManager.sceneCountInBuildSettings
        );

        if (!string.IsNullOrEmpty(trimmedSceneName))
        {
            if (Application.CanStreamedLevelBeLoaded(trimmedSceneName))
            {
                StartCoroutine(LoadSceneAsyncRoutine(trimmedSceneName));
            }
            else
            {
                isTransitioningLevel = false;
                Debug.LogError("[GoToNextLevel] 找不到或 Build Settings 未勾選場景：'" + trimmedSceneName + "'");
            }
            return;
        }

        int nextIndex = currentIndex + 1;
        if (currentIndex >= 0 && nextIndex < SceneManager.sceneCountInBuildSettings)
        {
            StartCoroutine(LoadSceneAsyncRoutine(nextIndex));
        }
        else
        {
            Debug.LogWarning("[GoToNextLevel] Build Settings 中沒有下一個場景（currentIndex=" + currentIndex + ", nextIndex=" + nextIndex + "），改為重新載入目前關卡。");
            StartCoroutine(LoadSceneAsyncRoutine(Mathf.Max(0, currentIndex)));
        }
    }

    private IEnumerator LoadSceneAsyncRoutine(string sceneName)
    {
        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        if (op == null)
        {
            isTransitioningLevel = false;
            Debug.LogError("[GoToNextLevel] LoadSceneAsync 回傳 null：'" + sceneName + "'");
            yield break;
        }

        while (!op.isDone)
        {
            yield return null;
        }
    }

    private IEnumerator LoadSceneAsyncRoutine(int buildIndex)
    {
        AsyncOperation op = SceneManager.LoadSceneAsync(buildIndex);
        if (op == null)
        {
            isTransitioningLevel = false;
            Debug.LogError("[GoToNextLevel] LoadSceneAsync 回傳 null（buildIndex=" + buildIndex + "）");
            yield break;
        }

        while (!op.isDone)
        {
            yield return null;
        }
    }

    public void RetryCurrentLevel()
    {
        if (isTransitioningLevel) return;

        isTransitioningLevel = true;
        isRunning = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        isGameOverShown = false;
        isStageClearShown = false;
        activeResultCanvas = null;

        int currentIndex = SceneManager.GetActiveScene().buildIndex;
        StartCoroutine(LoadSceneAsyncRoutine(Mathf.Max(0, currentIndex)));
    }

    public void StartTimer()
    {
        isRunning = true;
    }

    public void PauseTimer()
    {
        isRunning = false;
    }

    public void AddTime(float bonusSeconds)
    {
        remainingTime = Mathf.Clamp(remainingTime + bonusSeconds, 0f, totalTime);
        hasFinished = remainingTime <= 0f;
        ApplyEffectsByRemainingTime();
        UpdateTimerUI();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        if (alwaysOnTopMaterial != null)
        {
            Destroy(alwaysOnTopMaterial);
            alwaysOnTopMaterial = null;
        }

        for (int i = 0; i < clonedFontMaterials.Count; i++)
        {
            if (clonedFontMaterials[i] != null)
            {
                Destroy(clonedFontMaterials[i]);
            }
        }
        clonedFontMaterials.Clear();
    }
}