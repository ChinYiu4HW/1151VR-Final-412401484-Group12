using UnityEngine;

public class PCGazePointer : MonoBehaviour
{
    [Header("視線偵測設定")]
    public float rayDistance = 20.0f; 
    private GameObject currentHoveredObject;

    void Update()
    {
        // Raycast
        Ray ray = new Ray(transform.position, transform.forward);
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, rayDistance))
        {
            GameObject hitObject = hit.transform.gameObject;

            // 如果看著新物件
            if (currentHoveredObject != hitObject)
            {
                // 先離開舊物件
                ClearCurrentHover();

                // 進入新物件，發送 OnPointerEnter 訊息
                currentHoveredObject = hitObject;
                currentHoveredObject.SendMessage("OnPointerEnter", SendMessageOptions.DontRequireReceiver);
            }

            // 觸發互動
            if (Input.GetKeyDown(KeyCode.E) ||
                Input.GetMouseButtonDown(0) ||
                Input.GetButtonDown("Fire1") ||
                Input.GetKeyDown(KeyCode.JoystickButton0) ||
                Input.GetKeyDown(KeyCode.JoystickButton1))
            {
                currentHoveredObject.SendMessage("OnPointerClick", SendMessageOptions.DontRequireReceiver);
            }
        }
        else
        {
            // 沒看任何物件時清空
            ClearCurrentHover();
        }
    }

    void ClearCurrentHover()
    {
        if (currentHoveredObject != null)
        {
            // 發送 OnPointerExit 訊息
            currentHoveredObject.SendMessage("OnPointerExit", SendMessageOptions.DontRequireReceiver);
            currentHoveredObject = null;
        }
    }
}