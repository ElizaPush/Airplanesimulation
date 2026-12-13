using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

[RequireComponent(typeof(Rigidbody))]

public class PlaneController : MonoBehaviour
{
    //[Header("Aircraft")]
    //public Rigidbody aircraft;

    //[Header("Aero Surfaces")]
    //public AeroSurface leftWing;
    //public AeroSurface rightWing;
    //public AeroSurface horizontalTail;
    //public AeroSurface verticalTail;

    //[Header("Engine")]
    //public PlaneEngine engine;

    //[Header("Input Actions")]
    //public InputActionAsset inputActions;

    //[Header("Mass Properties")]
    //public Vector3 centerOfMass =
    //    new Vector3(0f, 0f, 0.3f);

    //public Vector3 inertiaTensor =
    //    new Vector3(800f, 1500f, 1800f);

    //[Header("Throttle")]
    //[Range(0f, 1f)]
    //public float throttle;

    //public float throttleChangeSpeed = 0.5f;

    //[Header("Control State")]
    //public float pitch;
    //public float roll;
    //public float yaw;

    //private InputAction pitchAction;
    //private InputAction rollAction;
    //private InputAction yawAction;
    //private InputAction throttleAction;

    //private InputActionMap planeMap;

    //private void Awake()
    //{
    //    if (aircraft == null)
    //        aircraft = GetComponent<Rigidbody>();

    //    aircraft.mass = 500f;
    //    aircraft.linearDamping = 0.05f;
    //    aircraft.angularDamping = 0.1f;

    //    aircraft.interpolation =
    //        RigidbodyInterpolation.Interpolate;

    //    aircraft.collisionDetectionMode =
    //        CollisionDetectionMode.ContinuousDynamic;

    //    aircraft.centerOfMass = centerOfMass;
    //    aircraft.inertiaTensor = inertiaTensor;
    //    aircraft.inertiaTensorRotation =
    //        Quaternion.identity;

    //    if (inputActions == null)
    //    {
    //        Debug.LogError(
    //            "PlaneController: Input Actions not assigned!"
    //        );
    //        return;
    //    }

    //    planeMap =
    //        inputActions.FindActionMap("Plane", true);

    //    pitchAction = planeMap.FindAction("Pitch", true);
    //    rollAction = planeMap.FindAction("Roll", true);
    //    yawAction = planeMap.FindAction("Yaw", true);

    //    throttleAction =
    //        planeMap.FindAction("Throttle", true);
    //}

    //private void OnEnable()
    //{
    //    if (planeMap != null)
    //        planeMap.Enable();
    //}

    //private void OnDisable()
    //{
    //    if (planeMap != null)
    //        planeMap.Disable();
    //}

    //private void Update()
    //{
    //    if (planeMap == null)
    //        return;

    //    pitch = pitchAction.ReadValue<float>();
    //    roll = rollAction.ReadValue<float>();
    //    yaw = yawAction.ReadValue<float>();

    //    float throttleInput =
    //        throttleAction.ReadValue<float>();

    //    throttle = Mathf.Clamp01(
    //        throttle +
    //        throttleInput *
    //        throttleChangeSpeed *
    //        Time.deltaTime
    //    );
    //}

    //private void FixedUpdate()
    //{
    //    // Руль высоты.
    //    if (horizontalTail != null)
    //        horizontalTail.SetControl(pitch);

    //    // Дифференциальное управление крыльями.
    //    if (leftWing != null)
    //        leftWing.SetControl(-roll);

    //    if (rightWing != null)
    //        rightWing.SetControl(roll);

    //    // Руль направления.
    //    if (verticalTail != null)
    //        verticalTail.SetControl(yaw);

    //    // Двигатель.
    //    if (engine != null)
    //        engine.SetThrottle(throttle);
    //}

    //Управление самолётом и Input System
    [Header("Aircraft")]
    public Rigidbody aircraft;

    [Header("Aero Surfaces")]
    public AeroSurface leftWing;
    public AeroSurface rightWing;
    public AeroSurface horizontalTail;
    public AeroSurface verticalTail;

    [Header("Engine")]
    public PlaneEngine engine;

    [Header("Input Actions")]
    public InputActionAsset inputActions;

    [Header("Mass Properties")]
    public Vector3 centerOfMass = new Vector3(0f, 0f, 0.3f);
    public Vector3 inertiaTensor = new Vector3(800f, 1500f, 1800f);

    [Header("Throttle")]
    [Range(0f, 1f)] public float throttle;  //положение рычага газа
    public float throttleChangeSpeed = 0.5f;  //скорость изменения газа

    [Header("Control State")]
    public float pitch;
    public float roll;
    public float yaw;
    [Range(0f, 1f)] public float flaps;
    public bool airbrake;

    private InputActionMap planeMap;
    private InputAction pitchAction, rollAction, yawAction, throttleAction;
    private InputAction flapsAction, brakeAction, cameraAction;
    private CameraSwitcher cameraSwitcher;

    private void Awake()
    {
        if (aircraft == null)
            aircraft = GetComponent<Rigidbody>();

        if (aircraft == null || inputActions == null)
        {
            Debug.LogError("PlaneController: не назначен Rigidbody или Input Actions");
            enabled = false;
            return;
        }

        aircraft.mass = 500f;
        aircraft.linearDamping = 0.05f;
        aircraft.angularDamping = 0.1f;
        aircraft.interpolation = RigidbodyInterpolation.Interpolate;
        aircraft.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        aircraft.centerOfMass = centerOfMass;
        aircraft.inertiaTensor = inertiaTensor;
        aircraft.inertiaTensorRotation = Quaternion.identity;

        planeMap = inputActions.FindActionMap("Plane", true);
        pitchAction = planeMap.FindAction("Pitch", true);
        rollAction = planeMap.FindAction("Roll", true);
        yawAction = planeMap.FindAction("Yaw", true);
        throttleAction = planeMap.FindAction("Throttle", true);

        //дополнительные клавиши заданы в коде
        flapsAction = new InputAction("Flaps", InputActionType.Button, "<Keyboard>/f");
        brakeAction = new InputAction("Airbrake", InputActionType.Button, "<Keyboard>/b");
        cameraAction = new InputAction("Camera", InputActionType.Button, "<Keyboard>/v");

        cameraSwitcher = GetComponent<CameraSwitcher>();
    }

    private void Start()
    {
        //материал с малым трением для коллайдеров самолёта
        PhysicsMaterial slippery = new PhysicsMaterial("Slippery");
        slippery.dynamicFriction = 0.02f;
        slippery.staticFriction = 0.02f;
        slippery.frictionCombine = PhysicsMaterialCombine.Minimum;

        foreach (Collider c in GetComponentsInChildren<Collider>())
            c.material = slippery;
    }

    private void OnEnable()
    {
        planeMap?.Enable();
        flapsAction?.Enable(); //включение кнопки F
        brakeAction?.Enable();
        cameraAction?.Enable();
    }

    private void OnDisable()
    {
        planeMap?.Disable();
        flapsAction?.Disable();
        brakeAction?.Disable();
        cameraAction?.Disable();
    }

    private void Update()
    {
        pitch = pitchAction.ReadValue<float>();  //Считываются значения трёх осей управления
        roll = rollAction.ReadValue<float>();
        yaw = yawAction.ReadValue<float>();

        // Газ как положение рычага, получаем направление изменения газа, умножаем на скорость и учитываем время между кадрами
        throttle = Mathf.Clamp01(
            throttle + throttleAction.ReadValue<float>() * throttleChangeSpeed * Time.deltaTime);

        // F  закрылки 0%, 50%, 100%, 0%
        if (flapsAction.WasPressedThisFrame())
            flaps = flaps >= 1f ? 0f : flaps + 0.5f; //переключение по нажатию

        // B  воздушный тормоз, пока клавиша нажата
        airbrake = brakeAction.IsPressed();

        // V смена камеры
        if (cameraAction.WasPressedThisFrame() && cameraSwitcher != null)
            cameraSwitcher.Toggle();
    }

    private void FixedUpdate()
    {
        if (horizontalTail != null) horizontalTail.SetControl(-pitch);
        if (verticalTail != null) verticalTail.SetControl(-yaw);   // киль повернут на -90

        if (leftWing != null)
        {
            leftWing.SetControl(roll);
            leftWing.SetFlaps(flaps); //передача крыльям положения закрылков
            leftWing.SetAirbrake(airbrake);
        }

        if (rightWing != null)
        {
            rightWing.SetControl(-roll);
            rightWing.SetFlaps(flaps); //передача крыльям
            rightWing.SetAirbrake(airbrake);
        }

        if (engine != null) engine.SetThrottle(throttle);
    }
}
