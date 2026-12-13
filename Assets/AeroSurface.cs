using UnityEngine;

public class AeroSurface : MonoBehaviour
{
    [Header("References")]
    public Rigidbody aircraft;

    [Header("Surface Parameters")]
    public float area = 8f;   //она определяет, насколько большая площадь взаимодействует с воздушным потоком

    [Header("Lift Parameters")]
    public float liftSlope = 5.5f;          // наклон C_L, на радиан
    public float zeroLiftAngle = 0f;        // градусы
    public float maxLiftCoefficient = 1.4f;

    [Header("Stall Parameters")]
    public float stallAngle = 15f; //критический угол, угол начала срыва
    [Range(0f, 1f)] public float postStallLift = 0.25f;
    public float stallDrag = 1.5f;

    [Header("Drag Parameters")]
    public float baseDragCoefficient = 0.025f;
    public float inducedDragFactor = 0.08f;

    [Header("Control")]
    public float maxDeflection = 15f;
    [Range(-1f, 1f)] public float controlInput;

    [Header("Flaps and Airbrake")]
    public float flapAngle = 5f;            // прибавка к эффективному углу атаки
    public float flapLiftBonus = 0.4f;      // прибавка к максимальному C_L
    public float flapDrag = 0.05f;          //прибавка к C_D
    public float airbrakeDrag = 0.12f;

    [Header("Wind")]
    public Vector3 windVelocity;

    [Header("Telemetry")]
    public float angleOfAttack;
    public float airspeed;
    public float liftCoefficient;
    public float dragCoefficient;
    public float liftForce;
    public float dragForce;
    public bool isStalled;

    private float flaps;
    private bool airbrake;
    private const float AirDensity = 1.225f;

    private void Awake()
    {
        if (aircraft == null)
            aircraft = GetComponentInParent<Rigidbody>();
    }

    public void SetControl(float input) => controlInput = Mathf.Clamp(input, -1f, 1f);
    public void SetFlaps(float value) => flaps = Mathf.Clamp01(value); //сюда передается от PlaneController 
    public void SetAirbrake(bool value) => airbrake = value;

    private void FixedUpdate()
    {
        if (aircraft == null)
            return;

        // Скорость точки поверхности относительно воздуха
        Vector3 airVelocity =
            aircraft.GetPointVelocity(transform.position) - windVelocity;

        airspeed = airVelocity.magnitude;

        if (airspeed < 0.5f)
        {
            angleOfAttack = liftCoefficient = dragCoefficient = 0f;
            liftForce = dragForce = 0f;
            isStalled = false;
            return;
        }

        Vector3 flow = airVelocity.normalized;

        float forwardSpeed = Vector3.Dot(airVelocity, transform.forward);
        float normalSpeed = Vector3.Dot(airVelocity, transform.up);

        //расчет угла атаки зависит	только от положения крыла и потока
        angleOfAttack =
            Mathf.Atan2(-normalSpeed, Mathf.Abs(forwardSpeed)) * Mathf.Rad2Deg;

        // закрылки меняют эффективный угол атаки, и зависит от закрылков
        float effectiveAngle = angleOfAttack - zeroLiftAngle
            + controlInput * maxDeflection
            + flaps * flapAngle; //крыло работает так, будто угол атаки больше, то есть добавка от закрылков

        float absAngle = Mathf.Abs(effectiveAngle);
        float stallLimit = stallAngle + flaps * flapAngle; //порог эффективного угла сдвигается с 15 до 20
        float maxCL = maxLiftCoefficient + flaps * flapLiftBonus; 

        float linearCL = Mathf.Clamp(
            liftSlope * effectiveAngle * Mathf.Deg2Rad, -maxCL, maxCL);

        // 0 до срыва, 1 в глубоком срыве
        float stallProgress = Mathf.InverseLerp(stallLimit, stallLimit + 20f, absAngle);

        // На малой скорости на земле индикатор не мигает
        isStalled = absAngle > stallLimit && airspeed > 5f;

        liftCoefficient = linearCL * Mathf.Lerp(1f, postStallLift, stallProgress);


        dragCoefficient = baseDragCoefficient
            + inducedDragFactor * liftCoefficient * liftCoefficient
            + stallDrag * stallProgress
            + flaps * flapDrag //растёт сопротивление
            + (airbrake ? airbrakeDrag : 0f);

        float dynamicPressure = 0.5f * AirDensity * airspeed * airspeed; 

        // Подъёмная сила перпендикулярна потоку
        Vector3 liftDirection =
            Vector3.ProjectOnPlane(transform.up, flow).normalized;

        Vector3 lift = liftDirection * dynamicPressure * area * liftCoefficient; //вычисляется уже реальная подъёмная сила

        // Сопротивление против потока
        Vector3 drag = -flow * dynamicPressure * area * dragCoefficient;

        liftForce = lift.magnitude;
        dragForce = drag.magnitude;

        aircraft.AddForceAtPosition(lift + drag, transform.position, ForceMode.Force); 
    }
}
