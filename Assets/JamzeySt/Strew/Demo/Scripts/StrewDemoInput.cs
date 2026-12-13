using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM && STREW_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace JamzeySt.Strew.Demo
{
    public static class StrewDemoInput
    {
        public const float StickRadius = 70f;
        public const float TouchLookScale = 1.6f;

        public static Rect BlockedRect;
        public static bool StickActive { get; private set; }
        public static Vector2 StickOrigin { get; private set; }
        public static Vector2 StickVector { get; private set; }
        public static bool TouchSeen { get; private set; }

        struct TouchPoint { public int id; public Vector2 pos, delta; public bool ended; }

        static readonly List<TouchPoint> _touches = new List<TouchPoint>();
        static readonly HashSet<int> _ignored = new HashSet<int>();
        static int _stickId = -1, _lookId = -1, _frame = -1;
        static Vector2 _touchLook;

#if !(ENABLE_INPUT_SYSTEM && STREW_INPUT_SYSTEM) && ENABLE_LEGACY_INPUT_MANAGER
        static Vector3 _lastMouse;
        static int _lastMouseFrame = -1;
#endif

        static float Dpi => Screen.dpi > 0f ? Screen.dpi / 160f : 1f;

        static void UpdateTouches()
        {
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;
            _touchLook = Vector2.zero;
            ReadTouches(_touches);
            if (_touches.Count > 0) TouchSeen = true;

            foreach (var t in _touches)
            {
                if (t.ended)
                {
                    if (t.id == _stickId) { _stickId = -1; StickActive = false; StickVector = Vector2.zero; }
                    if (t.id == _lookId) _lookId = -1;
                    _ignored.Remove(t.id);
                    continue;
                }
                if (_ignored.Contains(t.id)) continue;
                if (t.id != _stickId && t.id != _lookId)
                {
                    var gui = new Vector2(t.pos.x, Screen.height - t.pos.y);
                    if (BlockedRect.Contains(gui)) { _ignored.Add(t.id); continue; }
                    if (t.pos.x < Screen.width * 0.4f && _stickId < 0) { _stickId = t.id; StickOrigin = t.pos; StickActive = true; }
                    else if (_lookId < 0) _lookId = t.id;
                    else { _ignored.Add(t.id); continue; }
                }
                if (t.id == _stickId) StickVector = Vector2.ClampMagnitude((t.pos - StickOrigin) / (StickRadius * Dpi), 1f);
                else if (t.id == _lookId) _touchLook += t.delta * TouchLookScale / Dpi;
            }

            bool stickLive = false, lookLive = false;
            foreach (var t in _touches)
            {
                if (t.ended) continue;
                stickLive |= t.id == _stickId;
                lookLive |= t.id == _lookId;
            }
            if (!stickLive) { _stickId = -1; StickActive = false; StickVector = Vector2.zero; }
            if (!lookLive) _lookId = -1;
            if (_touches.Count == 0) _ignored.Clear();
        }

        static void ReadTouches(List<TouchPoint> list)
        {
            list.Clear();
#if ENABLE_INPUT_SYSTEM && STREW_INPUT_SYSTEM
            var ts = Touchscreen.current;
            if (ts == null) return;
            foreach (var tc in ts.touches)
            {
                var phase = tc.phase.ReadValue();
                if (phase == UnityEngine.InputSystem.TouchPhase.None) continue;
                list.Add(new TouchPoint
                {
                    id = tc.touchId.ReadValue(),
                    pos = tc.position.ReadValue(),
                    delta = tc.delta.ReadValue(),
                    ended = phase == UnityEngine.InputSystem.TouchPhase.Ended || phase == UnityEngine.InputSystem.TouchPhase.Canceled
                });
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            for (int i = 0; i < Input.touchCount; i++)
            {
                var t = Input.GetTouch(i);
                list.Add(new TouchPoint
                {
                    id = t.fingerId,
                    pos = t.position,
                    delta = t.deltaPosition,
                    ended = t.phase == UnityEngine.TouchPhase.Ended || t.phase == UnityEngine.TouchPhase.Canceled
                });
            }
#endif
        }

        public static Vector3 Move
        {
            get
            {
                UpdateTouches();
                var v = new Vector3(StickVector.x, 0f, StickVector.y);
#if ENABLE_INPUT_SYSTEM && STREW_INPUT_SYSTEM
                var k = Keyboard.current;
                if (k == null) return v;
                if (k.wKey.isPressed || k.upArrowKey.isPressed) v.z += 1f;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) v.z -= 1f;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1f;
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x -= 1f;
                if (k.eKey.isPressed) v.y += 1f;
                if (k.qKey.isPressed) v.y -= 1f;
#elif ENABLE_LEGACY_INPUT_MANAGER
                if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) v.z += 1f;
                if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v.z -= 1f;
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) v.x += 1f;
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) v.x -= 1f;
                if (Input.GetKey(KeyCode.E)) v.y += 1f;
                if (Input.GetKey(KeyCode.Q)) v.y -= 1f;
#endif
                return Vector3.ClampMagnitude(v, 1.5f);
            }
        }

        public static bool Fast
        {
            get
            {
#if ENABLE_INPUT_SYSTEM && STREW_INPUT_SYSTEM
                return Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#else
                return false;
#endif
            }
        }

        public static bool Looking
        {
            get
            {
                UpdateTouches();
                if (_lookId >= 0) return true;
#if ENABLE_INPUT_SYSTEM && STREW_INPUT_SYSTEM
                return Mouse.current != null && Mouse.current.rightButton.isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return !TouchSeen && Input.GetMouseButton(1);
#else
                return false;
#endif
            }
        }

        public static Vector2 LookDelta
        {
            get
            {
                UpdateTouches();
                if (_lookId >= 0) return _touchLook;
#if ENABLE_INPUT_SYSTEM && STREW_INPUT_SYSTEM
                return Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
#elif ENABLE_LEGACY_INPUT_MANAGER
                var m = Input.mousePosition;
                if (_lastMouseFrame != Time.frameCount - 1) _lastMouse = m;
                var d = m - _lastMouse;
                _lastMouse = m;
                _lastMouseFrame = Time.frameCount;
                return d;
#else
                return Vector2.zero;
#endif
            }
        }

        public static int DigitPressed()
        {
            for (int i = 0; i < 9; i++)
            {
#if ENABLE_INPUT_SYSTEM && STREW_INPUT_SYSTEM
                var k = Keyboard.current;
                if (k != null && (k[Key.Digit1 + i].wasPressedThisFrame || k[Key.Numpad1 + i].wasPressedThisFrame)) return i;
#elif ENABLE_LEGACY_INPUT_MANAGER
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) return i;
#endif
            }
            return -1;
        }

        public static bool KeyPressed(char letter)
        {
#if ENABLE_INPUT_SYSTEM && STREW_INPUT_SYSTEM
            var k = Keyboard.current;
            return k != null && k[Key.A + (char.ToUpperInvariant(letter) - 'A')].wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.A + (char.ToLowerInvariant(letter) - 'a'));
#else
            return false;
#endif
        }

        public static float Scroll
        {
            get
            {
#if ENABLE_INPUT_SYSTEM && STREW_INPUT_SYSTEM
                return Mouse.current != null ? Mouse.current.scroll.ReadValue().y / 120f : 0f;
#elif ENABLE_LEGACY_INPUT_MANAGER
                return Input.mouseScrollDelta.y;
#else
                return 0f;
#endif
            }
        }
    }
}
