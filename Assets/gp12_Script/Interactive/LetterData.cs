using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewLetter", menuName = "Inventory/Letter Data")]
public class LetterData : ScriptableObject
{
    [Header("基本資訊")]
    public string letterTitle;    

    [Header("自訂底圖")]
    public Sprite customBackground;

    [Header("單頁內容")]
    [TextArea(5, 10)]
    public string letterContent;

    [Header("多頁內容")]
    [TextArea(6, 15)]
    public List<string> pages = new List<string>();

    [Header("閱讀完按下關閉後的字幕")]
    [Tooltip("勾選則每次關掉這份信件/日記都播 / 取消勾選則整場只會在第一次關掉時播一次")]
    public bool replayCloseSubtitleEachTime = false;
    [Tooltip("玩家按下關閉鍵關掉此信件/日記時要播放的台詞")]
    public List<SubtitleLine> closeSubtitleLines = new List<SubtitleLine>();

    [Header("關閉後是否跳出任務與提示")]
    [Tooltip("勾選後，關掉此信件/日記時才會跳出下方任務與提示；取消勾選則不跳出")]
    public bool showObjectiveOnClose = false;
    [Tooltip("勾選則每次關掉都跳出；取消勾選則整場只會在第一次關掉時跳出一次")]
    public bool replayCloseObjectiveEachTime = false;
    [TextArea(2, 3)]
    public string closeObjectiveContent = "";
    [TextArea(2, 3)]
    public string closeHintContent = "";
    [Tooltip("任務提示跳出幾秒後自動消失（0 或負數表示不自動消失）")]
    public float closeObjectiveAutoHideDelay = 6f;

    public List<string> GetAllPages()
    {
        if (pages != null && pages.Count > 0)
        {
            return pages;
        }

        return new List<string> { letterContent };
    }
}