using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;
using TMPro;

public class OpeningSkipController : MonoBehaviour
{
    [Header("影片與場景設定")]
    public VideoPlayer videoPlayer;
    public string nextSceneName = "level1";

    [Header("跳過時顯示的 Loading 畫面")]
    public GameObject loadingPanel;
    public TMP_Text loadingText;
    public string baseLoadingMessage = "Loading";
    public float dotInterval = 0.25f;

    [Header("手把按鍵設定")]
    public KeyCode[] gamepadConfirmKeys = new KeyCode[]
    {
        KeyCode.JoystickButton0,
        KeyCode.JoystickButton1
    };

    private bool isSkipping = false;

    void Start()
    {
        Debug.Log("Start 執行");

        if (loadingPanel != null)
        {
            loadingPanel.SetActive(false);
        }

        if (videoPlayer != null)
        {
            videoPlayer.loopPointReached += OnVideoFinished;
            if (!videoPlayer.isPlaying)
            {
                videoPlayer.Play();
            }
        }
    }

    void Update()
    {
        if (Input.anyKeyDown) Debug.Log("Any key pressed");
        if (isSkipping) return;

        // 鍵盤 E 鍵
        if (Input.GetKeyDown(KeyCode.E))
        {
            Debug.Log("E pressed!");
            SkipOpening();
            return;
        }

        // 手把確認鍵
        if (gamepadConfirmKeys != null)
        {
            for (int i = 0; i < gamepadConfirmKeys.Length; i++)
            {
                if (Input.GetKeyDown(gamepadConfirmKeys[i]))
                {
                    Debug.Log("Gamepad confirm pressed: " + gamepadConfirmKeys[i]);
                    SkipOpening();
                    return;
                }
            }
        }
    }

    private void OnVideoFinished(VideoPlayer vp)
    {
        SkipOpening();
    }

    public void SkipOpening()
    {
        if (isSkipping) return;
        isSkipping = true;

        Debug.Log("SkipOpening 已被呼叫，準備前往: " + nextSceneName);
        StartCoroutine(LoadNextSceneRoutine());
    }

    private IEnumerator LoadNextSceneRoutine()
    {
        if (loadingPanel != null)
        {
            loadingPanel.SetActive(true);
        }

        if (videoPlayer != null)
        {
            videoPlayer.loopPointReached -= OnVideoFinished;
            if (videoPlayer.isPlaying)
            {
                videoPlayer.Stop();
            }
        }

        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(nextSceneName);
        asyncLoad.allowSceneActivation = false;

        float dotTimer = 0f;
        int dotCount = 1;

        if (loadingText != null)
        {
            loadingText.text = baseLoadingMessage + ".";
        }

        while (asyncLoad.progress < 0.9f || dotCount < 3)
        {
            dotTimer += Time.unscaledDeltaTime;
            if (dotTimer >= dotInterval)
            {
                dotTimer = 0f;
                dotCount = (dotCount % 3) + 1;
                if (loadingText != null)
                {
                    loadingText.text = baseLoadingMessage + new string('.', dotCount);
                }
            }
            yield return null;
        }

        asyncLoad.allowSceneActivation = true;
    }

    void OnDestroy()
    {
        if (videoPlayer != null)
        {
            videoPlayer.loopPointReached -= OnVideoFinished;
        }
    }
}