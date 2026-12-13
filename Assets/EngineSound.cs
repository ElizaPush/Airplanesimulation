using UnityEngine;
[RequireComponent(typeof(AudioSource))]
public class EngineSound : MonoBehaviour
{
    public PlaneEngine engine;
    public AudioClip engineClip;     

    public float minPitch = 0.6f;
    public float maxPitch = 1.6f;
    public float minVolume = 0.2f;
    public float maxVolume = 0.8f;

    private AudioSource source;

    private void Start()
    {
        if (engine == null)
            engine = GetComponent<PlaneEngine>();

        source = GetComponent<AudioSource>();

        if (engineClip == null)
        {
            Debug.LogWarning("EngineSound: не назначен Engine Clip");
            enabled = false;
            return;
        }

        source.clip = engineClip;
        source.loop = true;
        source.spatialBlend = 0f;
        source.Play();
    }

    private void Update()
    {
        if (engine == null)
            return;

        source.pitch = Mathf.Lerp(minPitch, maxPitch, engine.throttle);
        source.volume = Mathf.Lerp(minVolume, maxVolume, engine.throttle);
    }
}
