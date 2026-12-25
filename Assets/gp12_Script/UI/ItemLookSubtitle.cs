using System.Collections.Generic;
using UnityEngine;

[AddComponentMenu("Subtitle/Item Look Subtitle")]
public class ItemLookSubtitle : MonoBehaviour
{
    [Header("視點偵測距離")]
    public float maxLookDistance = 3.5f;

    [Header("Outline 外框設定")]
    public bool enableOutline = true;
    [Tooltip("若子物件也有 MeshRenderer / Outline，勾選後會一併同步開關")]
    public bool includeChildrenOutline = true;

    [Header("字幕設定")]
    public bool enableSubtitle = true;
    [Tooltip("勾選則每次視線重新對到都會播；取消勾選則此道具只會在第一次看到時播一次")]
    public bool replayEachLook = false;
    [Tooltip("填入 1 句或多句字幕（每句可各自設定 duration 與 pauseAfter）")]
    public List<SubtitleLine> lookLines = new List<SubtitleLine>()
    {
        new SubtitleLine { text = "這是一個看起來很普通的物品……", duration = 2.5f, pauseAfter = 0.2f }
    };

    private Transform playerCamera;
    private readonly List<Outline> outlines = new List<Outline>();
    private bool wasHitLastFrame = false;
    private bool hasPlayedOnce = false;

    private void Awake()
    {
        CollectOutlines();
        SetOutlinesEnabled(false);
    }

    private void Start()
    {
        RefreshCamera();
    }

    private void Update()
    {
        if (playerCamera == null || !playerCamera.gameObject.activeInHierarchy)
        {
            RefreshCamera();
            if (playerCamera == null) return;
        }

        float distance = Vector3.Distance(playerCamera.position, transform.position);
        bool isHitThisFrame = false;

        if (distance <= maxLookDistance)
        {
            Ray ray = new Ray(playerCamera.position, playerCamera.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, maxLookDistance))
            {
                if (hit.transform == transform || hit.transform.IsChildOf(transform))
                {
                    isHitThisFrame = true;

                    if (!wasHitLastFrame)
                    {
                        TryTriggerSubtitle();
                    }
                }
            }
        }

        SetOutlinesEnabled(enableOutline && isHitThisFrame);
        wasHitLastFrame = isHitThisFrame;
    }

    private void CollectOutlines()
    {
        outlines.Clear();

        if (!enableOutline) return;

        Outline rootOutline = GetComponent<Outline>();
        if (rootOutline == null)
        {
            rootOutline = gameObject.AddComponent<Outline>();
        }
        outlines.Add(rootOutline);

        if (includeChildrenOutline)
        {
            MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>(true);
            foreach (MeshRenderer mr in renderers)
            {
                if (mr == null || mr.gameObject == gameObject) continue;
                Outline childOutline = mr.GetComponent<Outline>();
                if (childOutline == null)
                {
                    childOutline = mr.gameObject.AddComponent<Outline>();
                }
                if (!outlines.Contains(childOutline))
                {
                    outlines.Add(childOutline);
                }
            }
        }
    }

    private void SetOutlinesEnabled(bool enabled)
    {
        for (int i = outlines.Count - 1; i >= 0; i--)
        {
            Outline outline = outlines[i];
            if (outline == null)
            {
                outlines.RemoveAt(i);
                continue;
            }

            try
            {
                if (outline.enabled != enabled)
                {
                    outline.enabled = enabled;
                }
            }
            catch (MissingReferenceException)
            {
                outlines.RemoveAt(i);
            }
        }
    }

    private void RefreshCamera()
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
            if (cam != null && cam.gameObject.activeInHierarchy)
            {
                playerCamera = cam.transform;
            }
        }
    }

    private void TryTriggerSubtitle()
    {
        if (!enableSubtitle || lookLines == null || lookLines.Count == 0)
        {
            return;
        }

        if (!replayEachLook && hasPlayedOnce)
        {
            return;
        }

        hasPlayedOnce = true;
        SubtitleUI.ShowSequence(lookLines);
    }
}