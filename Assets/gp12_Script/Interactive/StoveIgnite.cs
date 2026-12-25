using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class StoveIgnite : MonoBehaviour
{
    [Header("火焰物件（點燃時顯示，燒完後自動關閉）")]
    public GameObject[] fireObjectsToShow;
    [Tooltip("火燃燒幾秒後熄滅（建議配合燃燒字幕總時長）")]
    public float burnDuration = 12f;

    [Header("燒完後的灰燼亮光 VFX 與鑰匙")]
    public GameObject[] ashGlowVfxObjects;
    [Tooltip("閃令令特效亮起幾秒後停止（0 或負數表示一直亮著不自動停）")]
    public float ashGlowDuration = 5f;
    [Tooltip("勾選：時間到直接 SetActive(false)；取消：只停止發射，讓粒子自然散掉")]
    public bool disableAshVfxWhenDone = true;

    [Tooltip("平時隱藏的鑰匙物件；燒完後會顯示並可掉落")]
    public GameObject keyObjectToReveal;
    public bool dropKeyWithPhysics = true;
    public float keyDropImpulse = 0.6f;

    [Header("互動設定")]
    public float maxInteractDistance = 4.0f;
    public KeyCode pcIgniteKey = KeyCode.E;
    public KeyCode gamepadIgniteKey = KeyCode.JoystickButton0;
    public bool hideFireOnStart = true;
    public bool hideAshAndKeyOnStart = true;

    [Header("視線對準 UI（選填）")]
    public CanvasGroup pcPromptCanvasGroup;
    public CanvasGroup vrPromptCanvasGroup;

    [Header("字幕提示（選填）")]
    public List<SubtitleLine> needMatchSubtitleLines = new List<SubtitleLine>()
    {
        new SubtitleLine { text = "需要火柴才能點燃這個爐子。", duration = 2.5f, pauseAfter = 0.2f }
    };
    public List<SubtitleLine> ignitedSubtitleLines = new List<SubtitleLine>();
    public List<SubtitleLine> burnedOutSubtitleLines = new List<SubtitleLine>()
    {
        new SubtitleLine { text = "阿……灰燼裡好像有一點亮光。", duration = 3.0f, pauseAfter = 0.2f }
    };

    [Header("事件回呼（選填：例如更新任務、跳成就）")]
    public UnityEvent onIgnited;
    public UnityEvent onBurnFinished;
    public UnityEvent onAshGlowEnded;

    private Transform playerCamera;
    private bool hasMatches = false;
    private bool isIgnited = false;
    private bool isBurning = false;
    private Coroutine burnRoutine;
    private Coroutine ashGlowRoutine;

    private void Start()
    {
        FindActiveCamera();

        if (hideFireOnStart)
        {
            SetObjectsActive(fireObjectsToShow, false);
        }

        if (hideAshAndKeyOnStart)
        {
            SetObjectsActive(ashGlowVfxObjects, false);
            if (keyObjectToReveal != null)
            {
                keyObjectToReveal.SetActive(false);
            }
        }

        SetCanvasGroupVisible(pcPromptCanvasGroup, false);
        SetCanvasGroupVisible(vrPromptCanvasGroup, false);
    }

    public void GiveMatches()
    {
        hasMatches = true;
    }

    
    public void StopAshGlowNow()
    {
        if (ashGlowRoutine != null)
        {
            StopCoroutine(ashGlowRoutine);
            ashGlowRoutine = null;
        }
        StopAshGlowObjects();
    }

    private void Update()
    {
        if (isIgnited || isBurning) return;

        if (playerCamera == null || !playerCamera.gameObject.activeInHierarchy)
        {
            FindActiveCamera();
            if (playerCamera == null) return;
        }

        bool isHit = false;
        float distance = Vector3.Distance(playerCamera.position, transform.position);
        if (distance <= maxInteractDistance)
        {
            Ray ray = new Ray(playerCamera.position, playerCamera.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, maxInteractDistance + 0.5f))
            {
                if (hit.transform == transform || hit.transform.IsChildOf(transform))
                {
                    isHit = true;

                    if (Input.GetKeyDown(pcIgniteKey) || Input.GetKeyDown(gamepadIgniteKey))
                    {
                        TryIgnite();
                        return;
                    }
                }
            }
        }

        bool canShowPrompt = isHit && (hasMatches || MatchPickup.HasMatches);
        SetCanvasGroupVisible(pcPromptCanvasGroup, canShowPrompt);
        SetCanvasGroupVisible(vrPromptCanvasGroup, canShowPrompt);
    }

    private void TryIgnite()
    {
        if (!hasMatches && !MatchPickup.HasMatches)
        {
            if (needMatchSubtitleLines != null && needMatchSubtitleLines.Count > 0)
            {
                SubtitleUI.ShowSequence(needMatchSubtitleLines);
            }
            return;
        }

        isIgnited = true;
        isBurning = true;

        SetCanvasGroupVisible(pcPromptCanvasGroup, false);
        SetCanvasGroupVisible(vrPromptCanvasGroup, false);

        SetObjectsActive(fireObjectsToShow, true);
        RestartParticleSystems(fireObjectsToShow);

        if (ignitedSubtitleLines != null && ignitedSubtitleLines.Count > 0)
        {
            SubtitleUI.ShowSequence(ignitedSubtitleLines);
        }

        onIgnited?.Invoke();

        if (burnRoutine != null)
        {
            StopCoroutine(burnRoutine);
        }
        burnRoutine = StartCoroutine(BurnAndRevealRoutine());
    }

    private IEnumerator BurnAndRevealRoutine()
    {
        if (burnDuration > 0f)
        {
            yield return new WaitForSeconds(burnDuration);
        }

        // 熄滅火焰
        SetObjectsActive(fireObjectsToShow, false);

        // 亮起灰燼 VFX
        SetObjectsActive(ashGlowVfxObjects, true);
        RestartParticleSystems(ashGlowVfxObjects);

        // 顯示並掉落鑰匙
        if (keyObjectToReveal != null)
        {
            keyObjectToReveal.SetActive(true);
            if (dropKeyWithPhysics)
            {
                Rigidbody rb = keyObjectToReveal.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.isKinematic = false;
                    rb.WakeUp();
                    if (keyDropImpulse > 0f)
                    {
                        Vector3 randomDir = new Vector3(
                            Random.Range(-0.3f, 0.3f),
                            0.4f,
                            Random.Range(-0.3f, 0.3f)
                        ).normalized;
                        rb.AddForce(randomDir * keyDropImpulse, ForceMode.Impulse);
                    }
                }
            }
        }

        // 播放燒完後提示字幕與事件
        if (burnedOutSubtitleLines != null && burnedOutSubtitleLines.Count > 0)
        {
            SubtitleUI.ShowSequence(burnedOutSubtitleLines);
        }

        isBurning = false;
        burnRoutine = null;
        onBurnFinished?.Invoke();

        // 閃令令特效播完指定秒數後停止
        if (ashGlowDuration > 0f)
        {
            if (ashGlowRoutine != null)
            {
                StopCoroutine(ashGlowRoutine);
            }
            ashGlowRoutine = StartCoroutine(StopAshGlowAfterDelay(ashGlowDuration));
        }
    }

    private IEnumerator StopAshGlowAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        StopAshGlowObjects();
        ashGlowRoutine = null;
        onAshGlowEnded?.Invoke();
    }

    private void StopAshGlowObjects()
    {
        if (ashGlowVfxObjects == null) return;

        foreach (GameObject obj in ashGlowVfxObjects)
        {
            if (obj == null) continue;

            if (disableAshVfxWhenDone)
            {
                obj.SetActive(false);
            }
            else
            {
                ParticleSystem[] systems = obj.GetComponentsInChildren<ParticleSystem>(true);
                foreach (ParticleSystem ps in systems)
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }
    }

    private void RestartParticleSystems(GameObject[] targets)
    {
        if (targets == null) return;
        foreach (GameObject obj in targets)
        {
            if (obj == null) continue;
            ParticleSystem[] systems = obj.GetComponentsInChildren<ParticleSystem>(true);
            foreach (ParticleSystem ps in systems)
            {
                ps.Clear();
                ps.Play();
            }
        }
    }

    private void SetObjectsActive(GameObject[] targets, bool active)
    {
        if (targets == null) return;
        foreach (GameObject obj in targets)
        {
            if (obj != null)
            {
                obj.SetActive(active);
            }
        }
    }

    private void SetCanvasGroupVisible(CanvasGroup group, bool visible)
    {
        if (group == null) return;
        if (visible && !group.gameObject.activeSelf)
        {
            group.gameObject.SetActive(true);
        }
        group.alpha = visible ? 1f : 0f;
        group.interactable = false;
        group.blocksRaycasts = visible;
    }

    private void FindActiveCamera()
    {
        if (Camera.main != null && Camera.main.gameObject.activeInHierarchy)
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
}