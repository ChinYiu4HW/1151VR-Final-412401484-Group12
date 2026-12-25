using System.Collections;
using UnityEngine;

public class LockedDoor_Interactable : MonoBehaviour
{
    [Header("門鎖設定")]
    [Tooltip("需與 Key_InteractableItem 的 Key Id 完全一致，例如 DoorKey_01")]
    public string requiredKeyId = "DoorKey_01";
    [Tooltip("開門後是否從 PlayerKeyState 移除這把鑰匙")]
    public bool consumeKeyOnUnlock = false;

    [Header("開門旋轉設定")]
    [Tooltip("負責旋轉的門物件；若門模型軸心不在門框邊緣，請放一個位於門軸的空父物件")]
    public Transform doorPivot;
    [Tooltip("開門旋轉角度（依門的本地座標軸調整，例如 90 或 -90）")]
    public float openAngle = 90f;
    public float openSpeed = 4f;

    [Header("解鎖後傳送變體（可選，預設關閉不影響前面關卡）")]
    [Tooltip("勾選後，解鎖開門會把玩家傳送到指定位置（建議僅在最後一關或特殊門啟用）")]
    public bool teleportPlayerOnUnlock = false;
    [Tooltip("傳送目標點（空物件 Transform）")]
    public Transform teleportTarget;
    [Tooltip("要被傳送的玩家根物件；留空會自動找 Tag 為 Player 的物件或相機根節點")]
    public Transform playerRootToTeleport;
    [Tooltip("解鎖後延遲幾秒再傳送（讓開門旋轉與音效先起步）")]
    public float teleportDelay = 0.25f;
    [Tooltip("傳送時是否同步對齊目標點的朝向")]
    public bool matchTargetRotation = true;
    [Tooltip("解鎖時是否觸發 CountdownFogSpeedManager 的通關 Panel")]
    public bool showStageClearPanelOnUnlock = true;
    [Tooltip("勾選後，傳送完成會先等指定秒數才跳出通關 Panel（讓玩家自由走動）")]
    public bool delayStageClearAfterTeleport = false;
    [Tooltip("傳送後延遲幾秒跳出通關 Panel")]
    public float stageClearDelaySeconds = 5f;
    [Tooltip("勾選後，解鎖時會先暫停倒數計時器（避免這 5 秒內時間到變失敗）")]
    public bool pauseTimerOnUnlock = true;

    [Header("互動設定（僅 PC 的 E 鍵與藍牙手把指定鍵）")]
    public float maxInteractDistance = 4.0f;
    public KeyCode gamepadOpenKey = KeyCode.JoystickButton1;

    [Header("視線提示 UI 設定")]
    [Tooltip("有鑰匙且視線對準門時顯示的 UI（例如：按 E 鍵開門）")]
    public CanvasGroup hasKeyPromptCanvasGroup;
    [Tooltip("沒鑰匙且視線對準門時顯示的 UI（例如：需要鑰匙才能開門）")]
    public CanvasGroup needKeyPromptCanvasGroup;
    [Tooltip("按下互動鍵但沒鑰匙時可額外顯示的短暫提示")]
    public CanvasGroup lockedMessageCanvasGroup;
    public float lockedMessageDuration = 1.5f;

    private Transform playerCamera;
    private Outline doorOutline;
    private bool isUnlocked = false;
    private bool hasStartedTeleport = false;
    private float lockedMessageTimer = 0f;
    private Quaternion closedRotation;
    private Quaternion targetRotation;

    void Start()
    {
        FindActiveCamera();

        if (doorPivot == null)
        {
            doorPivot = transform;
        }

        closedRotation = doorPivot.localRotation;
        targetRotation = closedRotation;

        doorOutline = GetComponentInChildren<Outline>(true);
        if (doorOutline == null)
        {
            doorOutline = gameObject.AddComponent<Outline>();
        }
        SetOutlineActive(false);

        InitializeCanvasGroup(hasKeyPromptCanvasGroup);
        InitializeCanvasGroup(needKeyPromptCanvasGroup);
        InitializeCanvasGroup(lockedMessageCanvasGroup);
    }

    void Update()
    {
        if (playerCamera == null || !playerCamera.gameObject.activeInHierarchy)
        {
            FindActiveCamera();
        }

        bool isHitThisFrame = false;

        if (!isUnlocked && playerCamera != null)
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

                        if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(gamepadOpenKey))
                        {
                            TryOpenDoor();
                        }
                    }
                }
            }
        }

        bool canShowGazePrompt = !isUnlocked && isHitThisFrame;
        bool hasKey = canShowGazePrompt && HasRequiredKey();

        SetOutlineActive(canShowGazePrompt);

        SetCanvasGroupVisible(hasKeyPromptCanvasGroup, canShowGazePrompt && hasKey);
        SetCanvasGroupVisible(needKeyPromptCanvasGroup, canShowGazePrompt && !hasKey);

        if (lockedMessageCanvasGroup != null && lockedMessageTimer > 0f)
        {
            lockedMessageTimer -= Time.deltaTime;
            bool showLocked = lockedMessageTimer > 0f && !isUnlocked;
            SetCanvasGroupVisible(lockedMessageCanvasGroup, showLocked);
        }

        if (isUnlocked)
        {
            doorPivot.localRotation = Quaternion.Slerp(doorPivot.localRotation, targetRotation, Time.deltaTime * openSpeed);
        }
    }

    private PlayerKeyState GetPlayerKeyState()
    {
        if (PlayerKeyState.Instance != null)
        {
            return PlayerKeyState.Instance;
        }

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            return playerObj.GetComponent<PlayerKeyState>();
        }

        return null;
    }

    private bool HasRequiredKey()
    {
        PlayerKeyState keyHolder = GetPlayerKeyState();
        return keyHolder != null && keyHolder.HasKey(requiredKeyId);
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

    private void SetOutlineActive(bool active)
    {
        if (doorOutline == null || doorOutline.gameObject == null) return;

        try
        {
            if (doorOutline.enabled != active)
            {
                doorOutline.enabled = active;
            }
        }
        catch (MissingReferenceException)
        {
            doorOutline = null;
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

    private IEnumerator TeleportPlayerRoutine()
    {
        if (hasStartedTeleport) yield break;
        hasStartedTeleport = true;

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

                Debug.Log($"[LockedDoor_Interactable] 已傳送玩家至 {teleportTarget.name} ({teleportTarget.position})");
            }
            else
            {
                Debug.LogWarning("[LockedDoor_Interactable] 找不到可傳送的玩家物件（請指定 Player Root To Teleport 或確認 Player Tag）。");
            }
        }
        else
        {
            Debug.LogWarning("[LockedDoor_Interactable] 已勾選 Teleport Player On Unlock，但未指定 Teleport Target！");
        }

        if (showStageClearPanelOnUnlock && delayStageClearAfterTeleport)
        {
            if (stageClearDelaySeconds > 0f)
            {
                yield return new WaitForSecondsRealtime(stageClearDelaySeconds);
            }
            TriggerStageClearPanel();
        }
    }

    private void TriggerStageClearPanel()
    {
        if (CountdownFogSpeedManager.Instance != null)
        {
            CountdownFogSpeedManager.Instance.ShowStageClearPanel();
        }
        else
        {
            Debug.LogWarning("找不到 CountdownFogSpeedManager.Instance！");
        }
    }

    private void TryOpenDoor()
    {
        PlayerKeyState keyHolder = GetPlayerKeyState();

        if (keyHolder != null && keyHolder.HasKey(requiredKeyId))
        {
            if (consumeKeyOnUnlock)
            {
                keyHolder.ConsumeKey(requiredKeyId);
            }

            isUnlocked = true;
            lockedMessageTimer = 0f;
            SetCanvasGroupVisible(hasKeyPromptCanvasGroup, false);
            SetCanvasGroupVisible(needKeyPromptCanvasGroup, false);
            SetCanvasGroupVisible(lockedMessageCanvasGroup, false);

            targetRotation = closedRotation * Quaternion.Euler(0f, openAngle, 0f);
            Debug.Log("鑰匙正確，門已開啟！");

            if (pauseTimerOnUnlock && CountdownFogSpeedManager.Instance != null)
            {
                CountdownFogSpeedManager.Instance.PauseTimer();
            }

            if (teleportPlayerOnUnlock)
            {
                StartCoroutine(TeleportPlayerRoutine());
            }

            if (showStageClearPanelOnUnlock && !(teleportPlayerOnUnlock && delayStageClearAfterTeleport))
            {
                Debug.Log("立即觸發通關 Panel");
                TriggerStageClearPanel();
            }
        }
        else
        {
            Debug.Log("尚未取得對應鑰匙（" + requiredKeyId + "），無法開門！");
            if (lockedMessageCanvasGroup != null)
            {
                lockedMessageTimer = lockedMessageDuration;
            }
        }
    }
}