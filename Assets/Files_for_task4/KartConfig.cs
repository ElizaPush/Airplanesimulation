using UnityEngine;

[CreateAssetMenu(
    fileName = "KartConfig",
    menuName = "Karting/Kart Config")]

public class KartConfig : ScriptableObject
{
    [Header("Chassis")]
    public float mass = 220f;

    [Range(0f, 1f)]
    public float frontWeight = 0.45f;

    public float centerOfMassY = 0.08f;

    [Header("Tires")]
    public float mu = 1.2f;
    public float frontCa = 1800f;
    public float rearCa = 2000f;
    public float rollingResistance = 0.025f;
    public float brakeForce = 2200f;
    public float handbrakeResistance = 0.35f;

    [Header("Steering")]
    public float maxSteerAngle = 30f;

    [Header("Engine")]
    public float idleRpm = 900f;
    public float maxRpm = 6500f;
    public float inertia = 0.2f;
    public float engineFriction = 0.015f;
    public float throttleResponse = 4f;

    public float gearRatio = 8f;
    public float wheelRadius = 0.3f;
    public float efficiency = 0.9f;

    public AnimationCurve torqueCurve =
        new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(900f, 15f),
            new Keyframe(2000f, 30f),
            new Keyframe(4000f, 45f),
            new Keyframe(5000f, 40f),
            new Keyframe(6000f, 25f),
            new Keyframe(6500f, 0f)
        );
}
