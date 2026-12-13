using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.ShortcutManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace JamzeySt.Strew.Editor
{
    public enum StrewMode { Place, Paint, Erase, Line, Drop, Arrange, Swap, Stamp, Array }
    public enum StrewPage { Mode, Settings, Help }

    public sealed class StrewWindow : EditorWindow
    {
        const float NarrowBelow = 600f;
        const float ResultH = 26f;
        const float PreviewW = 214f;

        struct ModeInfo
        {
            public StrewMode Id;
            public string Label;
            public string[] Icon;
            public string Blurb;
            public string Keys;
            public bool Tool;
        }

        static readonly ModeInfo[] Modes =
        {
            new ModeInfo { Id = StrewMode.Place, Label = "Place", Icon = new[] { "Prefab Icon" }, Tool = true, Blurb = "One prefab, exactly where you click: on floors, on walls facing out, or hanging from ceilings.", Keys = "Click place  ·  Shift+Wheel rotate  ·  Ctrl+Wheel scale  ·  drag a prefab in from the Project window" },
            new ModeInfo { Id = StrewMode.Paint, Label = "Paint", Icon = new[] { "Grid.PaintTool" }, Tool = true, Blurb = "Drag across the Scene to fill an area. It stops at the density you set and never piles up.", Keys = "Drag paint  ·  Shift+Drag erase  ·  Ctrl+Wheel radius  ·  one Undo per stroke" },
            new ModeInfo { Id = StrewMode.Erase, Label = "Erase", Icon = new[] { "Grid.EraserTool", "TreeEditor.Trash" }, Tool = true, Blurb = "Drag to remove painted objects. Only prefabs from this palette go, never your level.", Keys = "Drag erase  ·  Ctrl+Wheel radius  ·  one Undo per stroke" },
            new ModeInfo { Id = StrewMode.Line, Label = "Line", Icon = new[] { "type:LineRenderer", "Prefab Icon" }, Tool = true, Blurb = "Click points to run a row of prefabs along them: fences, posts, lamps, hedges. Or follow a path or spline you already have.", Keys = "Click add point  ·  drag a point to move it  ·  Backspace remove last  ·  Enter build  ·  Esc clear" },
            new ModeInfo { Id = StrewMode.Stamp, Label = "Stamp", Icon = new[] { "PrefabVariant Icon", "Prefab Icon" }, Blurb = "Build a little scene by hand once, a rock pile or a campfire, and save it as one stamp. Place, paint or line it like any prefab; every copy settles onto the ground and can vary.", Keys = "Also in the Hierarchy: right-click > Strew > Save Selection as Stamp  ·  Tools > Strew > Stamp From Selection" },
            new ModeInfo { Id = StrewMode.Array, Label = "Array", Icon = new[] { "type:Grid", "HorizontalLayoutGroup Icon" }, Blurb = "Repeat the selection in a grid, a ring, or end to end by its sockets: crate stacks, chairs round a table, a run of wall. A live preview shows every copy before you build.", Keys = "Select what to repeat  ·  the Scene view previews the copies  ·  one Undo per build" },
            new ModeInfo { Id = StrewMode.Drop, Label = "Drop", Icon = new[] { "type:Rigidbody", "MoveTool" }, Blurb = "Settle the selection onto whatever is below it, by its real lowest point, or let physics tumble it into place.", Keys = "End drop  ·  Shift+End drop and align  (Scene view)  ·  Physics Drop is bindable in Shortcuts" },
            new ModeInfo { Id = StrewMode.Arrange, Label = "Arrange", Icon = new[] { "GridLayoutGroup Icon", "type:Transform" }, Blurb = "Align edges, space things evenly, or run them along a path.", Keys = "Every action is also in Tools > Strew > Arrange, ready for your own shortcuts" },
            new ModeInfo { Id = StrewMode.Swap, Label = "Swap", Icon = new[] { "Refresh" }, Blurb = "Swap the selection for another prefab, or a weighted mix from the palette. Positions stay put.", Keys = "Also in the Hierarchy: right-click > Strew" },
        };

        static readonly string[] ShortcutIds = { "Strew/Open Strew Window", "Strew/Place Tool", "Strew/Scatter Brush", "Strew/Line Tool", "Strew/Drop to Ground", "Strew/Drop and Align to Ground", "Strew/Physics Drop" };
        List<TerrainLayer> m_SceneLayers;

        [SerializeField] StrewMode m_Mode = StrewMode.Place;
        [SerializeField] StrewPage m_Page = StrewPage.Mode;
        StrewMode? m_PendingMode;
        StrewPage? m_PendingPage;
        Vector2 m_Scroll;
        StrewPaletteView m_Palette;
        bool m_Logged;
        int m_SceneCount = -1;
        bool m_CountDirty = true;
        double m_CountAt;
        List<StrewBrushPreset> m_Presets;
        float m_Col = 400f;
        string m_StampName = "";
        List<GameObject> m_Stamps;
        bool? m_HasDoc;

        public StrewMode Mode => m_Mode;
        public StrewPage Page => m_Page;

        [MenuItem(StrewInfo.MenuRoot + "Strew Window", priority = -100)]
        static void OpenMenu() => Open();

        [Shortcut("Strew/Open Strew Window")]
        static void OpenShortcut() => Open();

        public static StrewWindow Open()
        {
            var w = GetWindow<StrewWindow>();
            w.titleContent = new GUIContent("Strew", StrewUI.Icon("Grid.PaintTool"));
            w.minSize = new Vector2(380f, 520f);
            w.Show();
            w.Focus();
            return w;
        }

        public void ShowMode(StrewMode mode)
        {
            m_Mode = mode;
            m_Page = StrewPage.Mode;
            m_Scroll = Vector2.zero;
            Repaint();
        }

        public void ShowPage(StrewPage page)
        {
            m_Page = page;
            m_Scroll = Vector2.zero;
            Repaint();
        }

        void OnEnable()
        {
            wantsMouseMove = true;
            m_Palette = new StrewPaletteView(Repaint) { Strip = true };
            StrewFeedback.Changed += Repaint;
            Selection.selectionChanged += Repaint;
            Undo.undoRedoPerformed += OnChanged;
            EditorApplication.hierarchyChanged += OnChanged;
            EditorApplication.projectChanged += OnProject;
            ToolManager.activeToolChanged += OnToolChanged;
            StrewPhysicsDrop.Changed += Repaint;
            StrewLineTool.Changed += Repaint;
        }

        void OnDisable()
        {
            StrewFeedback.Changed -= Repaint;
            Selection.selectionChanged -= Repaint;
            Undo.undoRedoPerformed -= OnChanged;
            EditorApplication.hierarchyChanged -= OnChanged;
            EditorApplication.projectChanged -= OnProject;
            ToolManager.activeToolChanged -= OnToolChanged;
            StrewPhysicsDrop.Changed -= Repaint;
            StrewLineTool.Changed -= Repaint;
            StrewArrayPreview.On = false;
        }

        void OnChanged() { m_CountDirty = true; m_SceneLayers = null; StrewLineTool.Invalidate(); Repaint(); }
        void OnProject() { m_Presets = null; m_Stamps = null; m_HasDoc = null; m_CountDirty = true; Repaint(); }

        void OnToolChanged()
        {
            var t = ToolManager.activeToolType;
            if (t == typeof(StrewPlaceTool)) m_PendingMode = StrewMode.Place;
            else if (t == typeof(StrewLineTool)) m_PendingMode = StrewMode.Line;
            else if (t == typeof(StrewBrushTool)) m_PendingMode = StrewSettings.instance.BrushMode == StrewBrushMode.Erase ? StrewMode.Erase : StrewMode.Paint;
            Repaint();
        }

        void OnInspectorUpdate()
        {
            if (StrewFeedback.Age < 9f || StrewBrushTool.Stroking || m_CountDirty || AssetPreview.IsLoadingAssetPreviews()) Repaint();
        }

        static void Later(Action a) => EditorApplication.delayCall += () => { try { a(); } catch (Exception ex) { Debug.LogException(ex); } };

        static bool ToolOn(StrewMode m)
        {
            var t = ToolManager.activeToolType;
            var s = StrewSettings.instance;
            switch (m)
            {
                case StrewMode.Place: return t == typeof(StrewPlaceTool);
                case StrewMode.Paint: return t == typeof(StrewBrushTool) && s.BrushMode == StrewBrushMode.Paint;
                case StrewMode.Erase: return t == typeof(StrewBrushTool) && s.BrushMode == StrewBrushMode.Erase;
                case StrewMode.Line: return t == typeof(StrewLineTool);
                default: return false;
            }
        }

        static void StartTool(StrewMode m)
        {
            var s = StrewSettings.instance;
            switch (m)
            {
                case StrewMode.Place: StrewPlaceTool.Activate(); break;
                case StrewMode.Paint: s.BrushMode = StrewBrushMode.Paint; s.Commit(); StrewBrushTool.Activate(); break;
                case StrewMode.Erase: s.BrushMode = StrewBrushMode.Erase; s.Commit(); StrewBrushTool.Activate(); break;
                case StrewMode.Line: StrewLineTool.Activate(); break;
                default:
                    var t = ToolManager.activeToolType;
                    if (t == typeof(StrewPlaceTool) || t == typeof(StrewBrushTool) || t == typeof(StrewLineTool)) Tools.current = Tool.Move;
                    return;
            }
            var v = SceneView.lastActiveSceneView;
            if (v != null) v.Focus();
        }

        static void StopTool() => Tools.current = Tool.Move;

        void Pick(StrewMode m)
        {
            m_PendingMode = m;
            m_PendingPage = StrewPage.Mode;
            Later(() => StartTool(m));
        }

        void OnGUI()
        {
            try { DrawWindow(); }
            catch (ExitGUIException) { throw; }
            catch (Exception ex)
            {
                if (!m_Logged) { m_Logged = true; Debug.LogException(ex); }
            }
        }

        void DrawWindow()
        {
            var e = Event.current;
            if (e.type == EventType.Layout)
            {
                var s = StrewSettings.instance;
                if (ToolManager.activeToolType == typeof(StrewBrushTool) && (m_Mode == StrewMode.Paint || m_Mode == StrewMode.Erase))
                {
                    var want = s.BrushMode == StrewBrushMode.Erase ? StrewMode.Erase : StrewMode.Paint;
                    if (want != m_Mode && !m_PendingMode.HasValue) m_PendingMode = want;
                }
                if (m_PendingMode.HasValue) { m_Mode = m_PendingMode.Value; m_PendingMode = null; m_Scroll = Vector2.zero; GUI.FocusControl(null); }
                if (m_PendingPage.HasValue) { m_Page = m_PendingPage.Value; m_PendingPage = null; m_Scroll = Vector2.zero; GUI.FocusControl(null); }
                RefreshSceneCount();
                StrewArrayPreview.On = m_Page == StrewPage.Mode && m_Mode == StrewMode.Array;
                if (StrewArrayPreview.On) StrewArrayPreview.Refresh();
            }
            if (e.type == EventType.MouseMove) Repaint();

            StrewUI.Prepare();
            float w = position.width, h = position.height;
            bool narrow = w < NarrowBelow;
            float shelfH = narrow ? 54f : 78f;
            float stripH = narrow ? 128f : Mathf.Clamp(h * 0.25f, 132f, 190f);

            var shelf = new Rect(0f, 0f, w, shelfH);
            var result = new Rect(0f, h - ResultH, w, ResultH);
            var strip = new Rect(0f, result.y - stripH, w, stripH);
            var middle = new Rect(0f, shelf.yMax, w, strip.y - shelf.yMax);

            StrewUI.Rect(middle, StrewUI.ContentBg);
            Shelf(shelf, narrow);

            Rect preview, controls;
            if (narrow)
            {
                preview = new Rect(8f, middle.y + 8f, w - 16f, 66f);
                controls = new Rect(0f, preview.yMax + 4f, w, middle.yMax - preview.yMax - 4f);
            }
            else
            {
                preview = new Rect(12f, middle.y + 12f, PreviewW, middle.height - 24f);
                controls = new Rect(preview.xMax + 6f, middle.y, w - preview.xMax - 6f, middle.height);
            }
            Preview(preview, narrow);
            Controls(controls);

            StrewUI.Rect(strip, StrewUI.SidebarBg);
            StrewUI.Rect(new Rect(0f, strip.y, w, 1f), StrewUI.CardBorder);
            GUILayout.BeginArea(new Rect(strip.x, strip.y + 1f, strip.width, strip.height - 1f));
            m_Palette.OnGUI();
            GUILayout.EndArea();

            ResultLine(result);
        }

        void Shelf(Rect r, bool narrow)
        {
            StrewUI.Rect(r, StrewUI.HeaderBg);
            StrewUI.Rect(new Rect(r.x, r.yMax - 1f, r.width, 1f), StrewUI.CardBorder);
            var e = Event.current;

            float x = 12f;
            if (!narrow)
            {
                GUI.Label(new Rect(x, r.y + 14f, 90f, 22f), "Strew", StrewUI.Title);
                GUI.Label(new Rect(x, r.y + 38f, 90f, 16f), "v" + StrewInfo.Version, StrewUI.SmallMuted);
                StrewUI.RoundRect(new Rect(x + 62f, r.y + 22f, 7f, 7f), StrewUI.Highlight, 3.5f);
                x = 104f;
            }

            float util = narrow ? 64f : 76f;
            float avail = r.width - x - util - 8f;
            int count = Modes.Length;
            float tw = narrow ? 34f : Mathf.Clamp((avail - (count - 1) * 6f) / count, 52f, 84f);
            float th = narrow ? 34f : 58f;
            float gap = narrow ? Mathf.Clamp((avail - tw * count) / count, 3f, 14f) : 6f;
            float y = r.y + (r.height - th) * 0.5f;

            foreach (var m in Modes)
            {
                var tile = new Rect(x, y, tw, th);
                bool selected = m_Page == StrewPage.Mode && m_Mode == m.Id;
                bool on = ToolOn(m.Id);
                bool hover = tile.Contains(e.mousePosition);
                var fill = selected ? StrewUI.Accent : hover ? StrewUI.ButtonHover : StrewUI.ButtonBg;
                StrewUI.RoundRect(tile, fill, narrow ? th * 0.5f : 10f, selected ? StrewUI.AccentDeep : StrewUI.CardBorder, 1f);
                var icon = StrewUI.Icon(m.Icon);
                if (e.type == EventType.Repaint && icon != null)
                {
                    var ir = narrow ? new Rect(tile.center.x - 9f, tile.center.y - 9f, 18f, 18f) : new Rect(tile.center.x - 10f, tile.y + 9f, 20f, 20f);
                    GUI.DrawTexture(ir, icon, ScaleMode.ScaleToFit);
                }
                if (!narrow)
                {
                    var ls = new GUIStyle(StrewUI.Small) { alignment = TextAnchor.MiddleCenter, fontStyle = selected ? FontStyle.Bold : FontStyle.Normal };
                    ls.normal.textColor = selected ? StrewUI.AccentText : StrewUI.TextColor;
                    GUI.Label(new Rect(tile.x, tile.yMax - 22f, tile.width, 16f), m.Label, ls);
                }
                if (on) StrewUI.RoundRect(new Rect(tile.xMax - (narrow ? 9f : 12f), tile.y + (narrow ? 2f : 5f), 7f, 7f), selected ? StrewUI.AccentText : StrewUI.Accent, 3.5f);
                EditorGUIUtility.AddCursorRect(tile, MouseCursor.Link);
                string tip = m.Label + (m.Tool ? (on ? " (on in the Scene view)" : " (click to start)") : "");
                if (GUI.Button(tile, new GUIContent("", tip), GUIStyle.none)) Pick(m.Id);
                x += tw + gap;
            }

            float us = narrow ? 26f : 30f;
            float ux = r.xMax - 10f - us * 2f - 4f;
            float uy = r.y + (r.height - us) * 0.5f;
            UtilButton(new Rect(ux, uy, us, us), "Settings", StrewPage.Settings);
            UtilButton(new Rect(ux + us + 4f, uy, us, us), "_Help", StrewPage.Help);
        }

        void UtilButton(Rect r, string icon, StrewPage page)
        {
            bool on = m_Page == page;
            bool hover = r.Contains(Event.current.mousePosition);
            StrewUI.RoundRect(r, on ? StrewUI.Highlight : hover ? StrewUI.ButtonHover : StrewUI.ButtonBg, r.height * 0.5f, StrewUI.CardBorder, 1f);
            var tex = StrewUI.Icon(icon);
            if (tex != null && Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(r.center.x - 8f, r.center.y - 8f, 16f, 16f), tex, ScaleMode.ScaleToFit);
            EditorGUIUtility.AddCursorRect(r, MouseCursor.Link);
            if (GUI.Button(r, new GUIContent("", page.ToString()), GUIStyle.none)) m_PendingPage = on ? StrewPage.Mode : page;
        }

        void Preview(Rect r, bool narrow)
        {
            StrewUI.RoundRect(r, StrewUI.CardBg, 12f, StrewUI.CardBorder, 1f);
            var s = StrewSettings.instance;
            var pal = s.ActivePalette;
            var inner = new Rect(r.x + 12f, r.y + 12f, r.width - 24f, r.height - 24f);
            if (narrow) inner = new Rect(r.x + 8f, r.y + 7f, r.width - 16f, r.height - 14f);

            if (m_Page != StrewPage.Mode)
            {
                Header(inner, narrow, m_Page == StrewPage.Settings ? "Settings" : "Help", m_Page == StrewPage.Settings ? "Saved per project, outside Assets" : "Docs, support, every control", StrewUI.Icon(m_Page == StrewPage.Settings ? "Settings" : "_Help"), null);
                return;
            }

            switch (m_Mode)
            {
                case StrewMode.Place:
                {
                    var p = s.ActivePrefab;
                    var entry = pal != null ? pal.Find(p) : null;
                    string sub = p == null ? "Pick one in the strip below" : entry != null ? (pal.name + (entry.GroupName.Length > 0 ? " › " + entry.GroupName : "")) : "Not in the palette";
                    float used = Header(inner, narrow, p != null ? p.name : "No prefab yet", sub, null, p != null ? new[] { p } : null);
                    if (!narrow && p != null)
                    {
                        float y = used + 6f;
                        Stat(ref y, inner, "Rotation", $"{StrewPlacement.SnapYaw(s.Yaw, s.SnapRotation, s.RotationStep):0}°");
                        Stat(ref y, inner, "Scale", $"{s.Scale:0.##}×");
                        var hm = StrewPlaceTool.HoverMount;
                        Stat(ref y, inner, "Mount", s.Mount == StrewMountMode.Auto ? (hm.HasValue ? "auto · " + hm.Value.ToString().ToLowerInvariant() : "auto") : s.Mount.ToString().ToLowerInvariant());
                        Stat(ref y, inner, "Touches", s.RestOn == StrewRestOn.BoundsBottom ? "nearest point" : "pivot");
                        if (entry != null)
                        {
                            y += 6f;
                            GUI.Label(new Rect(inner.x, y, 70f, 20f), "Weight", StrewUI.SmallMuted);
                            EditorGUI.BeginChangeCheck();
                            float wv = StrewUI.ScrubBar(new Rect(inner.x + 72f, y + 1f, inner.width - 72f, 18f), entry.Weight, 0f, 5f, 0f, 100f, "0.##", "×", 0.5f, "How often the brush and Swap pick it. 0 = never");
                            if (EditorGUI.EndChangeCheck()) StrewPaletteUtility.SetWeight(pal, p, wv);
                            y += 24f;
                            var names = new string[pal.Groups.Count + 1];
                            names[0] = "No group";
                            int cur = 0;
                            for (int i = 0; i < pal.Groups.Count; i++) { names[i + 1] = pal.Groups[i]; if (pal.Groups[i] == entry.GroupName) cur = i + 1; }
                            GUI.Label(new Rect(inner.x, y, 70f, 20f), "Group", StrewUI.SmallMuted);
                            EditorGUI.BeginChangeCheck();
                            int picked = EditorGUI.Popup(new Rect(inner.x + 72f, y + 1f, inner.width - 72f, 18f), cur, names);
                            if (EditorGUI.EndChangeCheck()) { var pp = p; var g = picked == 0 ? "" : names[picked]; Later(() => StrewPaletteUtility.SetGroup(pal, pp, g)); }
                        }
                        else if (pal != null)
                        {
                            if (StrewUI.Pill(new Rect(inner.x, y + 8f, inner.width, 22f), "Add to " + pal.name, false, "Add this prefab to the active palette"))
                            {
                                var pp = p; var g = s.EffectiveGroup;
                                Later(() => { StrewPaletteUtility.AddPrefabs(pal, new[] { pp }, g); StrewFeedback.Done($"Added {pp.name} to {pal.name}", false); });
                            }
                        }
                    }
                    break;
                }
                case StrewMode.Line:
                {
                    var plan = StrewLineTool.CurrentPlan(out var poly);
                    var choices = s.LinePick == StrewLinePick.ActivePrefab || s.Choices().Count == 0 ? (s.ActivePrefab != null ? new[] { s.ActivePrefab } : new GameObject[0]) : s.Choices().Where(c => c.Weight > 0f).Select(c => c.Prefab).ToArray();
                    string title = s.LinePick == StrewLinePick.ActivePrefab ? (s.ActivePrefab != null ? s.ActivePrefab.name : "No prefab yet") : (s.EffectiveGroup.Length > 0 ? s.EffectiveGroup : pal != null ? pal.name : "Nothing to place");
                    string sub = s.LinePick == StrewLinePick.InOrder ? "Placed in palette order" : s.LinePick == StrewLinePick.Random ? "Random by weight" : "One prefab";
                    float used = Header(inner, narrow, title, sub, null, choices);
                    if (!narrow)
                    {
                        float y = used + 6f;
                        Stat(ref y, inner, "Points", s.LineFromPath ? (StrewLineTool.PathObject != null ? "path object" : "–") : StrewLineTool.Points.Count.ToString());
                        Stat(ref y, inner, "Length", poly.Count >= 2 ? $"{StrewLine.Length(poly):0.#} m" : "–");
                        Stat(ref y, inner, "Objects", plan.Count.ToString());
                    }
                    break;
                }
                case StrewMode.Stamp:
                {
                    var cur = StrewStamps.IsStamp(s.ActivePrefab) ? s.ActivePrefab : null;
                    if (cur == null)
                    {
                        int sel = StrewStamps.Roots(Selection.gameObjects).Count;
                        Header(inner, narrow, "No stamp picked", sel > 0 ? $"{sel} object{(sel == 1 ? "" : "s")} selected: save them as a stamp" : "Select a hand-made cluster in the Scene", StrewUI.Icon("PrefabVariant Icon", "Prefab Icon"), null);
                        break;
                    }
                    var st = cur.GetComponent<StrewStamp>();
                    float used = Header(inner, narrow, cur.name, st.KeepLinked ? "Copies stay linked to the stamp" : "Each copy is its own", null, new[] { cur });
                    if (!narrow)
                    {
                        float y = used + 6f;
                        Stat(ref y, inner, "Pieces", st.LivePieces.ToString());
                        Stat(ref y, inner, "Footprint", $"{st.Radius * 2f:0.#} m wide");
                        Stat(ref y, inner, "Height", $"{st.Height:0.#} m");
                        Stat(ref y, inner, "Ground", st.Conform ? (st.Tilt ? "per piece, tilted" : "per piece") : "as saved");
                        if (!st.KeepLinked && (st.DropOut > 0f || st.PieceTurn > 0f || st.PieceScale > 0f)) Stat(ref y, inner, "Variation", "on");
                    }
                    break;
                }
                case StrewMode.Paint:
                case StrewMode.Erase:
                {
                    var choices = s.Choices();
                    var active = choices.Where(c => c.Weight > 0f).ToList();
                    string title = s.EffectiveGroup.Length > 0 ? s.EffectiveGroup : pal != null ? pal.name : "Nothing to paint";
                    string sub = pal == null ? "Pick a palette below" : active.Count == 0 ? "Every prefab here is off" : $"{active.Count} prefab{(active.Count == 1 ? "" : "s")} in the mix";
                    float used = Header(inner, narrow, title, sub, null, active.Select(c => c.Prefab).ToArray());
                    if (!narrow)
                    {
                        float y = used + 6f;
                        if (m_Mode == StrewMode.Paint)
                        {
                            float perDab = s.BrushDensity * Mathf.PI * s.BrushRadius * s.BrushRadius;
                            Stat(ref y, inner, "Per dab", $"≈ {perDab:0.#}");
                        }
                        Stat(ref y, inner, "In scene", pal == null ? "–" : m_SceneCount < 0 ? "…" : m_SceneCount.ToString());
                        var last = StrewBrushTool.LastStroke;
                        if (last.Valid)
                        {
                            double ago = EditorApplication.timeSinceStartup - last.At;
                            Stat(ref y, inner, "Last stroke", last.Erased > 0 ? $"−{last.Erased}" : $"+{last.Placed}  {last.Milliseconds:0} ms");
                            Stat(ref y, inner, "", ago < 60 ? $"{ago:0} s ago" : $"{ago / 60:0} min ago");
                        }
                    }
                    break;
                }
                case StrewMode.Array:
                {
                    var src = StrewArray.Sources(Selection.gameObjects);
                    if (src.Count == 0)
                    {
                        Header(inner, narrow, "Nothing selected", "Select what to repeat in the Scene or Hierarchy", StrewUI.Icon("GridLayoutGroup Icon"), null);
                        break;
                    }
                    int copies = StrewArrayPreview.Current.Count;
                    float used = BigCount(inner, narrow, copies);
                    if (!narrow)
                    {
                        float y = used + 4f;
                        Stat(ref y, inner, "Of", src.Count == 1 ? src[0].name : $"{src.Count} objects");
                        Stat(ref y, inner, "Shape", s.ArrayShape.ToString().ToLowerInvariant());
                        Stat(ref y, inner, "Objects made", (copies * src.Count).ToString());
                        if (copies > StrewArrayPreview.MaxGhosts) Stat(ref y, inner, "Preview", $"first {StrewArrayPreview.MaxGhosts}");
                    }
                    break;
                }
                default:
                {
                    var sel = StrewArrangeCommands.Targets;
                    if (sel.Length == 0)
                    {
                        Header(inner, narrow, "Nothing selected", "Select objects in the Scene or Hierarchy", StrewUI.Icon("type:Transform"), null);
                        break;
                    }
                    float used = BigCount(inner, narrow, sel.Length);
                    if (!narrow)
                    {
                        float y = used + 4f;
                        foreach (var t in sel.Take(6))
                        {
                            GUI.Label(new Rect(inner.x, y, inner.width, 16f), "•  " + t.name, StrewUI.Small);
                            y += 16f;
                        }
                        if (sel.Length > 6) { GUI.Label(new Rect(inner.x, y, inner.width, 16f), $"   +{sel.Length - 6} more", StrewUI.SmallMuted); y += 16f; }
                        if (m_Mode == StrewMode.Swap)
                        {
                            y += 10f;
                            var with = s.ReplacePrefab != null ? s.ReplacePrefab : s.ActivePrefab;
                            GUI.Label(new Rect(inner.x, y, inner.width, 16f), "becomes", StrewUI.SmallMuted);
                            y += 18f;
                            var tr = new Rect(inner.x, y, 44f, 44f);
                            Thumb(tr, with);
                            GUI.Label(new Rect(tr.xMax + 8f, y + 4f, inner.width - 52f, 18f), with != null ? with.name : "pick a prefab", StrewUI.CardTitle);
                            GUI.Label(new Rect(tr.xMax + 8f, y + 22f, inner.width - 52f, 16f), "or Randomize from " + (s.EffectiveGroup.Length > 0 ? s.EffectiveGroup : pal != null ? pal.name : "a palette"), StrewUI.SmallMuted);
                        }
                    }
                    break;
                }
            }
        }

        float Header(Rect inner, bool narrow, string title, string sub, Texture icon, GameObject[] prefabs)
        {
            if (narrow)
            {
                var t = new Rect(inner.x, inner.y, inner.height, inner.height);
                if (prefabs != null && prefabs.Length > 0) Mosaic(t, prefabs);
                else
                {
                    StrewUI.RoundRect(t, StrewUI.Track, 8f);
                    if (icon != null && Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(t.center.x - 12f, t.center.y - 12f, 24f, 24f), icon, ScaleMode.ScaleToFit);
                }
                GUI.Label(new Rect(t.xMax + 10f, inner.y + 6f, inner.width - t.width - 10f, 20f), title, StrewUI.CardTitle);
                GUI.Label(new Rect(t.xMax + 10f, inner.y + 26f, inner.width - t.width - 10f, 30f), sub, StrewUI.SmallMuted);
                return inner.yMax;
            }
            float size = Mathf.Min(inner.width, 150f);
            var box = new Rect(inner.x + (inner.width - size) * 0.5f, inner.y, size, size);
            if (prefabs != null && prefabs.Length > 0) Mosaic(box, prefabs);
            else
            {
                StrewUI.RoundRect(box, StrewUI.Track, 12f, StrewUI.CardBorder, 1f);
                if (icon != null && Event.current.type == EventType.Repaint) GUI.DrawTexture(new Rect(box.center.x - 20f, box.center.y - 20f, 40f, 40f), icon, ScaleMode.ScaleToFit);
                else GUI.Label(box, "?", new GUIStyle(StrewUI.Title) { alignment = TextAnchor.MiddleCenter, fontSize = 34, normal = { textColor = StrewUI.Muted } });
            }
            float y = box.yMax + 10f;
            GUI.Label(new Rect(inner.x, y, inner.width, 20f), title, new GUIStyle(StrewUI.CardTitle) { fontSize = 13, clipping = TextClipping.Clip });
            var subStyle = new GUIStyle(StrewUI.SmallMuted) { wordWrap = true };
            float sh = subStyle.CalcHeight(new GUIContent(sub), inner.width);
            GUI.Label(new Rect(inner.x, y + 20f, inner.width, sh), sub, subStyle);
            return y + 20f + sh;
        }

        float BigCount(Rect inner, bool narrow, int n, string one = null, string many = null)
        {
            if (m_Mode == StrewMode.Array && m_Page == StrewPage.Mode && one == null) { one = "copy to build"; many = "copies to build"; }
            one ??= "object selected";
            many ??= "objects selected";
            var big = new GUIStyle(StrewUI.Title) { fontSize = narrow ? 26 : 44, alignment = TextAnchor.MiddleLeft, normal = { textColor = StrewUI.Accent } };
            if (narrow)
            {
                GUI.Label(new Rect(inner.x + 4f, inner.y, 60f, inner.height), n.ToString(), big);
                GUI.Label(new Rect(inner.x + 70f, inner.y + 14f, inner.width - 70f, 20f), n == 1 ? one : many, StrewUI.CardTitle);
                return inner.yMax;
            }
            GUI.Label(new Rect(inner.x, inner.y, inner.width, 54f), n.ToString(), big);
            GUI.Label(new Rect(inner.x, inner.y + 52f, inner.width, 20f), n == 1 ? one : many, StrewUI.CardTitle);
            return inner.y + 76f;
        }

        void Mosaic(Rect r, GameObject[] prefabs)
        {
            StrewUI.RoundRect(r, StrewUI.Track, 12f, StrewUI.CardBorder, 1f);
            int n = Mathf.Min(prefabs.Length, 4);
            if (n == 1) { Thumb(new Rect(r.x + 6f, r.y + 6f, r.width - 12f, r.height - 12f), prefabs[0], false); return; }
            float half = (r.width - 18f) * 0.5f;
            int rows = (n + 1) / 2;
            float top = r.y + (r.height - rows * half - (rows - 1) * 6f) * 0.5f;
            for (int i = 0; i < n; i++)
            {
                float rowX = (i / 2 == rows - 1 && n % 2 == 1) ? r.x + (r.width - half) * 0.5f : r.x + 6f + (i % 2) * (half + 6f);
                var cell = new Rect(rowX, top + (i / 2) * (half + 6f), half, half);
                Thumb(cell, prefabs[i]);
            }
            if (prefabs.Length > 4)
            {
                var badge = new Rect(r.xMax - 40f, r.yMax - 24f, 34f, 18f);
                StrewUI.RoundRect(badge, StrewUI.AccentDeep, 9f);
                GUI.Label(badge, "+" + (prefabs.Length - 4), StrewUI.BadgeText);
            }
        }

        static void Thumb(Rect r, GameObject prefab, bool frame = true)
        {
            if (frame) StrewUI.RoundRect(r, StrewUI.ButtonBg, 8f, StrewUI.CardBorder, 1f);
            if (prefab == null || Event.current.type != EventType.Repaint) return;
            Texture tex = AssetPreview.GetAssetPreview(prefab) ?? AssetPreview.GetMiniThumbnail(prefab);
            if (tex != null) GUI.DrawTexture(new Rect(r.x + 4f, r.y + 4f, r.width - 8f, r.height - 8f), tex, ScaleMode.ScaleToFit);
        }

        static void Stat(ref float y, Rect inner, string label, string value)
        {
            GUI.Label(new Rect(inner.x, y, 80f, 18f), label, StrewUI.SmallMuted);
            GUI.Label(new Rect(inner.x + 80f, y, inner.width - 80f, 18f), value, new GUIStyle(StrewUI.Small) { alignment = TextAnchor.MiddleRight });
            y += 18f;
        }

        void Controls(Rect r)
        {
            m_Col = Mathf.Max(220f, r.width - 24f - 14f);
            GUILayout.BeginArea(r);
            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUIStyle.none);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Space(12f);
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(m_Col)))
                {
                    GUILayout.Space(12f);
                    var s = StrewSettings.instance;
                    float lw = EditorGUIUtility.labelWidth;
                    EditorGUIUtility.labelWidth = 104f;
                    try
                    {
                        EditorGUI.BeginChangeCheck();
                        if (m_Page == StrewPage.Settings) DrawSettings(s);
                        else if (m_Page == StrewPage.Help) DrawHelp();
                        else
                        {
                            var info = Modes.First(x => x.Id == m_Mode);
                            ModeHeader(info);
                            switch (m_Mode)
                            {
                                case StrewMode.Place: DrawPlace(s); break;
                                case StrewMode.Paint: DrawPaint(s); break;
                                case StrewMode.Erase: DrawErase(s); break;
                                case StrewMode.Line: DrawLine(s); break;
                                case StrewMode.Drop: DrawDrop(); break;
                                case StrewMode.Arrange: DrawArrange(s); break;
                                case StrewMode.Swap: DrawSwap(s); break;
                                case StrewMode.Stamp: DrawStamp(s); break;
                                case StrewMode.Array: DrawArray(s); break;
                            }
                            GUILayout.Space(10f);
                            GUILayout.Label(info.Keys, StrewUI.SmallMuted);
                        }
                        if (EditorGUI.EndChangeCheck())
                        {
                            s.Commit();
                            SceneView.RepaintAll();
                        }
                    }
                    finally
                    {
                        EditorGUIUtility.labelWidth = lw;
                    }
                    GUILayout.Space(12f);
                }
            }
            EditorGUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void ModeHeader(ModeInfo info)
        {
            GUILayout.Label(info.Label, StrewUI.SectionTitle);
            GUILayout.Label(info.Blurb, StrewUI.SectionText);
            if (info.Tool)
            {
                bool on = ToolOn(info.Id);
                var r = GUILayoutUtility.GetRect(m_Col, 34f, GUILayout.Width(m_Col), GUILayout.Height(34f));
                var bg = on ? StrewUI.AccentSoft : new Color(StrewUI.Highlight.r, StrewUI.Highlight.g, StrewUI.Highlight.b, StrewUI.Pro ? 0.14f : 0.10f);
                StrewUI.RoundRect(r, bg, 9f, on ? StrewUI.Accent : StrewUI.Highlight, 1f);
                StrewUI.RoundRect(new Rect(r.x + 12f, r.center.y - 4f, 8f, 8f), on ? StrewUI.Accent : StrewUI.Highlight, 4f);
                GUI.Label(new Rect(r.x + 28f, r.y, r.width - 140f, r.height), on ? "On in the Scene view" : "Off", new GUIStyle(StrewUI.CardTitle) { alignment = TextAnchor.MiddleLeft });
                var b = new Rect(r.xMax - 104f, r.y + 6f, 96f, 22f);
                if (StrewUI.Pill(b, on ? "Stop" : "Start", !on, on ? "Back to Unity's Move tool" : "Turn this tool on")) Later(() => { if (on) StopTool(); else StartTool(info.Id); });
                GUILayout.Space(10f);
            }
            var s = StrewSettings.instance;
            bool needsPalette = m_Mode == StrewMode.Place || m_Mode == StrewMode.Paint || m_Mode == StrewMode.Erase || m_Mode == StrewMode.Line;
            if (needsPalette && (s.ActivePalette == null || s.ActivePalette.Count == 0)) Onboarding(s);
        }

        void Onboarding(StrewSettings s)
        {
            var r = GUILayoutUtility.GetRect(m_Col, 92f, GUILayout.Width(m_Col), GUILayout.Height(92f));
            StrewUI.RoundRect(r, StrewUI.CardBg, 10f, StrewUI.Highlight, 1f);
            GUI.Label(new Rect(r.x + 14f, r.y + 10f, r.width - 28f, 20f), "Start here", StrewUI.CardTitle);
            bool hasPal = s.ActivePalette != null;
            GUI.Label(new Rect(r.x + 14f, r.y + 30f, r.width - 28f, 16f), (hasPal ? "✓" : "1") + "  Make a palette, or pick one in the strip below", hasPal ? StrewUI.SmallMuted : StrewUI.Small);
            GUI.Label(new Rect(r.x + 14f, r.y + 48f, r.width - 28f, 16f), "2  Drag prefabs from the Project window onto the strip", hasPal ? StrewUI.Small : StrewUI.SmallMuted);
            if (!hasPal && StrewUI.Pill(new Rect(r.x + 14f, r.y + 66f, 120f, 20f), "New palette", true, "Create Assets/Strew Generated/Palettes/Strew Palette.asset"))
                Later(() =>
                {
                    s.ActivePalette = StrewPaletteUtility.CreateDefault();
                    s.ActiveGroup = "";
                    s.Commit();
                    StrewFeedback.Done("New palette: now drag prefabs onto the strip", false);
                });
            GUILayout.Space(10f);
        }

        void SubHead(string text)
        {
            GUILayout.Space(2f);
            GUILayout.Label(text, new GUIStyle(StrewUI.CardTitle) { fontSize = 11, normal = { textColor = StrewUI.Highlight } });
        }

        int Flow(string[] labels, bool[] on, string[] tips, bool[] enabled = null)
        {
            int clicked = -1;
            float x = 0f;
            EditorGUILayout.BeginHorizontal();
            for (int i = 0; i < labels.Length; i++)
            {
                float w = StrewUI.PillWidth(labels[i]);
                if (x > 0f && x + w > m_Col)
                {
                    GUILayout.FlexibleSpace();
                    EditorGUILayout.EndHorizontal();
                    GUILayout.Space(4f);
                    EditorGUILayout.BeginHorizontal();
                    x = 0f;
                }
                var r = GUILayoutUtility.GetRect(w, 22f, GUILayout.Width(w), GUILayout.Height(22f));
                r.y += 1f;
                r.height -= 2f;
                if (StrewUI.Pill(r, labels[i], on != null && on[i], tips != null ? tips[i] : null, enabled == null || enabled[i])) clicked = i;
                GUILayout.Space(4f);
                x += w + 4f;
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
            if (clicked >= 0) GUI.changed = true;
            return clicked;
        }

        static void ToggleRow(string label, ref bool a, string an, string at)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel(label);
                a = StrewUI.PillToggle(an, a, at);
                GUILayout.FlexibleSpace();
            }
        }

        void DrawPlace(StrewSettings s)
        {
            SubHead("Mount");
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel("Surface", "Auto: floors, walls and ceilings by how steep the surface is under the cursor.");
                s.Mount = (StrewMountMode)StrewUI.Segmented((int)s.Mount, new[] { "Auto", "Floor", "Wall", "Ceiling" },
                    new[] { "Floor, wall or ceiling by the surface angle", "Always stand on it", "Always hang it on the surface, facing out", "Always hang below it" });
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel("Wall facing", "Which side of the prefab faces out of the wall");
                bool wallish = s.Mount == StrewMountMode.Auto || s.Mount == StrewMountMode.Wall;
                s.WallFacing = (StrewWallFacing)StrewUI.Segmented((int)s.WallFacing, new[] { "Front", "Back", "Top" },
                    new[] { "The prefab's front (+Z) faces out: signs, lamps, paintings", "Its back faces out", "Its top faces out: plates, decals, vents" }, wallish);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel("Touches", "Nearest point: the side facing the surface touches it. Pivot: its pivot does.");
                s.RestOn = (StrewRestOn)StrewUI.Segmented((int)s.RestOn, new[] { "Nearest point", "Pivot" });
            }
            ToggleRow("Tilt", ref s.AlignToNormal, "Follow the surface", "Floors: tilt to slopes. Walls: lean with slanted walls. Ceilings: mount upside down. Off keeps it upright.");
            s.HeightOffset = StrewUI.Scrub("Height offset", "Extra lift along the up direction", s.HeightOffset, -1f, 1f, -1000f, 1000f, "0.##", " m", 0.01f);
            StrewUI.Hairline();

            SubHead("Rotation and scale");
            float step = s.SnapRotation ? s.RotationStep : 1f;
            s.Yaw = StrewUI.Scrub("Rotation", "Shift+Wheel in the Scene view. On walls it spins the prefab on the wall.", s.Yaw, -180f, 180f, -180f, 180f, "0", "°", step);
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel("Snap");
                s.SnapRotation = StrewUI.PillToggle($"Every {s.RotationStep:0}°", s.SnapRotation, "Rotation jumps in steps");
                GUILayout.Space(4f);
                s.RandomYaw = StrewUI.PillToggle("Random each time", s.RandomYaw, "A new random rotation after each placement");
                GUILayout.FlexibleSpace();
            }
            using (new EditorGUI.DisabledScope(!s.SnapRotation))
                s.RotationStep = StrewUI.Scrub("Snap step", "Rotation step in degrees", s.RotationStep, 1f, 90f, 1f, 180f, "0", "°", 1f);
            s.Scale = StrewUI.Scrub("Scale", "Ctrl+Wheel in the Scene view", s.Scale, 0.1f, 4f, 0.01f, 100f, "0.##", "×", 0.05f);
            StrewUI.Hairline();

            SubHead("Sockets");
            ToggleRow("Snap", ref s.SocketSnap, s.SocketSnap ? "Join to sockets" : "Off", "Near a free socket, the prefab joins it end to end: walls, pipes, fence runs. Tab picks another of its sockets.");
            using (new EditorGUI.DisabledScope(!s.SocketSnap))
            {
                ToggleRow("Auto sockets", ref s.SocketAuto, "On prefabs without any", "Prefabs with no Strew Socket get sockets at their ends, sides and top, from their bounds");
                s.SocketRadius = StrewUI.Scrub("Reach", "How close the cursor must be to a socket to join it", s.SocketRadius, 0.1f, 5f, 0.05f, 100f, "0.##", " m", 0.05f);
            }
            if (StrewPlaceTool.Snapped) StrewUI.Note("Joining: " + StrewPlaceTool.SnapInfo);
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel("Markers", "A Strew Socket is an empty child; its orange arrow (forward) points out of the piece.");
                if (StrewUI.PillButton("Add socket to selection", "Adds an empty Socket child to each selected object (do this in Prefab Mode)", Selection.gameObjects.Length > 0))
                    Later(() => EditorApplication.ExecuteMenuItem("GameObject/Strew/Add Socket"));
                GUILayout.FlexibleSpace();
            }
            StrewUI.Hairline();

            SubHead("Grid");
            ToggleRow("Snap to grid", ref s.SnapToGrid, s.SnapToGrid ? "On" : "Off", "Snap to a world grid on floors and gentle slopes");
            using (new EditorGUI.DisabledScope(!s.SnapToGrid))
                s.GridSize = StrewUI.Scrub("Grid size", "World grid cell size", s.GridSize, 0.1f, 10f, 0.01f, 1000f, "0.##", " m", 0.05f);
        }

        void DrawPaint(StrewSettings s)
        {
            SubHead("Preset");
            var presets = Presets();
            if (presets.Count > 0)
            {
                int hit = Flow(presets.Select(p => p.name).ToArray(), presets.Select(p => p == s.ActivePreset).ToArray(), presets.Select(p => AssetDatabase.GetAssetPath(p)).ToArray());
                if (hit >= 0)
                {
                    var pick = presets[hit];
                    Later(() => { StrewBrushPresets.Apply(pick, s); StrewFeedback.Done($"Brush preset: {pick.name}", false); SceneView.RepaintAll(); });
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                bool modified = StrewBrushPresets.IsModified(s.ActivePreset, s);
                if (s.ActivePreset != null)
                    GUILayout.Label(modified ? $"{s.ActivePreset.name} · changed" : $"{s.ActivePreset.name} · saved", modified ? new GUIStyle(StrewUI.SmallMuted) { normal = { textColor = StrewUI.Highlight } } : StrewUI.SmallMuted, GUILayout.Height(22f));
                GUILayout.FlexibleSpace();
                if (StrewUI.PillButton("Save", "Save the brush into the active preset", s.ActivePreset != null && modified))
                    Later(() => { StrewBrushPresets.Overwrite(s.ActivePreset, s); StrewFeedback.Done($"Saved {s.ActivePreset.name}", false); });
                if (StrewUI.PillButton("Save as new…", "Save the brush as a new preset"))
                    Later(() => { var p = StrewBrushPresets.SaveAsWithDialog(s); if (p != null) StrewFeedback.Done($"Saved new preset {p.name}", false); });
            }
            StrewUI.Hairline();

            SubHead("Brush");
            s.BrushRadius = StrewUI.Scrub("Radius", "Ctrl+Wheel in the Scene view", s.BrushRadius, 0.1f, 30f, 0.1f, 500f, "0.#", " m", 0.1f);
            s.BrushDensity = StrewUI.Scrub("Density", "Objects per square metre the brush fills up to", s.BrushDensity, 0.01f, 5f, 0.001f, 100f, "0.##", " /m²", 0.01f);
            s.BrushSpacing = StrewUI.Scrub("Min spacing", "No two objects closer than this", s.BrushSpacing, 0f, 10f, 0f, 100f, "0.##", " m", 0.05f);
            float perDab = s.BrushDensity * Mathf.PI * s.BrushRadius * s.BrushRadius;
            float maxBySpacing = s.BrushSpacing > 0f ? 0.55f * s.BrushRadius * s.BrushRadius / (0.25f * s.BrushSpacing * s.BrushSpacing) : float.PositiveInfinity;
            if (perDab > maxBySpacing) StrewUI.Note($"Wants about {perDab:0} per dab, but the spacing fits roughly {maxBySpacing:0}. Lower one of them.", true);
            StrewUI.Hairline();

            SubHead("Variation");
            var hitV = Flow(new[] { "Align to surface", "Random rotation", "Tint" }, new[] { s.BrushAlignToNormal, s.BrushRandomYaw, s.BrushTint },
                new[] { "Tilt each object to the surface", "Each object gets a random rotation", "Random colour between the two swatches, no material copies" });
            if (hitV == 0) s.BrushAlignToNormal = !s.BrushAlignToNormal;
            if (hitV == 1) s.BrushRandomYaw = !s.BrushRandomYaw;
            if (hitV == 2) s.BrushTint = !s.BrushTint;
            s.BrushScaleMin = StrewUI.Scrub("Smallest", "Random scale range: low end", s.BrushScaleMin, 0.05f, 4f, 0.01f, 100f, "0.##", "×", 0.05f);
            s.BrushScaleMax = Mathf.Max(s.BrushScaleMin, StrewUI.Scrub("Largest", "Random scale range: high end", s.BrushScaleMax, 0.05f, 4f, 0.01f, 100f, "0.##", "×", 0.05f));
            using (new EditorGUI.DisabledScope(!s.BrushTint))
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel("Tint range");
                s.BrushTintA = EditorGUILayout.ColorField(GUIContent.none, s.BrushTintA, false, false, false, GUILayout.Width(40f), GUILayout.Height(18f));
                var sw = GUILayoutUtility.GetRect(30f, 18f, GUILayout.ExpandWidth(true), GUILayout.Height(18f));
                if (s.BrushTint) StrewUI.Swatch(new Rect(sw.x + 4f, sw.y + 2f, sw.width - 8f, 14f), s.BrushTintA, s.BrushTintB);
                s.BrushTintB = EditorGUILayout.ColorField(GUIContent.none, s.BrushTintB, false, false, false, GUILayout.Width(40f), GUILayout.Height(18f));
            }
            StrewUI.Hairline();

            SubHead("Where it may land");
            s.BrushSlopeMin = StrewUI.Scrub("Flattest", "Only surfaces at least this steep", s.BrushSlopeMin, 0f, 90f, 0f, 90f, "0", "°", 1f);
            s.BrushSlopeMax = Mathf.Max(s.BrushSlopeMin, StrewUI.Scrub("Steepest", "Only surfaces at most this steep", s.BrushSlopeMax, 0f, 90f, 0f, 90f, "0", "°", 1f));
            var hitW = Flow(new[] { "Height band", "Land on painted", "Group in parent", "Settle with physics" }, new[] { s.BrushUseHeight, s.BrushLandOnStrewn, s.BrushGroup, s.BrushSettle },
                new[] { "Only between two world heights", "New objects may land on ones already painted", "Painted objects go under a \"Strew · palette\" object", "After each stroke, let the new objects tumble and settle with physics (its own Undo)" });
            if (hitW == 0) s.BrushUseHeight = !s.BrushUseHeight;
            if (hitW == 1) s.BrushLandOnStrewn = !s.BrushLandOnStrewn;
            if (hitW == 2) s.BrushGroup = !s.BrushGroup;
            if (hitW == 3) s.BrushSettle = !s.BrushSettle;
            using (new EditorGUI.DisabledScope(!s.BrushUseHeight))
            {
                s.BrushHeightMin = StrewUI.Scrub("Lowest", "Height band: bottom (world metres)", s.BrushHeightMin, -100f, 100f, -100000f, 100000f, "0.#", " m", 0.5f);
                s.BrushHeightMax = Mathf.Max(s.BrushHeightMin, StrewUI.Scrub("Highest", "Height band: top (world metres)", s.BrushHeightMax, -100f, 100f, -100000f, 100000f, "0.#", " m", 0.5f));
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel("Terrain layers", "Paint only on (or never on) chosen terrain textures, e.g. grass but not the road");
                s.BrushLayerMode = (StrewLayerMode)StrewUI.Segmented((int)s.BrushLayerMode, new[] { "Any", "Only on", "Never on" },
                    new[] { "Ignore terrain textures", "Only where the chosen layers are painted", "Everywhere except the chosen layers" });
            }
            m_SceneLayers ??= StrewTerrainLayers.InScene();
            using (new EditorGUI.DisabledScope(s.BrushLayerMode == StrewLayerMode.Any))
            {
                if (m_SceneLayers.Count == 0) StrewUI.Note("No terrain layers in the open scene.");
                else
                {
                    var names = m_SceneLayers.Select(l => l.name).ToArray();
                    var on = m_SceneLayers.Select(l => s.BrushLayers.Contains(l)).ToArray();
                    int hitL = Flow(names, on, m_SceneLayers.Select(l => "Terrain layer " + l.name).ToArray(), m_SceneLayers.Select(_ => s.BrushLayerMode != StrewLayerMode.Any).ToArray());
                    if (hitL >= 0)
                    {
                        var layer = m_SceneLayers[hitL];
                        if (!s.BrushLayers.Remove(layer)) s.BrushLayers.Add(layer);
                    }
                    s.BrushLayerThreshold = StrewUI.Scrub("Layer strength", "How strongly a layer must be painted at a spot to count", s.BrushLayerThreshold, 0.05f, 1f, 0f, 1f, "0.##", "", 0.05f);
                    ToggleRow("Off terrain", ref s.BrushLayersOnMeshes, s.BrushLayersOnMeshes ? "Paint on meshes too" : "Terrain only", "With a layer filter on, may the brush still paint on meshes and other non-terrain surfaces?");
                }
            }
        }

        void DrawLine(StrewSettings s)
        {
            var plan = StrewLineTool.CurrentPlan(out var poly);
            SubHead("Line");
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel("Source", "Clicked points: draw it in the Scene. Path object: children, a Line Renderer, or a Spline");
                int src = StrewUI.Segmented(s.LineFromPath ? 1 : 0, new[] { "Clicked points", "Path object" });
                if (src != (s.LineFromPath ? 1 : 0)) { s.LineFromPath = src == 1; StrewLineTool.Invalidate(); }
            }
            if (s.LineFromPath)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    StrewUI.RowLabel("Path", "An object whose children are the points, a Line Renderer, or a Spline Container (Splines package)");
                    EditorGUI.BeginChangeCheck();
                    StrewLineTool.PathObject = (GameObject)EditorGUILayout.ObjectField(StrewLineTool.PathObject, typeof(GameObject), true, GUILayout.Height(18f));
                    if (EditorGUI.EndChangeCheck()) StrewLineTool.Invalidate();
                }
#if !STREW_SPLINES
                StrewUI.Note("Install Unity's Splines package to follow Spline Containers as well.");
#endif
            }
            string summary = poly.Count >= 2 ? $"{plan.Count} objects along {StrewLine.Length(poly):0.#} m" : s.LineFromPath ? "Pick a path object" : $"{StrewLineTool.Points.Count} point{(StrewLineTool.Points.Count == 1 ? "" : "s")}: click at least 2 in the Scene";
            GUILayout.Label(summary, new GUIStyle(StrewUI.CardTitle) { fontSize = 12 });
            using (new EditorGUILayout.HorizontalScope())
            {
                if (StrewUI.BigButton(new GUIContent($"Build {plan.Count}", StrewUI.Icon("type:LineRenderer", "Prefab Icon"), "Place them all (Enter in the Scene view); one Undo"), plan.Count > 0, plan.Count > 0, 36f)) Later(() => StrewLineTool.BuildNow());
                GUILayout.Space(6f);
                if (StrewUI.BigButton(new GUIContent("Re-roll", "New random picks and jitter for the same line"), false, plan.Count > 0, 36f, 90f)) Later(StrewLineTool.Reroll);
                if (!s.LineFromPath)
                {
                    GUILayout.Space(6f);
                    if (StrewUI.BigButton(new GUIContent("Undo point"), false, StrewLineTool.Points.Count > 0, 36f, 100f)) Later(StrewLineTool.RemoveLast);
                    GUILayout.Space(6f);
                    if (StrewUI.BigButton(new GUIContent("Clear"), false, StrewLineTool.Points.Count > 0, 36f, 70f)) Later(StrewLineTool.ClearPoints);
                }
            }
            StrewUI.Hairline();

            SubHead("Spacing");
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel("By");
                s.LineUseCount = StrewUI.Segmented(s.LineUseCount ? 1 : 0, new[] { "Distance", "Count" }, new[] { "One object every N metres", "A fixed number spread evenly" }) == 1;
            }
            if (s.LineUseCount) s.LineCount = Mathf.RoundToInt(StrewUI.Scrub("Count", "How many objects along the line", s.LineCount, 2f, 100f, 1f, StrewLine.MaxObjects, "0", "", 1f));
            else s.LineSpacing = StrewUI.Scrub("Every", "Distance between objects along the line", s.LineSpacing, 0.2f, 20f, 0.05f, 1000f, "0.##", " m", 0.05f);
            var hitS = Flow(new[] { "Smooth curve", "Closed loop" }, new[] { s.LineSmooth, s.LineClosed }, new[] { "Round the corners between clicked points", "Join the last point back to the first" });
            if (hitS == 0) s.LineSmooth = !s.LineSmooth;
            if (hitS == 1) s.LineClosed = !s.LineClosed;
            StrewUI.Hairline();

            SubHead("Objects");
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel("Pick", "Which prefab goes at each spot");
                s.LinePick = (StrewLinePick)StrewUI.Segmented((int)s.LinePick, new[] { "Active prefab", "Random", "In order" },
                    new[] { "The prefab picked in the strip", "Weighted random from the palette (and group)", "Cycle through the palette: post, rail, post, rail…" });
            }
            var hitO = Flow(new[] { "Face along line", "Follow the surface", "Drop to ground" }, new[] { s.LineFaceAlong, s.LineAlign, s.LineGround },
                new[] { "Each object faces the line direction", "Tilt each one to the slope", "Settle each object on the surface below its spot" });
            if (hitO == 0) s.LineFaceAlong = !s.LineFaceAlong;
            if (hitO == 1) s.LineAlign = !s.LineAlign;
            if (hitO == 2) s.LineGround = !s.LineGround;
            s.LineTurn = StrewUI.Scrub("Turn", "Extra rotation for every object (e.g. 90° for models built along X)", s.LineTurn, -180f, 180f, -180f, 180f, "0", "°", 15f);
            s.LineJitter = StrewUI.Scrub("Wobble", "Random rotation ± this much", s.LineJitter, 0f, 45f, 0f, 180f, "0", "°", 1f);
            s.LineScaleMin = StrewUI.Scrub("Smallest", "Random scale range: low end", s.LineScaleMin, 0.1f, 3f, 0.01f, 100f, "0.##", "×", 0.05f);
            s.LineScaleMax = Mathf.Max(s.LineScaleMin, StrewUI.Scrub("Largest", "Random scale range: high end", s.LineScaleMax, 0.1f, 3f, 0.01f, 100f, "0.##", "×", 0.05f));
            if (GUI.changed) StrewLineTool.Invalidate();
        }

        void DrawStamp(StrewSettings s)
        {
            var roots = StrewStamps.Roots(Selection.gameObjects);
            SubHead("Make a stamp");
            GUILayout.Label(roots.Count == 0
                ? "Arrange a few objects by hand: rocks round a fire, a table with chairs, a pile of crates. Select them, then save them here as one stamp."
                : $"{roots.Count} object{(roots.Count == 1 ? "" : "s")} selected. Each one becomes a piece; the stamp's pivot sits on the ground under their middle.", StrewUI.SmallMuted);
            GUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel("Name", "Saved as Assets/Strew Generated/Stamps/<name>.prefab");
                var fr = GUILayoutUtility.GetRect(10f, 20f, GUILayout.ExpandWidth(true), GUILayout.Height(20f));
                m_StampName = EditorGUI.TextField(fr, m_StampName);
                if (string.IsNullOrEmpty(m_StampName) && Event.current.type == EventType.Repaint)
                    GUI.Label(new Rect(fr.x + 4f, fr.y, fr.width - 8f, fr.height), StrewStamps.DefaultName(roots), StrewUI.SmallMuted);
            }
            ToggleRow("Palette", ref s.StampAddToPalette, "Add to the \"" + StrewStamps.PaletteGroup + "\" group", "Puts the new stamp in the active palette, ready for Place, Paint and Line");
            GUILayout.Space(2f);
            if (StrewUI.BigButton(new GUIContent(roots.Count > 0 ? $"Save {roots.Count} as a stamp" : "Save selection as a stamp", StrewUI.Icon("PrefabVariant Icon", "Prefab Icon"), "Your objects stay where they are"), true, roots.Count > 0, 36f))
            {
                string name = m_StampName;
                bool add = s.StampAddToPalette;
                Later(() => { if (StrewStamps.CaptureSelection(name, add) != null) { m_StampName = ""; m_Stamps = null; } });
            }
            StrewUI.Hairline();

            SubHead("Stamps");
            if (m_Stamps == null) m_Stamps = StrewStamps.InProject();
            m_Stamps.RemoveAll(x => x == null);
            if (m_Stamps.Count == 0) StrewUI.Note("No stamps yet. Saved stamps show up here and in Assets/Strew Generated/Stamps.");
            else
            {
                const float tile = 60f;
                int perRow = Mathf.Max(1, Mathf.FloorToInt((m_Col + 6f) / (tile + 6f)));
                for (int i = 0; i < m_Stamps.Count; i += perRow)
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        for (int j = i; j < Mathf.Min(i + perRow, m_Stamps.Count); j++)
                        {
                            var go = m_Stamps[j];
                            var r = GUILayoutUtility.GetRect(tile, tile + 16f, GUILayout.Width(tile), GUILayout.Height(tile + 16f));
                            bool on = s.ActivePrefab == go;
                            var box = new Rect(r.x, r.y, tile, tile);
                            StrewUI.RoundRect(box, on ? StrewUI.AccentSoft : StrewUI.ButtonBg, 10f, on ? StrewUI.Accent : StrewUI.CardBorder, on ? 2f : 1f);
                            Thumb(new Rect(box.x + 2f, box.y + 2f, box.width - 4f, box.height - 4f), go, false);
                            GUI.Label(new Rect(r.x, box.yMax + 1f, tile, 14f), StrewUI.Fit(go.name, StrewUI.SmallMuted, tile), new GUIStyle(StrewUI.SmallMuted) { alignment = TextAnchor.MiddleCenter });
                            EditorGUIUtility.AddCursorRect(r, MouseCursor.Link);
                            if (GUI.Button(r, new GUIContent("", go.name), GUIStyle.none)) { s.ActivePrefab = go; GUI.changed = true; }
                            GUILayout.Space(6f);
                        }
                        GUILayout.FlexibleSpace();
                    }
                    GUILayout.Space(4f);
                }
            }

            var cur = StrewStamps.IsStamp(s.ActivePrefab) ? s.ActivePrefab : null;
            if (cur == null) return;
            var st = cur.GetComponent<StrewStamp>();
            StrewUI.Hairline();
            SubHead("How " + cur.name + " lands");
            bool conform = st.Conform, tilt = st.Tilt;
            float drop = st.DropOut, turn = st.PieceTurn, size = st.PieceScale;
            EditorGUI.BeginChangeCheck();
            ToggleRow("Ground", ref conform, "Each piece finds the ground", "Every piece settles onto the surface under it, keeping the height it had when you saved the stamp. Off: the stamp lands as one rigid piece.");
            using (new EditorGUI.DisabledScope(!conform))
                ToggleRow("Tilt", ref tilt, "Tilt pieces with the slope", "Pieces lean with the ground under them instead of staying upright");
            int linked;
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel("Copies", "Linked copies update when you edit the stamp prefab. Separate copies can vary.");
                linked = StrewUI.Segmented(st.KeepLinked ? 1 : 0, new[] { "Separate", "Linked" },
                    new[] { "Each copy is unpacked: its pieces stay prefabs, and it can vary", "Copies stay instances of the stamp prefab; edit the stamp to change them all" });
            }
            using (new EditorGUI.DisabledScope(linked == 1))
                drop = StrewUI.Scrub("Leave out", "Chance that each piece is skipped in a copy (Separate copies only)", drop * 100f, 0f, 90f, 0f, 90f, "0", "%", 5f) / 100f;
            turn = StrewUI.Scrub("Turn pieces", "Random turn per piece, either way", turn, 0f, 180f, 0f, 180f, "0", "°", 5f);
            size = StrewUI.Scrub("Size pieces", "Random size change per piece, either way", size * 100f, 0f, 50f, 0f, 90f, "0", "%", 5f) / 100f;
            if (EditorGUI.EndChangeCheck())
                StrewStamps.Edit(cur, "Edit Strew Stamp", x => { x.Conform = conform; x.Tilt = tilt; x.KeepLinked = linked == 1; x.DropOut = Mathf.Clamp(drop, 0f, 0.9f); x.PieceTurn = turn; x.PieceScale = Mathf.Clamp(size, 0f, 0.9f); });

            StrewUI.Hairline();
            SubHead("Use it");
            var pal = s.ActivePalette;
            bool inGroup = pal != null && pal.HasGroup(StrewStamps.PaletteGroup);
            int use = Flow(new[] { "Place it", "Run a line of it", "Paint the Stamps group" }, null,
                new[] { "Click to place this stamp", "Line tool, placing only this stamp", inGroup ? "Paint with every stamp in the palette's Stamps group" : "Add stamps to the palette's Stamps group first" },
                new[] { true, true, inGroup });
            if (use == 0) Pick(StrewMode.Place);
            else if (use == 1) { s.LinePick = StrewLinePick.ActivePrefab; Pick(StrewMode.Line); }
            else if (use == 2) { s.ActiveGroup = StrewStamps.PaletteGroup; Pick(StrewMode.Paint); }
        }

        static int IntScrub(string label, string tip, int v, int min, int max) =>
            Mathf.RoundToInt(StrewUI.Scrub(label, tip, v, min, max, 1f, StrewArray.MaxCopies, "0", "", 1f));

        void DrawArray(StrewSettings s)
        {
            var src = StrewArray.Sources(Selection.gameObjects);
            if (src.Count == 0) { StrewUI.Note("Select the object (or group of objects) to repeat. It stays put; copies are added around it.", true); GUILayout.Space(6f); }
            SubHead("Shape");
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel("Repeat as");
                s.ArrayShape = (StrewArrayShape)StrewUI.Segmented((int)s.ArrayShape, new[] { "Grid", "Ring", "Chain" },
                    new[] { "Rows, columns and layers", "Round a centre in front of it, like chairs round a table", "End to end, joined by its sockets: walls, pipes, rails" });
            }
            switch (s.ArrayShape)
            {
                case StrewArrayShape.Grid:
                    s.ArrayCountX = IntScrub("Across (X)", "Copies along X, counting the original", s.ArrayCountX, 1, 20);
                    s.ArrayCountZ = IntScrub("Deep (Z)", "Copies along Z, counting the original", s.ArrayCountZ, 1, 20);
                    s.ArrayCountY = IntScrub("Stacked (Y)", "Layers upward, counting the original", s.ArrayCountY, 1, 10);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        StrewUI.RowLabel("Spacing");
                        s.ArrayBySize = StrewUI.Segmented(s.ArrayBySize ? 0 : 1, new[] { "Its size + gap", "Fixed" }, new[] { "Step by the selection's own size plus a gap", "Step by a fixed distance" }) == 0;
                    }
                    if (s.ArrayBySize)
                    {
                        s.ArrayGap.x = StrewUI.Scrub("Gap X", "Space between copies along X", s.ArrayGap.x, -1f, 5f, -100f, 100f, "0.##", " m", 0.05f);
                        s.ArrayGap.z = StrewUI.Scrub("Gap Z", "Space between copies along Z", s.ArrayGap.z, -1f, 5f, -100f, 100f, "0.##", " m", 0.05f);
                        s.ArrayGap.y = StrewUI.Scrub("Gap Y", "Space between layers", s.ArrayGap.y, -1f, 5f, -100f, 100f, "0.##", " m", 0.05f);
                    }
                    else
                    {
                        s.ArraySpacing.x = StrewUI.Scrub("Step X", "Distance between copies along X", s.ArraySpacing.x, 0.1f, 20f, -1000f, 1000f, "0.##", " m", 0.1f);
                        s.ArraySpacing.z = StrewUI.Scrub("Step Z", "Distance between copies along Z", s.ArraySpacing.z, 0.1f, 20f, -1000f, 1000f, "0.##", " m", 0.1f);
                        s.ArraySpacing.y = StrewUI.Scrub("Step Y", "Distance between layers", s.ArraySpacing.y, 0.1f, 20f, -1000f, 1000f, "0.##", " m", 0.1f);
                    }
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        StrewUI.RowLabel("Axes");
                        s.ArrayLocal = StrewUI.Segmented(s.ArrayLocal ? 0 : 1, new[] { "Its own", "World" }, new[] { "Rows follow the object's rotation", "Rows follow world X and Z" }) == 0;
                    }
                    ToggleRow("Origin", ref s.ArrayCentered, "Centre on the original", "Off: the original is the corner. On: the grid is centred on it.");
                    break;
                case StrewArrayShape.Ring:
                    s.ArrayRingCount = IntScrub("Count", "How many round the ring, counting the original", s.ArrayRingCount, 2, 36);
                    s.ArrayRingRadius = StrewUI.Scrub("Radius", "Distance from the original to the centre, which is in front of it", s.ArrayRingRadius, 0.2f, 20f, 0.01f, 1000f, "0.##", " m", 0.1f);
                    s.ArrayRingArc = StrewUI.Scrub("Arc", "360°: a full ring. Less: spread evenly over the arc", s.ArrayRingArc, 10f, 360f, 1f, 360f, "0", "°", 5f);
                    ToggleRow("Facing", ref s.ArrayFaceCenter, "Face the centre", "Each copy turns to face the centre, like chairs round a table. Off keeps the original's rotation.");
                    break;
                case StrewArrayShape.Chain:
                {
                    s.ArrayChainCount = IntScrub("Count", "Pieces in the run, counting the original", s.ArrayChainCount, 2, 50);
                    var socks = src.Count > 0 ? StrewArray.ChainSockets(StrewArray.Pivot(src), src, true) : new List<StrewSocketInfo>();
                    if (socks.Count >= 2)
                    {
                        int def = StrewArray.DefaultFrom(socks);
                        int cur = s.ArrayChainFrom >= 0 && s.ArrayChainFrom < socks.Count ? s.ArrayChainFrom : def;
                        SubHead("Grow from");
                        int hit = Flow(socks.Select(x => x.Name).ToArray(), socks.Select((x, i) => i == cur).ToArray(), socks.Select(x => x.Auto ? "Automatic socket from the bounds" : "Strew Socket in the prefab").ToArray());
                        if (hit >= 0) s.ArrayChainFrom = hit;
                        if (socks[0].Auto) StrewUI.Note("No Strew Sockets on this object, so its bounds give the ends. Add sockets in Prefab Mode for exact joins.");
                    }
                    else if (src.Count > 0) StrewUI.Note("This needs at least two sockets to join end to end.", true);
                    s.ArrayChainBend = StrewUI.Scrub("Bend", "Turn at every joint, for curves and circles", s.ArrayChainBend, -90f, 90f, -180f, 180f, "0.#", "°", 1f);
                    break;
                }
            }
            StrewUI.Hairline();

            SubHead("Variation and ground");
            ToggleRow("Ground", ref s.ArrayGround, "Follow the ground", "Each copy moves up or down to keep the original's height over the ground under it");
            s.ArraySkip = StrewUI.Scrub("Leave out", "Chance that each copy is skipped", s.ArraySkip * 100f, 0f, 90f, 0f, 95f, "0", "%", 5f) / 100f;
            s.ArrayJitter = StrewUI.Scrub("Nudge", "Random sideways offset per copy", s.ArrayJitter, 0f, 2f, 0f, 100f, "0.##", " m", 0.05f);
            s.ArrayYawJitter = StrewUI.Scrub("Turn", "Random turn per copy, either way", s.ArrayYawJitter, 0f, 180f, 0f, 180f, "0", "°", 5f);
            s.ArrayScaleMin = StrewUI.Scrub("Smallest", "Random size per copy: lowest", s.ArrayScaleMin, 0.1f, 2f, 0.01f, 100f, "0.##", "×", 0.05f);
            s.ArrayScaleMax = Mathf.Max(s.ArrayScaleMin, StrewUI.Scrub("Largest", "Random size per copy: highest", s.ArrayScaleMax, 0.1f, 2f, 0.01f, 100f, "0.##", "×", 0.05f));
            ToggleRow("Hierarchy", ref s.ArrayGroup, "Group the copies", "Puts the copies under one Strew · Array object next to the original");
            StrewUI.Hairline();

            int n = StrewArrayPreview.Current.Count;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (StrewUI.BigButton(new GUIContent(n > 0 ? $"Build {n} cop{(n == 1 ? "y" : "ies")}" : "Build", StrewUI.Icon("GridLayoutGroup Icon"), "One Undo"), true, src.Count > 0 && n > 0, 36f))
                    Later(() => StrewArrayPreview.BuildNow());
                GUILayout.Space(6f);
                bool random = s.ArraySkip > 0f || s.ArrayJitter > 0f || s.ArrayYawJitter > 0f || s.ArrayScaleMin != s.ArrayScaleMax;
                if (StrewUI.BigButton(new GUIContent("Re-roll"), false, random, 36f, 90f)) { StrewArrayPreview.Seed++; GUI.changed = true; }
            }
        }

        static Color ColorRow(string label, string tip, Color value, ref bool changed)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel(label, tip);
                EditorGUI.BeginChangeCheck();
                var c = EditorGUILayout.ColorField(GUIContent.none, value, true, false, false, GUILayout.Width(120f), GUILayout.Height(20f));
                if (EditorGUI.EndChangeCheck()) { value = c; value.a = 1f; changed = true; }
                GUILayout.Space(8f);
                GUILayout.Label("#" + ColorUtility.ToHtmlStringRGB(value), StrewUI.SmallMuted, GUILayout.Height(20f));
                GUILayout.FlexibleSpace();
            }
            return value;
        }

        void DrawErase(StrewSettings s)
        {
            SubHead("Eraser");
            s.BrushRadius = StrewUI.Scrub("Radius", "Ctrl+Wheel in the Scene view", s.BrushRadius, 0.1f, 30f, 0.1f, 500f, "0.#", " m", 0.1f);
            GUILayout.Space(4f);
            StrewUI.Note("Removes only prefabs from " + (s.EffectiveGroup.Length > 0 ? $"the \"{s.EffectiveGroup}\" group" : "this palette") + " inside the circle. Everything else stays.");
            StrewUI.Note("While painting, hold Shift to erase without switching modes.");
        }

        void DrawDrop()
        {
            int n = StrewArrangeCommands.Targets.Length;
            SubHead("Drop the selection");
            using (new EditorGUILayout.HorizontalScope())
            {
                if (StrewUI.BigButton(new GUIContent("Drop to ground", StrewUI.Icon("type:Rigidbody", "MoveTool"), "End in the Scene view"), false, n > 0, 40f)) Later(() => StrewDrop.DropSelection(false));
                GUILayout.Space(6f);
                if (StrewUI.BigButton(new GUIContent("Drop and align", StrewUI.Icon("type:Rigidbody", "MoveTool"), "Shift+End in the Scene view"), false, n > 0, 40f)) Later(() => StrewDrop.DropSelection(true));
            }
            if (n == 0) { GUILayout.Space(4f); StrewUI.Note("Select the objects to drop first.", true); }
            StrewUI.Hairline();

            SubHead("Physics drop");
            GUILayout.Label("Let the selection fall, tumble and come to rest against each other and the ground. Works on surfaces without colliders too.", StrewUI.SmallMuted);
            var s = StrewSettings.instance;
            var run = StrewPhysicsDrop.Current;
            using (new EditorGUI.DisabledScope(run != null))
            {
                s.PhysicsDropHeight = StrewUI.Scrub("Drop from", "Lift everything first so it falls and tumbles", s.PhysicsDropHeight, 0f, 5f, 0f, 100f, "0.#", " m", 0.1f);
                s.PhysicsMaxSeconds = StrewUI.Scrub("Time limit", "Stops early when everything is at rest", s.PhysicsMaxSeconds, 1f, 10f, 0.5f, 60f, "0.#", " s", 0.5f);
                ToggleRow("Start", ref s.PhysicsTumble, "Tumble", "Give each object a random spin as it starts falling");
            }
            if (run == null)
            {
                if (StrewUI.BigButton(new GUIContent("Physics drop", StrewUI.Icon("type:Rigidbody", "MoveTool"), "Watch the selection fall and settle; one Undo"), false, n > 0, 40f))
                    Later(StrewPhysicsDrop.DropSelection);
            }
            else
            {
                var bar = GUILayoutUtility.GetRect(m_Col, 24f, GUILayout.Width(m_Col), GUILayout.Height(24f));
                StrewUI.RoundRect(bar, StrewUI.Track, 6f, StrewUI.CardBorder, 1f);
                StrewUI.RoundRect(new Rect(bar.x + 1f, bar.y + 1f, Mathf.Max(10f, (bar.width - 2f) * run.Progress), bar.height - 2f), StrewUI.Accent, 5f);
                GUI.Label(bar, $"Simulating {run.Count} · {run.Seconds:0.0} s", new GUIStyle(StrewUI.BadgeText) { normal = { textColor = StrewUI.TextColor } });
                GUILayout.Space(6f);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (StrewUI.BigButton(new GUIContent("Keep it now"), true, true, 30f)) Later(() => StrewPhysicsDrop.End(true));
                    GUILayout.Space(6f);
                    if (StrewUI.BigButton(new GUIContent("Cancel"), false, true, 30f)) Later(() => StrewPhysicsDrop.End(false));
                }
            }
            StrewUI.Hairline();
            SubHead("How it lands");
            Bullet("Moves straight down until the object's real lowest point touches the surface.");
            Bullet("Lifts objects that are sunk up to half their height.");
            Bullet("Ignores the selection itself, so a stack all reaches the ground.");
            Bullet("Nothing below? It's left alone and counted in the result line.");
            Bullet("Physics drop adds temporary colliders and bodies only while it runs, then removes them.");
        }

        static void Bullet(string text) => GUILayout.Label("•  " + text, StrewUI.Bullet);

        void DrawArrange(StrewSettings s)
        {
            int n = StrewArrangeCommands.Targets.Length;
            SubHead("Align");
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel("Relative to", "Selection: the bounds of everything. Active object: the last one clicked stays put.");
                s.ArrangeAlignTo = (StrewAlignTo)StrewUI.Segmented((int)s.ArrangeAlignTo, new[] { "Selection", "Active object" });
            }
            string[] edges = { "Min", "Center", "Max" };
            float bw = Mathf.Floor((m_Col - 104f - 8f) / 3f);
            foreach (StrewAxis axis in Enum.GetValues(typeof(StrewAxis)))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    StrewUI.RowLabel(axis.ToString());
                    for (int i = 0; i < 3; i++)
                    {
                        var r = GUILayoutUtility.GetRect(bw, 22f, GUILayout.Width(bw), GUILayout.Height(22f));
                        r.y += 1f; r.height -= 2f; r.width -= 4f;
                        var a = axis; var ed = (StrewAlignEdge)i;
                        if (StrewUI.Pill(r, edges[i], false, $"Align {axis} {edges[i]}", n >= 2)) Later(() => StrewArrangeCommands.Align(a, ed));
                    }
                }
            }
            if (n < 2) StrewUI.Note("Select 2 or more objects to align.", true);
            StrewUI.Hairline();

            SubHead("Distribute");
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel("Even", "Centers: equal steps. Gaps: equal empty space between objects.");
                s.ArrangeDistribute = (StrewDistributeMode)StrewUI.Segmented((int)s.ArrangeDistribute, new[] { "Centers", "Gaps" });
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel("Along");
                foreach (StrewAxis axis in Enum.GetValues(typeof(StrewAxis)))
                {
                    var r = GUILayoutUtility.GetRect(bw, 22f, GUILayout.Width(bw), GUILayout.Height(22f));
                    r.y += 1f; r.height -= 2f; r.width -= 4f;
                    var a = axis;
                    if (StrewUI.Pill(r, axis.ToString(), false, $"Spread evenly along {axis}; the two ends stay put", n >= 3)) Later(() => StrewArrangeCommands.Distribute(a));
                }
            }
            if (n < 3) StrewUI.Note("Select 3 or more objects to distribute.", true);
            StrewUI.Hairline();

            SubHead("Line up");
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel("Path", "An object whose children are the path points, or a Line Renderer");
                StrewArrangeGUI.PathObject = (GameObject)EditorGUILayout.ObjectField(StrewArrangeGUI.PathObject, typeof(GameObject), true, GUILayout.Height(18f));
            }
            var hit = Flow(new[] { "Face along path", "Drop to ground" }, new[] { s.ArrangeFacePath, s.ArrangeDropOnPath }, new[] { "Turn each object to face the path direction", "Settle each object on the surface below its spot" });
            if (hit == 0) s.ArrangeFacePath = !s.ArrangeFacePath;
            if (hit == 1) s.ArrangeDropOnPath = !s.ArrangeDropOnPath;
            using (new EditorGUILayout.HorizontalScope())
            {
                var path = StrewArrangeGUI.PathObject;
                if (StrewUI.BigButton(new GUIContent("Along path"), false, path != null && n >= 1, 30f)) Later(() => StrewArrangeCommands.AlongPath(path));
                GUILayout.Space(6f);
                if (StrewUI.BigButton(new GUIContent("Between ends"), false, n >= 3, 30f)) Later(StrewArrangeCommands.BetweenEnds);
            }
        }

        void DrawSwap(StrewSettings s)
        {
            int n = StrewArrangeCommands.Targets.Length;
            SubHead("Swap for");
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel("Prefab", "Empty: use the prefab picked in the strip");
                s.ReplacePrefab = (GameObject)EditorGUILayout.ObjectField(s.ReplacePrefab, typeof(GameObject), false, GUILayout.Height(18f));
            }
            if (s.ReplacePrefab == null) StrewUI.Note("Empty uses the prefab picked in the strip: " + (s.ActivePrefab != null ? s.ActivePrefab.name : "none yet") + ".");
            var hit = Flow(new[] { "Keep rotation", "Keep scale", "Keep bottom height", "Keep names" },
                new[] { s.ReplaceKeepRotation, s.ReplaceKeepScale, s.ReplaceRestOnBottom, s.ReplaceKeepName },
                new[] { "Keep each object's rotation", "Keep how much each object was scaled", "The new lowest point sits where the old one was", "Keep the old object names" });
            if (hit == 0) s.ReplaceKeepRotation = !s.ReplaceKeepRotation;
            if (hit == 1) s.ReplaceKeepScale = !s.ReplaceKeepScale;
            if (hit == 2) s.ReplaceRestOnBottom = !s.ReplaceRestOnBottom;
            if (hit == 3) s.ReplaceKeepName = !s.ReplaceKeepName;
            GUILayout.Space(6f);
            var with = s.ReplacePrefab != null ? s.ReplacePrefab : s.ActivePrefab;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (StrewUI.BigButton(new GUIContent(with != null ? "Swap for " + with.name : "Swap"), false, n > 0 && with != null, 40f)) Later(() => StrewArrangeCommands.Replace(false));
                GUILayout.Space(6f);
                if (StrewUI.BigButton(new GUIContent("Randomize from palette"), false, n > 0 && s.Choices().Count > 0, 40f)) Later(() => StrewArrangeCommands.Replace(true));
            }
            if (n == 0) { GUILayout.Space(4f); StrewUI.Note("Select the objects to swap first.", true); }
            StrewUI.Hairline();
            SubHead("Good to know");
            Bullet("Randomize picks by the palette weights, from the group chosen in the strip.");
            Bullet("Children you added to a prefab come along to the new one.");
            Bullet("Objects locked inside another prefab are skipped. One Undo for the lot.");
        }

        void DrawSettings(StrewSettings s)
        {
            BackLink();
            SubHead("Surfaces");
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel("Lands on", "What Place, Paint and Drop can land on. Meshes work without colliders.");
                s.Surface = (StrewSurfaceSource)StrewUI.Segmented((int)s.Surface, new[] { "Meshes + colliders", "Meshes", "Colliders" });
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel("Layers");
                int mask = EditorGUILayout.MaskField(UnityEditorInternal.InternalEditorUtility.LayerMaskToConcatenatedLayersMask(s.Layers), UnityEditorInternal.InternalEditorUtility.layers);
                s.Layers = UnityEditorInternal.InternalEditorUtility.ConcatenatedLayersMaskToLayerMask(mask);
            }
            StrewUI.Hairline();
            SubHead("Feedback");
            ToggleRow("Scene messages", ref s.SceneNotifications, s.SceneNotifications ? "On" : "Off", "Show results in the Scene view too, not only in the result line");
            StrewUI.Hairline();
            SubHead("Window colours");
            GUILayout.Label("The window is built from three colours. Text, borders and lighter or darker shades are worked out from them.", StrewUI.SmallMuted);
            GUILayout.Space(2f);
            StrewUI.CurrentColors(out var bg, out var panels, out var accent);
            bool changed = false;
            bg = ColorRow("Background", "The window body; the top shelf and palette strip are darker shades of it", bg, ref changed);
            panels = ColorRow("Panels", "Cards, buttons and pills; borders come from it too", panels, ref changed);
            accent = ColorRow("Accent", "Selected modes, toggles, value bars and highlights", accent, ref changed);
            if (changed)
            {
                s.ThemeCustom = true;
                s.ThemeBackground = bg;
                s.ThemePanels = panels;
                s.ThemeAccent = accent;
                SceneView.RepaintAll();
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel("");
                if (StrewUI.PillButton("Reset to default colours", "Charcoal, grey and orange (cream, white and orange in the light skin)", s.ThemeCustom))
                {
                    s.ThemeCustom = false;
                    StrewUI.DefaultColors(StrewUI.Pro, out s.ThemeBackground, out s.ThemePanels, out s.ThemeAccent);
                    GUI.changed = true;
                    SceneView.RepaintAll();
                }
                GUILayout.FlexibleSpace();
            }
            if (s.ThemeCustom)
            {
                float diff = Mathf.Abs(StrewUI.Brightness(accent) - StrewUI.Brightness(bg));
                if (diff < 0.18f) StrewUI.Note("The accent is close to the background, so selected items will be hard to see.", true);
            }
            StrewUI.Hairline();
            SubHead("Shortcuts");
            foreach (var id in ShortcutIds)
            {
                string binding;
                try { binding = ShortcutManager.instance.GetShortcutBinding(id).ToString(); }
                catch (Exception) { binding = "?"; }
                using (new EditorGUILayout.HorizontalScope())
                {
                    StrewUI.RowLabel(id.Replace("Strew/", ""), null, 190f);
                    GUILayout.Label(string.IsNullOrEmpty(binding) ? "not set" : binding, string.IsNullOrEmpty(binding) ? StrewUI.SmallMuted : StrewUI.Small, GUILayout.Height(22f));
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (StrewUI.PillButton("Open Shortcuts…")) Later(() => EditorApplication.ExecuteMenuItem("Edit/Shortcuts..."));
                GUILayout.FlexibleSpace();
            }
            StrewUI.Hairline();
            SubHead("Data");
            GUILayout.Label("Settings live in UserSettings/JamzeySt.Strew.asset, never in Assets. New palettes and presets go to Assets/Strew Generated.", StrewUI.SmallMuted);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (StrewUI.PillButton("Reset tool settings…") &&
                    EditorUtility.DisplayDialog("Reset Strew settings", "Put every Place, Paint, Arrange and Swap option back to its default? Palettes, presets and objects stay as they are.", "Reset", "Cancel"))
                    Later(() => { s.ResetToolSettings(); StrewFeedback.Done("Tool settings back to defaults", false); });
                GUILayout.Space(4f);
                if (StrewUI.PillButton("Show welcome again")) Later(() => { StrewWelcome.Reset(); StrewFeedback.Done("This window opens again next time the project loads", false); });
                GUILayout.FlexibleSpace();
            }
        }

        void DrawHelp()
        {
            BackLink();
            SubHead("About");
            Line("Product", $"{StrewInfo.ProductName} {StrewInfo.Version}");
            Line("Unity", Application.unityVersion);
            Line("Pipeline", GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.GetType().Name : "Built-in");
            GUILayout.Space(6f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (!m_HasDoc.HasValue) m_HasDoc = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(StrewHelp.DocumentationPath) != null;
                bool hasDoc = m_HasDoc.Value;
                if (StrewUI.BigButton(new GUIContent("Documentation (PDF)", StrewUI.Icon("_Help")), false, hasDoc, 32f)) Later(StrewHelp.OpenDocumentation);
                GUILayout.Space(6f);
                if (StrewUI.BigButton(new GUIContent("Email support"), false, true, 32f)) Later(StrewHelp.EmailSupport);
            }
            StrewUI.Hairline();
            SubHead("Every control");
            StrewUI.Keys("Click", "Place: put the prefab down");
            StrewUI.Keys("Shift + Wheel", "Place: rotate");
            StrewUI.Keys("Ctrl + Wheel", "Place: scale  ·  Paint / Erase: radius");
            StrewUI.Keys("Drag", "Paint or erase");
            StrewUI.Keys("Shift + Drag", "Erase while painting");
            StrewUI.Keys("End", "Drop the selection");
            StrewUI.Keys("Shift + End", "Drop and align");
            StrewUI.Keys("Tab", "Place: join by the next socket");
            StrewUI.Keys("Double-click", "Any value bar: type an exact number");
            GUILayout.Space(4f);
            Bullet("Menus: Tools > Strew, and right-click in the Hierarchy > Strew.");
            Bullet("Stamps: select a hand-made cluster, then Stamp > Save. Place, paint or line it like any prefab.");
            Bullet("Sockets: add Strew Socket children in Prefab Mode (orange arrow points out). Pieces then click together end to end.");
            Bullet("Array: select something, pick Grid, Ring or Chain, check the preview in the Scene view, then Build.");
            Bullet("Folder palettes: Folder on the strip, or right-click a folder > Create > Strew > Palette From Folder. New prefabs in that folder join by themselves.");
            Bullet("Overlays: Strew Place and Strew Brush appear with their tools; Strew Arrange is in the Overlays menu.");
        }

        void BackLink()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (StrewUI.PillButton("← Back to " + m_Mode)) m_PendingPage = StrewPage.Mode;
                GUILayout.FlexibleSpace();
            }
            GUILayout.Space(6f);
            GUILayout.Label(m_Page == StrewPage.Settings ? "Settings" : "Help", StrewUI.SectionTitle);
            GUILayout.Space(4f);
        }

        static void Line(string label, string value)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                StrewUI.RowLabel(label);
                GUILayout.Label(value, StrewUI.Small, GUILayout.Height(22f));
            }
        }

        void ResultLine(Rect r)
        {
            float age = StrewFeedback.Age;
            bool fresh = StrewFeedback.Message.Length > 0 && age < 8f;
            var kind = StrewFeedback.Kind;
            var baseBg = StrewUI.HeaderBg;
            if (fresh && age < 0.9f)
            {
                var flash = kind == StrewMessageKind.Warning ? StrewUI.WarningColor : StrewUI.Accent;
                baseBg = Color.Lerp(new Color(flash.r * 0.45f, flash.g * 0.45f, flash.b * 0.45f, 1f), baseBg, Mathf.Clamp01(age / 0.9f));
            }
            StrewUI.Rect(r, baseBg);
            StrewUI.Rect(new Rect(r.x, r.y, r.width, 1f), StrewUI.CardBorder);

            var s = StrewSettings.instance;
            int sel = StrewArrangeCommands.Targets.Length;
            var parts = new List<string> { sel == 1 ? "1 selected" : $"{sel} selected" };
            if (s.ActivePalette != null) parts.Add(s.EffectiveGroup.Length > 0 ? $"{s.ActivePalette.name} › {s.EffectiveGroup}" : s.ActivePalette.name);
            string right = string.Join("   ·   ", parts);
            while (parts.Count > 1 && StrewUI.StatusLabel.CalcSize(new GUIContent(right)).x > r.width * 0.42f)
            {
                parts.RemoveAt(parts.Count - 1);
                right = string.Join("   ·   ", parts);
            }
            float rw = Mathf.Min(r.width * 0.42f, StrewUI.StatusLabel.CalcSize(new GUIContent(right)).x + 6f);
            GUI.Label(new Rect(r.xMax - rw - 10f, r.y + 1f, rw, r.height - 1f), right, new GUIStyle(StrewUI.StatusLabel) { alignment = TextAnchor.MiddleRight, normal = { textColor = StrewUI.Muted } });

            var left = new Rect(r.x + 10f, r.y + 1f, r.width - rw - 30f, r.height - 1f);
            if (fresh)
            {
                float alpha = age < 6f ? 1f : 1f - (age - 6f) / 2f;
                var dot = kind == StrewMessageKind.Warning ? StrewUI.WarningColor : kind == StrewMessageKind.Success ? StrewUI.Accent : StrewUI.Highlight;
                StrewUI.RoundRect(new Rect(left.x, left.center.y - 4f, 8f, 8f), new Color(dot.r, dot.g, dot.b, alpha), 4f);
                var style = new GUIStyle(StrewUI.StatusLabel);
                style.normal.textColor = new Color(StrewUI.TextColor.r, StrewUI.TextColor.g, StrewUI.TextColor.b, alpha);
                GUI.Label(new Rect(left.x + 16f, left.y, left.width - 16f, left.height), StrewFeedback.Message, style);
            }
            else
            {
                string tip = m_Page == StrewPage.Mode ? "Tip: double-click any value bar to type a number" : "Settings are saved as you change them";
                GUI.Label(left, tip, new GUIStyle(StrewUI.StatusLabel) { normal = { textColor = StrewUI.Muted } });
            }
        }

        void RefreshSceneCount()
        {
            if (!m_CountDirty) return;
            if (EditorApplication.timeSinceStartup - m_CountAt < 0.5) return;
            m_CountDirty = false;
            m_CountAt = EditorApplication.timeSinceStartup;
            var st = StrewSettings.instance;
            if (st.ActivePalette == null) { m_SceneCount = -1; return; }
            var prefabs = st.ActivePalette.Entries.Where(x => x.Prefab != null).Select(x => x.Prefab).ToList();
            m_SceneCount = StrewInstanceSet.Collect(prefabs, 4f).Count;
        }

        List<StrewBrushPreset> Presets()
        {
            if (m_Presets != null) return m_Presets;
            m_Presets = AssetDatabase.FindAssets("t:StrewBrushPreset")
                .Select(g => AssetDatabase.LoadAssetAtPath<StrewBrushPreset>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(p => p != null).OrderBy(p => AssetDatabase.GetAssetPath(p).StartsWith(StrewAssets.Root) ? 0 : 1).ThenBy(p => p.name).ToList();
            return m_Presets;
        }
    }

    [InitializeOnLoad]
    public static class StrewWelcome
    {
        static string Key
        {
            get
            {
                uint h = 2166136261;
                foreach (char c in Application.dataPath) h = (h ^ c) * 16777619;
                return "JamzeySt.Strew.Welcomed." + h.ToString("X8");
            }
        }

        static StrewWelcome()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode || EditorPrefs.GetBool(Key, false)) return;
                EditorPrefs.SetBool(Key, true);
                StrewWindow.Open();
            };
        }

        public static void Reset() => EditorPrefs.DeleteKey(Key);
    }
}
