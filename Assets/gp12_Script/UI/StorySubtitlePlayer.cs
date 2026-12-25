using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class StorySubtitlePlayer : MonoBehaviour
{
    [Header("播放時機")]
    [Tooltip("勾選後，進入此場景時會自動延遲 startDelay 秒開始播放主線字幕")]
    public bool playOnStart = true;
    public float startDelay = 1.0f;
    public bool playOnlyOnce = true;

    [Header("主線台詞列表（依序播放）")]
    public List<SubtitleLine> storyLines = new List<SubtitleLine>()
    {
        new SubtitleLine { text = "這是哪裡……門好像被鎖住了。", duration = 3.0f, pauseAfter = 0.3f },
        new SubtitleLine { text = "先在房間裡找找看有沒有鑰匙吧。", duration = 3.5f, pauseAfter = 0f }
    };

    private bool hasPlayed = false;

    void Start()
    {
        if (playOnStart)
        {
            StartCoroutine(DelayedPlayRoutine());
        }
    }

    private IEnumerator DelayedPlayRoutine()
    {
        if (startDelay > 0f)
        {
            yield return new WaitForSeconds(startDelay);
        }
        PlayStory();
    }

    /// <summary>
    /// 外部事件（例如拿到鑰匙、打開第一扇門）也可呼叫此方法觸發下一段主線字幕
    /// </summary>
    public void PlayStory()
    {
        if (playOnlyOnce && hasPlayed) return;
        hasPlayed = true;

        SubtitleUI.ShowSequence(storyLines);
    }
}