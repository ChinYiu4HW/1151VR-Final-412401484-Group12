using System.Collections.Generic;
using UnityEngine;

public class SecretBook_Trigger : MonoBehaviour
{
    [Header("書櫃暗門 Animator 設定")]
    public Animator bookshelfAnimator;
    public string openStateName = "Bookshelf_Open";

    [Header("開門音效設定")]
    public AudioSource audioSource;
    public AudioClip openSoundClip;
    [Range(0f, 1f)]
    public float openSoundVolume = 1.0f;

    [Header("視線對準 UI 與外框設定")]
    public CanvasGroup uiPromptCanvasGroup;
    public float maxInteractDistance = 4.0f;
    public bool triggerOnce = true;

    [Header("開啟按鍵設定")]
    public KeyCode gamepadOpenKey = KeyCode.JoystickButton1;

    [Header("觸發機關後的字幕（選填）")]
    public bool showSubtitleOnActivate = false;
    public List<SubtitleLine> activateSubtitleLines = new List<SubtitleLine>();

    private Transform playerCamera;
    private Outline itemOutline;
    private bool hasActivated = false;

    void Start()
    {
        if (Camera.main != null)
        {
            playerCamera = Camera.main.transform;
        }

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null && bookshelfAnimator != null)
            {
                audioSource = bookshelfAnimator.GetComponent<AudioSource>();
            }
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
            }
        }
        audioSource.playOnAwake = false;

        itemOutline = GetComponent<Outline>();
        if (itemOutline == null)
        {
            itemOutline = gameObject.AddComponent<Outline>();
        }
        itemOutline.enabled = false;

        if (uiPromptCanvasGroup != null)
        {
            uiPromptCanvasGroup.alpha = 0f;
            uiPromptCanvasGroup.blocksRaycasts = false;
            uiPromptCanvasGroup.interactable = false;
        }
    }

    void Update()
    {
        if (triggerOnce && hasActivated)
        {
            if (itemOutline != null) itemOutline.enabled = false;
            if (uiPromptCanvasGroup != null)
            {
                uiPromptCanvasGroup.alpha = 0f;
                uiPromptCanvasGroup.blocksRaycasts = false;
            }
            return;
        }

        if (playerCamera == null && Camera.main != null)
        {
            playerCamera = Camera.main.transform;
        }
        if (playerCamera == null) return;

        bool hitSelf = false;
        float distance = Vector3.Distance(playerCamera.position, transform.position);

        if (distance <= maxInteractDistance)
        {
            Ray ray = new Ray(playerCamera.position, playerCamera.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, maxInteractDistance))
            {
                if (hit.transform == transform || hit.transform.IsChildOf(transform))
                {
                    hitSelf = true;

                    if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(gamepadOpenKey))
                    {
                        hasActivated = true;

                        PlayOpenSound();

                        if (bookshelfAnimator != null && !string.IsNullOrEmpty(openStateName))
                        {
                            bookshelfAnimator.Play(openStateName, 0, 0f);
                        }
                        if (showSubtitleOnActivate && activateSubtitleLines != null && activateSubtitleLines.Count > 0)
                        {
                            SubtitleUI.ShowSequence(activateSubtitleLines);
                        }
                    }
                }
            }
        }

        if (itemOutline != null) itemOutline.enabled = hitSelf;
        if (uiPromptCanvasGroup != null)
        {
            uiPromptCanvasGroup.alpha = hitSelf ? 1f : 0f;
            uiPromptCanvasGroup.blocksRaycasts = hitSelf;
        }
    }

    private void PlayOpenSound()
    {
        if (openSoundClip == null) return;

        if (audioSource != null)
        {
            audioSource.PlayOneShot(openSoundClip, openSoundVolume);
        }
        else
        {
            AudioSource.PlayClipAtPoint(openSoundClip, transform.position, openSoundVolume);
        }
    }
}