using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JamzeySt.Strew.Editor
{
    public struct StrewSocketInfo
    {
        public string Name;
        public string Kind;
        public Vector3 Position;
        public Vector3 Forward;
        public Vector3 Up;
        public bool Auto;
        public bool TargetOnly;
        public bool NeverTarget;

        public Quaternion Rotation => Quaternion.LookRotation(Forward, SafeUp(Forward, Up));

        public static Vector3 SafeUp(Vector3 f, Vector3 u)
        {
            if (u.sqrMagnitude < 1e-8f || Mathf.Abs(Vector3.Dot(f.normalized, u.normalized)) > 0.99f)
                u = Mathf.Abs(f.normalized.y) > 0.9f ? Vector3.forward : Vector3.up;
            return u;
        }
    }

    public struct StrewWorldSocket
    {
        public GameObject Owner;
        public int Index;
        public StrewSocketInfo Socket;
        public bool Taken;
    }

    public static class StrewSockets
    {
        public const float JoinTolerance = 0.03f;

        static readonly Dictionary<GameObject, List<StrewSocketInfo>> s_Cache = new Dictionary<GameObject, List<StrewSocketInfo>>();
        static readonly List<GameObject> s_Owners = new List<GameObject>();
        static bool s_OwnersDirty = true;

        static StrewSockets()
        {
            EditorApplication.projectChanged += ClearCache;
            Undo.undoRedoPerformed += () => { ClearCache(); s_OwnersDirty = true; };
            EditorApplication.hierarchyChanged += () => s_OwnersDirty = true;
        }

        public static void ClearCache() => s_Cache.Clear();
        public static void MarkSceneDirty() => s_OwnersDirty = true;

        static Matrix4x4 FrameOf(Transform root) => Matrix4x4.TRS(Vector3.zero, root.rotation, root.lossyScale) * root.worldToLocalMatrix;

        public static List<StrewSocketInfo> Explicit(GameObject root)
        {
            var list = new List<StrewSocketInfo>();
            if (root == null) return list;
            var frame = FrameOf(root.transform);
            foreach (var s in root.GetComponentsInChildren<StrewSocket>(true))
            {
                var t = s.transform;
                list.Add(new StrewSocketInfo
                {
                    Name = s.name,
                    Kind = s.Kind ?? "",
                    Position = frame.MultiplyPoint3x4(t.position),
                    Forward = frame.MultiplyVector(t.forward).normalized,
                    Up = frame.MultiplyVector(t.up).normalized,
                });
            }
            return list;
        }

        public static List<StrewSocketInfo> AutoFrom(Bounds b)
        {
            var c = b.center;
            var list = new List<StrewSocketInfo>
            {
                new StrewSocketInfo { Name = "+X end", Position = new Vector3(b.max.x, b.min.y, c.z), Forward = Vector3.right, Up = Vector3.up },
                new StrewSocketInfo { Name = "−X end", Position = new Vector3(b.min.x, b.min.y, c.z), Forward = Vector3.left, Up = Vector3.up },
                new StrewSocketInfo { Name = "+Z side", Position = new Vector3(c.x, b.min.y, b.max.z), Forward = Vector3.forward, Up = Vector3.up },
                new StrewSocketInfo { Name = "−Z side", Position = new Vector3(c.x, b.min.y, b.min.z), Forward = Vector3.back, Up = Vector3.up },
                new StrewSocketInfo { Name = "Top", Position = new Vector3(c.x, b.max.y, c.z), Forward = Vector3.up, Up = Vector3.forward },
                new StrewSocketInfo { Name = "Bottom", Position = new Vector3(c.x, b.min.y, c.z), Forward = Vector3.down, Up = Vector3.forward, NeverTarget = true },
            };
            for (int i = 0; i < list.Count; i++) { var s = list[i]; s.Auto = true; s.Kind = ""; list[i] = s; }
            return list;
        }

        public static List<StrewSocketInfo> Of(GameObject prefab, bool auto)
        {
            if (prefab == null) return new List<StrewSocketInfo>();
            bool persistent = EditorUtility.IsPersistent(prefab);
            if (persistent && s_Cache.TryGetValue(prefab, out var cached)) return auto || cached.Count == 0 || !cached[0].Auto ? cached : new List<StrewSocketInfo>();
            var list = Explicit(prefab);
            if (list.Count == 0)
            {
                var fp = StrewFootprint.Of(prefab);
                if (fp != null && fp.Bounds.size.sqrMagnitude > 1e-8f) list = AutoFrom(fp.Bounds);
            }
            if (persistent) s_Cache[prefab] = list;
            if (!auto && list.Count > 0 && list[0].Auto) return new List<StrewSocketInfo>();
            return list;
        }

        public static bool HasExplicit(GameObject prefab) => prefab != null && prefab.GetComponentInChildren<StrewSocket>(true) != null;

        public static Matrix4x4 FrameToWorld(Transform instance, GameObject source)
        {
            var a = Matrix4x4.TRS(Vector3.zero, source.transform.rotation, source.transform.lossyScale);
            return instance.localToWorldMatrix * a.inverse;
        }

        public static StrewSocketInfo ToWorld(in StrewSocketInfo s, Matrix4x4 m)
        {
            var r = s;
            r.Position = m.MultiplyPoint3x4(s.Position);
            r.Forward = m.MultiplyVector(s.Forward).normalized;
            r.Up = m.MultiplyVector(s.Up).normalized;
            return r;
        }

        public static bool Compatible(in StrewSocketInfo a, in StrewSocketInfo b) =>
            string.IsNullOrEmpty(a.Kind) || string.IsNullOrEmpty(b.Kind) || a.Kind == b.Kind;

        public static Matrix4x4 Join(in StrewSocketInfo mine, in StrewSocketInfo target, float bend = 0f)
        {
            var want = Quaternion.AngleAxis(bend, StrewSocketInfo.SafeUp(target.Forward, target.Up)) * Quaternion.LookRotation(-target.Forward, StrewSocketInfo.SafeUp(target.Forward, target.Up));
            var have = mine.Rotation;
            var rot = want * Quaternion.Inverse(have);
            return Matrix4x4.TRS(target.Position, Quaternion.identity, Vector3.one) * Matrix4x4.Rotate(rot) * Matrix4x4.TRS(-mine.Position, Quaternion.identity, Vector3.one);
        }

        public static StrewPose Solve(StrewFootprint fp, in StrewSocketInfo mine, in StrewSocketInfo target, float scale)
        {
            float s = Mathf.Max(0.0001f, scale);
            var want = Quaternion.LookRotation(-target.Forward, StrewSocketInfo.SafeUp(target.Forward, target.Up));
            var baseRot = want * Quaternion.Inverse(mine.Rotation);
            var pos = target.Position - baseRot * (mine.Position * s);
            return new StrewPose
            {
                Position = pos,
                Rotation = baseRot * (fp != null ? fp.RootRotation : Quaternion.identity),
                Scale = (fp != null ? fp.RootScale : Vector3.one) * s,
                Frame = Matrix4x4.TRS(pos, baseRot, Vector3.one * s),
            };
        }

        static void RefreshOwners()
        {
            if (!s_OwnersDirty) return;
            s_OwnersDirty = false;
            s_Owners.Clear();
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            var seen = new HashSet<GameObject>();
            var sockets = stage != null ? stage.FindComponentsOfType<StrewSocket>() : Object.FindObjectsByType<StrewSocket>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var s in sockets)
            {
                if (s == null || EditorUtility.IsPersistent(s)) continue;
                var owner = PrefabUtility.GetOutermostPrefabInstanceRoot(s.gameObject);
                if (owner == null) owner = s.transform.parent != null ? s.transform.parent.gameObject : s.gameObject;
                if (seen.Add(owner)) s_Owners.Add(owner);
            }
            var all = stage != null ? stage.FindComponentsOfType<Transform>() : Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var t in all)
            {
                var go = t.gameObject;
                if (EditorUtility.IsPersistent(go) || !PrefabUtility.IsOutermostPrefabInstanceRoot(go)) continue;
                if (seen.Add(go)) s_Owners.Add(go);
            }
        }

        public static void SocketsOf(GameObject owner, bool auto, List<StrewWorldSocket> results)
        {
            if (owner == null) return;
            var src = PrefabUtility.IsOutermostPrefabInstanceRoot(owner) ? PrefabUtility.GetCorrespondingObjectFromSource(owner) : null;
            if (src != null)
            {
                var list = Of(src, auto);
                var m = FrameToWorld(owner.transform, src);
                for (int i = 0; i < list.Count; i++)
                    results.Add(new StrewWorldSocket { Owner = owner, Index = i, Socket = ToWorld(list[i], m) });
                return;
            }
            var socks = owner.GetComponentsInChildren<StrewSocket>();
            for (int i = 0; i < socks.Length; i++)
            {
                var t = socks[i].transform;
                results.Add(new StrewWorldSocket { Owner = owner, Index = i, Socket = new StrewSocketInfo { Name = socks[i].name, Kind = socks[i].Kind ?? "", Position = t.position, Forward = t.forward, Up = t.up } });
            }
        }

        public static void Gather(Vector3 near, float radius, bool auto, ICollection<GameObject> ignore, List<StrewWorldSocket> results)
        {
            results.Clear();
            RefreshOwners();
            float reach = radius + 50f;
            var tmp = new List<StrewWorldSocket>();
            foreach (var owner in s_Owners)
            {
                if (owner == null || !owner.activeInHierarchy) continue;
                if (ignore != null && ignore.Contains(owner)) continue;
                if ((owner.transform.position - near).sqrMagnitude > reach * reach) continue;
                tmp.Clear();
                SocketsOf(owner, auto, tmp);
                foreach (var w in tmp)
                    if ((w.Socket.Position - near).sqrMagnitude <= radius * radius * 4f) results.Add(w);
            }
            float tol2 = JoinTolerance * JoinTolerance;
            for (int i = 0; i < results.Count; i++)
                for (int j = i + 1; j < results.Count; j++)
                {
                    if (results[i].Owner == results[j].Owner) continue;
                    if ((results[i].Socket.Position - results[j].Socket.Position).sqrMagnitude > tol2) continue;
                    var a = results[i]; a.Taken = true; results[i] = a;
                    var b = results[j]; b.Taken = true; results[j] = b;
                }
        }

        public static List<int> Order(List<StrewSocketInfo> mine, in StrewSocketInfo target)
        {
            var idx = new List<int>();
            for (int i = 0; i < mine.Count; i++)
                if (!mine[i].TargetOnly && Compatible(mine[i], target)) idx.Add(i);
            var t = target;
            idx.Sort((a, b) =>
            {
                int c = Vector3.Dot(mine[a].Forward, t.Forward).CompareTo(Vector3.Dot(mine[b].Forward, t.Forward));
                return c != 0 ? c : a.CompareTo(b);
            });
            return idx;
        }

        static readonly List<StrewWorldSocket> s_Found = new List<StrewWorldSocket>();
        public static IReadOnlyList<StrewWorldSocket> LastGathered => s_Found;

        public static bool Snap(GameObject prefab, Vector3 point, float radius, float scale, bool auto, int cycle, out StrewPose pose, out StrewWorldSocket target, out StrewSocketInfo mine)
        {
            pose = default;
            target = default;
            mine = default;
            if (prefab == null) return false;
            Gather(point, radius, auto, null, s_Found);
            var own = Of(prefab, auto);
            if (own.Count == 0) return false;
            float best = radius * radius;
            int bestI = -1;
            for (int i = 0; i < s_Found.Count; i++)
            {
                var w = s_Found[i];
                if (w.Taken || w.Socket.NeverTarget) continue;
                float d = (w.Socket.Position - point).sqrMagnitude;
                if (d > best) continue;
                if (Order(own, w.Socket).Count == 0) continue;
                best = d;
                bestI = i;
            }
            if (bestI < 0) return false;
            target = s_Found[bestI];
            var order = Order(own, target.Socket);
            int pick = order[((cycle % order.Count) + order.Count) % order.Count];
            mine = own[pick];
            pose = Solve(StrewFootprint.Of(prefab), mine, target.Socket, scale);
            return true;
        }

        [MenuItem("GameObject/Strew/Add Socket", false, 31)]
        static void AddSocketMenu(MenuCommand cmd)
        {
            var parent = cmd.context as GameObject ?? Selection.activeGameObject;
            var go = new GameObject("Socket");
            Undo.RegisterCreatedObjectUndo(go, "Add Strew Socket");
            if (parent != null) Undo.SetTransformParent(go.transform, parent.transform, "Add Strew Socket");
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            Undo.AddComponent<StrewSocket>(go);
            Selection.activeGameObject = go;
            ClearCache();
        }
    }
}
