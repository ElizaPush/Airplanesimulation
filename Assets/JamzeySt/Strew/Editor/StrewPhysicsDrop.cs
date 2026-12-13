using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JamzeySt.Strew.Editor
{
    public sealed class StrewPhysicsDropOptions
    {
        public float DropHeight;
        public bool Tumble;
        public float MaxSeconds = 5f;
        public int Seed;
    }

    public sealed class StrewPhysicsDrop
    {
        public const float StepSeconds = 0.02f;
        const float MinSeconds = 0.3f;

        struct BodyState { public Rigidbody Body; public bool Added; public bool Kinematic; public bool Gravity; }

        readonly List<Transform> m_Targets = new List<Transform>();
        readonly List<Vector3> m_StartPos = new List<Vector3>();
        readonly List<Quaternion> m_StartRot = new List<Quaternion>();
        readonly List<BodyState> m_Bodies = new List<BodyState>();
        readonly List<Component> m_Temp = new List<Component>();
        readonly List<(Rigidbody rb, bool kinematic)> m_Frozen = new List<(Rigidbody, bool)>();
        readonly List<(MeshCollider mc, bool convex)> m_Convex = new List<(MeshCollider, bool)>();
        readonly StrewPhysicsDropOptions m_O;
        readonly SimulationMode m_PrevMode;
        float m_Time;
        bool m_Finished;

        public static StrewPhysicsDrop Current { get; private set; }
        public static event Action Changed;

        public int Count => m_Targets.Count;
        public float Seconds => m_Time;
        public float Progress => Mathf.Clamp01(m_Time / Mathf.Max(0.1f, m_O.MaxSeconds));
        public bool Done { get; private set; }
        public int TempColliders { get; private set; }

        public StrewPhysicsDrop(IList<Transform> targets, StrewPhysicsDropOptions options)
        {
            m_O = options ?? new StrewPhysicsDropOptions();
            var set = new HashSet<Transform>();
            foreach (var t in targets)
                if (t != null && set.Add(t)) m_Targets.Add(t);
            foreach (var t in m_Targets)
            {
                m_StartPos.Add(t.position);
                m_StartRot.Add(t.rotation);
            }

            m_PrevMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            try { Setup(set); }
            catch
            {
                Cleanup();
                throw;
            }
        }

        bool IsTarget(Transform t, HashSet<Transform> set)
        {
            for (; t != null; t = t.parent)
                if (set.Contains(t)) return true;
            return false;
        }

        void Setup(HashSet<Transform> set)
        {
            var stage = StageUtility.GetCurrentStageHandle();
            foreach (var rb in stage.FindComponentsOfType<Rigidbody>())
                if (rb != null && !rb.isKinematic && !IsTarget(rb.transform, set))
                {
                    m_Frozen.Add((rb, rb.isKinematic));
                    rb.isKinematic = true;
                }

            var rng = new System.Random(m_O.Seed);
            bool anyBounds = false;
            Bounds region = default;
            foreach (var t in m_Targets)
            {
                if (m_O.DropHeight > 0f) t.position += Vector3.up * m_O.DropHeight;

                var colliders = t.GetComponentsInChildren<Collider>();
                bool hasCollider = false;
                foreach (var c in colliders)
                {
                    if (!c.enabled || c.isTrigger) continue;
                    hasCollider = true;
                    if (c is MeshCollider mc && !mc.convex)
                    {
                        m_Convex.Add((mc, false));
                        mc.convex = true;
                    }
                }
                if (!hasCollider)
                {
                    foreach (var mf in t.GetComponentsInChildren<MeshFilter>())
                    {
                        if (mf.sharedMesh == null) continue;
                        var mc = Temp<MeshCollider>(mf.gameObject);
                        mc.sharedMesh = mf.sharedMesh;
                        mc.convex = true;
                    }
                }

                var body = t.GetComponent<Rigidbody>();
                var state = new BodyState { Body = body, Added = body == null };
                if (body == null) body = Temp<Rigidbody>(t.gameObject);
                state.Body = body;
                state.Kinematic = body.isKinematic;
                state.Gravity = body.useGravity;
                body.isKinematic = false;
                body.useGravity = true;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = m_O.Tumble
                    ? new Vector3((float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f) * 4f
                    : Vector3.zero;
                m_Bodies.Add(state);

                var b = StrewBounds.World(t);
                if (!anyBounds) { region = b; anyBounds = true; }
                else region.Encapsulate(b);
            }

            if (anyBounds)
            {
                region.Expand(new Vector3(20f, 0f, 20f));
                region.SetMinMax(new Vector3(region.min.x, region.min.y - 500f, region.min.z), new Vector3(region.max.x, region.max.y + 1f, region.max.z));
                foreach (var mf in stage.FindComponentsOfType<MeshFilter>())
                {
                    if (mf == null || mf.sharedMesh == null || !mf.gameObject.activeInHierarchy || IsTarget(mf.transform, set)) continue;
                    if (!mf.TryGetComponent(out MeshRenderer r) || !r.enabled || !r.bounds.Intersects(region)) continue;
                    if (mf.GetComponent<Collider>() != null) continue;
                    var mc = Temp<MeshCollider>(mf.gameObject);
                    mc.sharedMesh = mf.sharedMesh;
                    TempColliders++;
                }
                foreach (var terrain in stage.FindComponentsOfType<Terrain>())
                {
                    if (terrain == null || terrain.terrainData == null || !terrain.isActiveAndEnabled) continue;
                    if (terrain.TryGetComponent(out TerrainCollider tc) && tc.enabled) continue;
                    var col = Temp<TerrainCollider>(terrain.gameObject);
                    col.terrainData = terrain.terrainData;
                    TempColliders++;
                }
            }
            Physics.SyncTransforms();
        }

        T Temp<T>(GameObject go) where T : Component
        {
            var c = go.AddComponent<T>();
            c.hideFlags = HideFlags.DontSave | HideFlags.HideInInspector;
            m_Temp.Add(c);
            return c;
        }

        public bool Step(int steps)
        {
            if (Done) return false;
            for (int i = 0; i < steps; i++)
            {
                Physics.Simulate(StepSeconds);
                m_Time += StepSeconds;
                if (m_Time >= m_O.MaxSeconds || (m_Time >= MinSeconds && AllAsleep()))
                {
                    Done = true;
                    break;
                }
            }
            return !Done;
        }

        bool AllAsleep()
        {
            foreach (var b in m_Bodies)
                if (b.Body != null && !b.Body.IsSleeping()) return false;
            return true;
        }

        public int Finish(bool keep)
        {
            if (m_Finished) return 0;
            m_Finished = true;
            var endPos = new List<Vector3>();
            var endRot = new List<Quaternion>();
            foreach (var t in m_Targets)
            {
                endPos.Add(t != null ? t.position : Vector3.zero);
                endRot.Add(t != null ? t.rotation : Quaternion.identity);
            }
            Cleanup();

            int moved = 0;
            var alive = new List<Object>();
            for (int i = 0; i < m_Targets.Count; i++)
            {
                var t = m_Targets[i];
                if (t == null) continue;
                t.SetPositionAndRotation(m_StartPos[i], m_StartRot[i]);
                alive.Add(t);
            }
            if (keep && alive.Count > 0)
            {
                Undo.RecordObjects(alive.ToArray(), "Strew Physics Drop");
                for (int i = 0; i < m_Targets.Count; i++)
                {
                    var t = m_Targets[i];
                    if (t == null) continue;
                    if ((endPos[i] - m_StartPos[i]).sqrMagnitude > 1e-8f || Quaternion.Angle(endRot[i], m_StartRot[i]) > 0.01f) moved++;
                    t.SetPositionAndRotation(endPos[i], endRot[i]);
                }
            }
            Physics.SyncTransforms();
            StrewSurface.MarkDirty();
            return moved;
        }

        void Cleanup()
        {
            foreach (var b in m_Bodies)
            {
                if (b.Body == null || b.Added) continue;
                b.Body.isKinematic = b.Kinematic;
                b.Body.useGravity = b.Gravity;
            }
            for (int i = m_Temp.Count - 1; i >= 0; i--)
                if (m_Temp[i] != null) Object.DestroyImmediate(m_Temp[i]);
            m_Temp.Clear();
            foreach (var (mc, convex) in m_Convex)
                if (mc != null) mc.convex = convex;
            foreach (var (rb, kinematic) in m_Frozen)
                if (rb != null) rb.isKinematic = kinematic;
            Physics.simulationMode = m_PrevMode;
        }

        public static int Run(IList<Transform> targets, StrewPhysicsDropOptions options, out float seconds)
        {
            var drop = new StrewPhysicsDrop(targets, options);
            try
            {
                while (drop.Step(25)) { }
            }
            finally
            {
                seconds = drop.Seconds;
            }
            return drop.Finish(true);
        }

        public static bool Start(IList<Transform> targets, StrewPhysicsDropOptions options, string label = null)
        {
            End(true);
            if (targets == null || targets.Count == 0) { StrewFeedback.Warn("Select objects to drop with physics"); return false; }
            try { Current = new StrewPhysicsDrop(targets, options); }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                StrewFeedback.Warn("Physics drop couldn't start");
                return false;
            }
            s_Label = label;
            EditorApplication.update += Tick;
            AssemblyReloadEvents.beforeAssemblyReload += Abort;
            EditorApplication.playModeStateChanged += OnPlayMode;
            StrewFeedback.Post($"Simulating {Current.Count} object{(Current.Count == 1 ? "" : "s")}…", StrewMessageKind.Info, false);
            Changed?.Invoke();
            return true;
        }

        static string s_Label;

        static void Tick()
        {
            var d = Current;
            if (d == null) { EditorApplication.update -= Tick; return; }
            try
            {
                if (!d.Step(3)) End(true);
                SceneView.RepaintAll();
                Changed?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                End(false);
            }
        }

        static void Abort() => End(false);

        static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode) End(false);
        }

        public static void End(bool keep)
        {
            var d = Current;
            if (d == null) return;
            Current = null;
            EditorApplication.update -= Tick;
            AssemblyReloadEvents.beforeAssemblyReload -= Abort;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            int moved = d.Finish(keep);
            if (keep) StrewFeedback.Done($"{s_Label ?? "Physics drop"}: {moved} of {d.Count} settled in {d.Seconds:0.0} s (one Undo)");
            else StrewFeedback.Post("Physics drop cancelled: everything is back where it was", StrewMessageKind.Info);
            Changed?.Invoke();
        }

        public static void DropSelection()
        {
            var s = StrewSettings.instance;
            Start(Selection.GetTransforms(SelectionMode.TopLevel | SelectionMode.Editable), s.ToPhysicsOptions(Environment.TickCount));
        }

        [MenuItem(StrewInfo.MenuRoot + "Physics Drop", priority = 22)]
        static void Menu() => DropSelection();

        [MenuItem(StrewInfo.MenuRoot + "Physics Drop", true)]
        static bool MenuValid() => Selection.GetTransforms(SelectionMode.TopLevel | SelectionMode.Editable).Length > 0;

        [MenuItem("GameObject/Strew/Physics Drop", false, 2)]
        static void Context(MenuCommand cmd)
        {
            if (cmd.context == null || Selection.objects.Length <= 1 || cmd.context == Selection.objects[0]) DropSelection();
        }

        [UnityEditor.ShortcutManagement.Shortcut("Strew/Physics Drop")]
        static void ShortcutDrop() => DropSelection();
    }
}
