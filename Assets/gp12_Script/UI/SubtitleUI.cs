using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[Serializable]
public class SubtitleLine
{
    [TextArea(2, 4)]
    public string text;
    [Tooltip("這句字幕顯示幾秒")]
    public float duration = 3.0f;
    [Tooltip("播完這句後，停頓幾秒再接下一句")]
    public float pauseAfter = 0.2f;
}

public class SubtitleUI : MonoBehaviour
{
    public enum SubtitleDisplayMode
    {
        Auto,               // 自動跟隨 VRPCController.isVRMode 決定 VR 或 PC
        VR_WorldSpace,      // 強制 VR World Space（跟隨頭部相機下方）
        PC_ScreenOverlay,   // 強制 PC Screen Space - Overlay（固定在螢幕下方）
        PC_WorldSpace       // 強制 PC World Space（用 pcWorldLocalOffset）
    }

    public static SubtitleUI Instance { get; private set; }

    [Header("模式與玩家控制器連動")]
    public SubtitleDisplayMode displayMode = SubtitleDisplayMode.Auto;
    [Tooltip("拖入場景中的 VRPCController（若留空會自動在場景中尋找）")]
    public VRPCController vrpcController;
    [Tooltip("主線連續字幕播放期間，是否擋掉一般 Trigger 字幕以免被打斷")]
    public bool blockNormalTriggerDuringStory = true;

    [Header("PC 螢幕字幕元件")]
    public CanvasGroup pcOverlayCanvasGroup;
    public TMP_Text pcOverlayTmpText;
    public Text pcOverlayLegacyText;

    [Header("VR / 3D 世界字幕元件")]
    [Tooltip("直接拖入 VR 玩家頭部相機（例如 Main Camera 或 XR 頭部相機）")]
    public Transform headCamera;
    public TMP_Text vrTmpText;
    public Text vrLegacyText;
    public CanvasGroup vrCanvasGroup;
    public bool followPlayerCamera = true;
    [Tooltip("VR 視角下方舒適距離（Z 為眼前距離，Y 為負值代表下方）")]
    public Vector3 vrCameraLocalOffset = new Vector3(0f, -0.32f, 1.6f);
    public Vector3 pcWorldLocalOffset = new Vector3(0f, -0.35f, 1.8f);
    [Tooltip("勾選後在 LateUpdate 緊貼頭部下方不延遲；取消則平滑跟隨")]
    public bool snapDirectlyToHead = true;
    public float followSmoothSpeed = 20f;

    [Header("預設顯示秒數")]
    public float defaultDuration = 3.0f;

    private Transform playerCamera;
    private Transform vrCanvasTransform;
    private float remainTimer = 0f;
    private bool isVisible = false;
    private bool activeIsVrMode = false;

    private Coroutine sequenceCoroutine;
    private bool isPlayingStorySequence = false;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    void Start()
    {
        FindControllerAndCamera();
        activeIsVrMode = ResolveIsVrMode();

        if (vrCanvasGroup != null)
        {
            vrCanvasTransform = vrCanvasGroup.transform;
            ConfigureWorldCanvas(vrCanvasGroup);
        }

        if (pcOverlayCanvasGroup != null)
        {
            Canvas pcCanvas = pcOverlayCanvasGroup.GetComponentInParent<Canvas>();
            if (pcCanvas != null)
            {
                pcCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
        }

        HideAll();
    }

    void Update()
    {
        if (vrpcController == null || playerCamera == null || !playerCamera.gameObject.activeInHierarchy)
        {
            FindControllerAndCamera();
        }

        // 若正在顯示中，且在 Auto 模式下於 Inspector 切換了 isVRMode，即時同步顯示面板
        if (isVisible && displayMode == SubtitleDisplayMode.Auto)
        {
            bool latestVr = ResolveIsVrMode();
            if (latestVr != activeIsVrMode)
            {
                string currentText = GetCurrentDisplayedText();
                activeIsVrMode = latestVr;
                ApplyPanelForCurrentMode(currentText);
            }
        }

        if (!isPlayingStorySequence && isVisible && remainTimer > 0f)
        {
            remainTimer -= Time.deltaTime;
            if (remainTimer <= 0f)
            {
                HideAll();
            }
        }
    }

    void LateUpdate()
    {
        if (!isVisible || !followPlayerCamera || vrCanvasTransform == null)
        {
            return;
        }

        if (playerCamera == null || !playerCamera.gameObject.activeInHierarchy)
        {
            FindControllerAndCamera();
            if (playerCamera == null) return;
        }

        bool useVrWorld = activeIsVrMode || displayMode == SubtitleDisplayMode.PC_WorldSpace;
        if (!useVrWorld)
        {
            return;
        }

        Vector3 offset = activeIsVrMode ? vrCameraLocalOffset : pcWorldLocalOffset;
        Vector3 targetPos = playerCamera.TransformPoint(offset);
        Quaternion targetRot = playerCamera.rotation;

        if (snapDirectlyToHead)
        {
            vrCanvasTransform.position = targetPos;
            vrCanvasTransform.rotation = targetRot;
        }
        else
        {
            vrCanvasTransform.position = Vector3.Lerp(vrCanvasTransform.position, targetPos, Time.deltaTime * followSmoothSpeed);
            vrCanvasTransform.rotation = Quaternion.Slerp(vrCanvasTransform.rotation, targetRot, Time.deltaTime * followSmoothSpeed);
        }
    }

    public static void Show(string text, float duration = -1f, bool forceInterruptStory = false)
    {
        if (Instance == null)
        {
            Debug.LogWarning("SubtitleUI.Instance 為空，請確認場景中有掛載 SubtitleUI 的物件。");
            return;
        }

        if (Instance.isPlayingStorySequence && Instance.blockNormalTriggerDuringStory && !forceInterruptStory)
        {
            return;
        }

        if (forceInterruptStory && Instance.sequenceCoroutine != null)
        {
            Instance.StopCoroutine(Instance.sequenceCoroutine);
            Instance.sequenceCoroutine = null;
            Instance.isPlayingStorySequence = false;
        }

        Instance.InternalShow(text, duration > 0f ? duration : Instance.defaultDuration);
    }

    public static void ShowSequence(IList<SubtitleLine> lines, Action onComplete = null)
    {
        if (Instance == null)
        {
            Debug.LogWarning("SubtitleUI.Instance 為空，請確認場景中有掛載 SubtitleUI 的物件。");
            return;
        }

        if (lines == null || lines.Count == 0) return;

        if (Instance.sequenceCoroutine != null)
        {
            Instance.StopCoroutine(Instance.sequenceCoroutine);
        }

        Instance.sequenceCoroutine = Instance.StartCoroutine(Instance.PlaySequenceRoutine(lines, onComplete));
    }

    public static void Hide()
    {
        if (Instance == null) return;

        if (Instance.sequenceCoroutine != null)
        {
            Instance.StopCoroutine(Instance.sequenceCoroutine);
            Instance.sequenceCoroutine = null;
        }

        Instance.isPlayingStorySequence = false;
        Instance.HideAll();
    }

    private IEnumerator PlaySequenceRoutine(IList<SubtitleLine> lines, Action onComplete)
    {
        isPlayingStorySequence = true;

        for (int i = 0; i < lines.Count; i++)
        {
            SubtitleLine line = lines[i];
            if (line == null || string.IsNullOrEmpty(line.text)) continue;

            float dur = line.duration > 0f ? line.duration : defaultDuration;
            InternalShow(line.text, dur);

            yield return new WaitForSeconds(dur);
            HideAll();

            if (line.pauseAfter > 0f && i < lines.Count - 1)
            {
                yield return new WaitForSeconds(line.pauseAfter);
            }
        }

        isPlayingStorySequence = false;
        sequenceCoroutine = null;
        onComplete?.Invoke();
    }

    private void InternalShow(string text, float duration)
    {
        FindControllerAndCamera();
        activeIsVrMode = ResolveIsVrMode();
        remainTimer = duration;
        isVisible = true;

        ApplyPanelForCurrentMode(text);
    }

    private void ApplyPanelForCurrentMode(string text)
    {
        bool usePcOverlay = !activeIsVrMode &&
                            displayMode != SubtitleDisplayMode.PC_WorldSpace &&
                            pcOverlayCanvasGroup != null;

        if (usePcOverlay)
        {
            SetGroupVisible(vrCanvasGroup, false);
            SetText(pcOverlayTmpText, pcOverlayLegacyText, text);
            SetGroupVisible(pcOverlayCanvasGroup, true);
        }
        else
        {
            SetGroupVisible(pcOverlayCanvasGroup, false);
            SetText(vrTmpText, vrLegacyText, text);

            Vector3 offset = activeIsVrMode ? vrCameraLocalOffset : pcWorldLocalOffset;
            if (followPlayerCamera && vrCanvasTransform != null && playerCamera != null)
            {
                vrCanvasTransform.position = playerCamera.TransformPoint(offset);
                vrCanvasTransform.rotation = playerCamera.rotation;
            }

            SetGroupVisible(vrCanvasGroup, true);
        }
    }

    private string GetCurrentDisplayedText()
    {
        if (pcOverlayCanvasGroup != null && pcOverlayCanvasGroup.alpha > 0.5f)
        {
            if (pcOverlayTmpText != null) return pcOverlayTmpText.text;
            if (pcOverlayLegacyText != null) return pcOverlayLegacyText.text;
        }

        if (vrTmpText != null) return vrTmpText.text;
        if (vrLegacyText != null) return vrLegacyText.text;
        return string.Empty;
    }

    private void HideAll()
    {
        isVisible = false;
        SetGroupVisible(vrCanvasGroup, false);
        SetGroupVisible(pcOverlayCanvasGroup, false);
    }

    private bool ResolveIsVrMode()
    {
        switch (displayMode)
        {
            case SubtitleDisplayMode.VR_WorldSpace:
                return true;
            case SubtitleDisplayMode.PC_ScreenOverlay:
            case SubtitleDisplayMode.PC_WorldSpace:
                return false;
            default:
                if (vrpcController != null)
                {
                    return vrpcController.isVRMode;
                }
                return false;
        }
    }

    private void SetText(TMP_Text tmp, Text legacy, string value)
    {
        if (tmp != null) tmp.text = value;
        if (legacy != null) legacy.text = value;
    }

    private void SetGroupVisible(CanvasGroup group, bool visible)
    {
        if (group == null) return;
        group.alpha = visible ? 1f : 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
    }

    private void ConfigureWorldCanvas(CanvasGroup group)
    {
        Canvas canvas = group.GetComponentInParent<Canvas>();
        if (canvas != null)
        {
            canvas.renderMode = RenderMode.WorldSpace;
            if (playerCamera != null)
            {
                canvas.worldCamera = playerCamera.GetComponent<Camera>();
            }
        }
    }

    private void FindControllerAndCamera()
    {
        if (vrpcController == null)
        {
#if UNITY_2023_1_OR_NEWER
            vrpcController = FindAnyObjectByType<VRPCController>();
#else
            vrpcController = FindObjectOfType<VRPCController>();
#endif
        }

        if (headCamera != null)
        {
            playerCamera = headCamera;
            return;
        }

        if (vrpcController != null)
        {
            Camera camInPlayer = vrpcController.GetComponentInChildren<Camera>();
            if (camInPlayer != null)
            {
                playerCamera = camInPlayer.transform;
                return;
            }
        }

        if (Camera.main != null)
        {
            playerCamera = Camera.main.transform;
        }
    }
}