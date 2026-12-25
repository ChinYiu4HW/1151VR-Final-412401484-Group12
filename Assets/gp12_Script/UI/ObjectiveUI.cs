using System.Collections;
using UnityEngine;
using TMPro;

public class ObjectiveUI : MonoBehaviour
{
    public static ObjectiveUI Instance { get; private set; }

    [Header("雙模式控制器")]
    public VRPCController vrpcController;

    [Header("PC 中央任務面板")]
    public CanvasGroup pcObjectiveGroup;
    public TMP_Text pcObjectiveTitleText; // 任務目標
    public TMP_Text pcHintBodyText;       // 提示內容

    [Header("VR 中央任務面板 (放在 VR_Subtitle_Canvas 內)")]
    public CanvasGroup vrObjectiveGroup;
    public TMP_Text vrObjectiveTitleText; // 任務目標
    public TMP_Text vrHintBodyText;       // 提示內容

    [Header("淡入淡出設定")]
    public float fadeDuration = 0.25f;

    private Coroutine displayRoutine;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        HideImmediate();
    }

    private void Start()
    {
        if (vrpcController == null)
            vrpcController = FindObjectOfType<VRPCController>();
    }

    /// <summary>
    /// 在畫面中央顯示任務目標與提示
    /// </summary>
    /// <param name="objective">任務目標文字，例如：找到房間的鑰匙</param>
    /// <param name="hint">提示文字，例如：這個房間看起來最常使用的地方是書桌</param>
    /// <param name="duration">顯示秒數（若設為 0 或負數則持續顯示直到呼叫 HideObjective）</param>
    public void ShowObjective(string objective, string hint, float duration = 4.5f)
    {
        if (displayRoutine != null)
            StopCoroutine(displayRoutine);

        bool isVR = vrpcController != null && vrpcController.isVRMode;

        string titleFormatted = $"任務目標：{objective}";
        string hintFormatted = $"提示：{hint}";

        if (pcObjectiveTitleText != null) pcObjectiveTitleText.text = titleFormatted;
        if (pcHintBodyText != null) pcHintBodyText.text = hintFormatted;

        if (vrObjectiveTitleText != null) vrObjectiveTitleText.text = titleFormatted;
        if (vrHintBodyText != null) vrHintBodyText.text = hintFormatted;

        displayRoutine = StartCoroutine(ShowRoutine(isVR, duration));
    }

    public void HideObjective()
    {
        if (displayRoutine != null)
            StopCoroutine(displayRoutine);

        StartCoroutine(FadeOutBoth());
    }

    private IEnumerator ShowRoutine(bool isVR, float duration)
    {
        CanvasGroup activeGroup = isVR ? vrObjectiveGroup : pcObjectiveGroup;
        CanvasGroup inactiveGroup = isVR ? pcObjectiveGroup : vrObjectiveGroup;

        if (inactiveGroup != null)
        {
            inactiveGroup.alpha = 0f;
            inactiveGroup.blocksRaycasts = false;
        }

        if (activeGroup != null)
        {
            yield return FadeCanvasGroup(activeGroup, activeGroup.alpha, 1f, fadeDuration);

            if (duration > 0f)
            {
                yield return new WaitForSeconds(duration);
                yield return FadeCanvasGroup(activeGroup, 1f, 0f, fadeDuration);
            }
        }
    }

    private IEnumerator FadeOutBoth()
    {
        if (pcObjectiveGroup != null && pcObjectiveGroup.alpha > 0f)
            yield return FadeCanvasGroup(pcObjectiveGroup, pcObjectiveGroup.alpha, 0f, fadeDuration);
        if (vrObjectiveGroup != null && vrObjectiveGroup.alpha > 0f)
            yield return FadeCanvasGroup(vrObjectiveGroup, vrObjectiveGroup.alpha, 0f, fadeDuration);
    }

    private IEnumerator FadeCanvasGroup(CanvasGroup group, float from, float to, float time)
    {
        float elapsed = 0f;
        while (elapsed < time)
        {
            elapsed += Time.deltaTime;
            group.alpha = Mathf.Lerp(from, to, elapsed / time);
            yield return null;
        }
        group.alpha = to;
    }

    private void HideImmediate()
    {
        if (pcObjectiveGroup != null) pcObjectiveGroup.alpha = 0f;
        if (vrObjectiveGroup != null) vrObjectiveGroup.alpha = 0f;
    }
}