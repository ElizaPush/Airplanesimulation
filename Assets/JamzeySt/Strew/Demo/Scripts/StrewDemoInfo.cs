using UnityEngine;

namespace JamzeySt.Strew.Demo
{
    [AddComponentMenu("Strew/Demo/Strew Demo Info")]
    public sealed class StrewDemoInfo : MonoBehaviour
    {
        public string Title = "Strew Demo";
        public string Mode = "Place";
        public StrewPalette Palette;
        public string Group = "";
        public GameObject Prefab;
        [TextArea(3, 12)] public string Steps = "";
        public Vector3 ViewPivot;
        public Vector3 ViewEuler = new Vector3(30f, 0f, 0f);
        public float ViewSize = 20f;
        public bool SetUpOnOpen = true;
    }
}
