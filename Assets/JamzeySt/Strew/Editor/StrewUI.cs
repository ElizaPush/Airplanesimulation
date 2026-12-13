using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace JamzeySt.Strew.Editor
{
    public static class StrewUI
    {
        public static readonly Color DarkBase = new Color(0x26 / 255f, 0x26 / 255f, 0x24 / 255f, 1f);
        public static readonly Color DarkPanels = new Color(0x30 / 255f, 0x30 / 255f, 0x2E / 255f, 1f);
        public static readonly Color DarkAccent = new Color(0xD9 / 255f, 0x77 / 255f, 0x57 / 255f, 1f);
        public static readonly Color LightBase = new Color(0xF5 / 255f, 0xF4 / 255f, 0xEE / 255f, 1f);
        public static readonly Color LightPanels = Color.white;
        public static readonly Color LightAccent = new Color(0xC1 / 255f, 0x5F / 255f, 0x3C / 255f, 1f);
        public static readonly Color WarningColor = new Color(0.91f, 0.78f, 0.30f, 1f);

        public static bool Pro => EditorGUIUtility.isProSkin;

        public struct Theme
        {
            public Color Accent, AccentDeep, AccentText, Highlight, AccentSoft, HeaderBg, SidebarBg, ContentBg, CardBg, CardBorder, ButtonBg, ButtonHover, Track, TextColor, Muted, HoverTint;
            public bool Dark;
        }

        static Theme s_Theme;
        static int s_ThemeKey = int.MinValue;

        public static void DefaultColors(bool pro, out Color background, out Color panels, out Color accent)
        {
            background = pro ? DarkBase : LightBase;
            panels = pro ? DarkPanels : LightPanels;
            accent = pro ? DarkAccent : LightAccent;
        }

        public static void CurrentColors(out Color background, out Color panels, out Color accent)
        {
            var st = StrewSettings.instance;
            if (st != null && st.ThemeCustom) { background = Opaque(st.ThemeBackground); panels = Opaque(st.ThemePanels); accent = Opaque(st.ThemeAccent); }
            else DefaultColors(Pro, out background, out panels, out accent);
        }

        static Color Opaque(Color c) { c.a = 1f; return c; }

        public static float Brightness(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
        static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);
        static Color Mix(Color a, Color b, float t) { var c = Color.Lerp(a, b, t); c.a = 1f; return c; }
        static Color Alpha(Color c, float a) { c.a = a; return c; }

        public static Theme Build(Color b, Color p, Color a)
        {
            bool dark = Brightness(b) < 0.5f;
            var t = new Theme { Dark = dark, ContentBg = b, CardBg = p, Accent = a };
            t.HeaderBg = dark ? Shade(b, 0.68f) : Shade(b, 0.95f);
            t.SidebarBg = dark ? Shade(b, 0.84f) : Shade(b, 0.975f);
            t.Track = dark ? Shade(b, 0.73f) : Shade(b, 0.93f);
            t.CardBorder = dark ? Mix(p, Color.white, 0.12f) : Mix(b, Color.black, 0.14f);
            t.ButtonBg = dark ? Mix(p, Color.white, 0.05f) : Mix(p, b, 0.4f);
            t.ButtonHover = dark ? Mix(p, Color.white, 0.12f) : Mix(p, Color.white, 0.5f);
            t.TextColor = dark ? new Color(0xF0 / 255f, 0xEE / 255f, 0xE6 / 255f, 1f) : new Color(0x26 / 255f, 0x26 / 255f, 0x24 / 255f, 1f);
            t.Muted = Mix(t.TextColor, b, 0.4f);
            t.AccentDeep = Shade(a, 0.77f);
            t.AccentText = Brightness(a) > 0.5f ? new Color(0x1A / 255f, 0x13 / 255f, 0x10 / 255f, 1f) : Color.white;
            t.Highlight = dark ? Mix(a, Color.white, 0.45f) : Shade(a, 0.94f);
            t.AccentSoft = Alpha(a, dark ? 0.16f : 0.12f);
            t.HoverTint = Alpha(t.Highlight, 0.07f);
            return t;
        }

        static int ThemeKey()
        {
            CurrentColors(out var b, out var p, out var a);
            unchecked { return ((b.GetHashCode() * 397) ^ p.GetHashCode()) * 397 ^ a.GetHashCode() ^ (Pro ? 1 : 0); }
        }

        public static Theme T
        {
            get
            {
                int key = ThemeKey();
                if (key != s_ThemeKey)
                {
                    CurrentColors(out var b, out var p, out var a);
                    s_Theme = Build(b, p, a);
                    s_ThemeKey = key;
                }
                return s_Theme;
            }
        }

        public static Color Accent => T.Accent;
        public static Color AccentDeep => T.AccentDeep;
        public static Color AccentText => T.AccentText;
        public static Color Highlight => T.Highlight;
        public static Color AccentSoft => T.AccentSoft;
        public static Color HeaderBg => T.HeaderBg;
        public static Color SidebarBg => T.SidebarBg;
        public static Color ContentBg => T.ContentBg;
        public static Color CardBg => T.CardBg;
        public static Color CardBorder => T.CardBorder;
        public static Color ButtonBg => T.ButtonBg;
        public static Color ButtonHover => T.ButtonHover;
        public static Color Track => T.Track;
        public static Color TextColor => T.TextColor;
        public static Color Muted => T.Muted;
        public static Color HoverTint => T.HoverTint;

        static Color Hex(int v) => new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f, 1f);

        static bool s_BuiltPro;
        static int s_Palette;
        static int s_StyleKey;
        static bool s_Built;
        static readonly Dictionary<Color, Texture2D> s_Tex = new Dictionary<Color, Texture2D>();
        static readonly Dictionary<string, Texture> s_Icons = new Dictionary<string, Texture>();

        public static GUIStyle Title, Subtitle, SectionTitle, SectionText, CardTitle, CardHint, NavLabel, Small, SmallMuted, BadgeText, Card, ButtonLabel, StatusLabel, KeyCap, Bullet;

        public static void Prepare()
        {
            int key = ThemeKey();
            if (s_Built && s_BuiltPro == Pro && Card != null && Card.normal.background != null && s_Palette == 4 && s_StyleKey == key) return;
            s_Palette = 4;
            s_StyleKey = key;
            s_Built = true;
            s_BuiltPro = Pro;
            foreach (var tex in s_Tex.Values) if (tex != null) Object.DestroyImmediate(tex);
            s_Tex.Clear();

            Title = new GUIStyle(EditorStyles.boldLabel) { fontSize = 17, normal = { textColor = TextColor } };
            Subtitle = new GUIStyle(EditorStyles.label) { fontSize = 11, normal = { textColor = Muted } };
            SectionTitle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 15, normal = { textColor = TextColor }, margin = new RectOffset(0, 0, 0, 2) };
            SectionText = new GUIStyle(EditorStyles.wordWrappedLabel) { fontSize = 11, normal = { textColor = Muted }, margin = new RectOffset(0, 0, 0, 10) };
            CardTitle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 12, normal = { textColor = TextColor } };
            CardHint = new GUIStyle(EditorStyles.wordWrappedMiniLabel) { normal = { textColor = Muted }, margin = new RectOffset(0, 0, 0, 6) };
            NavLabel = new GUIStyle(EditorStyles.label) { fontSize = 12, alignment = TextAnchor.MiddleLeft, normal = { textColor = TextColor } };
            Small = new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = TextColor } };
            SmallMuted = new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = Muted }, wordWrap = true };
            BadgeText = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white }, padding = new RectOffset(0, 0, 0, 1) };
            ButtonLabel = new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, normal = { textColor = TextColor } };
            StatusLabel = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleLeft, normal = { textColor = TextColor }, clipping = TextClipping.Clip };
            KeyCap = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, normal = { textColor = TextColor, background = Tex(ButtonBg) }, padding = new RectOffset(5, 5, 1, 1), margin = new RectOffset(0, 6, 2, 2) };
            Bullet = new GUIStyle(EditorStyles.wordWrappedLabel) { fontSize = 11, normal = { textColor = TextColor }, padding = new RectOffset(12, 0, 0, 0), margin = new RectOffset(0, 0, 1, 1) };
            Card = new GUIStyle { normal = { background = Tex(CardBg) }, padding = new RectOffset(12, 12, 10, 10), margin = new RectOffset(0, 0, 0, 10) };
        }

        public static Texture2D Tex(Color c)
        {
            if (s_Tex.TryGetValue(c, out var t) && t != null) return t;
            t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            s_Tex[c] = t;
            return t;
        }

        public static Texture Icon(params string[] names)
        {
            string key = string.Join("|", names) + (Pro ? "#d" : "");
            if (s_Icons.TryGetValue(key, out var cached)) return cached;
            Texture found = null;
            foreach (var n in names)
            {
                if (n.StartsWith("type:"))
                {
                    var type = TypeByName(n.Substring(5));
                    if (type != null) found = AssetPreview.GetMiniTypeThumbnail(type);
                    if (found != null) break;
                    continue;
                }
                if (Pro) found = EditorGUIUtility.FindTexture("d_" + n);
                if (found == null) found = EditorGUIUtility.FindTexture(n);
                if (found != null) break;
            }
            s_Icons[key] = found;
            return found;
        }

        static System.Type TypeByName(string name)
        {
            switch (name)
            {
                case "Transform": return typeof(Transform);
                case "SceneAsset": return typeof(SceneAsset);
                case "Rigidbody": return typeof(Rigidbody);
                case "LineRenderer": return typeof(LineRenderer);
                default: return null;
            }
        }

        public static void Rect(Rect r, Color c)
        {
            if (Event.current.type == EventType.Repaint) EditorGUI.DrawRect(r, c);
        }

        public static void Border(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 1f), c);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - 1f, r.width, 1f), c);
            EditorGUI.DrawRect(new Rect(r.x, r.y, 1f, r.height), c);
            EditorGUI.DrawRect(new Rect(r.xMax - 1f, r.y, 1f, r.height), c);
        }

        public static void BeginCard(string title, string hint = null, Texture icon = null)
        {
            EditorGUILayout.BeginVertical(Card);
            if (!string.IsNullOrEmpty(title))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (icon != null) GUILayout.Label(icon, GUILayout.Width(18f), GUILayout.Height(18f));
                    GUILayout.Label(title, CardTitle);
                }
            }
            if (!string.IsNullOrEmpty(hint)) GUILayout.Label(hint, CardHint);
            else GUILayout.Space(4f);
        }

        public static void EndCard()
        {
            EditorGUILayout.EndVertical();
            Border(GUILayoutUtility.GetLastRect(), CardBorder);
        }

        public static bool Button(Rect r, GUIContent content, bool active, bool enabled = true)
        {
            var e = Event.current;
            bool hover = enabled && r.Contains(e.mousePosition);
            if (e.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(r, active ? Accent : hover ? ButtonHover : ButtonBg);
                Border(r, active ? new Color(Accent.r * 0.7f, Accent.g * 0.7f, Accent.b * 0.7f, 1f) : CardBorder);
                var old = GUI.color;
                if (!enabled) GUI.color = new Color(1f, 1f, 1f, 0.4f);
                var label = new GUIStyle(ButtonLabel) { normal = { textColor = TextColor } };
                if (active) label.normal.textColor = AccentText;
                if (content.image != null)
                {
                    float w = label.CalcSize(new GUIContent(content.text)).x;
                    bool iconOnly = string.IsNullOrEmpty(content.text);
                    float total = iconOnly ? 16f : 16f + 6f + w;
                    float x = r.center.x - total * 0.5f;
                    GUI.DrawTexture(new Rect(x, r.center.y - 8f, 16f, 16f), content.image, ScaleMode.ScaleToFit);
                    if (!iconOnly) GUI.Label(new Rect(x + 22f, r.y, w + 4f, r.height), content.text, label);
                }
                else GUI.Label(r, content.text, label);
                GUI.color = old;
            }
            if (enabled) EditorGUIUtility.AddCursorRect(r, MouseCursor.Link);
            using (new EditorGUI.DisabledScope(!enabled))
                return GUI.Button(r, new GUIContent("", content.tooltip), GUIStyle.none);
        }

        public static bool BigButton(GUIContent content, bool active = false, bool enabled = true, float height = 30f, float width = 0f)
        {
            var r = width > 0f
                ? GUILayoutUtility.GetRect(width, height, GUILayout.Width(width), GUILayout.Height(height))
                : GUILayoutUtility.GetRect(content, ButtonLabel, GUILayout.Height(height), GUILayout.ExpandWidth(true));
            return Button(r, content, active, enabled);
        }

        public static void Badge(Rect r, string text, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            EditorGUI.DrawRect(r, color);
            GUI.Label(r, text, BadgeText);
        }

        public static void Keys(string keys, string what)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                foreach (var k in keys.Split('+'))
                    GUILayout.Label(k.Trim(), KeyCap, GUILayout.ExpandWidth(false));
                GUILayout.Label(what, Small, GUILayout.ExpandWidth(true));
            }
        }

        public static void Note(string text, bool warning = false)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                var icon = warning ? Icon("console.warnicon.sml") : Icon("console.infoicon.sml");
                if (icon != null) GUILayout.Label(icon, GUILayout.Width(16f), GUILayout.Height(16f));
                var style = new GUIStyle(SmallMuted);
                if (warning) style.normal.textColor = WarningColor;
                GUILayout.Label(text, style);
            }
        }

        public static void Swatch(Rect r, Color a, Color b)
        {
            if (Event.current.type != EventType.Repaint) return;
            const int steps = 16;
            float w = r.width / steps;
            for (int i = 0; i < steps; i++)
                EditorGUI.DrawRect(new Rect(r.x + i * w, r.y, w + 0.5f, r.height), Color.Lerp(a, b, i / (steps - 1f)));
            Border(r, CardBorder);
        }

        public static float SliderField(GUIContent label, float value, float min, float max, float hardMin, float hardMax, string unit = null)
        {
            var r = EditorGUILayout.GetControlRect();
            r = EditorGUI.PrefixLabel(r, label);
            const float field = 56f;
            float unitW = string.IsNullOrEmpty(unit) ? 0f : 26f;
            var slider = new Rect(r.x, r.y, Mathf.Max(0f, r.width - field - unitW - 6f), r.height);
            var box = new Rect(slider.xMax + 6f, r.y, field, r.height);
            float v = GUI.HorizontalSlider(slider, Mathf.Clamp(value, min, max), min, max);
            if (!Mathf.Approximately(v, Mathf.Clamp(value, min, max))) value = v;
            value = EditorGUI.FloatField(box, value);
            if (unitW > 0f) GUI.Label(new Rect(box.xMax + 3f, r.y, unitW, r.height), unit, SmallMuted);
            return Mathf.Clamp(value, hardMin, hardMax);
        }

        public static void MinMax(GUIContent label, ref float min, ref float max, float limitMin, float limitMax, string unit = null)
        {
            var r = EditorGUILayout.GetControlRect();
            r = EditorGUI.PrefixLabel(r, label);
            const float field = 44f;
            var a = new Rect(r.x, r.y, field, r.height);
            var b = new Rect(r.xMax - field, r.y, field, r.height);
            var s = new Rect(a.xMax + 6f, r.y, Mathf.Max(0f, b.x - a.xMax - 12f), r.height);
            min = EditorGUI.FloatField(a, min);
            EditorGUI.MinMaxSlider(s, ref min, ref max, limitMin, limitMax);
            max = EditorGUI.FloatField(b, max);
            min = Mathf.Clamp(min, limitMin, limitMax);
            max = Mathf.Clamp(max, min, limitMax);
        }

        public static void RoundRect(Rect r, Color fill, float radius, Color border = default, float borderWidth = 0f)
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, fill, 0f, radius);
            if (borderWidth > 0f) GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, border, borderWidth, radius);
        }

        static GUIStyle s_Pill;
        static GUIStyle PillStyle => s_Pill ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 11, padding = new RectOffset(0, 0, 0, 1) };

        public static float PillWidth(string text) => Mathf.Ceil(PillStyle.CalcSize(new GUIContent(text)).x) + 22f;

        public static bool Pill(Rect r, string text, bool on, string tooltip = null, bool enabled = true)
        {
            var e = Event.current;
            bool hover = enabled && r.Contains(e.mousePosition);
            if (e.type == EventType.Repaint)
            {
                var fill = on ? Accent : hover ? ButtonHover : ButtonBg;
                RoundRect(r, fill, r.height * 0.5f, on ? AccentDeep : CardBorder, 1f);
                var st = PillStyle;
                st.normal.textColor = on ? AccentText : enabled ? TextColor : Muted;
                st.fontStyle = on ? FontStyle.Bold : FontStyle.Normal;
                GUI.Label(r, text, st);
            }
            if (enabled) EditorGUIUtility.AddCursorRect(r, MouseCursor.Link);
            using (new EditorGUI.DisabledScope(!enabled))
                return GUI.Button(r, new GUIContent("", tooltip), GUIStyle.none);
        }

        public static bool PillToggle(string text, bool on, string tooltip = null)
        {
            float w = PillWidth(text);
            var r = GUILayoutUtility.GetRect(w, 22f, GUILayout.Width(w), GUILayout.Height(22f));
            r.y += 1f;
            r.height -= 2f;
            if (Pill(r, text, on, tooltip)) { GUI.changed = true; return !on; }
            return on;
        }

        public static bool PillButton(string text, string tooltip = null, bool enabled = true)
        {
            float w = PillWidth(text);
            var r = GUILayoutUtility.GetRect(w, 22f, GUILayout.Width(w), GUILayout.Height(22f));
            r.y += 1f;
            r.height -= 2f;
            return Pill(r, text, false, tooltip, enabled);
        }

        public static int Segmented(int value, string[] options, string[] tooltips = null, bool enabled = true)
        {
            enabled &= GUI.enabled;
            using (new EditorGUILayout.HorizontalScope())
            {
                for (int i = 0; i < options.Length; i++)
                {
                    float w = PillWidth(options[i]);
                    var r = GUILayoutUtility.GetRect(w, 22f, GUILayout.Width(w), GUILayout.Height(22f));
                    r.y += 1f;
                    r.height -= 2f;
                    if (Pill(r, options[i], value == i, tooltips != null && i < tooltips.Length ? tooltips[i] : null, enabled) && value != i) { value = i; GUI.changed = true; }
                    GUILayout.Space(4f);
                }
                GUILayout.FlexibleSpace();
            }
            return value;
        }

        static GUIStyle s_RowLabel;

        public static void RowLabel(string label, string tooltip = null, float width = 104f)
        {
            s_RowLabel ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleLeft, fixedHeight = 22f };
            s_RowLabel.normal.textColor = Muted;
            GUILayout.Label(new GUIContent(label, tooltip), s_RowLabel, GUILayout.Width(width), GUILayout.Height(22f));
        }

        public static void Hairline()
        {
            var r = GUILayoutUtility.GetRect(1f, 11f, GUILayout.ExpandWidth(true));
            Rect(new Rect(r.x, r.y + 5f, r.width, 1f), new Color(CardBorder.r, CardBorder.g, CardBorder.b, 0.7f));
        }

        static readonly int s_ScrubHash = "StrewScrub".GetHashCode();
        static int s_EditId;
        static string s_EditText;
        static GUIStyle s_ScrubText, s_ScrubEdit;

        public static float Scrub(string label, string tooltip, float value, float min, float max, float hardMin, float hardMax, string format = "0.##", string unit = "", float step = 0f, float labelWidth = 104f)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                RowLabel(label, tooltip, labelWidth);
                var bar = GUILayoutUtility.GetRect(60f, 22f, GUILayout.ExpandWidth(true), GUILayout.Height(22f));
                bar.y += 2f;
                bar.height -= 4f;
                value = ScrubBar(bar, value, min, max, hardMin, hardMax, format, unit, step, tooltip);
            }
            return value;
        }

        public static float ScrubBar(Rect bar, float value, float min, float max, float hardMin, float hardMax, string format, string unit, float step, string tooltip = null)
        {
            var e = Event.current;
            int id = GUIUtility.GetControlID(s_ScrubHash, FocusType.Passive, bar);
            s_ScrubText ??= new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleRight, padding = new RectOffset(0, 8, 0, 1) };
            s_ScrubEdit ??= new GUIStyle(EditorStyles.textField) { alignment = TextAnchor.MiddleRight };
            var inv = System.Globalization.CultureInfo.InvariantCulture;

            if (s_EditId == id)
            {
                bool commit = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);
                bool cancel = e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape;
                bool clickOut = e.type == EventType.MouseDown && !bar.Contains(e.mousePosition);
                GUI.SetNextControlName("StrewScrubEdit");
                s_EditText = GUI.TextField(bar, s_EditText ?? "", s_ScrubEdit);
                if (e.type == EventType.Repaint && GUI.GetNameOfFocusedControl() != "StrewScrubEdit") GUI.FocusControl("StrewScrubEdit");
                if (commit || clickOut)
                {
                    if (float.TryParse((s_EditText ?? "").Replace(',', '.'), System.Globalization.NumberStyles.Float, inv, out float typed))
                    {
                        value = Mathf.Clamp(typed, hardMin, hardMax);
                        GUI.changed = true;
                    }
                    s_EditId = 0;
                    GUI.FocusControl(null);
                    if (commit) e.Use();
                }
                else if (cancel)
                {
                    s_EditId = 0;
                    GUI.FocusControl(null);
                    e.Use();
                }
                return value;
            }

            bool live = GUI.enabled;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (live && e.button == 0 && bar.Contains(e.mousePosition))
                    {
                        if (e.clickCount == 2)
                        {
                            s_EditId = id;
                            s_EditText = value.ToString(format, inv);
                            GUIUtility.hotControl = 0;
                        }
                        else
                        {
                            GUIUtility.hotControl = id;
                            value = FromX(bar, e.mousePosition.x, min, max, step);
                            GUI.changed = true;
                        }
                        e.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id)
                    {
                        value = FromX(bar, e.mousePosition.x, min, max, step);
                        GUI.changed = true;
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id)
                    {
                        GUIUtility.hotControl = 0;
                        e.Use();
                    }
                    break;
                case EventType.Repaint:
                    bool hot = GUIUtility.hotControl == id, hover = live && bar.Contains(e.mousePosition);
                    RoundRect(bar, Track, 5f, hover || hot ? Accent : CardBorder, 1f);
                    float t = Mathf.InverseLerp(min, max, Mathf.Clamp(value, min, max));
                    if (t > 0.001f)
                    {
                        var fill = new Rect(bar.x + 1f, bar.y + 1f, Mathf.Max(8f, (bar.width - 2f) * t), bar.height - 2f);
                        var fc = !live ? new Color(Muted.r, Muted.g, Muted.b, 0.22f) : hot ? Accent : AccentDeep;
                        RoundRect(fill, fc, 4f);
                    }
                    s_ScrubText.normal.textColor = live ? TextColor : Muted;
                    GUI.Label(bar, value.ToString(format, inv) + unit, s_ScrubText);
                    break;
            }
            if (live) EditorGUIUtility.AddCursorRect(bar, MouseCursor.SlideArrow);
            if (!string.IsNullOrEmpty(tooltip)) GUI.Label(bar, new GUIContent("", tooltip + "  (drag, or double-click to type)"));
            return Mathf.Clamp(value, hardMin, hardMax);
        }

        public static string Fit(string text, GUIStyle style, float width)
        {
            if (string.IsNullOrEmpty(text) || style.CalcSize(new GUIContent(text)).x <= width) return text;
            for (int n = text.Length - 1; n > 1; n--)
            {
                string cut = text.Substring(0, n) + "…";
                if (style.CalcSize(new GUIContent(cut)).x <= width) return cut;
            }
            return "…";
        }

        static float FromX(Rect bar, float x, float min, float max, float step)
        {
            float v = Mathf.Lerp(min, max, Mathf.Clamp01((x - bar.x) / bar.width));
            if (step > 0f) v = Mathf.Round(v / step) * step;
            return v;
        }
    }
}
