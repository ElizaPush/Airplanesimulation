using System;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.ShortcutManagement;
using UnityEngine;

namespace JamzeySt.Strew.Editor
{
    [EditorTool("Strew Place")]
    public sealed class StrewPlaceTool : EditorTool
    {
        public const float MaxDistance = 10000f;
        public static readonly Color HitColor = new Color(0.25f, 0.95f, 0.35f, 1f);
        public static readonly Color MissColor = new Color(1f, 0.25f, 0.2f, 1f);

        static readonly int s_Hash = "JamzeySt.Strew.Place".GetHashCode();
        static GUIContent s_Icon;
        static GameObject s_DragPrefab;
        static bool s_HasHit;
        static StrewHit s_Hit;
        static Ray s_Ray;
        static bool s_Logged;
        static bool s_Snapped;
        static StrewPose s_SnapPose;
        static StrewWorldSocket s_Target;
        static StrewSocketInfo s_Mine;
        static int s_Cycle;
        public static Color SocketColor => StrewUI.Accent;

        public static bool Snapped => s_Snapped;
        public static string SnapInfo => s_Snapped ? $"{s_Mine.Name} → {s_Target.Owner?.name} · {s_Target.Socket.Name}" : "";

        public override GUIContent toolbarIcon => s_Icon ??= new GUIContent(EditorGUIUtility.IconContent("Prefab Icon").image, "Strew Place: click to place the active prefab on any surface");

        public static StrewMount? HoverMount => s_HasHit ? StrewPlacement.Resolve(StrewSettings.instance.Mount, s_Hit.Normal) : (StrewMount?)null;

        public static GameObject CurrentPrefab => s_DragPrefab != null ? s_DragPrefab : StrewSettings.instance.ActivePrefab;

        [MenuItem(StrewInfo.MenuRoot + "Place Tool", priority = 0)]
        public static void Activate() => ToolManager.SetActiveTool<StrewPlaceTool>();

        [Shortcut("Strew/Place Tool")]
        static void ActivateShortcut() => Activate();

        public override void OnActivated()
        {
            StrewSurface.MarkDirty();
            s_HasHit = false;
        }

        public override void OnWillBeDeactivated()
        {
            s_DragPrefab = null;
            s_HasHit = false;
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
                    if (e.keyCode == KeyCode.Tab && s_Snapped && GUIUtility.hotControl == 0)
                    {
                        s_Cycle++;
                        UpdateHit(e.mousePosition, s);
                        e.Use();
                        view.Repaint();
                    }
                    break;

                case EventType.ScrollWheel:
                    if (e.shift || e.control || e.command)
                    {
                        Wheel(e, s);
                        UpdateHit(e.mousePosition, s);
                        e.Use();
                        view.Repaint();
                    }
                    break;

                case EventType.MouseDown:
                    if (e.button == 0 && !e.alt && GUIUtility.hotControl == 0)
                    {
                        GUIUtility.hotControl = id;
                        UpdateHit(e.mousePosition, s);
                        PlaceCurrent(s);
                        e.Use();
                    }
                    break;

                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id) e.Use();
                    break;

                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id && e.button == 0)
                    {
                        GUIUtility.hotControl = 0;
                        e.Use();
                    }
                    break;

                case EventType.DragUpdated:
                case EventType.DragPerform:
                    var dragged = DraggedPrefab();
                    if (dragged == null) break;
                    s_DragPrefab = dragged;
                    UpdateHit(e.mousePosition, s);
                    DragAndDrop.visualMode = s_HasHit ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
                    if (e.type == EventType.DragPerform && s_HasHit)
                    {
                        DragAndDrop.AcceptDrag();
                        PlaceCurrent(s);
                        s_DragPrefab = null;
                    }
                    e.Use();
                    view.Repaint();
                    break;

                case EventType.DragExited:
                    s_DragPrefab = null;
                    view.Repaint();
                    break;

                case EventType.Repaint:
                    Draw(view, s);
                    break;
            }
        }

        static GameObject DraggedPrefab()
        {
            foreach (var o in DragAndDrop.objectReferences)
                if (o is GameObject go && EditorUtility.IsPersistent(go) && PrefabUtility.IsPartOfPrefabAsset(go))
                    return go;
            return null;
        }

        static void UpdateHit(Vector2 mouse, StrewSettings s)
        {
            s_Ray = HandleUtility.GUIPointToWorldRay(mouse);
            var filter = s.ToFilter();
            s_HasHit = StrewSurface.Raycast(s_Ray, MaxDistance, filter, out s_Hit);
            if (s_HasHit && s.SnapToGrid) s_Hit = StrewPlacement.SnapToGrid(s_Hit, s.GridSize, filter);
            var prefab = CurrentPrefab;
            s_Snapped = s_HasHit && s.SocketSnap && prefab != null &&
                StrewSockets.Snap(prefab, s_Hit.Point, Mathf.Max(0.05f, s.SocketRadius), s.Scale, s.SocketAuto, s_Cycle, out s_SnapPose, out s_Target, out s_Mine);
            if (!s_Snapped) s_Cycle = 0;
        }

        static void Wheel(Event e, StrewSettings s)
        {
            float d = Mathf.Abs(e.delta.y) >= Mathf.Abs(e.delta.x) ? e.delta.y : e.delta.x;
            if (d == 0f) return;
            if (e.shift)
            {
                float step = s.RotationStep > 0f ? s.RotationStep : 15f;
                float yaw = StrewPlacement.SnapYaw(s.Yaw, s.SnapRotation, step) + Mathf.Sign(d) * step;
                s.Yaw = Mathf.Repeat(yaw + 180f, 360f) - 180f;
            }
            else
            {
                s.Scale = Mathf.Clamp(s.Scale * (d > 0f ? 1f / 1.1f : 1.1f), 0.01f, 100f);
            }
            s.Commit();
        }

        static void PlaceCurrent(StrewSettings s)
        {
            var prefab = CurrentPrefab;
            if (prefab == null) { StrewFeedback.Warn("Pick a prefab to place (Palette or the overlay)"); return; }
            if (!s_HasHit) { StrewFeedback.Post("No surface under the cursor", StrewMessageKind.Warning, false); return; }
            var pose = s_Snapped ? s_SnapPose : StrewPlacement.ComputePose(StrewFootprint.Of(prefab), s_Hit, s.ToOptions());
            string joined = s_Snapped ? $", joined to {s_Target.Owner.name}" : "";
            StrewPlacement.Place(prefab, pose);
            StrewSockets.MarkSceneDirty();
            StrewFeedback.Post($"Placed {prefab.name}{joined}", StrewMessageKind.Success, false);
            if (s_DragPrefab != null) s.ActivePrefab = s_DragPrefab;
            if (s.RandomYaw) s.Yaw = UnityEngine.Random.Range(-180f, 180f);
            s.Commit();
            StrewSurface.MarkDirty();
        }

        static void Draw(SceneView view, StrewSettings s)
        {
            if (s_Ray.direction == Vector3.zero) return;
            if (!s_HasHit)
            {
                var p = s_Ray.GetPoint(10f);
                float r = HandleUtility.GetHandleSize(p) * 0.12f;
                Handles.color = MissColor;
                Handles.DrawWireDisc(p, s_Ray.direction, r);
                var right = view.camera.transform.right * r;
                var upv = view.camera.transform.up * r;
                Handles.DrawLine(p - right - upv, p + right + upv);
                Handles.DrawLine(p - right + upv, p + right - upv);
                return;
            }

            float hs = HandleUtility.GetHandleSize(s_Hit.Point) * 0.2f;
            Handles.color = HitColor;
            Handles.DrawWireDisc(s_Hit.Point, s_Hit.Normal, hs);
            Handles.DrawLine(s_Hit.Point, s_Hit.Point + s_Hit.Normal * hs * 2f, 2f);

            var prefab = CurrentPrefab;
            if (prefab == null) return;
            var fp = StrewFootprint.Of(prefab);
            var pose = s_Snapped ? s_SnapPose : StrewPlacement.ComputePose(fp, s_Hit, s.ToOptions());
            if (s.SocketSnap) DrawSockets(s_Hit.Point);
            if (s_Snapped)
            {
                var tp = s_Target.Socket.Position;
                float ts = HandleUtility.GetHandleSize(tp) * 0.14f;
                Handles.color = SocketColor;
                Handles.DrawSolidDisc(tp, s_Target.Socket.Forward, ts * 0.6f);
                Handles.DrawLine(s_Hit.Point, tp, 2f);
                Handles.Label(tp + Vector3.up * ts * 2f, SnapInfo + "   (Tab: next socket)", EditorStyles.whiteMiniLabel);
            }
            DrawGhost(fp, pose, view.camera);
            using (new Handles.DrawingScope(new Color(HitColor.r, HitColor.g, HitColor.b, 0.55f), pose.Frame))
                Handles.DrawWireCube(fp.Bounds.center, fp.Bounds.size);
        }

        static void DrawSockets(Vector3 near)
        {
            foreach (var w in StrewSockets.LastGathered)
            {
                if (w.Owner == null || w.Socket.NeverTarget) continue;
                var p = w.Socket.Position;
                float r = HandleUtility.GetHandleSize(p) * 0.07f;
                Handles.color = w.Taken ? new Color(0.62f, 0.61f, 0.58f, 0.5f) : SocketColor;
                Handles.DrawWireDisc(p, w.Socket.Forward, r);
                if (!w.Taken) Handles.DrawLine(p, p + w.Socket.Forward * r * 2.5f);
            }
        }

        static void DrawGhost(StrewFootprint fp, in StrewPose pose, Camera cam)
        {
            foreach (var part in fp.Parts)
            {
                var m = pose.Frame * part.Matrix;
                var mats = part.Materials;
                if (mats == null || mats.Length == 0) continue;
                for (int sub = 0; sub < part.Mesh.subMeshCount; sub++)
                {
                    var mat = mats[Mathf.Min(sub, mats.Length - 1)];
                    if (mat != null) Graphics.DrawMesh(part.Mesh, m, mat, 0, cam, sub);
                }
            }
        }
    }
}
