using UnityEngine;

public class playerLook : MonoBehaviour
{
    public Camera cam;
    private float xRotation = 0f;

    public float xSensitivity = 30f;
    public float ySensitivity = 30f;

    [Tooltip("Temporary multiplier (the Farmer charge drops this to cap camera speed).")]
    public float sensitivityScale = 1f;

    public void processLook(Vector2 input)
    {
        // Player's sensitivity setting (pause menu / main menu) on top of the temporary scale
        float user = GameSettings.LookSensitivity;
        float mouseX = input.x * user;
        float mouseY = input.y * user * (GameSettings.InvertY ? -1f : 1f);

        xRotation -= (mouseY * Time.deltaTime) * ySensitivity * sensitivityScale;
        xRotation = Mathf.Clamp(xRotation, -80f, 80f);
        cam.transform.localRotation = Quaternion.Euler(xRotation, 0, 0);

        transform.Rotate(Vector3.up * (mouseX * Time.deltaTime) * xSensitivity * sensitivityScale);
    }
}
