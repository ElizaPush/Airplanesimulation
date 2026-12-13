using System;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.ShortcutManagement;
using UnityEngine;

namespace JamzeySt.Strew.Editor
{
    [EditorTool("Strew Brush")]
    public sealed class StrewBrushTool : EditorTool
    {
        public const float DabStep = 0.35f;

        static readonly int s_Hash = "JamzeySt.Strew.Brush".GetHashCode();
        static GUIContent s_Icon;
        static StrewStroke s_Stroke;
        static Vector3 s_LastDab;
        static bool s_HasHit;
        static StrewHit s_Hit;
        static Ray s_Ray;
        static StrewInstanceSet s_CursorSet;
        static bool s_CursorDirty = true;
        static bool s_Logged;
        static GUIStyle s_Label;

        static StrewBrushTool()
        {
            EditorApplication.hierarchyChanged += () => s_CursorDirty = true;
        }

        public override GUIContent toolbarIcon => s_Icon ??= new GUIContent(EditorGUIUtility.IconContent("Grid.PaintTool").image, "Strew Brush: paint prefabs from the palette, Shift+drag erases");

        [MenuItem(StrewInfo.MenuRoot + "Scatter Brush", priority = 2)]
        public static void Activate() => ToolManager.SetActiveTool<StrewBrushTool>();

        [Shortcut("Strew/Scatter Brush")]
        static void ActivateShortcut() => Activate();

        public override void OnActivated()
        {
            StrewSurface.MarkDirty();
            s_CursorDirty = true;
            s_HasHit = false;
        }

        public override void OnWillBeDeactivated() => EndStroke();

        public override void OnToolGUI(EditorWindow window)
        {
            if (!(window is SceneView view)) return;
            try { DoGUI(view); }
            catch (ExitGUIException) { throw; }
            catch (Exception ex)
            {
                EndStroke();
                if (!s_Logged) { s_Logged = true; Debug.LogException(ex); }
            }
        }

        static void DoGUI(SceneView view)
        {
            var e = Event.current;
            int id = GUIUtility.GetControlID(s_Hash, FocusType.Passive);
            var s = StrewSettings.instance;

            switch (e.type)
            {
                case EventType.Layout:
                    HandleUtility.AddDefaultControl(id);
                    break;

                case EventType.MouseMove:
                    UpdateHit(e.mousePosition, s);
                    view.Repaint();
                    break;

                case EventType.KeyDown:
                case EventType.KeyUp:
                    if (e.keyCode == KeyCode.LeftShift || e.keyCode == KeyCode.RightShift) view.Repaint();
                    break;

                case EventType.ScrollWheel:
                    if (e.control || e.command)
                    {
                        float d = Mathf.Abs(e.delta.y) >= Mathf.Abs(e.delta.x) ? e.delta.y : e.delta.x;
                        if (d != 0f)
                        {
                            s.BrushRadius = Mathf.Clamp(s.BrushRadius * (d > 0f ? 1f / 1.1f : 1.1f), 0.1f, 500f);
                            s.Commit();
                        }
                        e.Use();
                        view.Repaint();
                    }
                    break;

                case EventType.MouseDown:
                    if (e.button == 0 && !e.alt && GUIUtility.hotControl == 0)
                    {
                        GUIUtility.hotControl = id;
                        UpdateHit(e.mousePosition, s);
                        bool erase = e.shift || s.BrushMode == StrewBrushMode.Erase;
                        s_Stroke = new StrewStroke(s.Choices(), s.ToBrushOptions(), Environment.TickCount, s.GroupName, erase);
                        if (s_HasHit) Dab();
                        e.Use();
                    }
                    break;

                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id)
                    {
                        UpdateHit(e.mousePosition, s);
                        if (s_HasHit && s_Stroke != null && (s_Hit.Point - s_LastDab).magnitude >= Mathf.Max(0.05f, s.BrushRadius * DabStep)) Dab();
                        e.Use();
                        view.Repaint();
                    }
                    break;

                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id && e.button == 0)
                    {
                        EndStroke();
                        GUIUtility.hotControl = 0;
                        e.Use();
                    }
                    break;

                case EventType.Repaint:
                    Draw(view, s, e.shift || s.BrushMode == StrewBrushMode.Erase);
                    break;
            }
        }

        static void Dab()
        {
            s_Stroke.Dab(s_Hit);
            s_LastDab = s_Hit.Point;
        }

        public struct StrokeStats { public int Placed, Erased; public double Milliseconds, At; public bool Valid; }
        public static StrokeStats LastStroke { get; private set; }
        public static bool Stroking => s_Stroke != null;

        static void EndStroke()
        {
            if (s_Stroke == null) return;
            s_Stroke.End();
            var st = s_Stroke;
            s_Stroke = null;
            s_CursorDirty = true;
            LastStroke = new StrokeStats { Placed = st.Placed, Erased = st.Erased, Milliseconds = st.Milliseconds, At = EditorApplication.timeSinceStartup, Valid = true };
            if (st.Erasing) StrewFeedback.Post(st.Erased > 0 ? $"Erased {st.Erased} objects (one Undo)" : "Nothing from this palette to erase here", st.Erased > 0 ? StrewMessageKind.Success : StrewMessageKind.Info, false);
            else if (st.Placed > 0)
            {
                StrewFeedback.Done($"Painted {st.Placed} objects in {st.Milliseconds:0} ms (one Undo)", false);
                var s = StrewSettings.instance;
                if (s.BrushSettle)
                {
                    var targets = new System.Collections.Generic.List<Transform>();
                    foreach (var go in st.Created) if (go != null) targets.Add(go.transform);
                    var o = s.ToPhysicsOptions(Environment.TickCount);
                    o.DropHeight = Mathf.Min(o.DropHeight, 0.5f);
                    StrewPhysicsDrop.Start(targets, o, "Settled with physics");
                }
            }
            else StrewFeedback.Post(StrewSettings.instance.Choices().Count == 0 ? "Nothing to paint: pick a palette" : "Nothing placed: area full, or filters rule it out", StrewMessageKind.Warning, false);
        }

        static void UpdateHit(Vector2 mouse, StrewSettings s)
        {
            s_Ray = HandleUtility.GUIPointToWorldRay(mouse);
            var filter = s.ToFilter();
            if (!s.BrushLandOnStrewn)
            {
                if (s_Stroke != null) filter.Ignore = s_Stroke.Instances.All;
                else
                {
                    if (s_CursorDirty || s_CursorSet == null)
                    {
                        var prefabs = new System.Collections.Generic.List<GameObject>();
                        foreach (var c in s.Choices()) prefabs.Add(c.Prefab);
                        s_CursorSet = StrewInstanceSet.Collect(prefabs, 4f);
                        s_CursorDirty = false;
                    }
                    filter.Ignore = s_CursorSet.All;
                }
            }
            s_HasHit = StrewSurface.Raycast(s_Ray, StrewPlaceTool.MaxDistance, filter, out s_Hit);
        }

        static void Draw(SceneView view, StrewSettings s, bool erase)
        {
            if (s_Ray.direction == Vector3.zero) return;
            if (!s_HasHit)
            {
                var p = s_Ray.GetPoint(10f);
                float r = HandleUtility.GetHandleSize(p) * 0.12f;
                Handles.color = StrewPlaceTool.MissColor;
                Handles.DrawWireDisc(p, s_Ray.direction, r);
                var right = view.camera.transform.right * r;
                var up = view.camera.transform.up * r;
                Handles.DrawLine(p - right - up, p + right + up);
                Handles.DrawLine(p - right + up, p + right - up);
                return;
            }

            Handles.color = StrewPlaceTool.HitColor;
            Handles.DrawWireDisc(s_Hit.Point, s_Hit.Normal, s.BrushRadius, 2f);
            if (s.BrushSpacing > 0f) Handles.DrawWireDisc(s_Hit.Point, s_Hit.Normal, Mathf.Min(s.BrushSpacing, s.BrushRadius) * 0.5f);
            Handles.DrawLine(s_Hit.Point, s_Hit.Point + s_Hit.Normal * HandleUtility.GetHandleSize(s_Hit.Point) * 0.4f, 2f);

            s_Label ??= new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = Color.white } };
            var choices = s.Choices();
            string text = erase ? "Erase" : choices.Count == 0 ? "No prefabs: pick a palette" : null;
            if (text != null) Handles.Label(s_Hit.Point + s_Hit.Normal * HandleUtility.GetHandleSize(s_Hit.Point) * 0.5f, text, s_Label);
        }
    }
}
