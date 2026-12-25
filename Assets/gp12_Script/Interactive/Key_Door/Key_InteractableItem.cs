using UnityEngine;

public class Key_InteractableItem : MonoBehaviour
{
    public static float lastPickupTime = -999f;

    [Header("鑰匙設定")]
    [Tooltip("對應門鎖檢查的鑰匙 ID，例如 DoorKey_01")]
    public string keyId = "DoorKey_01";
    public string keyDisplayName = "鑰匙";

    [Header("互動設定")]
    public float maxInteractDistance = 4.0f;
    public bool destroyOnPickup = true;

    [Header("抽屜連動設定")]
    [Tooltip("勾選後，必須等抽屜打開才允許顯示外框、提示 UI 與拾取")]
    public bool requireDrawerOpen = true;
    [SerializeField] private bool isDrawerOpened = false;

    [Header("UI 提示與外框設定")]
    public CanvasGroup uiPromptCanvasGroup;

    private Transform playerCamera;
    private Outline keyOutline;
    private bool isPickedUp = false;

    void Start()
    {
        FindActiveCamera();

        // 自動從自身或子物件（例如 CleAll）取得 Outline
        keyOutline = GetComponentInChildren<Outline>(true);
        if (keyOutline == null)
        {
            keyOutline = gameObject.AddComponent<Outline>();
        }
        keyOutline.enabled = false;

        // 初始化 UI 狀態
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
    }

    void Update()
    {
        if (isPickedUp) return;

        if (playerCamera == null)
        {
            FindActiveCamera();
            if (playerCamera == null) return;
        }

        // 若需要等抽屜打開，抽屜未開啟前直接關閉視覺與互動
        bool canInteractNow = !requireDrawerOpen || isDrawerOpened;
        if (!canInteractNow)
        {
            SetInteractVisuals(false);
            return;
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

                    if (Input.GetKeyDown(KeyCode.E) ||
                        Input.GetMouseButtonDown(0) ||
                        Input.GetKeyDown(KeyCode.JoystickButton1) ||
                        Input.GetButtonDown("Fire1"))
                    {
                        PickupKey();
                    }
                }
            }
        }

        SetInteractVisuals(isHitThisFrame);
    }

    /// <summary>
    /// 供抽屜腳本在開關抽屜時呼叫
    /// </summary>
    public void SetDrawerOpened(bool opened)
    {
        isDrawerOpened = opened;

        if (!isDrawerOpened)
        {
            SetInteractVisuals(false);
        }
    }

    private void SetInteractVisuals(bool active)
    {
        if (keyOutline != null && keyOutline.gameObject != null)
        {
            if (active && !keyOutline.enabled)
            {
                keyOutline.enabled = true;
                keyOutline.SendMessage("NeedsUpdate", SendMessageOptions.DontRequireReceiver);
            }
            else if (!active && keyOutline.enabled)
            {
                keyOutline.enabled = false;
            }
        }

        if (uiPromptCanvasGroup != null)
        {
            uiPromptCanvasGroup.alpha = active ? 1f : 0f;
            uiPromptCanvasGroup.blocksRaycasts = active;
        }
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

    private void PickupKey()
    {
        PlayerKeyState keyHolder = PlayerKeyState.Instance;
        if (keyHolder == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                keyHolder = playerObj.GetComponent<PlayerKeyState>();
            }
        }

        if (keyHolder == null)
        {
            Debug.LogWarning("找不到 PlayerKeyState，請確認 Player 物件已掛載 PlayerKeyState！");
            return;
        }

        isPickedUp = true;
        lastPickupTime = Time.time;
        keyHolder.AddKey(keyId);
        SetInteractVisuals(false);

        if (destroyOnPickup)
        {
            Destroy(gameObject);
        }
        else
        {
            gameObject.SetActive(false);
        }
    }
}