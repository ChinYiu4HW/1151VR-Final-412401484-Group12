using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class TeleportItem_Interactable : MonoBehaviour
{
    [Header("解鎖條件拿完才出現")]
    [Tooltip("勾選後，需持有指定鑰匙才會顯示並允許互動")]
    public bool requireKeyToReveal = true;
    [Tooltip("需與 Key_InteractableItem 的 Key Id 一致，例如 DoorKey_03")]
    public string requiredKeyId = "DoorKey_03";
    [Tooltip("解鎖顯示藥瓶時額外觸發的事件（例如亮燈、播音效）")]
    public UnityEvent onRevealedByKey;

    [Header("傳送目標設定")]
    [Tooltip("玩家要被傳送到的目標空物件")]
    public Transform teleportTarget;
    [Tooltip("要被傳送的玩家Root")]
    public Transform playerRootToTeleport;
    [Tooltip("傳送時是否同步對齊目標點的朝向")]
    public bool matchTargetRotation = true;
    [Tooltip("按下 E 後延遲幾秒再傳送")]
    public float teleportDelay = 0.1f;
    [Tooltip("是否只允許觸發一次")]
    public bool oneShot = true;

    [Header("互動與 Raycast 設定")]
    public float maxInteractDistance = 4.0f;
    public KeyCode gamepadInteractKey = KeyCode.JoystickButton1;
    [Tooltip("若勾選，Raycast 看到物品時會顯示同物件或子物件上的 Outline")]
    public bool enableOutlineOnGaze = true;

    [Header("E 鍵提示 UI 設定")]
    [Tooltip("視線對準此物品時顯示的 E 鍵提示 UI")]
    public CanvasGroup interactPromptCanvasGroup;

    [Header("音效設定（選填）")]
    public AudioSource audioSource;
    public AudioClip interactClip;

    [Header("流程與事件整合（選填）")]
    [Tooltip("傳送時是否暫停 CountdownFogSpeedManager 倒數")]
    public bool pauseTimerOnTeleport = false;
    [Tooltip("傳送後是否延遲跳出通關 Panel")]
    public bool showStageClearPanelAfterDelay = false;
    public float stageClearDelaySeconds = 5f;
    [Tooltip("傳送完成後額外觸發的事件（例如開燈、切隱藏空間、播字幕）")]
    public UnityEvent onTeleported;

    private Transform playerCamera;
    private Outline itemOutline;
    private Renderer[] cachedRenderers;
    private Collider[] cachedColliders;
    private bool isRevealed = false;
    private bool hasTriggered = false;
    private bool isTeleporting = false;

    private void Awake()
    {
        cachedRenderers = GetComponentsInChildren<Renderer>(true);
        cachedColliders = GetComponentsInChildren<Collider>(true);
    }

    private void Start()
    {
        FindActiveCamera();

        if (enableOutlineOnGaze)
        {
            itemOutline = GetComponentInChildren<Outline>(true);
            SetOutlineActive(false);
        }

        InitializeCanvasGroup(interactPromptCanvasGroup);

        isRevealed = !requireKeyToReveal || HasRequiredKey();
        ApplyRevealedState(isRevealed, invokeEvent: false);
    }

    private void Update()
    {
        if (requireKeyToReveal && !isRevealed)
        {
            if (HasRequiredKey())
            {
                isRevealed = true;
                ApplyRevealedState(true, invokeEvent: true);
            }
            else
            {
                SetOutlineActive(false);
                SetCanvasGroupVisible(interactPromptCanvasGroup, false);
                return;
            }
        }

        if (playerCamera == null || !playerCamera.gameObject.activeInHierarchy)
        {
            FindActiveCamera();
        }

        bool isHitThisFrame = false;

        if (!isTeleporting && !(oneShot && hasTriggered) && playerCamera != null)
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

                        if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(gamepadInteractKey))
                        {
                            StartCoroutine(TeleportRoutine());
                        }
                    }
                }
            }
        }

        SetOutlineActive(isHitThisFrame);
        SetCanvasGroupVisible(interactPromptCanvasGroup, isHitThisFrame);
    }

    private PlayerKeyState ResolveKeyState()
    {
        if (PlayerKeyState.Instance != null)
        {
            return PlayerKeyState.Instance;
        }

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            PlayerKeyState state = playerObj.GetComponent<PlayerKeyState>();
            if (state != null) return state;
        }

#if UNITY_2023_1_OR_NEWER
        return FindAnyObjectByType<PlayerKeyState>();
#else
        return FindObjectOfType<PlayerKeyState>();
#endif
    }

    private bool HasRequiredKey()
    {
        if (string.IsNullOrEmpty(requiredKeyId)) return true;
        PlayerKeyState keyHolder = ResolveKeyState();
        return keyHolder != null && keyHolder.HasKey(requiredKeyId);
    }

    private void ApplyRevealedState(bool revealed, bool invokeEvent)
    {
        if (cachedRenderers != null)
        {
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                if (cachedRenderers[i] != null)
                    cachedRenderers[i].enabled = revealed;
            }
        }

        if (cachedColliders != null)
        {
            for (int i = 0; i < cachedColliders.Length; i++)
            {
                if (cachedColliders[i] != null)
                    cachedColliders[i].enabled = revealed;
            }
        }

        if (!revealed)
        {
            SetOutlineActive(false);
            SetCanvasGroupVisible(interactPromptCanvasGroup, false);
        }
        else if (invokeEvent)
        {
            onRevealedByKey?.Invoke();
        }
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

    private Transform ResolvePlayerTeleportRoot()
    {
        if (playerRootToTeleport != null)
        {
            return playerRootToTeleport;
        }

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            return playerObj.transform;
        }

        if (playerCamera != null)
        {
            return playerCamera.root;
        }

        return null;
    }

    private void InitializeCanvasGroup(CanvasGroup group)
    {
        if (group == null) return;

        SetCanvasGroupVisible(group, false);
        Canvas parentCanvas = group.GetComponentInParent<Canvas>();
        if (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay && Camera.main != null)
        {
            parentCanvas.worldCamera = Camera.main;
        }
    }

    private void SetCanvasGroupVisible(CanvasGroup group, bool visible)
    {
        if (group == null) return;

        group.alpha = visible ? 1f : 0f;
        group.interactable = false;
        group.blocksRaycasts = visible;
    }

    private void SetOutlineActive(bool active)
    {
        if (!enableOutlineOnGaze || itemOutline == null || itemOutline.gameObject == null) return;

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

    private IEnumerator TeleportRoutine()
    {
        if (isTeleporting || (oneShot && hasTriggered)) yield break;

        isTeleporting = true;
        hasTriggered = true;

        SetOutlineActive(false);
        SetCanvasGroupVisible(interactPromptCanvasGroup, false);

        if (audioSource != null && interactClip != null)
        {
            audioSource.PlayOneShot(interactClip);
        }

        if (pauseTimerOnTeleport && CountdownFogSpeedManager.Instance != null)
        {
            CountdownFogSpeedManager.Instance.PauseTimer();
        }

        if (teleportDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(teleportDelay);
        }

        if (teleportTarget != null)
        {
            Transform playerRoot = ResolvePlayerTeleportRoot();
            if (playerRoot != null)
            {
                CharacterController cc = playerRoot.GetComponent<CharacterController>();
                if (cc == null)
                {
                    cc = playerRoot.GetComponentInChildren<CharacterController>();
                }

                Rigidbody rb = playerRoot.GetComponent<Rigidbody>();
                bool wasKinematic = false;
                if (rb != null)
                {
                    wasKinematic = rb.isKinematic;
                    rb.velocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.isKinematic = true;
                }

                if (cc != null)
                {
                    cc.enabled = false;
                }

                playerRoot.position = teleportTarget.position;
                if (matchTargetRotation)
                {
                    playerRoot.rotation = teleportTarget.rotation;
                }

                Physics.SyncTransforms();

                if (cc != null)
                {
                    cc.enabled = true;
                }

                if (rb != null)
                {
                    rb.isKinematic = wasKinematic;
                }

                onTeleported?.Invoke();
            }
            else
            {
                Debug.LogWarning("[TeleportItem_Interactable] 找不到可傳送的玩家物件。");
            }
        }
        else
        {
            Debug.LogWarning("[TeleportItem_Interactable] 未指定 Teleport Target！");
        }

        isTeleporting = false;

        if (showStageClearPanelAfterDelay)
        {
            if (stageClearDelaySeconds > 0f)
            {
                yield return new WaitForSecondsRealtime(stageClearDelaySeconds);
            }

            if (CountdownFogSpeedManager.Instance != null)
            {
                CountdownFogSpeedManager.Instance.ShowStageClearPanel();
            }
        }
    }
}