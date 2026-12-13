using System;
using UnityEditor;
using UnityEditor.Overlays;
using UnityEngine;
using UnityEngine.UIElements;

namespace JamzeySt.Strew.Editor
{
    public static class StrewArrangeCommands
    {
        const string Root = StrewInfo.MenuRoot + "Arrange/";

        public static Transform[] Targets => Selection.GetTransforms(SelectionMode.TopLevel | SelectionMode.Editable);

        static Transform Anchor => StrewSettings.instance.ArrangeAlignTo == StrewAlignTo.ActiveObject ? Selection.activeTransform : null;

        public static void Notify(string msg) => StrewFeedback.Warn(msg);

        public static void Align(StrewAxis axis, StrewAlignEdge edge)
        {
            var t = Targets;
            if (!StrewArrange.Align(t, axis, edge, Anchor)) Notify(Anchor != null ? "Select the objects to align to the active one" : "Select at least two objects to align");
            else StrewFeedback.Done($"Aligned {t.Length} objects: {axis} {edge}" + (Anchor != null ? $" of {Anchor.name}" : ""));
        }

        public static void Distribute(StrewAxis axis)
        {
            var t = Targets;
            if (!StrewArrange.Distribute(t, axis, StrewSettings.instance.ArrangeDistribute)) Notify("Select at least three objects to distribute");
            else StrewFeedback.Done($"Distributed {t.Length} objects along {axis} ({StrewSettings.instance.ArrangeDistribute})");
        }

        public static void AlongPath(GameObject pathObject)
        {
            var s = StrewSettings.instance;
            var path = StrewArrange.PathFrom(pathObject);
            if (path == null) { Notify(pathObject == null ? "Pick a path object first" : "The path needs 2+ child objects or a Line Renderer"); return; }
            var targets = Targets;
            var filtered = Array.FindAll(targets, t => t.gameObject != pathObject && !t.IsChildOf(pathObject.transform));
            if (!StrewArrange.AlongPath(filtered, path, s.ArrangeFacePath, s.ArrangeDropOnPath, s.ToFilter())) Notify("Select the objects to line up");
            else StrewFeedback.Done($"Lined up {filtered.Length} objects along {pathObject.name}");
        }

        public static void BetweenEnds()
        {
            var t = Targets;
            if (!StrewArrange.BetweenEnds(t, StrewSettings.instance.ArrangeFacePath)) Notify("Select at least three objects to line up");
            else StrewFeedback.Done($"Lined up {t.Length} objects between the two farthest");
        }

        public static void Replace(bool randomize)
        {
            var s = StrewSettings.instance;
            var targets = Targets;
            if (targets.Length == 0) { Notify("Select objects to replace"); return; }
            StrewReplaceResult r;
            if (randomize)
            {
                var choices = s.Choices();
                if (choices.Count == 0) { Notify("Pick a palette first"); return; }
                r = StrewReplace.Randomize(targets, choices, Environment.TickCount, s.ToReplaceOptions());
            }
            else
            {
                var prefab = s.ReplacePrefab != null ? s.ReplacePrefab : s.ActivePrefab;
                if (prefab == null) { Notify("Pick a prefab to replace with"); return; }
                r = StrewReplace.ReplaceWith(targets, prefab, s.ToReplaceOptions());
            }
            if (r.Created.Count > 0) Selection.objects = r.Created.ToArray();
            string msg = $"Replaced {r.Replaced}";
            if (r.Skipped > 0) msg += $", {r.Skipped} kept";
            if (r.Locked > 0) msg += $", {r.Locked} inside a prefab";
            StrewFeedback.Post(msg, r.Replaced > 0 ? StrewMessageKind.Success : StrewMessageKind.Warning);
        }

        [MenuItem(Root + "Align X Min", priority = 40)] static void AXMin() => Align(StrewAxis.X, StrewAlignEdge.Min);
        [MenuItem(Root + "Align X Center", priority = 41)] static void AXCen() => Align(StrewAxis.X, StrewAlignEdge.Center);
        [MenuItem(Root + "Align X Max", priority = 42)] static void AXMax() => Align(StrewAxis.X, StrewAlignEdge.Max);
        [MenuItem(Root + "Align Y Min", priority = 43)] static void AYMin() => Align(StrewAxis.Y, StrewAlignEdge.Min);
        [MenuItem(Root + "Align Y Center", priority = 44)] static void AYCen() => Align(StrewAxis.Y, StrewAlignEdge.Center);
        [MenuItem(Root + "Align Y Max", priority = 45)] static void AYMax() => Align(StrewAxis.Y, StrewAlignEdge.Max);
        [MenuItem(Root + "Align Z Min", priority = 46)] static void AZMin() => Align(StrewAxis.Z, StrewAlignEdge.Min);
        [MenuItem(Root + "Align Z Center", priority = 47)] static void AZCen() => Align(StrewAxis.Z, StrewAlignEdge.Center);
        [MenuItem(Root + "Align Z Max", priority = 48)] static void AZMax() => Align(StrewAxis.Z, StrewAlignEdge.Max);
        [MenuItem(Root + "Distribute X", priority = 60)] static void DX() => Distribute(StrewAxis.X);
        [MenuItem(Root + "Distribute Y", priority = 61)] static void DY() => Distribute(StrewAxis.Y);
        [MenuItem(Root + "Distribute Z", priority = 62)] static void DZ() => Distribute(StrewAxis.Z);
        [MenuItem(Root + "Line Up Between Ends", priority = 63)] static void LBE() => BetweenEnds();
        [MenuItem(StrewInfo.MenuRoot + "Replace With Prefab", priority = 22)] static void RW() => Replace(false);
        [MenuItem(StrewInfo.MenuRoot + "Randomize From Palette", priority = 23)] static void RR() => Replace(true);

        [MenuItem("GameObject/Strew/Replace With Prefab", false, 2)]
        static void RWContext(MenuCommand cmd) { if (FirstOfMany(cmd)) Replace(false); }

        [MenuItem("GameObject/Strew/Randomize From Palette", false, 3)]
        static void RRContext(MenuCommand cmd) { if (FirstOfMany(cmd)) Replace(true); }

        static bool FirstOfMany(MenuCommand cmd) => cmd.context == null || Selection.objects.Length <= 1 || cmd.context == Selection.objects[0];
    }

    public static class StrewArrangeGUI
    {
        static GameObject s_PathObject;
        static readonly string[] Edges = { "Min", "Center", "Max" };

        static void Defer(Action action) => EditorApplication.delayCall += () => action();

        public static GameObject PathObject { get => s_PathObject; set => s_PathObject = value; }

        public static void Draw()
        {
            int count = StrewArrangeCommands.Targets.Length;
            EditorGUILayout.LabelField($"{count} selected", EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField("Align", EditorStyles.boldLabel);
            DrawAlign(false);
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Distribute", EditorStyles.boldLabel);
            DrawDistribute(false);
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Line up", EditorStyles.boldLabel);
            DrawLineUp(false);
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Replace", EditorStyles.boldLabel);
            DrawReplace(false);
        }

        static GUIStyle ButtonStyle(bool large) => large ? EditorStyles.miniButton : EditorStyles.miniButton;
        static GUILayoutOption[] ButtonHeight(bool large) => large ? new[] { GUILayout.Height(24f) } : new GUILayoutOption[0];

        static void Scoped(Action body)
        {
            var s = StrewSettings.instance;
            float labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 120;
            try
            {
                EditorGUI.BeginChangeCheck();
                body();
                if (EditorGUI.EndChangeCheck()) s.Commit();
            }
            finally
            {
                EditorGUIUtility.labelWidth = labelWidth;
            }
        }

        public static void DrawAlign(bool large) => Scoped(() =>
        {
            var s = StrewSettings.instance;
            s.ArrangeAlignTo = (StrewAlignTo)EditorGUILayout.EnumPopup(new GUIContent("Relative to", "Selection: the bounds of everything selected. Active Object: the last-clicked object stays put."), s.ArrangeAlignTo);
            bool enough = StrewArrangeCommands.Targets.Length >= 2;
            using (new EditorGUI.DisabledScope(!enough))
            {
                foreach (StrewAxis axis in Enum.GetValues(typeof(StrewAxis)))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label(axis.ToString(), EditorStyles.boldLabel, GUILayout.Width(18));
                        for (int e = 0; e < 3; e++)
                            if (GUILayout.Button(new GUIContent(Edges[e], $"Align {axis} {Edges[e]} of every selected object"), ButtonStyle(large), ButtonHeight(large))) { var a = axis; var ed = (StrewAlignEdge)e; Defer(() => StrewArrangeCommands.Align(a, ed)); }
                    }
                }
            }
        });

        public static void DrawDistribute(bool large) => Scoped(() =>
        {
            var s = StrewSettings.instance;
            s.ArrangeDistribute = (StrewDistributeMode)EditorGUILayout.EnumPopup(new GUIContent("Even", "Centers: equal steps between centres. Gaps: equal empty space between objects."), s.ArrangeDistribute);
            using (new EditorGUI.DisabledScope(StrewArrangeCommands.Targets.Length < 3))
            using (new EditorGUILayout.HorizontalScope())
            {
                foreach (StrewAxis axis in Enum.GetValues(typeof(StrewAxis)))
                    if (GUILayout.Button(new GUIContent("Along " + axis, $"Spread the selection evenly along {axis}; the two end objects stay put"), ButtonStyle(large), ButtonHeight(large))) { var a = axis; Defer(() => StrewArrangeCommands.Distribute(a)); }
            }
        });

        public static void DrawLineUp(bool large) => Scoped(() =>
        {
            var s = StrewSettings.instance;
            s_PathObject = (GameObject)EditorGUILayout.ObjectField(new GUIContent("Path", "An object whose children are the path points, or a Line Renderer."), s_PathObject, typeof(GameObject), true);
            s.ArrangeFacePath = EditorGUILayout.Toggle(new GUIContent("Face along path", "Turn each object to face the path direction."), s.ArrangeFacePath);
            s.ArrangeDropOnPath = EditorGUILayout.Toggle(new GUIContent("Drop to ground", "Settle each object on the surface below its spot on the path."), s.ArrangeDropOnPath);
            int count = StrewArrangeCommands.Targets.Length;
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(s_PathObject == null || count < 1))
                    if (GUILayout.Button(new GUIContent("Along path", "Space the selection evenly along the path, keeping its order"), ButtonStyle(large), ButtonHeight(large))) { var path = s_PathObject; Defer(() => StrewArrangeCommands.AlongPath(path)); }
                using (new EditorGUI.DisabledScope(count < 3))
                    if (GUILayout.Button(new GUIContent("Between ends", "The two farthest objects stay put; the rest space out on the line between them"), ButtonStyle(large), ButtonHeight(large))) Defer(StrewArrangeCommands.BetweenEnds);
            }
        });

        public static void DrawReplace(bool large) => Scoped(() =>
        {
            var s = StrewSettings.instance;
            s.ReplacePrefab = (GameObject)EditorGUILayout.ObjectField(new GUIContent("With", "Empty: use the active prefab."), s.ReplacePrefab, typeof(GameObject), false);
            if (s.ReplacePrefab == null)
                EditorGUILayout.LabelField(" ", "Active prefab: " + (s.ActivePrefab != null ? s.ActivePrefab.name : "none"), EditorStyles.miniLabel);
            s.ReplaceKeepRotation = EditorGUILayout.Toggle("Keep rotation", s.ReplaceKeepRotation);
            s.ReplaceKeepScale = EditorGUILayout.Toggle(new GUIContent("Keep scale", "Keeps how much each object was scaled relative to its prefab."), s.ReplaceKeepScale);
            s.ReplaceRestOnBottom = EditorGUILayout.Toggle(new GUIContent("Keep bottom height", "The new object's lowest point sits where the old one's was."), s.ReplaceRestOnBottom);
            s.ReplaceKeepName = EditorGUILayout.Toggle("Keep names", s.ReplaceKeepName);
            int count = StrewArrangeCommands.Targets.Length;
            var with = s.ReplacePrefab != null ? s.ReplacePrefab : s.ActivePrefab;
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(count == 0 || with == null))
                    if (GUILayout.Button(new GUIContent(with != null ? $"Replace with {with.name}" : "Replace", "Swap every selected object for the prefab, keeping where it is"), ButtonStyle(large), ButtonHeight(large))) Defer(() => StrewArrangeCommands.Replace(false));
                using (new EditorGUI.DisabledScope(count == 0 || s.Choices().Count == 0))
                    if (GUILayout.Button(new GUIContent("Randomize from palette", "Swap each selected object for a weighted random pick from the active palette (and group)"), ButtonStyle(large), ButtonHeight(large))) Defer(() => StrewArrangeCommands.Replace(true));
            }
        });
    }

    public sealed class StrewArrangeWindow : EditorWindow
    {
        Vector2 m_Scroll;

        [MenuItem(StrewInfo.MenuRoot + "Arrange", priority = 3)]
        public static void Open()
        {
            var w = GetWindow<StrewArrangeWindow>();
            w.titleContent = new GUIContent("Strew Arrange", EditorGUIUtility.IconContent("Transform Icon").image);
            w.minSize = new Vector2(240f, 300f);
            w.Show();
        }

        void OnSelectionChange() => Repaint();

        void OnGUI()
        {
            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll);
            try { StrewArrangeGUI.Draw(); }
            catch (ExitGUIException) { throw; }
            catch (Exception ex) { Debug.LogException(ex); }
            EditorGUILayout.EndScrollView();
        }
    }

    [Overlay(typeof(SceneView), "jamzeyst-strew-arrange", "Strew Arrange", false)]
    public sealed class StrewArrangeOverlay : Overlay
    {
        public override VisualElement CreatePanelContent()
        {
            var root = new IMGUIContainer(StrewArrangeGUI.Draw);
            root.style.width = 250;
            Selection.selectionChanged += root.MarkDirtyRepaint;
            root.RegisterCallback<DetachFromPanelEvent>(_ => Selection.selectionChanged -= root.MarkDirtyRepaint);
            return root;
        }
    }
}
