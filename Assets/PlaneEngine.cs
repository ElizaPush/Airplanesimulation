using UnityEngine;

public class PlaneEngine : MonoBehaviour
{
    [Header("References")]
    public Rigidbody aircraft;
    public Transform enginePoint;

    [Header("Engine Parameters")]
    public float maxThrust = 3500f;          // Н (по заданию 2000-5000)
    public float throttleResponse = 1.5f;    // скорость отклика на газ

    [Header("Speed Effect")]
    public float fullThrustSpeed = 0f;       // м/с, до неё тяга полная
    public float zeroThrustSpeed = 220f;     // м/с, здесь тяга минимальная
    [Range(0f, 1f)]
    public float minimumThrustFactor = 0.4f;

    [Header("Telemetry")]
    [Range(0f, 1f)]
    public float throttle;
    public float targetThrottle;
    public float currentThrust;
    public float thrustKN;

    private void Awake()
    {
        if (aircraft == null)
            aircraft = GetComponentInParent<Rigidbody>();

        if (aircraft == null)
        {
            Debug.LogError("PlaneEngine: Rigidbody not found on " + gameObject.name);
            enabled = false;
        }
    }

    public void SetThrottle(float value)
    {
        targetThrottle = Mathf.Clamp01(value);
    }

    private void FixedUpdate()
    {
        // Плавное изменение газа
        throttle = Mathf.MoveTowards(
            throttle,
            targetThrottle,
            throttleResponse * Time.fixedDeltaTime
        );

        // Тяга падает с ростом скорости
        float speed = aircraft.linearVelocity.magnitude;

        float speedFactor = Mathf.Lerp(
            1f,
            minimumThrustFactor,
            Mathf.InverseLerp(fullThrustSpeed, zeroThrustSpeed, speed)
        );

        currentThrust = maxThrust * throttle * speedFactor;
        thrustKN = currentThrust / 1000f;

        // Тяга направлена вдоль носа самолёта
        Vector3 thrustDirection = aircraft.transform.forward;

        Vector3 forcePosition = enginePoint != null
            ? enginePoint.position
            : aircraft.worldCenterOfMass;

        aircraft.AddForceAtPosition(
            thrustDirection * currentThrust,
            forcePosition,
            ForceMode.Force
        );

        Debug.Log($"газ={throttle:F2}  тяга={currentThrust:F0}  скорость={aircraft.linearVelocity.magnitude:F2}  kinematic={aircraft.isKinematic}  constraints={aircraft.constraints}");
    }
}
