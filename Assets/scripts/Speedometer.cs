using UnityEngine;
using TMPro;

public class SpeedometerUI : MonoBehaviour
{
    public playerMotor player;
    public TextMeshProUGUI speedText;

    public float smoothing = 5f; // Adjust this to control smoothing strength
    public int momentum;
    public bool fatal = false;

    public Color normalColor = Color.white;
    public Color fatalColor = Color.red;

    private float smoothedSpeed = 0f;

    void LateUpdate()
    {
        if (player == null || speedText == null)
            return;

        smoothedSpeed = Mathf.Lerp(smoothedSpeed, player.CurrentSpeed, Time.deltaTime * smoothing);

        float fatalSpeed = MomentumUtil.FatalSpeed(player.mass);
        momentum = Mathf.RoundToInt(player.mass * smoothedSpeed);
        fatal = smoothedSpeed >= fatalSpeed;

        string buff = player.SpeedBonus > 0.001f ? $"  (+{player.SpeedBonus * 100f:F0}% buff)" : "";
        speedText.text = fatal
            ? $"Speed: {smoothedSpeed:F1} / {fatalSpeed:F0} FATAL{buff}"
            : $"Speed: {smoothedSpeed:F1} / {fatalSpeed:F0}{buff}";
        speedText.color = fatal ? fatalColor : normalColor;
    }
}
