using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;
using TMPro;

public class StartMenuController : MonoBehaviour
{
    [Header("選單設定")]
    public GameObject[] underlines;  
    private int currentIndex = 0;

    [Header("影片與 Loading 畫面設定")]
    public VideoPlayer videoPlayer;
    public GameObject videoContainer;    
    public GameObject loadingPanel;
    public TMP_Text loadingText;

    [Header("點點動畫設定")]
    public string baseLoadingMessage = "Loading";
    public float dotInterval = 0.25f;
    public float minLoadingTime = 1.0f; 

    private bool isStartingGame = false;

    void Start()
    {
        if (loadingPanel != null)
        {
            loadingPanel.SetActive(false);
        }
        UpdateMenuSelection();
    }

    void Update()
    {
        if (isStartingGame) return;

        // 防止 underlines 為空時除以 0 報錯
        int optionCount = (underlines != null && underlines.Length > 0) ? underlines.Length : 2;

        // 向下切換
        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
        {
            currentIndex = (currentIndex + 1) % optionCount;
            UpdateMenuSelection();
        }
        // 向上切換
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
        {
            currentIndex = (currentIndex - 1 + optionCount) % optionCount;
            UpdateMenuSelection();
        }

        // 確定執行
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.JoystickButton0))
        {
            ExecuteCurrentOption();
        }
    }

    void UpdateMenuSelection()
    {
        if (underlines == null) return;
        for (int i = 0; i < underlines.Length; i++)
        {
            if (underlines[i] != null)
            {
                underlines[i].SetActive(i == currentIndex);
            }
        }
    }

    public void ExecuteCurrentOption()
    {
        if (isStartingGame) return;

        if (currentIndex == 0)
        {
            TriggerGameStart();
        }
        else if (currentIndex == 1)
        {
            QuitGame();
        }
    }

    // 開始遊戲
    public void TriggerGameStart()
    {
        if (isStartingGame) return;
        isStartingGame = true;

        StartCoroutine(LoadLevel1Routine());
    }

    private IEnumerator LoadLevel1Routine()
    {
        // LoadingPanel
        if (loadingPanel != null)
        {
            loadingPanel.SetActive(true);
        }

        // 停掉影片並關掉 Quad
        if (videoPlayer != null && videoPlayer.isPlaying)
        {
            videoPlayer.Stop();
        }
        if (videoContainer != null)
        {
            videoContainer.SetActive(false);
        }

        // 開始背景非同步載入，並先卡住不讓它瞬間切走
        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync("level1");
        asyncLoad.allowSceneActivation = false;

        float elapsed = 0f;
        float dotTimer = 0f;
        int dotCount = 1;

        if (loadingText != null)
        {
            loadingText.text = baseLoadingMessage + ".";
        }

        // 等背景載入達到 0.9 且至少播滿 minLoadingTime
        while (asyncLoad.progress < 0.9f || elapsed < minLoadingTime)
        {
            elapsed += Time.unscaledDeltaTime;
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

        // 進入 level1
        asyncLoad.allowSceneActivation = true;
    }

    // 離開遊戲
    public void QuitGame()
    {
        Debug.Log("Game is exiting...");

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}