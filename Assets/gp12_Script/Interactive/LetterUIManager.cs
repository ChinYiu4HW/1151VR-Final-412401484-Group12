using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.UI;
using UnityEngine.XR;

public class LetterUIManager : MonoBehaviour
{
    public static LetterUIManager Instance;

    [Header("UI 元件")]
    public GameObject letterUIPanel;
    public Image backgroundImage;          // letter_background 的 Image
    public Sprite defaultLetterSprite;     // 信紙 PNG
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI contentText;
    public Button closeButton;

    [Header("翻頁 UI 元件")]
    public Button prevPageButton;
    public Button nextPageButton;
    public TextMeshProUGUI pageNumberText; // 顯示例如 "1 / 3"

    [Header("操作設定")]
    [Tooltip("手把關閉按鍵")]
    public KeyCode gamepadCloseKey = KeyCode.JoystickButton1;
    [Tooltip("開啟後防誤觸冷卻時間")]
    public float closeCooldown = 0.2f;

    [Header("VR 模式調整")]
    [Tooltip("VR 模式下 UI 距離玩家相機的距離")]
    public float vrDistance = 1.0f;
    [Tooltip("VR 模式下 UI 的實體尺寸縮放")]
    public Vector3 vrScale = new Vector3(0.0012f, 0.0012f, 0.0012f);
    [Tooltip("VR 模式下是否讓 UI 跟隨頭部轉動")]
    public bool followHeadInVR = true;
    [Tooltip("跟隨平滑度（0 表示完全鎖死不延遲，數值越大跟隨越快）")]
    public float followSmoothSpeed = 18f;

    private bool isLetterOpen = false;
    private float openedAtUnscaledTime = -999f;
    private Canvas parentCanvas;
    private Material alwaysOnTopMaterial;
    private Transform vrCameraTransform;
    private Sprite initialBackgroundSprite;
    private Action onLetterClosedCallback;

    // 目前閱讀的信件/筆記與翻頁狀態
    private LetterData activeLetter;
    private HashSet<LetterData> playedCloseSubtitleLetters = new HashSet<LetterData>();
    private List<string> currentPages = new List<string>();
    private int currentPageIndex = 0;
    private float axisTurnCooldown = 0f;

    public bool IsLetterOpen => isLetterOpen;

    private static readonly int ZTestPropertyID = Shader.PropertyToID("_ZTest");

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        if (backgroundImage != null)
        {
            initialBackgroundSprite = backgroundImage.sprite;
        }

        if (letterUIPanel != null)
        {
            letterUIPanel.SetActive(false);
        }

        if (closeButton != null)
        {
            closeButton.onClick.AddListener(CloseLetter);
        }

        if (prevPageButton != null)
        {
            prevPageButton.onClick.AddListener(PrevPage);
        }

        if (nextPageButton != null)
        {
            nextPageButton.onClick.AddListener(NextPage);
        }

        parentCanvas = GetComponentInParent<Canvas>();
        if (parentCanvas == null)
        {
            parentCanvas = GetComponent<Canvas>();
        }

        Shader customShader = Shader.Find("UI/AlwaysOnTop");
        if (customShader != null)
        {
            alwaysOnTopMaterial = new Material(customShader);
        }
    }

    private void Start()
    {
        RefreshVRCamera();
        AdaptCanvasToCurrentMode();
    }

    private void Update()
    {
        if (letterUIPanel == null || !letterUIPanel.activeSelf)
        {
            return;
        }

        if (Time.unscaledTime - openedAtUnscaledTime < closeCooldown)
        {
            return;
        }

        if (axisTurnCooldown > 0f)
        {
            axisTurnCooldown -= Time.unscaledDeltaTime;
        }

        // 翻頁
        if (currentPages.Count > 1)
        {
            float horizontal = Input.GetAxisRaw("Horizontal");

            if (Input.GetKeyDown(KeyCode.RightArrow) ||
                Input.GetKeyDown(KeyCode.D) ||
                Input.GetKeyDown(KeyCode.JoystickButton5) || // R1 / RB
                (horizontal > 0.6f && axisTurnCooldown <= 0f))
            {
                NextPage();
                axisTurnCooldown = 0.28f;
            }
            else if (Input.GetKeyDown(KeyCode.LeftArrow) ||
                     Input.GetKeyDown(KeyCode.A) ||
                     Input.GetKeyDown(KeyCode.JoystickButton4) || // L1 / LB
                     (horizontal < -0.6f && axisTurnCooldown <= 0f))
            {
                PrevPage();
                axisTurnCooldown = 0.28f;
            }
        }

        //  關閉信件
        if (Input.GetKeyDown(KeyCode.Escape) ||
            Input.GetMouseButtonDown(1) ||
            Input.GetKeyDown(gamepadCloseKey))
        {
            CloseLetter();
        }
    }

    private void LateUpdate()
    {
        if (letterUIPanel == null || !letterUIPanel.activeSelf)
        {
            return;
        }

        if (XRSettings.isDeviceActive && followHeadInVR && parentCanvas != null)
        {
            FollowHeadTransform(instant: false);
        }
    }

    private void RefreshVRCamera()
    {
        if (Camera.main != null)
        {
            vrCameraTransform = Camera.main.transform;
        }
    }

    private void FollowHeadTransform(bool instant)
    {
        if (vrCameraTransform == null || !vrCameraTransform.gameObject.activeInHierarchy)
        {
            RefreshVRCamera();
            if (vrCameraTransform == null)
            {
                return;
            }
        }

        Vector3 targetPos = vrCameraTransform.position + (vrCameraTransform.forward * vrDistance);
        Quaternion targetRot = vrCameraTransform.rotation;

        if (instant || followSmoothSpeed <= 0f)
        {
            parentCanvas.transform.position = targetPos;
            parentCanvas.transform.rotation = targetRot;
        }
        else
        {
            float t = 1f - Mathf.Exp(-followSmoothSpeed * Time.unscaledDeltaTime);
            parentCanvas.transform.position = Vector3.Lerp(parentCanvas.transform.position, targetPos, t);
            parentCanvas.transform.rotation = Quaternion.Slerp(parentCanvas.transform.rotation, targetRot, t);
        }
    }

    public void ShowLetter(LetterData letter, Sprite overrideBackground = null, Action onClosedCallback = null)
    {
        if (letter == null)
        {
            return;
        }

        activeLetter = letter;
        onLetterClosedCallback = onClosedCallback;

        RefreshVRCamera();
        AdaptCanvasToCurrentMode();

        ApplyBackgroundSprite(letter, overrideBackground);

        if (titleText != null)
        {
            titleText.text = letter.letterTitle;
        }

        currentPages = letter.GetAllPages();
        currentPageIndex = 0;
        UpdatePageDisplay();

        if (letterUIPanel != null)
        {
            letterUIPanel.SetActive(true);
        }

        ApplyAlwaysOnTopMaterials();

        isLetterOpen = true;
        openedAtUnscaledTime = Time.unscaledTime;

        Debug.Log($"信件/筆記 UI 已開啟：{letter.letterTitle}（共 {currentPages.Count} 頁）");
    }

    private void ApplyBackgroundSprite(LetterData letter, Sprite overrideBackground)
    {
        if (backgroundImage == null)
        {
            return;
        }

        
        if (overrideBackground != null)
        {
            backgroundImage.sprite = overrideBackground;
        }
        else if (letter.customBackground != null)
        {
            backgroundImage.sprite = letter.customBackground;
        }
        else if (defaultLetterSprite != null)
        {
            backgroundImage.sprite = defaultLetterSprite;
        }
        else if (initialBackgroundSprite != null)
        {
            backgroundImage.sprite = initialBackgroundSprite;
        }
    }

    public void NextPage()
    {
        if (currentPages == null || currentPageIndex >= currentPages.Count - 1)
        {
            return;
        }

        currentPageIndex++;
        UpdatePageDisplay();
    }

    public void PrevPage()
    {
        if (currentPages == null || currentPageIndex <= 0)
        {
            return;
        }

        currentPageIndex--;
        UpdatePageDisplay();
    }

    private void UpdatePageDisplay()
    {
        if (currentPages == null || currentPages.Count == 0)
        {
            return;
        }

        if (contentText != null)
        {
            contentText.text = currentPages[currentPageIndex];
        }

        bool isMultiPage = currentPages.Count > 1;

        if (prevPageButton != null)
        {
            prevPageButton.gameObject.SetActive(isMultiPage);
            prevPageButton.interactable = currentPageIndex > 0;
        }

        if (nextPageButton != null)
        {
            nextPageButton.gameObject.SetActive(isMultiPage);
            nextPageButton.interactable = currentPageIndex < currentPages.Count - 1;
        }

        if (pageNumberText != null)
        {
            pageNumberText.gameObject.SetActive(isMultiPage);
            pageNumberText.text = $"{currentPageIndex + 1} / {currentPages.Count}";
        }
    }

    public void CloseLetter()
    {
        bool wasOpen = isLetterOpen || (letterUIPanel != null && letterUIPanel.activeSelf);
        LetterData closingLetter = activeLetter;

        if (letterUIPanel != null)
        {
            letterUIPanel.SetActive(false);
        }

        if (backgroundImage != null)
        {
            if (defaultLetterSprite != null)
            {
                backgroundImage.sprite = defaultLetterSprite;
            }
            else if (initialBackgroundSprite != null)
            {
                backgroundImage.sprite = initialBackgroundSprite;
            }
        }

        isLetterOpen = false;
        activeLetter = null;

        Debug.Log("信件/筆記 UI 已關閉");

        if (wasOpen)
        {
            TryTriggerCloseSubtitle(closingLetter);

            Action callback = onLetterClosedCallback;
            onLetterClosedCallback = null;
            callback?.Invoke();
        }
        else
        {
            onLetterClosedCallback = null;
        }
    }

    private void TryTriggerCloseSubtitle(LetterData letter)
    {
        if (letter == null || letter.closeSubtitleLines == null || letter.closeSubtitleLines.Count == 0)
        {
            return;
        }

        if (!letter.replayCloseSubtitleEachTime && playedCloseSubtitleLetters.Contains(letter))
        {
            return;
        }

        playedCloseSubtitleLetters.Add(letter);
        SubtitleUI.ShowSequence(letter.closeSubtitleLines);
    }

    private void AdaptCanvasToCurrentMode()
    {
        if (parentCanvas == null)
        {
            return;
        }

        bool isVRActive = XRSettings.isDeviceActive;
        RectTransform rect = parentCanvas.GetComponent<RectTransform>();
        CanvasScaler scaler = parentCanvas.GetComponent<CanvasScaler>();

        if (isVRActive)
        {
            parentCanvas.transform.SetParent(null);
            parentCanvas.renderMode = RenderMode.WorldSpace;

            if (scaler != null)
            {
                scaler.enabled = false;
            }

            if (rect != null)
            {
                rect.sizeDelta = new Vector2(1600f, 1000f);
            }

            parentCanvas.transform.localScale = vrScale;
            FollowHeadTransform(instant: true);
        }
        else
        {
            
            parentCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            parentCanvas.transform.localScale = Vector3.one;

            if (rect != null)
            {
                rect.localPosition = Vector3.zero;
                rect.localRotation = Quaternion.identity;
            }

            if (scaler != null)
            {
                scaler.enabled = true;
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
            }
        }
    }

    private void ApplyAlwaysOnTopMaterials()
    {
        if (letterUIPanel == null)
        {
            return;
        }

        if (alwaysOnTopMaterial != null)
        {
            Graphic[] graphics = letterUIPanel.GetComponentsInChildren<Graphic>(true);
            foreach (Graphic g in graphics)
            {
                if (!(g is TextMeshProUGUI))
                {
                    g.material = alwaysOnTopMaterial;
                }
            }
        }

        TextMeshProUGUI[] tmps = letterUIPanel.GetComponentsInChildren<TextMeshProUGUI>(true);
        foreach (TextMeshProUGUI tmp in tmps)
        {
            if (tmp.fontMaterial != null)
            {
                tmp.fontMaterial.SetFloat(ZTestPropertyID, (float)UnityEngine.Rendering.CompareFunction.Always);
            }
        }
    }
}