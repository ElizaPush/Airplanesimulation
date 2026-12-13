using UnityEngine;

public class PlaneHud : MonoBehaviour
{
    [Header("References")]
    public Rigidbody aircraft;
    public AeroSurface mainWing;
    public PlaneEngine engine;

    [Header("Telemetry")]
    public float speedMS;
    public float speedKMH;
    public float verticalSpeed;
    public float gLoad = 1f;
    public float pitch;
    public float roll;
    public float heading;

    private Vector3 previousVelocity;
    private PlaneController controller;
    private RingCourse rings;

    private void Start()
    {
        if (aircraft == null)
            aircraft = GetComponentInParent<Rigidbody>();

        controller = GetComponent<PlaneController>();
        rings = GetComponent<RingCourse>();
        previousVelocity = aircraft.linearVelocity;
    }

    private void FixedUpdate()
    {
        Vector3 velocity = aircraft.linearVelocity;

        speedMS = velocity.magnitude;
        speedKMH = speedMS * 3.6f;
        verticalSpeed = velocity.y;

        // Перегрузка вдоль вертикальной оси самолёта
        Vector3 acceleration = (velocity - previousVelocity) / Time.fixedDeltaTime;
        float rawG = Vector3.Dot(acceleration - Physics.gravity, aircraft.transform.up)
            / Physics.gravity.magnitude;
        gLoad = Mathf.Lerp(gLoad, rawG, 0.1f);
        previousVelocity = velocity;

        Vector3 angles = aircraft.transform.eulerAngles;
        pitch = -Mathf.DeltaAngle(0f, angles.x);   // нос вверх = плюс
        roll = -Mathf.DeltaAngle(0f, angles.z);    // крен вправо = плюс
        heading = angles.y;
    }

    private void OnGUI()
    {
        if (aircraft == null)
            return;

        GUILayout.BeginArea(new Rect(10, 10, 340, 400), GUI.skin.box);
        GUILayout.Label("ТЕЛЕМЕТРИЯ");
        GUILayout.Label($"Скорость: {speedMS:F1} м/с | {speedKMH:F0} км/ч");

        if (mainWing != null)
        {
            GUILayout.Label($"Воздушная скорость: {mainWing.airspeed:F1} м/с");
            GUILayout.Label($"Угол атаки: {mainWing.angleOfAttack:F1}°");
        }

        if (engine != null)
        {
            GUILayout.Label($"Тяга: {engine.thrustKN:F2} кН");
            GUILayout.Label($"Газ: {engine.throttle * 100f:F0}%");
        }

        GUILayout.Label($"Вертикальная скорость: {verticalSpeed:F1} м/с");
        GUILayout.Label($"Крен: {roll:F0}°  Тангаж: {pitch:F0}°  Курс: {heading:F0}°");
        GUILayout.Label($"Перегрузка: {gLoad:F2} g");

        if (controller != null)
            GUILayout.Label($"Закрылки [F]: {controller.flaps * 100f:F0}%  " +
                            $"Тормоз [B]: {(controller.airbrake ? "ВКЛ" : "выкл")}");

        if (rings != null)
            GUILayout.Label($"Кольца: {rings.passed}/{rings.Total}  Время: {rings.time:F1} с");

        if (mainWing != null && mainWing.isStalled)
        {
            GUI.color = Color.red;
            GUILayout.Label("СРЫВ !!!");
            GUI.color = Color.white;
        }

        GUILayout.EndArea();
    }
}
