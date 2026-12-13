using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.Overlays;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UIElements;

namespace JamzeySt.Strew.Editor
{
    [Overlay(typeof(SceneView), "jamzeyst-strew-brush", "Strew Brush", true)]
    public sealed class StrewBrushOverlay : Overlay, ITransientOverlay
    {
        public bool visible => ToolManager.activeToolType == typeof(StrewBrushTool);

        public override VisualElement CreatePanelContent()
        {
            var root = new IMGUIContainer(OnGUI);
            root.style.width = 270;
            return root;
        }

        static void OnGUI()
        {
            var s = StrewSettings.instance;
            float labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 104;
            try
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    var preset = (StrewBrushPreset)EditorGUILayout.ObjectField(s.ActivePreset, typeof(StrewBrushPreset), false);
                    if (EditorGUI.EndChangeCheck())
                    {
                        if (preset != null) StrewBrushPresets.Apply(preset, s);
                        else { s.ActivePreset = null; s.Commit(); }
                        SceneView.RepaintAll();
                    }
                    bool modified = StrewBrushPresets.IsModified(s.ActivePreset, s);
                    using (new EditorGUI.DisabledScope(s.ActivePreset == null || !modified))
                        if (GUILayout.Button(new GUIContent(modified ? "Save*" : "Save", "Save the current brush settings into this preset."), GUILayout.Width(48)))
                            EditorApplication.delayCall += () => StrewBrushPresets.Overwrite(s.ActivePreset, s);
                    if (GUILayout.Button(new GUIContent("New", "Save the current brush settings as a new preset."), GUILayout.Width(40)))
                        EditorApplication.delayCall += () => StrewBrushPresets.SaveAsWithDialog(s);
                }

                EditorGUI.BeginChangeCheck();
                using (new EditorGUILayout.HorizontalScope())
                {
                    s.ActivePalette = (StrewPalette)EditorGUILayout.ObjectField(s.ActivePalette, typeof(StrewPalette), false);
                    if (GUILayout.Button("Open", GUILayout.Width(48))) StrewPaletteWindow.Open();
                }
                var palette = s.ActivePalette;
                if (palette != null && palette.Groups.Count > 0)
                {
                    var names = new string[palette.Groups.Count + 1];
                    names[0] = "All groups";
                    for (int i = 0; i < palette.Groups.Count; i++) names[i + 1] = palette.Groups[i];
                    int current = 0;
                    for (int i = 0; i < palette.Groups.Count; i++) if (palette.Groups[i] == s.EffectiveGroup) current = i + 1;
                    int picked = EditorGUILayout.Popup("Group", current, names);
                    s.ActiveGroup = picked == 0 ? "" : names[picked];
                }
                int count = s.Choices().Count;
                if (count == 0) EditorGUILayout.HelpBox("Pick a palette (or a prefab in the Place tool) to paint with.", MessageType.None);

                s.BrushMode = (StrewBrushMode)GUILayout.Toolbar((int)s.BrushMode, new[] { "Paint", "Erase" });
                s.BrushRadius = Mathf.Max(0.1f, EditorGUILayout.FloatField("Radius", s.BrushRadius));
                s.BrushDensity = Mathf.Max(0.001f, EditorGUILayout.FloatField(new GUIContent("Density / m²", "How many objects per square metre the brush fills up to."), s.BrushDensity));
                s.BrushSpacing = Mathf.Max(0f, EditorGUILayout.FloatField(new GUIContent("Min spacing", "No two objects closer than this (metres)."), s.BrushSpacing));

                s.BrushAlignToNormal = EditorGUILayout.Toggle("Align to surface", s.BrushAlignToNormal);
                s.BrushRandomYaw = EditorGUILayout.Toggle("Random rotation", s.BrushRandomYaw);
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.PrefixLabel("Scale");
                    s.BrushScaleMin = Mathf.Max(0.01f, EditorGUILayout.FloatField(s.BrushScaleMin));
                    s.BrushScaleMax = Mathf.Max(0.01f, EditorGUILayout.FloatField(s.BrushScaleMax));
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    s.BrushTint = EditorGUILayout.Toggle(new GUIContent("Tint", "Random colour between the two swatches, without copying materials."), s.BrushTint);
                    using (new EditorGUI.DisabledScope(!s.BrushTint))
                    {
                        s.BrushTintA = EditorGUILayout.ColorField(GUIContent.none, s.BrushTintA, false, false, false, GUILayout.Width(40));
                        s.BrushTintB = EditorGUILayout.ColorField(GUIContent.none, s.BrushTintB, false, false, false, GUILayout.Width(40));
                    }
                }

                float min = s.BrushSlopeMin, max = s.BrushSlopeMax;
                EditorGUILayout.MinMaxSlider(new GUIContent($"Slope {min:0}–{max:0}°", "Only surfaces within this steepness."), ref min, ref max, 0f, 90f);
                s.BrushSlopeMin = min;
                s.BrushSlopeMax = max;
                using (new EditorGUILayout.HorizontalScope())
                {
                    s.BrushUseHeight = EditorGUILayout.Toggle(new GUIContent("Height", "Only between these world heights."), s.BrushUseHeight);
                    using (new EditorGUI.DisabledScope(!s.BrushUseHeight))
                    {
                        s.BrushHeightMin = EditorGUILayout.FloatField(s.BrushHeightMin);
                        s.BrushHeightMax = EditorGUILayout.FloatField(s.BrushHeightMax);
                    }
                }
                int mask = EditorGUILayout.MaskField("Layers", InternalEditorUtility.LayerMaskToConcatenatedLayersMask(s.Layers), InternalEditorUtility.layers);
                s.Layers = InternalEditorUtility.ConcatenatedLayersMaskToLayerMask(mask);
                s.BrushLandOnStrewn = EditorGUILayout.Toggle(new GUIContent("Land on painted", "Let new objects land on top of ones already painted."), s.BrushLandOnStrewn);
                s.BrushGroup = EditorGUILayout.Toggle(new GUIContent("Group in parent", "Put painted objects under a \"Strew · <palette>\" object."), s.BrushGroup);

                EditorGUILayout.LabelField("Drag: paint   Shift+drag: erase   Ctrl+Wheel: radius", EditorStyles.wordWrappedMiniLabel);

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
