using UnityEngine;

public class GamepadDiagnostic : MonoBehaviour
{
    private float timer;

    void Update()
    {
        timer += Time.deltaTime;

        if (timer >= 0.5f)
        {
            timer = 0f;

            string[] names = Input.GetJoystickNames();

            string result = "=== GAMEPAD TEST ===\n";

            result += "Joystick Count: " + names.Length + "\n";

            for (int i = 0; i < names.Length; i++)
            {
                result += "Joystick " + i + ": " + names[i] + "\n";
            }

            result += "Horizontal: " +
                Input.GetAxis("Horizontal") + "\n";

            result += "Vertical: " +
                Input.GetAxis("Vertical") + "\n";

            result += "Joystick Button 0: " +
                Input.GetKey(KeyCode.JoystickButton0) + "\n";

            result += "Joystick Button 1: " +
                Input.GetKey(KeyCode.JoystickButton1);

            Debug.Log(result);
        }
    }
}