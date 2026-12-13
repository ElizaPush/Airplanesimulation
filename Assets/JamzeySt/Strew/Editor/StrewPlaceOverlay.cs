using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.Overlays;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UIElements;

namespace JamzeySt.Strew.Editor
{
    [Overlay(typeof(SceneView), "jamzeyst-strew-place", "Strew Place", true)]
    public sealed class StrewPlaceOverlay : Overlay, ITransientOverlay
    {
        public bool visible => ToolManager.activeToolType == typeof(StrewPlaceTool);

        public override VisualElement CreatePanelContent()
        {
            var root = new IMGUIContainer(OnGUI);
            root.style.width = 260;
            return root;
        }

        static void OnGUI()
        {
            var s = StrewSettings.instance;
            float labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 104;
            try
            {
                EditorGUI.BeginChangeCheck();
                var prefab = StrewPlaceTool.CurrentPrefab;
                using (new EditorGUILayout.HorizontalScope())
                {
                    Texture tex = prefab != null ? (AssetPreview.GetAssetPreview(prefab) ?? AssetPreview.GetMiniThumbnail(prefab)) : null;
                    GUILayout.Box(new GUIContent(tex), GUILayout.Width(44), GUILayout.Height(44));
                    using (new EditorGUILayout.VerticalScope())
                    {
                        s.ActivePrefab = (GameObject)EditorGUILayout.ObjectField(s.ActivePrefab, typeof(GameObject), false);
                        if (GUILayout.Button("Open Palette")) StrewPaletteWindow.Open();
                    }
                }
                if (prefab == null)
                    EditorGUILayout.HelpBox("Pick a prefab here or in the Palette, or drag one from the Project window into the Scene.", MessageType.None);

                s.AlignToNormal = EditorGUILayout.Toggle(new GUIContent("Align to surface", "Tilt to the surface normal. Off keeps the object upright."), s.AlignToNormal);
                s.Mount = (StrewMountMode)EditorGUILayout.EnumPopup(new GUIContent("Mount", "Auto: floors, walls and ceilings by how steep the surface is."), s.Mount);
                using (new EditorGUI.DisabledScope(s.Mount == StrewMountMode.Floor || s.Mount == StrewMountMode.Ceiling))
                    s.WallFacing = (StrewWallFacing)EditorGUILayout.EnumPopup(new GUIContent("Wall facing", "Which side of the prefab faces out of the wall."), s.WallFacing);
                s.RestOn = (StrewRestOn)EditorGUILayout.EnumPopup(new GUIContent("Rest on", "Bounds Bottom: the lowest point touches the surface. Pivot: the prefab's pivot does."), s.RestOn);
                s.HeightOffset = EditorGUILayout.FloatField(new GUIContent("Height offset", "Extra distance along the up direction."), s.HeightOffset);

                using (new EditorGUILayout.HorizontalScope())
                {
                    s.SnapToGrid = EditorGUILayout.Toggle(new GUIContent("Grid snap", "Snap the position to a world grid (floors and gentle slopes)."), s.SnapToGrid);
                    using (new EditorGUI.DisabledScope(!s.SnapToGrid))
                        s.GridSize = Mathf.Max(0.01f, EditorGUILayout.FloatField(s.GridSize, GUILayout.Width(52)));
                }

                s.Yaw = EditorGUILayout.Slider("Rotation", s.Yaw, -180f, 180f);
                using (new EditorGUILayout.HorizontalScope())
                {
                    s.SnapRotation = EditorGUILayout.Toggle("Snap rotation", s.SnapRotation);
                    using (new EditorGUI.DisabledScope(!s.SnapRotation))
                        s.RotationStep = Mathf.Clamp(EditorGUILayout.FloatField(s.RotationStep, GUILayout.Width(52)), 1f, 180f);
                }
                s.RandomYaw = EditorGUILayout.Toggle(new GUIContent("Random rotation", "Pick a new random rotation after each placement."), s.RandomYaw);
                s.Scale = Mathf.Max(0.01f, EditorGUILayout.FloatField("Scale", s.Scale));

                s.Surface = (StrewSurfaceSource)EditorGUILayout.EnumPopup(new GUIContent("Surfaces", "What the cursor can land on. Meshes work without colliders."), s.Surface);
                int mask = EditorGUILayout.MaskField("Layers", InternalEditorUtility.LayerMaskToConcatenatedLayersMask(s.Layers), InternalEditorUtility.layers);
                s.Layers = InternalEditorUtility.ConcatenatedLayersMaskToLayerMask(mask);

                EditorGUILayout.LabelField("Click: place   Shift+Wheel: rotate   Ctrl+Wheel: scale", EditorStyles.wordWrappedMiniLabel);

                if (EditorGUI.EndChangeCheck())
                {
                    s.Commit();
                    SceneView.RepaintAll();
                }
            }
            finally
            {
                EditorGUIUtility.labelWidth = labelWidth;
            }
        }
    }
}
