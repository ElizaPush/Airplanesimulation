using UnityEngine;

namespace JamzeySt.Strew.Demo
{
    [AddComponentMenu("Strew/Demo/Strew Demo UI")]
    public class StrewDemoUI : MonoBehaviour
    {
        public StrewDemoCamera demoCamera;
        public StrewDemoInfo info;

        static readonly Color Panel = new Color(0x26 / 255f, 0x26 / 255f, 0x24 / 255f, 0.92f);
        static readonly Color Card = new Color(0x30 / 255f, 0x30 / 255f, 0x2E / 255f, 1f);
        static readonly Color Hover = new Color(0x3C / 255f, 0x3B / 255f, 0x38 / 255f, 1f);
        static readonly Color Accent = new Color(0xD9 / 255f, 0x77 / 255f, 0x57 / 255f, 1f);
        static readonly Color Peach = new Color(0xEE / 255f, 0xB5 / 255f, 0x9A / 255f, 1f);
        static readonly Color Text = new Color(0xF0 / 255f, 0xEE / 255f, 0xE6 / 255f, 1f);
        static readonly Color Muted = new Color(0xA9 / 255f, 0xA6 / 255f, 0x9D / 255f, 1f);

        const float Width = 310f;
        bool m_Hidden;
        bool m_ShowSteps;
        Vector2 m_Scroll;
        GUIStyle m_Title, m_Small, m_Section, m_Button, m_ButtonOn, m_Caption, m_CaptionSub, m_Key;

        void Update()
        {
            if (demoCamera == null) return;
            int digit = StrewDemoInput.DigitPressed();
            if (digit >= 0 && digit < demoCamera.stations.Length) demoCamera.GoTo(digit);
            if (StrewDemoInput.KeyPressed('n')) demoCamera.Next(1);
            if (StrewDemoInput.KeyPressed('b')) demoCamera.Next(-1);
            if (StrewDemoInput.KeyPressed('h')) m_Hidden = !m_Hidden;
        }

        static Texture2D s_White;
        static void Fill(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (s_White == null) s_White = Texture2D.whiteTexture;
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, s_White);
            GUI.color = old;
        }

        void Styles()
        {
            if (m_Title != null) return;
            m_Title = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, normal = { textColor = Text } };
            m_Small = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true, normal = { textColor = Muted } };
            m_Section = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, normal = { textColor = Peach } };
            m_Button = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(10, 6, 4, 4), normal = { textColor = Text }, hover = { textColor = Text } };
            m_ButtonOn = new GUIStyle(m_Button) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.1f, 0.075f, 0.06f) }, hover = { textColor = new Color(0.1f, 0.075f, 0.06f) } };
            m_Caption = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Text } };
            m_CaptionSub = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.UpperCenter, wordWrap = true, normal = { textColor = Text } };
            m_Key = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true, normal = { textColor = Text } };
        }

        void OnGUI()
        {
            Styles();
            float scale = Mathf.Max(1f, Screen.height / 1080f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float sw = Screen.width / scale, sh = Screen.height / scale;
            Rect panel;
            if (m_Hidden)
            {
                panel = new Rect(10f, 10f, 170f, 30f);
                Fill(panel, Panel);
                if (GUI.Button(panel, "  Show panel (H)", m_Button)) m_Hidden = false;
            }
            else
            {
                float h = Mathf.Min(sh - 20f, 720f);
                panel = new Rect(10f, 10f, Width, h);
                Fill(panel, Panel);
                Fill(new Rect(panel.x, panel.y, panel.width, 3f), Accent);
                GUILayout.BeginArea(new Rect(panel.x + 12f, panel.y + 12f, Width - 24f, h - 22f));
                m_Scroll = GUILayout.BeginScrollView(m_Scroll, GUIStyle.none, GUI.skin.verticalScrollbar);
                DrawPanel();
                GUILayout.EndScrollView();
                GUILayout.EndArea();
            }
            StrewDemoInput.BlockedRect = new Rect(panel.x * scale, panel.y * scale, panel.width * scale, panel.height * scale);
            DrawCaption(sw, sh);
            GUI.matrix = Matrix4x4.identity;
        }

        void DrawPanel()
        {
            GUILayout.Label(info != null ? info.Title : "Strew demo", m_Title);
            GUILayout.Label("1–9 or N / B: stations  ·  right mouse + WASD: fly  ·  Q / E: down / up  ·  Shift: faster  ·  wheel while flying: speed  ·  H: hide", m_Small);

            if (demoCamera != null && demoCamera.stations.Length > 0)
            {
                Section("Stations");
                for (int i = 0; i < demoCamera.stations.Length; i++)
                {
                    bool here = !demoCamera.Flying && demoCamera.Current == i;
                    var r = GUILayoutUtility.GetRect(Width - 40f, 26f, GUILayout.ExpandWidth(true));
                    bool hover = r.Contains(Event.current.mousePosition);
                    Fill(r, here ? Accent : hover ? Hover : Card);
                    if (GUI.Button(r, $"{i + 1}.  {demoCamera.stations[i].name}", here ? m_ButtonOn : m_Button)) demoCamera.GoTo(i);
                    GUILayout.Space(3f);
                }
                if (demoCamera.Flying) GUILayout.Label("Flying freely. Press a number to go back to a station.", m_Small);
                else if (!string.IsNullOrEmpty(demoCamera.stations[demoCamera.Current].description))
                    GUILayout.Label(demoCamera.stations[demoCamera.Current].description, m_Key);
            }

            if (info != null && !string.IsNullOrEmpty(info.Steps))
            {
                Section("Try it in the editor");
                GUILayout.Label("Strew is an editor tool: stop Play Mode and open Tools > Strew > Strew Window. This scene sets it up for you.", m_Small);
                var r = GUILayoutUtility.GetRect(Width - 40f, 24f, GUILayout.ExpandWidth(true));
                Fill(r, r.Contains(Event.current.mousePosition) ? Hover : Card);
                if (GUI.Button(r, m_ShowSteps ? "Hide the steps" : "Show the steps", m_Button)) m_ShowSteps = !m_ShowSteps;
                if (m_ShowSteps) GUILayout.Label(info.Steps, m_Key);
            }
        }

        void Section(string title)
        {
            GUILayout.Space(10f);
            GUILayout.Label(title, m_Section);
        }

        void DrawCaption(float sw, float sh)
        {
            if (demoCamera == null || demoCamera.Flying || demoCamera.stations.Length == 0) return;
            float age = Time.unscaledTime - demoCamera.ArrivedAt;
            float a = Mathf.Clamp01(1f - (age - 3.5f) / 1.2f);
            if (a <= 0f) return;
            var s = demoCamera.stations[demoCamera.Current];
            float w = Mathf.Min(720f, sw - 40f);
            var box = new Rect((sw - w) * 0.5f, sh - 118f, w, 88f);
            Fill(box, new Color(Panel.r, Panel.g, Panel.b, 0.85f * a));
            Fill(new Rect(box.x, box.y, box.width, 3f), new Color(Accent.r, Accent.g, Accent.b, a));
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            GUI.Label(new Rect(box.x, box.y + 8f, box.width, 30f), $"{demoCamera.Current + 1}  ·  {s.name}", m_Caption);
            GUI.Label(new Rect(box.x + 16f, box.y + 42f, box.width - 32f, 44f), s.description, m_CaptionSub);
            GUI.color = old;
        }
    }
}
