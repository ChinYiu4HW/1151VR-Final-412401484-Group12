using System.Collections.Generic;
using UnityEngine;

public class PlayerKeyState : MonoBehaviour
{
    public static PlayerKeyState Instance { get; private set; }

    [Header("目前擁有的鑰匙 ID")]
    [SerializeField] private List<string> ownedKeyIds = new List<string>();

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
        }
    }

    public bool HasKey(string keyId)
    {
        if (string.IsNullOrEmpty(keyId)) return false;
        return ownedKeyIds.Contains(keyId);
    }

    public void AddKey(string keyId)
    {
        if (string.IsNullOrEmpty(keyId)) return;

        if (!ownedKeyIds.Contains(keyId))
        {
            ownedKeyIds.Add(keyId);
            Debug.Log($"已取得鑰匙：{keyId}");
        }
    }

    public bool ConsumeKey(string keyId)
    {
        if (HasKey(keyId))
        {
            ownedKeyIds.Remove(keyId);
            Debug.Log($"已使用鑰匙：{keyId}");
            return true;
        }
        return false;
    }
}