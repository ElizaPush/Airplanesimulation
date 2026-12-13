using UnityEngine;
using UnityEngine.InputSystem;

public class PlaneWind : MonoBehaviour
{
    public Vector3 windStrength = new Vector3(7f, 0f, 0f);   // м/с
    public float gustStrength = 0f;                          // порывы, м/с
    public float gustFrequency = 0.3f;
    public bool windOn;

    private AeroSurface[] surfaces;

    private void Start()
    {
        surfaces = GetComponentsInChildren<AeroSurface>();
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame)
            windOn = !windOn;
    }

    private void FixedUpdate()
    {
        Vector3 current = Vector3.zero;

        if (windOn)
        {
            float gust = (Mathf.PerlinNoise(Time.time * gustFrequency, 0f) - 0.5f)
                         * 2f * gustStrength;
            current = windStrength + windStrength.normalized * gust;
        }

        foreach (AeroSurface surface in surfaces)
            surface.windVelocity = current;
    }

    private void OnGUI()
    {
        GUI.Box(new Rect(Screen.width - 160, 10, 150, 25),
            windOn ? "Ветер [G]: ВКЛ" : "Ветер [G]: ВЫКЛ");
    }
}
