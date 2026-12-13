using UnityEngine;

public class CameraSwitcher : MonoBehaviour
{
    public Camera followCamera;
    public Camera cockpitCamera;
    public Vector3 cockpitPosition = new Vector3(0f, 1f, 0.5f);

    private bool inCockpit;

    private void Start()
    {
        if (followCamera == null)
            followCamera = Camera.main;

        if (cockpitCamera == null)
        {
            GameObject go = new GameObject("CockpitCamera");
            cockpitCamera = go.AddComponent<Camera>();
            cockpitCamera.CopyFrom(followCamera);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = cockpitPosition;
            go.transform.localRotation = Quaternion.identity;
            cockpitCamera.nearClipPlane = 0.1f;
        }

        Apply();
    }

    public void Toggle()
    {
        inCockpit = !inCockpit;
        Apply();
    }

    private void Apply()
    {
        // Выключаем только Camera, AudioListener остаётся работать
        followCamera.enabled = !inCockpit;
        cockpitCamera.enabled = inCockpit;
    }
}
