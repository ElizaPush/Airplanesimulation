using UnityEngine;

namespace JamzeySt.Strew
{
    [AddComponentMenu("Strew/Strew Socket")]
    public sealed class StrewSocket : MonoBehaviour
    {
        [Tooltip("Sockets only join sockets of the same kind. Leave empty to join anything.")]
        public string Kind = "";

        void OnDrawGizmos()
        {
            var t = transform;
            float s = 0.15f;
            Gizmos.color = new Color(0.85f, 0.47f, 0.34f, 1f);
            Gizmos.DrawWireSphere(t.position, s * 0.5f);
            Gizmos.DrawLine(t.position, t.position + t.forward * s * 2.5f);
            Gizmos.color = new Color(0.93f, 0.71f, 0.60f, 1f);
            Gizmos.DrawLine(t.position, t.position + t.up * s * 1.5f);
        }
    }
}
