using UnityEngine;

public class BGMManager : MonoBehaviour
{
    public static BGMManager Instance { get; private set; }

    [Header("BGM 歌曲設定")]
    public AudioClip bgmClip;
    [Range(0f, 1f)]
    public float bgmVolume = 0.35f;

    [Header("雨聲環境音設定")]
    public AudioClip rainClip;
    [Range(0f, 1f)]
    public float rainVolume = 0.25f;

    [Header("AudioSource（留空會自動建立）")]
    public AudioSource bgmSource;
    public AudioSource rainSource;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        // 初始化兩個獨立的 AudioSource
        bgmSource = SetupSource(bgmSource, bgmClip, bgmVolume);
        rainSource = SetupSource(rainSource, rainClip, rainVolume);
    }

    private AudioSource SetupSource(AudioSource source, AudioClip clip, float volume)
    {
        if (source == null)
        {
            source = gameObject.AddComponent<AudioSource>();
        }

        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 0f; 
        source.volume = volume;

        if (clip != null && source.clip != clip)
        {
            source.clip = clip;
        }

        if (source.clip != null && !source.isPlaying)
        {
            source.Play();
        }

        return source;
    }

    public void SetBGMVolume(float newVolume)
    {
        bgmVolume = Mathf.Clamp01(newVolume);
        if (bgmSource != null) bgmSource.volume = bgmVolume;
    }

    public void SetRainVolume(float newVolume)
    {
        rainVolume = Mathf.Clamp01(newVolume);
        if (rainSource != null) rainSource.volume = rainVolume;
    }

    public void ChangeBGM(AudioClip newClip, bool restartIfSame = false)
    {
        if (bgmSource == null || newClip == null) return;
        if (bgmSource.clip == newClip && !restartIfSame) return;

        bgmSource.clip = newClip;
        bgmSource.loop = true;
        bgmSource.Play();
    }
}