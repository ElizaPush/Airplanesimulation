using UnityEngine;

public class KartEngine : MonoBehaviour
{
    public float Rpm { get; private set; }
    public float Torque { get; private set; }
    public float Throttle { get; private set; }

    private float omega;

    public KartEngine(KartConfig config)
    {
        Rpm = config.idleRpm;
        omega = Rpm * 2f * Mathf.PI / 60f;
    }

    public float Step(
        KartConfig config,
        float throttleInput,
        float wheelSpeed,
        float loadTorque,
        float dt)
    {
        // Плавное изменение газа
        Throttle = Mathf.MoveTowards(
            Throttle,
            Mathf.Clamp01(throttleInput),
            config.throttleResponse * dt
        );

        // Обороты, соответствующие скорости колес
        float wheelOmega =
            Mathf.Abs(wheelSpeed) / config.wheelRadius;

        float coupledOmega =
            wheelOmega * config.gearRatio;

        float idleOmega =
            config.idleRpm * 2f * Mathf.PI / 60f;

        float maxOmega =
            config.maxRpm * 2f * Mathf.PI / 60f;

        omega = Mathf.Clamp(
            Mathf.Max(omega, coupledOmega),
            idleOmega,
            maxOmega
        );

        Rpm = omega * 60f / (2f * Mathf.PI);

        // Момент из кривой
        float driveTorque =
            Mathf.Max(0f,
                config.torqueCurve.Evaluate(Rpm))
            * Throttle;

        // Плавный ограничитель оборотов
        float limiter = 1f - Mathf.InverseLerp(
            config.maxRpm * 0.9f,
            config.maxRpm,
            Rpm
        );

        driveTorque *= limiter;

        float frictionTorque =
            config.engineFriction * omega;

        // Уравнение вращения двигателя
        float acceleration =
            (driveTorque - frictionTorque - loadTorque)
            / Mathf.Max(config.inertia, 0.01f);

        omega += acceleration * dt;

        omega = Mathf.Clamp(
            Mathf.Max(omega, coupledOmega),
            idleOmega,
            maxOmega
        );

        Rpm = omega * 60f / (2f * Mathf.PI);

        // Момент, передаваемый на трансмиссию
        float availableTorque = Mathf.Max(
            0f,
            config.torqueCurve.Evaluate(Rpm)
        );

        limiter = 1f - Mathf.InverseLerp(
            config.maxRpm * 0.9f,
            config.maxRpm,
            Rpm
        );

        Torque = Mathf.Max(
            0f,
            availableTorque * Throttle * limiter
            - config.engineFriction * omega
        );

        return Torque;
    }
}
