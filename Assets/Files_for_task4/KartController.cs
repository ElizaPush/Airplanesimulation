using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class KartController : MonoBehaviour
{
    [Header("Configuration")]
    public KartConfig config;

    [Header("Wheel Points")]
    public Transform frontLeft;
    public Transform frontRight;
    public Transform rearLeft;
    public Transform rearRight;

    [Header("Input")]
    public InputActionReference moveAction;
    public InputActionReference handbrakeAction;

    private Rigidbody rb;
    private KartEngine engine;
    private Transform[] wheels;

    private Vector2 input;
    private bool handbrake;
    private float previousLoad;

    // Данные для телеметрии
    public float Speed { get; private set; }
    public float RearFx { get; private set; }
    public float FrontFy { get; private set; }

    public float[] LateralSpeeds = new float[4];

    public float Rpm => engine != null
        ? engine.Rpm : 0f;

    public float Torque => engine != null
        ? engine.Torque : 0f;

    public bool Handbrake => handbrake;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();

        // Создаем копию конфига для настроек
        // во время игры
        config = Instantiate(config);

        rb.mass = config.mass;

        rb.centerOfMass = new Vector3(
            0f,
            config.centerOfMassY,
            0f
        );

        engine = new KartEngine(config);

        wheels = new Transform[]
        {
            frontLeft,
            frontRight,
            rearLeft,
            rearRight
        };
    }

    private void OnEnable()
    {
        moveAction.action.Enable();
        handbrakeAction.action.Enable();
    }

    private void OnDisable()
    {
        moveAction.action.Disable();
        handbrakeAction.action.Disable();
    }

    private void Update()
    {
        input = moveAction.action.ReadValue<Vector2>();

        handbrake =
            handbrakeAction.action.IsPressed();

        float steer =
            input.x * config.maxSteerAngle;

        frontLeft.localRotation =
            Quaternion.Euler(0f, steer, 0f);

        frontRight.localRotation =
            Quaternion.Euler(0f, steer, 0f);
    }

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        Speed = Vector3.ProjectOnPlane(
            rb.linearVelocity,
            Vector3.up
        ).magnitude;

        float throttle = Mathf.Max(0f, input.y);
        float brake = Mathf.Max(0f, -input.y);

        // Средняя скорость задних колес
        float rearSpeed =
            (
                Vector3.Dot(
                    rb.GetPointVelocity(rearLeft.position),
                    rearLeft.forward
                )
                +
                Vector3.Dot(
                    rb.GetPointVelocity(rearRight.position),
                    rearRight.forward
                )
            ) * 0.5f;

        // Двигатель вызывается только один раз
        // за физический шаг
        float motorTorque = engine.Step(
            config,
            throttle,
            rearSpeed,
            previousLoad,
            dt
        );

        // Перевод момента двигателя в силу
        float driveForce =
            motorTorque
            * config.gearRatio
            * config.efficiency
            / config.wheelRadius;

        float weight =
            rb.mass * Physics.gravity.magnitude;

        float frontNormal =
            weight * config.frontWeight * 0.5f;

        float rearNormal =
            weight * (1f - config.frontWeight) * 0.5f;

        RearFx = 0f;
        FrontFy = 0f;

        float actualDrive = 0f;

        for (int i = 0; i < wheels.Length; i++)
        {
            bool isFront = i < 2;

            float normal =
                isFront ? frontNormal : rearNormal;

            float ca =
                isFront ? config.frontCa : config.rearCa;

            float wheelDrive =
                isFront ? 0f : driveForce * 0.5f;

            //при нажатии ручника боковая жёсткость задних шин должна становиться равной нулю
            if (handbrake && !isFront)
            {
                ca = 0f;
                wheelDrive = 0f;
            }

            actualDrive += ApplyWheelForce(
                wheels[i],
                i,
                isFront,
                normal,
                ca,
                wheelDrive,
                brake,
                dt
            );
        }

        // Нагрузка двигателя от ведущих колес
        // используется на следующем физическом шаге
        previousLoad =
            actualDrive
            * config.wheelRadius
            / Mathf.Max(
                config.gearRatio * config.efficiency,
                0.01f
            );

        // При полной остановке тормоз
        // удерживает картинг на месте
        if (brake > 0.01f &&
            throttle < 0.01f &&
            Speed < 0.15f)
        {
            Vector3 velocity = rb.linearVelocity;

            rb.linearVelocity =
                new Vector3(0f, velocity.y, 0f);

            rb.angularVelocity = Vector3.zero;
        }
    }

    private float ApplyWheelForce(
        Transform wheel,
        int index,
        bool isFront,
        float normal,
        float ca,
        float drive,
        float brake,
        float dt)
    {
        // Проверяем наличие поверхности под колесом
        Vector3 rayOrigin =
            wheel.position + Vector3.up * 0.3f;

        bool grounded = Physics.Raycast(
            rayOrigin,
            Vector3.down,
            out RaycastHit hit,
            0.65f,
            ~(1 << gameObject.layer),
            QueryTriggerInteraction.Ignore
        );

        if (!grounded)
        {
            LateralSpeeds[index] = 0f;
            return 0f;
        }

        Vector3 forward = Vector3.ProjectOnPlane(
            wheel.forward,
            hit.normal
        ).normalized;

        Vector3 right =
            Vector3.Cross(hit.normal, forward).normalized;

        // Скорость конкретной точки Rigidbody
        Vector3 velocity =
            rb.GetPointVelocity(wheel.position);

        float vLong =
            Vector3.Dot(velocity, forward);

        float vLat =
            Vector3.Dot(velocity, right);

        LateralSpeeds[index] = vLat;

        // Боковая сила
        float fy = -ca * vLat;

        float resistance =
            config.rollingResistance;

        if (handbrake && !isFront)
        {
            resistance +=
                config.handbrakeResistance;
        }

        // Сопротивление качению
        float rollingForce =
            resistance * normal;

        // Тормозная сила на одно колесо
        float brakingForce =
            config.brakeForce * brake * 0.25f;

        // Не позволяем тормозу разгонять
        // колесо в обратном направлении
        float maxStopForce =
            Mathf.Abs(vLong)
            * rb.mass * 0.25f
            / dt;

        float opposingForce =
            Mathf.Min(
                rollingForce + brakingForce,
                maxStopForce
            );

        float fx =
            drive
            - Mathf.Sign(vLong) * opposingForce;

        // Фрикционный круг
        float maxForce = config.mu * normal;

        Vector2 tireForce = new Vector2(fx, fy);

        float scale = 1f;

        if (tireForce.magnitude > maxForce)
        {
            scale =
                maxForce / tireForce.magnitude;

            tireForce *= scale;
        }

        fx = tireForce.x;
        fy = tireForce.y;

        // Прикладываем силу в точке колеса
        Vector3 force =
            forward * fx + right * fy;

        rb.AddForceAtPosition(
            force,
            wheel.position,
            ForceMode.Force
        );

        // Суммарные силы осей для телеметрии
        if (isFront)
        {
            FrontFy += fy;
        }
        else
        {
            RearFx += fx;
        }

        // Отладочные линии в Scene
        Debug.DrawRay(
            wheel.position,
            forward * fx * 0.002f,
            Color.green
        );

        Debug.DrawRay(
            wheel.position,
            right * fy * 0.002f,
            Color.blue
        );

        return isFront ? 0f : drive * scale;
    }
}
