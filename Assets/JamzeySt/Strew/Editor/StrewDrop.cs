using System.Collections.Generic;
using UnityEditor;
using UnityEditor.ShortcutManagement;
using UnityEngine;

namespace JamzeySt.Strew.Editor
{
    public static class StrewDrop
    {
        public const float SearchDistance = 10000f;

        static readonly List<StrewFootprint.Part> s_Parts = new List<StrewFootprint.Part>();

        [MenuItem(StrewInfo.MenuRoot + "Drop to Ground", priority = 20)]
        static void DropMenu() => DropSelection(false);

        [MenuItem(StrewInfo.MenuRoot + "Drop and Align to Ground", priority = 21)]
        static void DropAlignMenu() => DropSelection(true);

        [MenuItem(StrewInfo.MenuRoot + "Drop to Ground", true)]
        [MenuItem(StrewInfo.MenuRoot + "Drop and Align to Ground", true)]
        static bool HasSelection() => Selection.GetTransforms(SelectionMode.TopLevel | SelectionMode.Editable).Length > 0;

        [MenuItem("GameObject/Strew/Drop to Ground", false, 0)]
        static void DropContext(MenuCommand cmd) { if (FirstOfMany(cmd)) DropSelection(false); }

        [MenuItem("GameObject/Strew/Drop and Align to Ground", false, 1)]
        static void DropAlignContext(MenuCommand cmd) { if (FirstOfMany(cmd)) DropSelection(true); }

        [Shortcut("Strew/Drop to Ground", typeof(SceneView), KeyCode.End)]
        static void DropShortcut() => DropSelection(false);

        [Shortcut("Strew/Drop and Align to Ground", typeof(SceneView), KeyCode.End, ShortcutModifiers.Shift)]
        static void DropAlignShortcut() => DropSelection(true);

        static bool FirstOfMany(MenuCommand cmd) => cmd.context == null || Selection.objects.Length <= 1 || cmd.context == Selection.objects[0];

        public static void DropSelection(bool align)
        {
            var targets = Selection.GetTransforms(SelectionMode.TopLevel | SelectionMode.Editable);
            if (targets.Length == 0) { StrewFeedback.Warn("Select objects to drop"); return; }
            int dropped = Drop(targets, align, StrewSettings.instance.ToFilter(), out int missed);
            string msg = (align ? $"Dropped and aligned {dropped}" : $"Dropped {dropped}") + (missed > 0 ? $", {missed} had nothing below" : "");
            StrewFeedback.Post(msg, dropped > 0 && missed == 0 ? StrewMessageKind.Success : StrewMessageKind.Warning);
        }

        public static int Drop(IList<Transform> targets, bool align, StrewCastFilter filter, out int missed)
        {
            missed = 0;
            if (targets == null || targets.Count == 0) return 0;
            var ignore = new HashSet<GameObject>();
            var records = new List<Object>();
            foreach (var t in targets)
            {
                if (t == null) continue;
                ignore.Add(t.gameObject);
                records.Add(t);
            }
            Undo.RecordObjects(records.ToArray(), align ? "Strew Drop and Align" : "Strew Drop to Ground");
            filter.Ignore = ignore;
            Physics.SyncTransforms();

            int dropped = 0;
            foreach (var t in targets)
            {
                if (t == null) continue;
                if (align ? DropAligned(t, filter) : DropUpright(t, filter)) dropped++;
                else missed++;
            }
            StrewSurface.MarkDirty();
            return dropped;
        }

        static bool Extent(Transform t, out Bounds bounds, out bool hasMeshes)
        {
            StrewFootprint.CollectParts(t.gameObject, s_Parts);
            hasMeshes = s_Parts.Count > 0;
            if (hasMeshes)
            {
                bounds = StrewFootprint.BoundsOf(s_Parts);
                return true;
            }
            bool any = false;
            bounds = default;
            foreach (var c in t.GetComponentsInChildren<Collider>())
            {
                if (!c.enabled) continue;
                if (!any) { bounds = c.bounds; any = true; }
                else bounds.Encapsulate(c.bounds);
            }
            if (!any) bounds = new Bounds(t.position, Vector3.zero);
            return any;
        }

        static float Lowest(Vector3 dir, Bounds fallback, bool hasMeshes)
        {
            if (!hasMeshes)
            {
                float min = float.PositiveInfinity;
                for (int i = 0; i < 8; i++)
                {
                    var p = fallback.center + Vector3.Scale(fallback.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    min = Mathf.Min(min, Vector3.Dot(p, dir));
                }
                return min;
            }
            float low = float.PositiveInfinity;
            foreach (var p in s_Parts) low = Mathf.Min(low, StrewFootprint.LowestAlong(p.Mesh, p.Matrix, dir));
            return low;
        }

        static bool DropUpright(Transform t, StrewCastFilter filter)
        {
            Extent(t, out var b, out bool hasMeshes);
            float bottom = Lowest(Vector3.up, b, hasMeshes);
            float startY = b.size.y > 0f ? b.center.y : t.position.y + 0.5f;
            var e = b.extents * 0.8f;
            var columns = new[]
            {
                new Vector2(b.center.x, b.center.z),
                new Vector2(b.center.x - e.x, b.center.z - e.z),
                new Vector2(b.center.x + e.x, b.center.z - e.z),
                new Vector2(b.center.x - e.x, b.center.z + e.z),
                new Vector2(b.center.x + e.x, b.center.z + e.z),
            };
            float surface = float.NegativeInfinity;
            foreach (var c in columns)
            {
                var ray = new Ray(new Vector3(c.x, startY, c.y), Vector3.down);
                if (StrewSurface.Raycast(ray, SearchDistance, filter, out var h)) surface = Mathf.Max(surface, h.Point.y);
            }
            if (float.IsNegativeInfinity(surface)) return false;
            t.position += Vector3.up * (surface - bottom);
            return true;
        }

        static bool DropAligned(Transform t, StrewCastFilter filter)
        {
            Extent(t, out var b, out _);
            float startY = b.size.y > 0f ? b.center.y : t.position.y + 0.5f;
            var ray = new Ray(new Vector3(b.center.x, startY, b.center.z), Vector3.down);
            if (!StrewSurface.Raycast(ray, SearchDistance, filter, out var h)) return false;
            t.rotation = Quaternion.FromToRotation(t.up, h.Normal) * t.rotation;
            Extent(t, out b, out _);
            t.position += Vector3.up * (h.Point.y - b.center.y);
            Extent(t, out b, out bool hasMeshes);
            float lowest = Lowest(h.Normal, b, hasMeshes) - Vector3.Dot(h.Point, h.Normal);
            t.position -= h.Normal * lowest;
            return true;
        }
    }
}
