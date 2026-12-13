using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.ShortcutManagement;
using UnityEngine;

namespace JamzeySt.Strew.Editor
{
    [EditorTool("Strew Line")]
    public sealed class StrewLineTool : EditorTool
    {
        public const int MaxPreview = 300;

        static readonly int s_Hash = "JamzeySt.Strew.Line".GetHashCode();
        static GUIContent s_Icon;
        static bool s_HasHit;
        static StrewHit s_Hit;
        static Ray s_Ray;
        static bool s_Logged;
        static int s_Seed = 1;
        static string s_PlanKey;
        static List<StrewLineItem> s_Plan = new List<StrewLineItem>();
        static List<Vector3> s_Poly = new List<Vector3>();

        public static readonly List<Vector3> Points = new List<Vector3>();
        public static GameObject PathObject;
        public static event Action Changed;

        public override GUIContent toolbarIcon => s_Icon ??= new GUIContent(StrewUI.Icon("type:LineRenderer", "Prefab Icon"), "Strew Line: click points, Enter builds a row of prefabs along them");

        [MenuItem(StrewInfo.MenuRoot + "Line Tool", priority = 3)]
        public static void Activate() => ToolManager.SetActiveTool<StrewLineTool>();

        [Shortcut("Strew/Line Tool")]
        static void ActivateShortcut() => Activate();

        public static List<Vector3> SourcePoints(StrewSettings s, out bool closed)
        {
            closed = s.LineClosed;
            if (s.LineFromPath)
            {
                var path = StrewArrange.PathFrom(PathObject, out bool pathClosed);
                closed |= pathClosed;
                return path ?? new List<Vector3>();
            }
            return new List<Vector3>(Points);
        }

        public static List<StrewLineItem> CurrentPlan(out List<Vector3> poly)
        {
            var s = StrewSettings.instance;
            var src = SourcePoints(s, out bool closed);
            string key = EditorJsonUtility.ToJson(s) + "|" + s_Seed + "|" + (PathObject != null ? PathObject.GetHashCode() : 0) + "|" + string.Join(";", src);
            if (key != s_PlanKey)
            {
                s_PlanKey = key;
                bool smooth = s.LineSmooth && !(s.LineFromPath && PathObject != null && IsSpline(PathObject));
                s_Poly = StrewLine.Polyline(src, smooth, closed);
                var samples = StrewLine.Resample(s_Poly, closed, s.LineUseCount, s.LineSpacing, s.LineCount);
                s_Plan = StrewLine.Plan(samples, s.Choices(), s.ActivePrefab, s.ToLineOptions(), s_Seed);
            }
            poly = s_Poly;
            return s_Plan;
        }

        static bool IsSpline(GameObject go)
        {
#if STREW_SPLINES
            return go != null && go.GetComponent<UnityEngine.Splines.SplineContainer>() != null;
#else
            return false;
#endif
        }

        public static void Invalidate() { s_PlanKey = null; Changed?.Invoke(); SceneView.RepaintAll(); }

        public static void Reroll() { s_Seed = Environment.TickCount; Invalidate(); }

        public static void ClearPoints()
        {
            Points.Clear();
            Invalidate();
        }

        public static void RemoveLast()
        {
            if (Points.Count > 0) Points.RemoveAt(Points.Count - 1);
            Invalidate();
        }

        public static int BuildNow()
        {
            var s = StrewSettings.instance;
            var plan = CurrentPlan(out var poly);
            if (plan.Count == 0)
            {
                StrewFeedback.Warn(s.LineFromPath ? "Pick a path object with 2+ points" : s.Choices().Count == 0 && s.ActivePrefab == null ? "Pick a prefab or palette first" : "Click 2 or more points in the Scene first");
                return 0;
            }
            var made = StrewLine.Build(plan, s.BrushGroup);
            StrewFeedback.Done($"Built {made.Count} objects along {StrewLine.Length(poly):0.#} m (one Undo)");
            if (!s.LineFromPath) Points.Clear();
            s_Seed = Environment.TickCount;
            Invalidate();
            return made.Count;
        }

        public override void OnActivated()
        {
            StrewSurface.MarkDirty();
            Invalidate();
        }

        public override void OnToolGUI(EditorWindow window)
        {
            if (!(window is SceneView view)) return;
            try { DoGUI(view); }
            catch (ExitGUIException) { throw; }
            catch (Exception ex)
            {
                if (!s_Logged) { s_Logged = true; Debug.LogException(ex); }
            }
        }

        static void DoGUI(SceneView view)
        {
            var e = Event.current;
            var s = StrewSettings.instance;
            int id = GUIUtility.GetControlID(s_Hash, FocusType.Passive);

            if (!s.LineFromPath)
            {
                for (int i = 0; i < Points.Count; i++)
                {
                    float size = HandleUtility.GetHandleSize(Points[i]) * 0.09f;
                    Handles.color = i == Points.Count - 1 ? StrewUI.Accent : StrewUI.Highlight;
                    EditorGUI.BeginChangeCheck();
                    var moved = Handles.FreeMoveHandle(Points[i], size, Vector3.zero, Handles.SphereHandleCap);
                    if (EditorGUI.EndChangeCheck())
                    {
                        var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                        Points[i] = StrewSurface.Raycast(ray, StrewPlaceTool.MaxDistance, s.ToFilter(), out var mh) ? mh.Point : moved;
                        Invalidate();
                    }
                }
            }

            switch (e.type)
            {
                case EventType.Layout:
                    HandleUtility.AddDefaultControl(id);
                    break;
                case EventType.MouseMove:
                    UpdateHit(e.mousePosition, s);
                    view.Repaint();
                    break;
                case EventType.MouseDown:
                    if (e.button == 0 && !e.alt && HandleUtility.nearestControl == id && GUIUtility.hotControl == 0)
                    {
                        UpdateHit(e.mousePosition, s);
                        if (s.LineFromPath) StrewFeedback.Post("Using the path object: switch Source to Clicked points to draw your own line", StrewMessageKind.Info, false);
                        else if (s_HasHit) { Points.Add(s_Hit.Point); Invalidate(); }
                        else StrewFeedback.Post("No surface under the cursor", StrewMessageKind.Warning, false);
                        e.Use();
                    }
                    break;
                case EventType.KeyDown:
                    if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { BuildNow(); e.Use(); }
                    else if ((e.keyCode == KeyCode.Backspace || e.keyCode == KeyCode.Delete) && Points.Count > 0 && !s.LineFromPath) { RemoveLast(); e.Use(); }
                    else if (e.keyCode == KeyCode.Escape && Points.Count > 0 && !s.LineFromPath) { ClearPoints(); e.Use(); }
                    break;
                case EventType.Repaint:
                    Draw(view, s);
                    break;
            }
        }

        static void UpdateHit(Vector2 mouse, StrewSettings s)
        {
            s_Ray = HandleUtility.GUIPointToWorldRay(mouse);
            s_HasHit = StrewSurface.Raycast(s_Ray, StrewPlaceTool.MaxDistance, s.ToFilter(), out s_Hit);
        }

        static void Draw(SceneView view, StrewSettings s)
        {
            var plan = CurrentPlan(out var poly);
            if (poly.Count >= 2)
            {
                Handles.color = StrewUI.Accent;
                Handles.DrawAAPolyLine(4f, poly.ToArray());
            }
            if (!s.LineFromPath && Points.Count > 0 && s_HasHit)
            {
                Handles.color = new Color(StrewUI.Accent.r, StrewUI.Accent.g, StrewUI.Accent.b, 0.5f);
                Handles.DrawDottedLine(Points[Points.Count - 1], s_Hit.Point, 4f);
            }
            for (int i = 0; i < plan.Count && i < MaxPreview; i++)
            {
                var it = plan[i];
                var fp = StrewFootprint.Of(it.Prefab);
                if (fp == null) continue;
                foreach (var part in fp.Parts)
                {
                    var mats = part.Materials;
                    if (mats == null || mats.Length == 0) continue;
                    var m = it.Pose.Frame * part.Matrix;
                    for (int sub = 0; sub < part.Mesh.subMeshCount; sub++)
                    {
                        var mat = mats[Mathf.Min(sub, mats.Length - 1)];
                        if (mat != null) Graphics.DrawMesh(part.Mesh, m, mat, 0, view.camera, sub);
                    }
                }
            }

            if (s_Ray.direction != Vector3.zero && !s.LineFromPath)
            {
                if (s_HasHit)
                {
                    float hs = HandleUtility.GetHandleSize(s_Hit.Point) * 0.18f;
                    Handles.color = StrewPlaceTool.HitColor;
                    Handles.DrawWireDisc(s_Hit.Point, s_Hit.Normal, hs);
                }
                else
                {
                    var p = s_Ray.GetPoint(10f);
                    Handles.color = StrewPlaceTool.MissColor;
                    Handles.DrawWireDisc(p, s_Ray.direction, HandleUtility.GetHandleSize(p) * 0.12f);
                }
            }
            if (poly.Count >= 2)
            {
                var label = $"{plan.Count} objects · {StrewLine.Length(poly):0.#} m" + (s.LineFromPath ? "" : "   Enter: build · Backspace: undo point · Esc: clear");
                Handles.Label(poly[poly.Count - 1] + Vector3.up * HandleUtility.GetHandleSize(poly[poly.Count - 1]) * 0.4f, label, EditorStyles.whiteBoldLabel);
            }
        }
    }
}
