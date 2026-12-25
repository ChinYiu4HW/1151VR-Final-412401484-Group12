using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using TMPro;

public class Letter_InteractableItem : MonoBehaviour
{
    public enum PlatformDisplayMode
    {
        AutoByXRSettings,
        ForcePC,
        ForceVR
    }

    [Header("信件/日記資料")]
    public LetterData letterData;

    [Header("互動設定")]
    public float maxInteractDistance = 4.0f;
    [Tooltip("勾選後看完會銷毀物件；取消勾選則保留物件，可多次重複點開")]
    public bool destroyOnRead = false;

    [Header("開啟按鍵設定（僅 PC 的 E 鍵與藍牙手把指定鍵）")]
    [Tooltip("藍牙手把開啟按鍵（預設 JoystickButton1 為常見手把 ○ 鍵，可依實際手把調整）")]
    public KeyCode gamepadOpenKey = KeyCode.JoystickButton1;

    [Header("UI 提示與外框設定")]
    public CanvasGroup uiPromptCanvasGroup;

    [Header("對到時自製字幕（依各物件 Inspector 個別設定）")]
    [Tooltip("勾選後，玩家視線對到此物件時會在字幕區播放下方自製台詞")]
    public bool showSubtitleOnHover = false;
    [Tooltip("勾選則每次對到都播；取消勾選則此物件只會在第一次對到時播一次")]
    public bool replaySubtitleEachHover = false;
    [Tooltip("自製對到字幕清單（可填 1 句、2 句或多句，並各自設定 duration 與 pauseAfter）")]
    public List<SubtitleLine> hoverSubtitleLines = new List<SubtitleLine>();

    [Header("關閉後是否跳出任務與提示（仿 Memo，直接在場景物件拖入 UI）")]
    [Tooltip("勾選後，關掉此信件/日記時才會跳出下方任務與提示；取消勾選則不跳出")]
    public bool showObjectiveOnClose = false;
    [Tooltip("勾選則每次關掉都跳出；取消勾選則只會在第一次關掉時跳出一次")]
    public bool replayCloseObjectiveEachTime = false;
    public PlatformDisplayMode objectivePlatformMode = PlatformDisplayMode.AutoByXRSettings;

    public GameObject pcObjectivePanel;
    public CanvasGroup pcObjectiveCanvasGroup;
    public TMP_Text pcObjectiveText;
    public TMP_Text pcHintText;

    public GameObject vrObjectivePanel;
    public CanvasGroup vrObjectiveCanvasGroup;
    public TMP_Text vrObjectiveText;
    public TMP_Text vrHintText;

    [TextArea(2, 3)]
    public string closeObjectiveContent = "";
    [TextArea(2, 3)]
    public string closeHintContent = "";
    [Tooltip("任務提示跳出幾秒後自動消失（0 或負數表示不自動消失）")]
    public float closeObjectiveAutoHideDelay = 6f;

    private Transform playerCamera;
    private Outline drawerOutline;
    private bool wasHitLastFrame = false;
    private bool hasPlayedHoverSubtitleOnce = false;
    private bool hasShownCloseObjectiveOnce = false;
    private Coroutine hideObjectiveCoroutine;

    private bool IsObjectiveVRModeActive()
    {
        switch (objectivePlatformMode)
        {
            case PlatformDisplayMode.ForceVR:
                return true;
            case PlatformDisplayMode.ForcePC:
                return false;
            default:
                return XRSettings.isDeviceActive;
        }
    }

    void Start()
    {
        FindActiveCamera();

        drawerOutline = GetComponent<Outline>();
        if (drawerOutline == null)
        {
            drawerOutline = gameObject.AddComponent<Outline>();
        }
        drawerOutline.enabled = false;

        if (uiPromptCanvasGroup != null)
        {
            uiPromptCanvasGroup.alpha = 0f;
            uiPromptCanvasGroup.blocksRaycasts = false;

            Canvas parentCanvas = uiPromptCanvasGroup.GetComponentInParent<Canvas>();
            if (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                if (Camera.main != null)
                {
                    parentCanvas.worldCamera = Camera.main;
                }
            }
        }

        if (showObjectiveOnClose)
        {
            HideAllObjectiveUI();
        }
    }

    void Update()
    {
        if (playerCamera == null)
        {
            FindActiveCamera();
            if (playerCamera == null) return;
        }

        float distance = Vector3.Distance(playerCamera.position, transform.position);
        bool isHitThisFrame = false;

        if (distance <= maxInteractDistance)
        {
            Ray ray = new Ray(playerCamera.position, playerCamera.forward);
            RaycastHit hit;

            if (Physics.Raycast(ray, out hit, maxInteractDistance))
            {
                if (hit.transform == transform || hit.transform.IsChildOf(transform))
                {
                    isHitThisFrame = true;

                    if (!wasHitLastFrame)
                    {
                        TryTriggerHoverSubtitle();
                    }

                    // 僅透過 PC 鍵盤 E 鍵或藍牙手把指定鍵開啟
                    if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(gamepadOpenKey))
                    {
                        ReadLetter();
                    }
                }
            }
        }

        if (drawerOutline != null)
        {
            drawerOutline.enabled = isHitThisFrame;
        }

        if (uiPromptCanvasGroup != null)
        {
            uiPromptCanvasGroup.alpha = isHitThisFrame ? 1f : 0f;
            uiPromptCanvasGroup.blocksRaycasts = isHitThisFrame;
        }

        wasHitLastFrame = isHitThisFrame;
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
        }
        else
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                Camera cam = playerObj.GetComponentInChildren<Camera>();
                if (cam != null)
                    playerCamera = cam.transform;
            }
        }
    }

    void ReadLetter()
    {
        if (LetterUIManager.Instance != null && letterData != null)
        {
            // 若勾選關閉後跳任務提示，註冊關閉回呼給 LetterUIManager
            if (showObjectiveOnClose)
            {
                LetterUIManager.Instance.ShowLetter(letterData, null, OnLetterClosed);
            }
            else
            {
                LetterUIManager.Instance.ShowLetter(letterData);
            }

            Debug.Log("信件已開啟：" + letterData.name);

            if (destroyOnRead)
            {
                // 若勾選銷毀物件且有設關閉後任務，先隱藏渲染與碰撞器，等關閉後任務跑完再銷毀
                if (showObjectiveOnClose)
                {
                    foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                    foreach (Collider c in GetComponentsInChildren<Collider>(true)) c.enabled = false;
                }
                else
                {
                    Destroy(gameObject);
                }
            }
        }
        else
        {
            Debug.LogWarning("未找到 LetterUIManager 或未指定 LetterData！");
        }
    }

    private void OnLetterClosed()
    {
        if (!showObjectiveOnClose) return;

        if (!replayCloseObjectiveEachTime && hasShownCloseObjectiveOnce)
        {
            if (destroyOnRead) Destroy(gameObject);
            return;
        }

        hasShownCloseObjectiveOnce = true;
        ApplyObjectiveAndHint();

        if (destroyOnRead && closeObjectiveAutoHideDelay <= 0f)
        {
            Destroy(gameObject);
        }
    }

    private void ApplyObjectiveAndHint()
    {
        bool useVR = IsObjectiveVRModeActive();

        if (useVR)
        {
            ApplyPanelState(vrObjectivePanel, vrObjectiveCanvasGroup, true);
            SetObjectiveOrHint(vrObjectiveText, closeObjectiveContent, true);
            SetObjectiveOrHint(vrHintText, closeHintContent, true);

            ApplyPanelState(pcObjectivePanel, pcObjectiveCanvasGroup, false);
            HideObjectiveAndHint(pcObjectiveText);
            HideObjectiveAndHint(pcHintText);
        }
        else
        {
            ApplyPanelState(pcObjectivePanel, pcObjectiveCanvasGroup, true);
            SetObjectiveOrHint(pcObjectiveText, closeObjectiveContent, true);
            SetObjectiveOrHint(pcHintText, closeHintContent, true);

            ApplyPanelState(vrObjectivePanel, vrObjectiveCanvasGroup, false);
            HideObjectiveAndHint(vrObjectiveText);
            HideObjectiveAndHint(vrHintText);
        }

        if (hideObjectiveCoroutine != null)
        {
            StopCoroutine(hideObjectiveCoroutine);
            hideObjectiveCoroutine = null;
        }

        if (closeObjectiveAutoHideDelay > 0f)
        {
            hideObjectiveCoroutine = StartCoroutine(AutoHideObjectiveRoutine(closeObjectiveAutoHideDelay));
        }
    }

    private IEnumerator AutoHideObjectiveRoutine(float delay)
    {
        yield return new WaitForSeconds(delay);
        HideAllObjectiveUI();
        hideObjectiveCoroutine = null;

        if (destroyOnRead)
        {
            Destroy(gameObject);
        }
    }

    private void HideAllObjectiveUI()
    {
        ApplyPanelState(pcObjectivePanel, pcObjectiveCanvasGroup, false);
        ApplyPanelState(vrObjectivePanel, vrObjectiveCanvasGroup, false);
        HideObjectiveAndHint(pcObjectiveText);
        HideObjectiveAndHint(pcHintText);
        HideObjectiveAndHint(vrObjectiveText);
        HideObjectiveAndHint(vrHintText);
    }

    private void ApplyPanelState(GameObject panel, CanvasGroup cg, bool visible)
    {
        if (panel != null)
        {
            // 防呆：避免誤綁整顆 Canvas 時在隱藏階段把 PC_Subtitle_Canvas 關掉
            if (!visible && panel.GetComponent<Canvas>() != null)
            {
                Debug.LogWarning($"[Letter_InteractableItem] 略過關閉 Canvas：{panel.name}，請改綁底下的子面板。");
                if (cg != null)
                {
                    cg.alpha = 0f;
                    cg.interactable = false;
                    cg.blocksRaycasts = false;
                }
                return;
            }

            if (panel.activeSelf != visible)
            {
                panel.SetActive(visible);
            }
        }

        if (cg != null)
        {
            cg.alpha = visible ? 1f : 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;
        }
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
}