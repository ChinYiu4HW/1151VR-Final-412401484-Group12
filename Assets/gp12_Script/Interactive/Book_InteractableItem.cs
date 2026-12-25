using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class Book_InteractableItem : MonoBehaviour
{
    [Header("書本／信件資料")]
    public LetterData letterData;

    [Header("書本專用 UI 底圖（選填，留空則沿用預設）")]
    public Sprite bookBackgroundSprite;

    [Header("書本專屬 UI（若指定此 CanvasGroup，按 E 會直接顯示它而不開 LetterUI_Panel）")]
    public CanvasGroup greatSurgeryCanvasGroup;

    [Header("視線對準時顯示的書名與小簡介")]
    public string bookTitle = "《西菲利斯》（Syphilis，1887 年初版，1909 年修訂）";
    [TextArea(2, 4)]
    public string bookShortDescription = "書頁間夾著一張書籤，記有病名由來與水銀療法的批註。";

    [Header("視線對準 UI 元件（E 提示、書名、小簡介）")]
    public CanvasGroup uiPromptCanvasGroup;
    [Tooltip("選填：若書名與小簡介放在獨立面板或 CanvasGroup 下，可拖入此欄一起顯示／隱藏")]
    public CanvasGroup bookInfoCanvasGroup;
    public TMP_Text bookTitleText;
    public TMP_Text bookDescriptionText;

    [Header("互動設定")]
    public float maxInteractDistance = 4.0f;
    [Tooltip("勾選後看完會銷毀物件；取消勾選則保留物件，可多次重複點開")]
    public bool destroyOnRead = false;

    [Header("開啟與關閉按鍵設定（PC 與藍牙手把）")]
    [Tooltip("藍牙手把開啟按鍵（預設 JoystickButton1 為常見手把 ○ 鍵，可依實際手把調整）")]
    public KeyCode gamepadOpenKey = KeyCode.JoystickButton1;
    [Tooltip("Great Surgery 面板手把關閉鍵（設為 None 則只用 Esc / 右鍵）")]
    public KeyCode gamepadCloseKey = KeyCode.JoystickButton1;

    [Header("對到時自製字幕（依各物件 Inspector 個別設定）")]
    [Tooltip("勾選後，玩家視線對到此物件時會在字幕區播放下方自製台詞")]
    public bool showSubtitleOnHover = false;
    [Tooltip("勾選則每次對到都播；取消勾選則此物件只會在第一次對到時播一次")]
    public bool replaySubtitleEachHover = false;
    [Tooltip("自製對到字幕清單（可填 1 句、2 句或多句，並各自設定 duration 與 pauseAfter）")]
    public List<SubtitleLine> hoverSubtitleLines = new List<SubtitleLine>();

    private Transform playerCamera;
    private Outline itemOutline;
    private bool wasHitLastFrame = false;
    private bool hasPlayedHoverSubtitleOnce = false;
    private bool isGreatSurgeryOpen = false;
    private bool openedGreatSurgeryThisFrame = false;

    void Start()
    {
        FindActiveCamera();

        itemOutline = GetComponent<Outline>();
        if (itemOutline == null)
        {
            itemOutline = gameObject.AddComponent<Outline>();
        }
        itemOutline.enabled = false;

        ApplyBookInfoTexts();

        InitializeHoverGroup(uiPromptCanvasGroup);
        if (bookInfoCanvasGroup != null && bookInfoCanvasGroup != uiPromptCanvasGroup)
        {
            InitializeHoverGroup(bookInfoCanvasGroup);
        }

        if (greatSurgeryCanvasGroup != null)
        {
            SetCanvasGroupState(greatSurgeryCanvasGroup, false);
        }
    }

    void Update()
    {
        // 若 Great Surgery 正在開啟，支援 ESC / 右鍵 / 手把關閉鍵關閉，並隱藏視線提示
        if (isGreatSurgeryOpen)
        {
            SetOutlineEnabled(false);
            SetHoverGroupVisible(uiPromptCanvasGroup, false);
            if (bookInfoCanvasGroup != null && bookInfoCanvasGroup != uiPromptCanvasGroup)
            {
                SetHoverGroupVisible(bookInfoCanvasGroup, false);
            }
            wasHitLastFrame = false;

            if (openedGreatSurgeryThisFrame)
            {
                openedGreatSurgeryThisFrame = false;
                return;
            }

            bool wantCloseGreatSurgery =
                Input.GetKeyDown(KeyCode.Escape) ||
                Input.GetMouseButtonDown(1) ||
                (gamepadCloseKey != KeyCode.None && Input.GetKeyDown(gamepadCloseKey));

            if (wantCloseGreatSurgery)
            {
                CloseGreatSurgery();
            }
            return;
        }

        // 書本/信件 UI 正在開啟時，隱藏視線提示並避免重複觸發
        if (LetterUIManager.Instance != null && LetterUIManager.Instance.IsLetterOpen)
        {
            SetOutlineEnabled(false);
            SetHoverGroupVisible(uiPromptCanvasGroup, false);
            if (bookInfoCanvasGroup != null && bookInfoCanvasGroup != uiPromptCanvasGroup)
            {
                SetHoverGroupVisible(bookInfoCanvasGroup, false);
            }
            wasHitLastFrame = false;
            return;
        }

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
                        ApplyBookInfoTexts();
                        TryTriggerHoverSubtitle();
                    }

                    // 僅透過 PC 鍵盤 E 鍵或藍牙手把指定鍵開啟
                    if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(gamepadOpenKey))
                    {
                        OpenBook();
                    }
                }
            }
        }

        SetOutlineEnabled(isHitThisFrame);

        SetHoverGroupVisible(uiPromptCanvasGroup, isHitThisFrame);
        if (bookInfoCanvasGroup != null && bookInfoCanvasGroup != uiPromptCanvasGroup)
        {
            SetHoverGroupVisible(bookInfoCanvasGroup, isHitThisFrame);
        }

        wasHitLastFrame = isHitThisFrame;
    }

    private void SetOutlineEnabled(bool enabled)
    {
        if (itemOutline != null && itemOutline.enabled != enabled)
        {
            itemOutline.enabled = enabled;
        }
    }

    private void ApplyBookInfoTexts()
    {
        if (bookTitleText != null)
        {
            bookTitleText.text = bookTitle;
        }

        if (bookDescriptionText != null)
        {
            bookDescriptionText.text = bookShortDescription;
        }
    }

    private void InitializeHoverGroup(CanvasGroup group)
    {
        if (group == null) return;

        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        Canvas parentCanvas = group.GetComponentInParent<Canvas>();
        if (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            if (Camera.main != null)
            {
                parentCanvas.worldCamera = Camera.main;
            }
        }
    }

    private void SetHoverGroupVisible(CanvasGroup group, bool visible)
    {
        if (group == null) return;

        if (visible && !group.gameObject.activeSelf)
        {
            group.gameObject.SetActive(true);
        }

        group.alpha = visible ? 1f : 0f;
        group.blocksRaycasts = visible;
        group.interactable = false;
    }

    private void SetCanvasGroupState(CanvasGroup group, bool visible)
    {
        if (group == null) return;

        if (visible && !group.gameObject.activeSelf)
        {
            group.gameObject.SetActive(true);
        }

        group.alpha = visible ? 1f : 0f;
        group.interactable = visible;
        group.blocksRaycasts = visible;
    }

    public void CloseGreatSurgery()
    {
        if (greatSurgeryCanvasGroup != null)
        {
            SetCanvasGroupState(greatSurgeryCanvasGroup, false);
        }
        isGreatSurgeryOpen = false;
        openedGreatSurgeryThisFrame = false;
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
                {
                    playerCamera = cam.transform;
                }
            }
        }
    }

    void OpenBook()
    {
        // 若有指定 Great Surgery CanvasGroup，直接顯示該面板
        if (greatSurgeryCanvasGroup != null)
        {
            SetCanvasGroupState(greatSurgeryCanvasGroup, true);
            isGreatSurgeryOpen = true;
            openedGreatSurgeryThisFrame = true;
            Debug.Log("已直接開啟 Great Surgery 面板：" + bookTitle);

            if (destroyOnRead)
            {
                Destroy(gameObject);
            }
            return;
        }

        // 未指定時，維持原本走 LetterUIManager
        if (LetterUIManager.Instance != null && letterData != null)
        {
            LetterUIManager.Instance.ShowLetter(letterData, bookBackgroundSprite);
            Debug.Log("書籍已開啟：" + bookTitle);

            if (destroyOnRead)
            {
                Destroy(gameObject);
            }
        }
        else
        {
            Debug.LogWarning("未找到 LetterUIManager 或未指定 LetterData / GreatSurgeryCanvasGroup！");
        }
    }
}