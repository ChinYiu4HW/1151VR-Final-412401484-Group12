using UnityEngine;

public class VRPCController : MonoBehaviour
{
    [Header("模式切換")]
    public bool isVRMode = false; // PC版 VR 版切換用

    [Header("移動與視角設定")]
    public float moveSpeed = 3.0f;
    public float mouseSensitivity = 2.0f;
    public float gravity = -20f;

    private float rotationX = 0f;
    private float rotationY = 0f;
    private CharacterController characterController;
    private float verticalVelocity = 0f;
    private bool inputLocked = false;

    [Header("身高與蹲下設定")]
    public float normalHeight = 1.8f;
    public float crouchHeight = 1.0f;
    public float transitionSpeed = 10f;

    public bool IsInputLocked => inputLocked;

    public void SetInputLocked(bool locked)
    {
        inputLocked = locked;
    }

    void Start()
    {
        characterController = GetComponent<CharacterController>();
        if (characterController == null)
        {
            characterController = gameObject.AddComponent<CharacterController>();
            characterController.radius = 0.2f;
            characterController.height = 1.8f;
        }

        Vector3 currentRotation = transform.localEulerAngles;
        rotationX = currentRotation.y;
        rotationY = currentRotation.x;
    }

    void Update()
    {
        float targetHeight = normalHeight;
        if (!inputLocked && Input.GetKey(KeyCode.LeftControl))
        {
            targetHeight = crouchHeight;
        }

        characterController.height = Mathf.Lerp(characterController.height, targetHeight, Time.deltaTime * transitionSpeed);

      
        // 模擬 VR 頭部轉動 (只會在PC版打開時啟用)
    
        if (!isVRMode && !inputLocked)
        {
            if (Input.GetMouseButton(0))
            {
                rotationX += Input.GetAxis("Mouse X") * mouseSensitivity;
                rotationY -= Input.GetAxis("Mouse Y") * mouseSensitivity;
                rotationY = Mathf.Clamp(rotationY, -80f, 80f);

                transform.localRotation = Quaternion.Euler(rotationY, rotationX, 0f);
            }
        }

        // 移動控制 (鎖定輸入時將 moveX / moveZ 歸零)
  
        float moveX = 0f;
        float moveZ = 0f;

        if (!inputLocked)
        {
            try
            {
                moveX = Input.GetAxis("Horizontal");
                moveZ = Input.GetAxis("Vertical");

                if (Mathf.Abs(moveX) < 0.01f && Mathf.Abs(moveZ) < 0.01f)
                {
                    moveX = Input.GetAxis("Joystick Axis 1");
                    moveZ = -Input.GetAxis("Joystick Axis 2");
                }
            }
            catch { }

            if (Input.GetKey(KeyCode.UpArrow)) moveZ = 1f;
            if (Input.GetKey(KeyCode.DownArrow)) moveZ = -1f;
            if (Input.GetKey(KeyCode.LeftArrow)) moveX = -1f;
            if (Input.GetKey(KeyCode.RightArrow)) moveX = 1f;
        }

        Transform camTransform = Camera.main != null ? Camera.main.transform : transform;
        Vector3 forward = camTransform.forward;
        Vector3 right = camTransform.right;

        forward.y = 0f;
        right.y = 0f;
        forward.Normalize();
        right.Normalize();

        // 隨倒計時剩餘時間降低移動速度倍率
        float speedMultiplier = CountdownFogSpeedManager.Instance != null
            ? CountdownFogSpeedManager.Instance.CurrentSpeedMultiplier
            : 1f;
        float currentSpeed = moveSpeed * speedMultiplier;

        Vector3 moveDirection = (forward * moveZ + right * moveX) * currentSpeed;

       
        // 處理重力與上下樓梯
     
        if (characterController.isGrounded)
        {
            verticalVelocity = -2.0f;
        }
        else
        {
            verticalVelocity += gravity * Time.deltaTime;
        }

        moveDirection.y = verticalVelocity;
        characterController.Move(moveDirection * Time.deltaTime);
    }
}