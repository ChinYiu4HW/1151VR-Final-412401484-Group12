using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class MatchPickup : MonoBehaviour
{
    [Header("互動設定")]
    public float maxInteractDistance = 4.0f;
    public KeyCode pcPickupKey = KeyCode.E;
    public KeyCode gamepadPickupKey = KeyCode.JoystickButton0;

    [Header("視線對準 UI 與外框")]
    public CanvasGroup pcPromptCanvasGroup;
    public CanvasGroup vrPromptCanvasGroup;
    public bool enableOutline = true;

    [Header("拾取時播放的字幕")]
    public bool showSubtitleOnPickup = false;
    public List<SubtitleLine> pickupSubtitleLines = new List<SubtitleLine>();

    [Header("拾取後觸發事件")]
    public UnityEvent onPickedUp;

    public static bool HasMatches { get; private set; } = false;

    private Transform playerCamera;
    private Outline itemOutline;
    private bool isPickedUp = false;

    private void Awake()
    {
        HasMatches = false;
    }

    private void Start()
    {
        FindActiveCamera();

        itemOutline = GetComponentInChildren<Outline>(true);
        if (itemOutline == null && enableOutline)
        {
            itemOutline = gameObject.AddComponent<Outline>();
        }
        SetOutlineActive(false);

        SetCanvasGroupVisible(pcPromptCanvasGroup, false);
        SetCanvasGroupVisible(vrPromptCanvasGroup, false);
    }

    private void Update()
    {
        if (isPickedUp) return;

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

                    if (Input.GetKeyDown(pcPickupKey) || Input.GetKeyDown(gamepadPickupKey))
                    {
                        Pickup();
                        return;
                    }
                }
            }
        }

        SetOutlineActive(enableOutline && isHit);
        SetCanvasGroupVisible(pcPromptCanvasGroup, isHit);
        SetCanvasGroupVisible(vrPromptCanvasGroup, isHit);
    }

    private void Pickup()
    {
        isPickedUp = true;
        HasMatches = true;

        onPickedUp?.Invoke();

        SetOutlineActive(false);
        SetCanvasGroupVisible(pcPromptCanvasGroup, false);
        SetCanvasGroupVisible(vrPromptCanvasGroup, false);

        if (showSubtitleOnPickup && pickupSubtitleLines != null && pickupSubtitleLines.Count > 0)
        {
            SubtitleUI.ShowSequence(pickupSubtitleLines);
        }

        gameObject.SetActive(false);
    }

    private void SetOutlineActive(bool active)
    {
        if (itemOutline != null && itemOutline.enabled != active)
        {
            itemOutline.enabled = active;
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