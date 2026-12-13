using System;
using UnityEngine;

namespace JamzeySt.Strew.Demo
{
    [AddComponentMenu("Strew/Demo/Strew Demo Camera")]
    public class StrewDemoCamera : MonoBehaviour
    {
        [Serializable]
        public struct Station
        {
            public string name;
            [TextArea(1, 4)] public string description;
            public Vector3 position;
            public Vector3 lookAt;
        }

        public Station[] stations = Array.Empty<Station>();
        public int startStation;
        public float smoothing = 3f;
        public float flySpeed = 8f;
        public float fastMultiplier = 3f;
        public float lookSensitivity = 0.15f;
        public float minHeight = 0.3f;

        public int Current { get; private set; }
        public bool Flying { get; private set; }
        public float ArrivedAt { get; private set; } = -100f;

        float m_Yaw, m_Pitch;

        void Start()
        {
            Current = Mathf.Clamp(startStation, 0, Mathf.Max(0, stations.Length - 1));
            Snap();
            ArrivedAt = Time.unscaledTime;
        }

        public void GoTo(int index)
        {
            if (stations.Length == 0) return;
            Current = ((index % stations.Length) + stations.Length) % stations.Length;
            Flying = false;
            ArrivedAt = Time.unscaledTime;
        }

        public void Next(int step) => GoTo(Current + step);

        public void Snap()
        {
            if (stations.Length == 0) return;
            var s = stations[Current];
            transform.SetPositionAndRotation(s.position, Quaternion.LookRotation(s.lookAt - s.position));
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            var move = StrewDemoInput.Move;
            bool looking = StrewDemoInput.Looking;
            float scroll = StrewDemoInput.Scroll;
            if (Flying && Mathf.Abs(scroll) > 0.01f) flySpeed = Mathf.Clamp(flySpeed * (scroll > 0f ? 1.15f : 1f / 1.15f), 1f, 80f);

            if (!Flying && (looking || move.sqrMagnitude > 0.01f))
            {
                var e = transform.eulerAngles;
                m_Yaw = e.y;
                m_Pitch = e.x > 180f ? e.x - 360f : e.x;
                Flying = true;
            }

            if (Flying)
            {
                if (looking)
                {
                    var d = StrewDemoInput.LookDelta * lookSensitivity;
                    m_Yaw += d.x;
                    m_Pitch = Mathf.Clamp(m_Pitch - d.y, -85f, 85f);
                }
                transform.rotation = Quaternion.Euler(m_Pitch, m_Yaw, 0f);
                float speed = flySpeed * (StrewDemoInput.Fast ? fastMultiplier : 1f);
                var p = transform.position + transform.TransformDirection(new Vector3(move.x, 0f, move.z)) * speed * dt + Vector3.up * move.y * speed * dt;
                p.y = Mathf.Max(p.y, minHeight);
                transform.position = p;
                return;
            }

            if (stations.Length == 0) return;
            var s = stations[Current];
            float k = 1f - Mathf.Exp(-smoothing * dt);
            transform.position = Vector3.Lerp(transform.position, s.position, k);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(s.lookAt - s.position), k);
        }
    }
}
