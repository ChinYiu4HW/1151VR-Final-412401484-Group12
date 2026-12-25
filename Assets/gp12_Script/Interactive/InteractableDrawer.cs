using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class InteractableDrawer : MonoBehaviour
{
    [Header("互動設定")]
    public float maxInteractDistance = 4.0f;
    public bool isOpen = false;

    [Header("拉開方向與距離設定")]
    public Vector3 openDirection = new Vector3(0, 0, 0.5f);
    public float slideSpeed = 5.0f;

    [Header("抽屜內鑰匙連動設定")]
    [Tooltip("若抽屜內有鑰匙，可拖入對應的 Key_InteractableItem")]
    public Key_InteractableItem linkedKeyItem;

    [Header("UI 提示與動畫設定")]
    public CanvasGroup uiPromptCanvasGroup;
    public Image circleDrawImage;
    public float drawDuration = 0.8f;

    [Header("呼吸燈動畫設定")]
    public float pulseSpeed = 4.0f;
    public float scaleAmplitude = 0.12f;

    private Transform playerCamera;
    private Vector3 closedLocalPosition;
    private Rigidbody rb;
    private Outline drawerOutline;

    private readonly HashSet<Outline> brokenOutlines =
        new HashSet<Outline>();

    private float drawTimer = 0f;
    private bool wasHitLastFrame = false;
    private Vector3 initialUIPromptScale;

    void Start()
    {
        // 取得玩家攝影機
        if (Camera.main != null)
        {
            playerCamera = Camera.main.transform;
        }

        // 記錄抽屜初始位置
        closedLocalPosition = transform.localPosition;

        // 自動尋找子物件中的鑰匙
        if (linkedKeyItem == null)
        {
            linkedKeyItem =
                GetComponentInChildren<Key_InteractableItem>(true);
        }

        // 初始化 UI
        if (uiPromptCanvasGroup != null)
        {
            initialUIPromptScale =
                uiPromptCanvasGroup.transform.localScale;

            uiPromptCanvasGroup.alpha = 0f;
            uiPromptCanvasGroup.blocksRaycasts = false;
        }

        // 取得或新增 Outline
        drawerOutline = GetComponent<Outline>();

        if (drawerOutline == null)
        {
            drawerOutline = gameObject.AddComponent<Outline>();
        }

        // 關閉初始外框
        SetOutlineSafe(false);

        // Rigidbody 設定
        rb = GetComponent<Rigidbody>();

        if (rb != null)
        {
            rb.isKinematic = true;
        }

        // 初始化圓圈 UI
        if (circleDrawImage != null)
        {
            circleDrawImage.fillAmount = 0f;
        }

        // 同步鑰匙狀態
        NotifyKeyDrawerState();
    }

    void Update()
    {
        // 確認攝影機是否存在
        if (playerCamera == null ||
            !playerCamera.gameObject.activeInHierarchy)
        {
            if (Camera.main != null)
            {
                playerCamera = Camera.main.transform;
            }
            else
            {
                SetOutlineSafe(false);
                return;
            }
        }

        // 射線與距離檢測
        float distance = Vector3.Distance(
            playerCamera.position,
            transform.position
        );

        bool isHitThisFrame = false;

        if (distance <= maxInteractDistance)
        {
            Ray ray = new Ray(
                playerCamera.position,
                playerCamera.forward
            );

            RaycastHit hit;

            if (Physics.Raycast(
                ray,
                out hit,
                maxInteractDistance + 2f))
            {
                bool hitSelfOrChild =
                    hit.transform == transform ||
                    hit.transform.IsChildOf(transform);

                bool hitLinkedKey =
                    linkedKeyItem != null &&
                    linkedKeyItem.gameObject.activeInHierarchy &&
                    (hit.transform == linkedKeyItem.transform ||
                     hit.transform.IsChildOf(linkedKeyItem.transform));

                if (hitSelfOrChild)
                {
                    isHitThisFrame = true;

                    // 剛撿完鑰匙短時間內不連帶關櫃；抽屜已開且正對鑰匙時優先讓鑰匙拾取
                    bool recentlyPickedKey =
                        Time.time - Key_InteractableItem.lastPickupTime < 0.25f;
                    bool blockCloseWhileAimingKey = isOpen && hitLinkedKey;

                    if (!recentlyPickedKey &&
                        !blockCloseWhileAimingKey &&
                        (Input.GetKeyDown(KeyCode.E) ||
                         Input.GetMouseButtonDown(0) ||
                         Input.GetButtonDown("Fire1")))
                    {
                        ToggleDrawer();
                    }
                }
            }
        }

        // 安全切換 Outline
        SetOutlineSafe(isHitThisFrame);

        // UI 提示與動畫
        if (uiPromptCanvasGroup != null)
        {
            if (isHitThisFrame)
            {
                uiPromptCanvasGroup.alpha = 1f;
                uiPromptCanvasGroup.blocksRaycasts = true;

                // 剛開始注視物件時重置計時
                if (!wasHitLastFrame)
                {
                    drawTimer = 0f;
                }

                // 圓圈填滿動畫
                if (drawTimer < drawDuration)
                {
                    drawTimer += Time.deltaTime;

                    if (circleDrawImage != null)
                    {
                        circleDrawImage.fillAmount =
                            drawDuration > 0f
                            ? Mathf.Clamp01(drawTimer / drawDuration)
                            : 1f;
                    }
                }
                else
                {
                    if (circleDrawImage != null)
                    {
                        circleDrawImage.fillAmount = 1f;
                    }

                    // 呼吸燈縮放動畫
                    float scaleFactor =
                        1.0f +
                        Mathf.Sin(Time.time * pulseSpeed) *
                        scaleAmplitude;

                    uiPromptCanvasGroup.transform.localScale =
                        initialUIPromptScale * scaleFactor;
                }
            }
            else
            {
                // 隱藏 UI
                uiPromptCanvasGroup.alpha = 0f;
                uiPromptCanvasGroup.blocksRaycasts = false;

                drawTimer = 0f;

                if (circleDrawImage != null)
                {
                    circleDrawImage.fillAmount = 0f;
                }

                uiPromptCanvasGroup.transform.localScale =
                    initialUIPromptScale;
            }
        }

        wasHitLastFrame = isHitThisFrame;

        // 抽屜平滑移動
        Vector3 targetPos = isOpen
            ? closedLocalPosition + openDirection
            : closedLocalPosition;

        transform.localPosition = Vector3.Lerp(
            transform.localPosition,
            targetPos,
            Time.deltaTime * slideSpeed
        );
    }

    // 開啟或關閉抽屜
    void ToggleDrawer()
    {
        isOpen = !isOpen;

        NotifyKeyDrawerState();

        Debug.Log(
            isOpen ? "抽屜打開了！" : "抽屜關上了！"
        );
    }

    // 通知鑰匙目前的抽屜狀態
    private void NotifyKeyDrawerState()
    {
        if (linkedKeyItem != null)
        {
            linkedKeyItem.SetDrawerOpened(isOpen);
        }
    }

    // 安全控制 Outline
    private void SetOutlineSafe(bool active)
    {
        if (drawerOutline == null)
        {
            return;
        }

        if (brokenOutlines.Contains(drawerOutline))
        {
            drawerOutline = null;
            return;
        }

        try
        {
            if (drawerOutline.gameObject == null)
            {
                brokenOutlines.Add(drawerOutline);
                drawerOutline = null;
                return;
            }

            // 檢查物件底下的 MeshRenderer
            MeshRenderer[] renderers =
                drawerOutline.GetComponentsInChildren<MeshRenderer>(true);

            foreach (MeshRenderer renderer in renderers)
            {
                if (renderer == null)
                {
                    brokenOutlines.Add(drawerOutline);
                    drawerOutline = null;
                    return;
                }
            }

            // 切換 Outline
            if (drawerOutline.enabled != active)
            {
                drawerOutline.enabled = active;
            }
        }
        catch (MissingReferenceException)
        {
            brokenOutlines.Add(drawerOutline);
            drawerOutline = null;
        }
    }

    // 物件被停用時關閉 Outline
    void OnDisable()
    {
        SetOutlineSafe(false);
    }
}