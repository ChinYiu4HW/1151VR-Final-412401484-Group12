using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using TMPro;

public class MemoSchedule_Interactable : MonoBehaviour
{
    public enum PlatformDisplayMode
    {
        AutoByXRSettings,
        ForcePC,
        ForceVR
    }

    [Header("PC / VR 顯示模式（任務提示用）")]
    public PlatformDisplayMode platformDisplayMode = PlatformDisplayMode.AutoByXRSettings;

    [Header("Memo 圖片 UI PC 與 VR 各一組，共用同一張圖片")]
    public Sprite scheduleSprite;

    public GameObject pcSchedulePanel;
    public CanvasGroup pcScheduleCanvasGroup;
    public Image pcScheduleImage;
    public Button pcCloseButton;

    public GameObject vrSchedulePanel;
    public CanvasGroup vrScheduleCanvasGroup;
    public Image vrScheduleImage;
    public Button vrCloseButton;

    [Header("場景互動與快捷鍵設定")]
    public float maxInteractDistance = 4.0f;
    public KeyCode gamepadInteractKey = KeyCode.JoystickButton1;
    public bool openWhenPickedUp = true;
    [Tooltip("勾選後，關卡一開始就視為已拾取 MEMO，可直接按 Q / 手把鍵打開")]
    public bool startAlreadyPickedUp = false;
    [Tooltip("開局已擁有時，是否隱藏場景中原本的 Memo 模型與碰撞體")]
    public bool hideWorldObjectWhenAlreadyPickedUp = true;

    [Header("隨時查看與關閉快捷鍵")]
    public KeyCode pcToggleKey = KeyCode.Q;
    public KeyCode pcCloseKey = KeyCode.Escape;
    public KeyCode gamepadToggleKey = KeyCode.JoystickButton3;
    public KeyCode gamepadNorthKey = KeyCode.JoystickButton3;
    public KeyCode gamepadNorthAltKey = KeyCode.JoystickButton4;
    public KeyCode gamepadCloseKey = KeyCode.JoystickButton1;
    public KeyCode gamepadCloseAltKey = KeyCode.JoystickButton0;

    [Header("視線對到提示 UI 與外框 PC + VR")]
    public CanvasGroup pcPromptCanvasGroup;
    public CanvasGroup vrPromptCanvasGroup;

    [Header("對到時自製字幕")]
    public bool showSubtitleOnHover = false;
    public bool replaySubtitleEachHover = false;
    public List<SubtitleLine> hoverSubtitleLines = new List<SubtitleLine>();

    [Header("第一次關閉 Memo 後才跳出任務與提示")]
    public TMP_Text pcObjectiveText;
    public TMP_Text vrObjectiveText;
    [TextArea(2, 3)]
    public string newObjectiveContent = "找到大門的三把鑰匙0/3";

    public TMP_Text pcHintText;
    public TMP_Text vrHintText;
    [TextArea(2, 3)]
    public string newHintContent = "規律且有秩序的時間表能看出屋子主人的行為模式 -> 前往書房";

    [Tooltip("任務提示跳出幾秒後自動消失（0 或負數表示不自動消失）")]
    public float objectiveAutoHideDelay = 6f;

    private Transform playerCamera;
    private Outline itemOutline;
    private VRPCController cachedVrPcController;
    private bool wasHitLastFrame = false;
    private bool hasPlayedHoverSubtitleOnce = false;
    private bool isPickedUp = false;
    private bool hasShownObjectiveAfterFirstClose = false;
    private bool isScheduleOpen = false;
    private bool isOpenedThisFrame = false;
    private Coroutine hideObjectiveCoroutine;

    public bool IsPickedUp => isPickedUp;
    public bool IsScheduleOpen => isScheduleOpen;

    private bool IsVRModeActive()
    {
        switch (platformDisplayMode)
        {
            case PlatformDisplayMode.ForceVR:
                return true;
            case PlatformDisplayMode.ForcePC:
                return false;
            default:
                if (XRSettings.isDeviceActive) return true;

                if (cachedVrPcController == null)
                {
#if UNITY_2023_1_OR_NEWER
                    cachedVrPcController = FindAnyObjectByType<VRPCController>();
#else
                    cachedVrPcController = FindObjectOfType<VRPCController>();
#endif
                }
                return cachedVrPcController != null && cachedVrPcController.isVRMode;
        }
    }

    void Awake()
    {
        if (pcCloseButton != null)
        {
            pcCloseButton.onClick.RemoveAllListeners();
            pcCloseButton.onClick.AddListener(CloseSchedule);
        }

        if (vrCloseButton != null)
        {
            vrCloseButton.onClick.RemoveAllListeners();
            vrCloseButton.onClick.AddListener(CloseSchedule);
        }
    }

    void Start()
    {
        FindActiveCamera();

        itemOutline = GetComponentInChildren<Outline>(true);
        if (itemOutline == null)
        {
            itemOutline = gameObject.AddComponent<Outline>();
        }
        SetOutlineActive(false);

        InitializeCanvasGroup(pcPromptCanvasGroup);
        InitializeCanvasGroup(vrPromptCanvasGroup);

        HideObjectiveAndHint(pcObjectiveText);
        HideObjectiveAndHint(vrObjectiveText);
        HideObjectiveAndHint(pcHintText);
        HideObjectiveAndHint(vrHintText);

        ApplySpriteToImages();
        SetScheduleVisible(false);

        if (startAlreadyPickedUp)
        {
            ApplyAlreadyPickedUpState();
        }
    }

    private void ApplyAlreadyPickedUpState()
    {
        isPickedUp = true;
        SetOutlineActive(false);
        HidePromptUI(pcPromptCanvasGroup);
        HidePromptUI(vrPromptCanvasGroup);
        ApplySpriteToImages();
        SetScheduleVisible(false);

        if (hideWorldObjectWhenAlreadyPickedUp)
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = false;
            }
            foreach (Collider c in GetComponentsInChildren<Collider>(true))
            {
                c.enabled = false;
            }
        }
    }

    void Update()
    {
        if (playerCamera == null || !playerCamera.gameObject.activeInHierarchy)
        {
            FindActiveCamera();
        }

        if (isOpenedThisFrame)
        {
            isOpenedThisFrame = false;
            return;
        }

        if (isScheduleOpen)
        {
            if (Input.GetKeyDown(pcCloseKey) ||
                Input.GetKeyDown(pcToggleKey) ||
                Input.GetKeyDown(gamepadToggleKey) ||
                Input.GetKeyDown(gamepadNorthKey) ||
                Input.GetKeyDown(gamepadNorthAltKey) ||
                Input.GetKeyDown(gamepadCloseKey) ||
                Input.GetKeyDown(gamepadCloseAltKey))
            {
                CloseSchedule();
            }
            return;
        }

        if (isPickedUp)
        {
            if (Input.GetKeyDown(pcToggleKey) ||
                Input.GetKeyDown(gamepadToggleKey) ||
                Input.GetKeyDown(gamepadNorthKey) ||
                Input.GetKeyDown(gamepadNorthAltKey))
            {
                OpenSchedule();
            }
            return;
        }

        bool isHitThisFrame = false;

        if (playerCamera != null)
        {
            float distance = Vector3.Distance(playerCamera.position, transform.position);
            if (distance <= maxInteractDistance)
            {
                Ray ray = new Ray(playerCamera.position, playerCamera.forward);
                if (Physics.Raycast(ray, out RaycastHit hit, maxInteractDistance + 1f))
                {
                    if (hit.transform == transform || hit.transform.IsChildOf(transform))
                    {
                        isHitThisFrame = true;

                        if (!wasHitLastFrame)
                        {
                            TryTriggerHoverSubtitle();
                        }

                        if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(gamepadInteractKey))
                        {
                            PickupMemo();
                            return;
                        }
                    }
                }
            }
        }

        SetOutlineActive(isHitThisFrame);
        SetCanvasGroupVisible(pcPromptCanvasGroup, isHitThisFrame);
        SetCanvasGroupVisible(vrPromptCanvasGroup, isHitThisFrame);

        wasHitLastFrame = isHitThisFrame;
    }

    private void PickupMemo()
    {
        if (isPickedUp) return;

        isPickedUp = true;

        SetOutlineActive(false);
        HidePromptUI(pcPromptCanvasGroup);
        HidePromptUI(vrPromptCanvasGroup);

        ApplySpriteToImages();

        if (openWhenPickedUp)
        {
            SetScheduleVisible(true);
        }
        else if (!hasShownObjectiveAfterFirstClose)
        {
            hasShownObjectiveAfterFirstClose = true;
            ApplyObjectiveAndHint();
        }

        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            r.enabled = false;
        }
        foreach (Collider c in GetComponentsInChildren<Collider>(true))
        {
            c.enabled = false;
        }
    }

    public void OpenSchedule()
    {
        if (!isPickedUp) return;
        SetScheduleVisible(true);
    }

    public void CloseSchedule()
    {
        bool wasOpen = isScheduleOpen;
        SetScheduleVisible(false);

        if (wasOpen && isPickedUp && !hasShownObjectiveAfterFirstClose)
        {
            hasShownObjectiveAfterFirstClose = true;
            ApplyObjectiveAndHint();
        }
    }

    public void SetScheduleVisible(bool visible)
    {
        isScheduleOpen = visible;
        if (visible)
        {
            isOpenedThisFrame = true;
            ApplySpriteToImages();
        }

        bool useVR = IsVRModeActive();

        if (visible)
        {
            ApplyPanelState(
                useVR ? vrSchedulePanel : pcSchedulePanel,
                useVR ? vrScheduleCanvasGroup : pcScheduleCanvasGroup,
                true
            );
            ApplyPanelState(
                useVR ? pcSchedulePanel : vrSchedulePanel,
                useVR ? pcScheduleCanvasGroup : vrScheduleCanvasGroup,
                false
            );
        }
        else
        {
            ApplyPanelState(pcSchedulePanel, pcScheduleCanvasGroup, false);
            ApplyPanelState(vrSchedulePanel, vrScheduleCanvasGroup, false);
        }
    }

    private void ApplyPanelState(GameObject panel, CanvasGroup cg, bool visible)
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
                if (parentCg != null && parentCg != cg && parentCg.alpha < 0.01f)
                {
                    parentCg.alpha = 1f;
                }

                current = current.parent;
            }

            Canvas parentCanvas = panel.GetComponentInParent<Canvas>(true);
            if (parentCanvas != null && parentCanvas.renderMode == RenderMode.WorldSpace && Camera.main != null)
            {
                parentCanvas.worldCamera = Camera.main;
            }
        }

        panel.SetActive(visible);

        if (cg != null)
        {
            cg.alpha = visible ? 1f : 0f;
            cg.interactable = visible;
            cg.blocksRaycasts = visible;
        }
    }

    private void InitializeCanvasGroup(CanvasGroup group)
    {
        if (group == null) return;

        Canvas parentCanvas = group.GetComponentInParent<Canvas>(true);
        if (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay && Camera.main != null)
        {
            parentCanvas.worldCamera = Camera.main;
        }

        HidePromptUI(group);
    }

    private void SetCanvasGroupVisible(CanvasGroup group, bool visible)
    {
        if (group == null) return;

        if (visible && !group.gameObject.activeSelf)
        {
            group.gameObject.SetActive(true);
        }

        group.alpha = visible ? 1f : 0f;
        group.interactable = false;
        group.blocksRaycasts = visible;
    }

    private void HidePromptUI(CanvasGroup group)
    {
        if (group == null) return;

        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
        group.gameObject.SetActive(false);
    }

    private void SetOutlineActive(bool active)
    {
        if (itemOutline == null || itemOutline.gameObject == null) return;

        try
        {
            if (itemOutline.enabled != active)
            {
                itemOutline.enabled = active;
            }
        }
        catch (MissingReferenceException)
        {
            itemOutline = null;
        }
    }

    private void ApplySpriteToImages()
    {
        if (scheduleSprite == null) return;
        if (pcScheduleImage != null) pcScheduleImage.sprite = scheduleSprite;
        if (vrScheduleImage != null) vrScheduleImage.sprite = scheduleSprite;
    }

    private void ApplyObjectiveAndHint()
    {
        bool useVR = IsVRModeActive();

        if (useVR)
        {
            SetObjectiveOrHint(vrObjectiveText, newObjectiveContent, true);
            SetObjectiveOrHint(vrHintText, newHintContent, true);
            HideObjectiveAndHint(pcObjectiveText);
            HideObjectiveAndHint(pcHintText);
        }
        else
        {
            SetObjectiveOrHint(pcObjectiveText, newObjectiveContent, true);
            SetObjectiveOrHint(pcHintText, newHintContent, true);
            HideObjectiveAndHint(vrObjectiveText);
            HideObjectiveAndHint(vrHintText);
        }

        if (hideObjectiveCoroutine != null)
        {
            StopCoroutine(hideObjectiveCoroutine);
            hideObjectiveCoroutine = null;
        }

        if (objectiveAutoHideDelay > 0f)
        {
            hideObjectiveCoroutine = StartCoroutine(AutoHideObjectiveRoutine(objectiveAutoHideDelay));
        }
    }

    private IEnumerator AutoHideObjectiveRoutine(float delay)
    {
        yield return new WaitForSeconds(delay);

        HideObjectiveAndHint(pcObjectiveText);
        HideObjectiveAndHint(vrObjectiveText);
        HideObjectiveAndHint(pcHintText);
        HideObjectiveAndHint(vrHintText);
        hideObjectiveCoroutine = null;
    }

    private void SetObjectiveOrHint(TMP_Text targetText, string content, bool visible)
    {
        if (targetText == null || string.IsNullOrEmpty(content)) return;

        targetText.text = content;
        targetText.gameObject.SetActive(visible);

        CanvasGroup cg = targetText.GetComponentInParent<CanvasGroup>(true);
        if (cg != null)
        {
            cg.gameObject.SetActive(visible);
            cg.alpha = visible ? 1f : 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;
        }
    }

    private void HideObjectiveAndHint(TMP_Text targetText)
    {
        if (targetText == null) return;

        targetText.gameObject.SetActive(false);
        CanvasGroup cg = targetText.GetComponentInParent<CanvasGroup>(true);
        if (cg != null)
        {
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;
        }
    }

    private void TryTriggerHoverSubtitle()
    {
        if (!showSubtitleOnHover || hoverSubtitleLines == null || hoverSubtitleLines.Count == 0)
        {
            return;
        }

        if (!replaySubtitleEachHover && hasPlayedHoverSubtitleOnce)
        {
            return;
        }

        hasPlayedHoverSubtitleOnce = true;
        SubtitleUI.ShowSequence(hoverSubtitleLines);
    }

    private void FindActiveCamera()
    {
        if (Camera.main != null)
        {
            playerCamera = Camera.main.transform;
            return;
        }

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            Camera cam = playerObj.GetComponentInChildren<Camera>();
            if (cam != null)
            {
                playerCamera = cam.transform;
            }
        }
    }
}