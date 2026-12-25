using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR;
using TMPro;

public class KeyPickupWatcherUI : MonoBehaviour
{
    public enum PlatformDisplayMode
    {
        AutoByXRSettings,
        ForcePC,
        ForceVR
    }

    [Header("要監聽的鑰匙設定")]
    [Tooltip("對應 PlayerKeyState 裡記錄的 keyId，例如 DoorKey_02")]
    public string targetKeyId = "DoorKey_02";
    [Tooltip("若需同時檢查多把鑰匙")]
    public List<string> additionalKeyIds = new List<string>();
    public bool requireAllKeys = false;
    public float checkInterval = 0.15f;
    public bool triggerOnce = true;

    [Header("PC / VR 顯示模式")]
    public PlatformDisplayMode platformDisplayMode = PlatformDisplayMode.AutoByXRSettings;

    [Header("任務文字更新 PC 與 VR 各一組")]
    public TMP_Text pcObjectiveText;
    public TMP_Text vrObjectiveText;
    [TextArea(1, 2)]
    public string objectiveContent = "找到大門的三把鑰匙2/3";

    [Header("成就彈窗 UI PC 與 VR 各一組")]
    public GameObject pcAchievementPanel;
    public CanvasGroup pcAchievementCanvasGroup;
    public TMP_Text pcAchievementTitleText;
    public TMP_Text pcAchievementDescText;

    public GameObject vrAchievementPanel;
    public CanvasGroup vrAchievementCanvasGroup;
    public TMP_Text vrAchievementTitleText;
    public TMP_Text vrAchievementDescText;

    [TextArea(1, 2)]
    public string achievementTitle = "成就 : 所有或一無所有";
    [TextArea(2, 4)]
    public string achievementDescription = "說明 : 賭徒的勝利，但你真的很敢，如果線索是紙條呢(笑)";
    public float achievementShowDuration = 5f;

    [Header("成功通關 Panel（PC 與 VR 各一組，選填）")]
    public bool enableClearPanelOnKeyDetected = true;
    [Tooltip("偵測到鑰匙後幾秒跳出成功通關 Panel")]
    public float clearPanelDelay = 3f;
    public bool useUnscaledDelayForClearPanel = false;
    public bool unlockCursorOnClear = true;

    public GameObject pcClearPanel;
    public CanvasGroup pcClearCanvasGroup;

    public GameObject vrClearPanel;
    public CanvasGroup vrClearCanvasGroup;

    public UnityEvent onClearPanelShown;

    [Header("偵測到鑰匙後的附加動作（選填）")]
    public GameObject[] objectsToDisableOnDetected;
    public UnityEvent onKeyDetected;

    private VRPCController cachedVrPcController;
    private float checkTimer = 0f;
    private bool hasTriggered = false;

    private void Start()
    {
        SetPanelVisible(pcAchievementPanel, pcAchievementCanvasGroup, false, false);
        SetPanelVisible(vrAchievementPanel, vrAchievementCanvasGroup, false, false);

        SetPanelVisible(pcClearPanel, pcClearCanvasGroup, false, false);
        SetPanelVisible(vrClearPanel, vrClearCanvasGroup, false, false);
    }

    private void Update()
    {
        if (triggerOnce && hasTriggered) return;

        checkTimer += Time.unscaledDeltaTime;
        if (checkTimer < checkInterval) return;
        checkTimer = 0f;

        if (HasTargetKeysInInventory())
        {
            TriggerForCurrentPlatform();
        }
    }

    public void ForceCheckNow()
    {
        if (triggerOnce && hasTriggered) return;
        if (HasTargetKeysInInventory())
        {
            TriggerForCurrentPlatform();
        }
    }

    private bool HasTargetKeysInInventory()
    {
        PlayerKeyState keyHolder = ResolveKeyState();
        if (keyHolder == null) return false;

        List<string> keysToCheck = new List<string>();
        if (!string.IsNullOrEmpty(targetKeyId))
        {
            keysToCheck.Add(targetKeyId);
        }
        if (additionalKeyIds != null)
        {
            foreach (string id in additionalKeyIds)
            {
                if (!string.IsNullOrEmpty(id) && !keysToCheck.Contains(id))
                {
                    keysToCheck.Add(id);
                }
            }
        }

        if (keysToCheck.Count == 0) return false;

        if (requireAllKeys)
        {
            foreach (string id in keysToCheck)
            {
                if (!keyHolder.HasKey(id)) return false;
            }
            return true;
        }

        foreach (string id in keysToCheck)
        {
            if (keyHolder.HasKey(id)) return true;
        }
        return false;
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

    private void TriggerForCurrentPlatform()
    {
        hasTriggered = true;

        if (objectsToDisableOnDetected != null)
        {
            foreach (GameObject obj in objectsToDisableOnDetected)
            {
                if (obj != null) obj.SetActive(false);
            }
        }

        bool useVR = IsVRModeActive();

        TMP_Text targetObjective = useVR ? vrObjectiveText : pcObjectiveText;
        if (targetObjective != null && !string.IsNullOrEmpty(objectiveContent))
        {
            targetObjective.text = objectiveContent;
            targetObjective.gameObject.SetActive(true);
        }

        RunnerPayload payload = new RunnerPayload
        {
            isVR = useVR,
            activeAchPanel = useVR ? vrAchievementPanel : pcAchievementPanel,
            activeAchCg = useVR ? vrAchievementCanvasGroup : pcAchievementCanvasGroup,
            otherAchPanel = useVR ? pcAchievementPanel : vrAchievementPanel,
            otherAchCg = useVR ? pcAchievementCanvasGroup : vrAchievementCanvasGroup,
            titleText = useVR ? vrAchievementTitleText : pcAchievementTitleText,
            descText = useVR ? vrAchievementDescText : pcAchievementDescText,
            achievementTitle = achievementTitle,
            achievementDescription = achievementDescription,
            achDuration = achievementShowDuration,
            enableClearPanel = enableClearPanelOnKeyDetected,
            clearDelay = clearPanelDelay,
            useUnscaledClearDelay = useUnscaledDelayForClearPanel,
            unlockCursor = unlockCursorOnClear,
            activeClearPanel = useVR ? vrClearPanel : pcClearPanel,
            activeClearCg = useVR ? vrClearCanvasGroup : pcClearCanvasGroup,
            otherClearPanel = useVR ? pcClearPanel : vrClearPanel,
            otherClearCg = useVR ? pcClearCanvasGroup : vrClearCanvasGroup,
            onClearShown = onClearPanelShown
        };

        GameObject runnerObj = new GameObject("KeyPickupWatcherRunner");
        DontDestroyOnLoad(runnerObj);
        KeyPickupWatcherRunner runner = runnerObj.AddComponent<KeyPickupWatcherRunner>();
        runner.Show(payload);

        onKeyDetected?.Invoke();
    }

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

    private static void SetPanelVisible(GameObject panel, CanvasGroup cg, bool visible, bool interactive)
    {
        if (panel != null)
        {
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
                if (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay && Camera.main != null)
                {
                    parentCanvas.worldCamera = Camera.main;
                }
            }

            panel.SetActive(visible);
        }

        if (cg != null)
        {
            cg.alpha = visible ? 1f : 0f;
            cg.interactable = visible && interactive;
            cg.blocksRaycasts = visible && interactive;
        }
    }

    private struct RunnerPayload
    {
        public bool isVR;
        public GameObject activeAchPanel;
        public CanvasGroup activeAchCg;
        public GameObject otherAchPanel;
        public CanvasGroup otherAchCg;
        public TMP_Text titleText;
        public TMP_Text descText;
        public string achievementTitle;
        public string achievementDescription;
        public float achDuration;
        public bool enableClearPanel;
        public float clearDelay;
        public bool useUnscaledClearDelay;
        public bool unlockCursor;
        public GameObject activeClearPanel;
        public CanvasGroup activeClearCg;
        public GameObject otherClearPanel;
        public CanvasGroup otherClearCg;
        public UnityEvent onClearShown;
    }

    private sealed class KeyPickupWatcherRunner : MonoBehaviour
    {
        private bool achievementDone = false;
        private bool clearDone = false;

        public void Show(RunnerPayload data)
        {
            SetPanelVisible(data.otherAchPanel, data.otherAchCg, false, false);
            SetPanelVisible(data.otherClearPanel, data.otherClearCg, false, false);

            if (data.titleText != null) data.titleText.text = data.achievementTitle;
            if (data.descText != null) data.descText.text = data.achievementDescription;

            SetPanelVisible(data.activeAchPanel, data.activeAchCg, true, false);

            if (data.achDuration > 0f)
            {
                StartCoroutine(HideAchievementAfterDelay(data.activeAchPanel, data.activeAchCg, data.achDuration));
            }
            else
            {
                achievementDone = true;
            }

            if (data.enableClearPanel && data.activeClearPanel != null)
            {
                StartCoroutine(ShowClearPanelAfterDelay(data));
            }
            else
            {
                clearDone = true;
            }

            TryDestroySelf();
        }

        private IEnumerator HideAchievementAfterDelay(GameObject panel, CanvasGroup cg, float delay)
        {
            yield return new WaitForSeconds(delay);
            SetPanelVisible(panel, cg, false, false);
            achievementDone = true;
            TryDestroySelf();
        }

        private IEnumerator ShowClearPanelAfterDelay(RunnerPayload data)
        {
            if (data.clearDelay > 0f)
            {
                if (data.useUnscaledClearDelay)
                    yield return new WaitForSecondsRealtime(data.clearDelay);
                else
                    yield return new WaitForSeconds(data.clearDelay);
            }

            SetPanelVisible(data.activeClearPanel, data.activeClearCg, true, true);

            if (data.unlockCursor && !data.isVR)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            data.onClearShown?.Invoke();
            clearDone = true;
            TryDestroySelf();
        }

        private void TryDestroySelf()
        {
            if (achievementDone && clearDone)
            {
                Destroy(gameObject);
            }
        }
    }
}