using UnityEngine;
using TMPro;

public class SimpleEndingTrigger : MonoBehaviour
{
    [Header("結局面板設定")]
    public GameObject secretEndingPanel;
    [Tooltip("若要沿用原本的通關面板，也可拖入這裡")]
    public GameObject stageClearPanel;
    public float delaySeconds = 3f;
    public bool unlockCursor = true;

    [Header("CanvasGroup 還原設定")]
    [Tooltip("面板開啟時自動將 CanvasGroup 設為顯示且可互動")]
    public bool restoreCanvasGroup = true;
    [Tooltip("若面板上方還有父層 CanvasGroup（例如 alpha 設為 0），一併還原")]
    public bool restoreParentCanvasGroups = true;

    [Header("覆蓋 StageClearPanel 文字（SECRET ENDING）")]
    public bool overrideStageClearText = true;
    public TMP_Text stageClearTitleText;
    [TextArea(1, 3)]
    public string secretEndingTitle = "SECRET ENDING｜遲來的解藥";

    public TMP_Text stageClearBodyText;
    [TextArea(3, 8)]
    public string secretEndingBody = "地窖裡的病歷寫明了起點，泛黃的報紙記錄著 1910 年「606 號」新藥的問世，而角落那具緊握著藥瓶的骸骨，則是這場悲劇唯一的句點。" +
        "他曾想活下去，卻在放血與水銀的摧殘下漸漸失去了記憶與理智，最後選擇把自己反鎖在黑暗裡。風暴早就停了，但有些人終究沒能等到天亮。";

    private bool triggered = false;

    public void TriggerEnding() // 可給 UI 按鈕或互動事件呼叫
    {
        if (triggered) return;
        triggered = true;

        if (CountdownFogSpeedManager.Instance != null)
            CountdownFogSpeedManager.Instance.PauseTimer();

        Invoke(nameof(ShowPanel), delaySeconds);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
            TriggerEnding();
    }

    private void ShowPanel()
    {
        if (overrideStageClearText)
        {
            if (stageClearTitleText != null)
                stageClearTitleText.text = secretEndingTitle;

            if (stageClearBodyText != null)
                stageClearBodyText.text = secretEndingBody;
        }

        ActivatePanel(stageClearPanel);
        ActivatePanel(secretEndingPanel);

        if (unlockCursor)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void ActivatePanel(GameObject panel)
    {
        if (panel == null) return;

        panel.SetActive(true);

        if (!restoreCanvasGroup) return;

        CanvasGroup group = panel.GetComponent<CanvasGroup>();
        if (group != null)
        {
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
        }

        if (restoreParentCanvasGroups)
        {
            CanvasGroup[] parentGroups = panel.GetComponentsInParent<CanvasGroup>(true);
            for (int i = 0; i < parentGroups.Length; i++)
            {
                if (parentGroups[i] == null) continue;
                parentGroups[i].alpha = 1f;
                parentGroups[i].interactable = true;
                parentGroups[i].blocksRaycasts = true;
            }
        }
    }
}