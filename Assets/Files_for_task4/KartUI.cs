using UnityEngine;
using UnityEngine.InputSystem;

public class KartUI : MonoBehaviour
{
    public KartController kart;

    private bool showSettings = true;
    private Vector2 scroll;

    private void Update()
    {
        if (Keyboard.current != null &&
            Keyboard.current.tabKey.wasPressedThisFrame)
        {
            showSettings = !showSettings;
        }
    }

    private void OnGUI()
    {
        if (kart == null || kart.config == null)
            return;

        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = 16;
        style.normal.textColor = Color.white;

        GUILayout.BeginArea(
            new Rect(10, 10, 310, 360),
            GUI.skin.box
        );

        GUILayout.Label("KART TELEMETRY", style);

        GUILayout.Label(
            $"Speed: {kart.Speed:F2} m/s", style);

        GUILayout.Label(
            $"Speed: {kart.Speed * 3.6f:F1} km/h", style);

        GUILayout.Label(
            $"RPM: {kart.Rpm:F0}", style);

        GUILayout.Label(
            $"Torque: {kart.Torque:F1} Nm", style);

        GUILayout.Label(
            $"Rear Fx: {kart.RearFx:F1} N", style);

        GUILayout.Label(
            $"Front Fy: {kart.FrontFy:F1} N", style);

        GUILayout.Label(
            $"FL vLat: {kart.LateralSpeeds[0]:F2}", style);

        GUILayout.Label(
            $"FR vLat: {kart.LateralSpeeds[1]:F2}", style);

        GUILayout.Label(
            $"RL vLat: {kart.LateralSpeeds[2]:F2}", style);

        GUILayout.Label(
            $"RR vLat: {kart.LateralSpeeds[3]:F2}", style);

        GUILayout.Label(
            $"Handbrake: {kart.Handbrake}", style);

        GUILayout.EndArea();

        if (!showSettings)
            return;

        KartConfig c = kart.config;

        GUILayout.BeginArea(
            new Rect(
                Mathf.Max(325, Screen.width - 290),
                10,
                280,
                Mathf.Min(510, Screen.height - 20)
            ),
            GUI.skin.box
        );

        GUILayout.Label("KART SETTINGS (Tab)", style);

        scroll = GUILayout.BeginScrollView(scroll);

        c.mu = Slider(
            "Friction mu", c.mu, 0.1f, 2f);

        c.frontCa = Slider(
            "Front Ca", c.frontCa, 0f, 4000f);

        c.rearCa = Slider(
            "Rear Ca", c.rearCa, 0f, 4000f);

        c.maxSteerAngle = Slider(
            "Steer Angle", c.maxSteerAngle, 5f, 45f);

        c.maxRpm = Slider(
            "Max RPM", c.maxRpm, 3000f, 9000f);

        c.inertia = Slider(
            "Engine Inertia", c.inertia, 0.05f, 1f);

        c.gearRatio = Slider(
            "Gear Ratio", c.gearRatio, 3f, 14f);

        c.wheelRadius = Slider(
            "Wheel Radius", c.wheelRadius, 0.15f, 0.4f);

        GUILayout.EndScrollView();

        GUILayout.EndArea();
    }

    private float Slider(
        string title,
        float value,
        float min,
        float max)
    {
        GUILayout.Label($"{title}: {value:F2}");

        return GUILayout.HorizontalSlider(
            value,
            min,
            max
        );
    }
}
