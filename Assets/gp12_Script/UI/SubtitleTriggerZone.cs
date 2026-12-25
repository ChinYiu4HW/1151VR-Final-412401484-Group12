using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using TMPro;

public class SubtitleTriggerZone : MonoBehaviour
{
    public enum PlatformDisplayMode
    {
        AutoByXRSettings,
        ForcePC,
        ForceVR
    }

    [Header("PC / VR 顯示模式（避免兩邊同時跳出）")]
    [Tooltip("AutoByXRSettings：VR 裝置啟用時走 VR，否則走 PC；也可強制指定單一模式測試")]
    public PlatformDisplayMode platformDisplayMode = PlatformDisplayMode.AutoByXRSettings;

    [Header("觸發設定")]
    public bool triggerOnce = true;
    [Tooltip("勾選後使用下方多句台詞依序播放；不勾選則播放單句字幕")]
    public bool useMultiLineSequence = false;

    [Header("單句字幕內容")]
    [TextArea(2, 3)]
    public string singleText = "抽屜裡好像有東西閃了一下……";
    public float singleDuration = 3.0f;

    [Header("多句字幕內容（勾選 Use Multi Line Sequence 時使用）")]
    public List<SubtitleLine> sequenceLines = new List<SubtitleLine>();

    [Header("字幕播完後跳出任務目標與提示")]
    [Tooltip("勾選後，字幕播完會在畫面中央跳出任務目標與提示")]
    public bool showObjectiveAfterSubtitle = false;

    public string objectiveTitle = "找到房間的鑰匙";
    [TextArea(2, 4)]
    public string objectiveHint = "這個房間看起來最常使用的地方是書桌";

    [Tooltip("任務提示顯示幾秒後自動消失（0 或負數表示不自動消失）")]
    public float objectiveAutoHideDelay = 5.0f;

    [Header("PC 與 VR 分開綁定任務／提示文字元件")]
    public TMP_Text pcObjectiveText;
    public TMP_Text pcHintText;
    public TMP_Text vrObjectiveText;
    public TMP_Text vrHintText;

    [Header("選填：若也有用 ObjectiveUI 單例可一併呼叫")]
    public bool callObjectiveUISingleton = true;

    private bool hasTriggered = false;
    private Coroutine hideObjectiveCoroutine;

    private bool IsVRModeActive()
    {
        switch (platformDisplayMode)
        {
            case PlatformDisplayMode.ForceVR:
                return true;
            case PlatformDisplayMode.ForcePC:
                return false;
            default:
                return XRSettings.isDeviceActive;
        }
    }

    private void Start()
    {
        HideObjectiveAndHint(pcObjectiveText);
        HideObjectiveAndHint(pcHintText);
        HideObjectiveAndHint(vrObjectiveText);
        HideObjectiveAndHint(vrHintText);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (triggerOnce && hasTriggered) return;

        // 支援玩家主物件、子物件 Collider 或掛有 CharacterController 的玩家
        if (other.CompareTag("Player") ||
            other.transform.root.CompareTag("Player") ||
            other.GetComponentInParent<CharacterController>() != null)
        {
            hasTriggered = true;

            if (useMultiLineSequence && sequenceLines.Count > 0)
            {
                // 播完多句台詞後，透過 onComplete 回呼喚出任務目標與提示
                SubtitleUI.ShowSequence(sequenceLines, OnSubtitleFinished);
            }
            else
            {
                SubtitleUI.Show(singleText, singleDuration);
                if (showObjectiveAfterSubtitle)
                {
                    Invoke(nameof(OnSubtitleFinished), singleDuration);
                }
            }
        }
    }

    private void OnSubtitleFinished()
    {
        if (!showObjectiveAfterSubtitle) return;

        ApplyObjectiveAndHint();

        if (callObjectiveUISingleton && ObjectiveUI.Instance != null)
        {
            float duration = objectiveAutoHideDelay > 0f ? objectiveAutoHideDelay : 9999f;
            ObjectiveUI.Instance.ShowObjective(objectiveTitle, objectiveHint, duration);
        }
    }

    private void ApplyObjectiveAndHint()
    {
        bool useVR = IsVRModeActive();

        if (useVR)
        {
            SetObjectiveOrHint(vrObjectiveText, objectiveTitle, true);
            SetObjectiveOrHint(vrHintText, objectiveHint, true);
            HideObjectiveAndHint(pcObjectiveText);
            HideObjectiveAndHint(pcHintText);
        }
        else
        {
            SetObjectiveOrHint(pcObjectiveText, objectiveTitle, true);
            SetObjectiveOrHint(pcHintText, objectiveHint, true);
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
        HideObjectiveAndHint(pcHintText);
        HideObjectiveAndHint(vrObjectiveText);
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
}