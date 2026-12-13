using System.IO;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;

namespace JamzeySt.Strew.Editor
{
    public static class StrewBrushPresets
    {
        public const string DefaultFolder = StrewAssets.GeneratedFolder + "/Brush Presets";

        public static void Capture(StrewSettings s, StrewBrushPreset p, bool includePalette)
        {
            if (includePalette)
            {
                p.Palette = s.ActivePalette;
                p.PaletteGroup = s.EffectiveGroup;
            }
            p.Radius = s.BrushRadius;
            p.Density = s.BrushDensity;
            p.Spacing = s.BrushSpacing;
            p.AlignToNormal = s.BrushAlignToNormal;
            p.RandomRotation = s.BrushRandomYaw;
            p.ScaleMin = s.BrushScaleMin;
            p.ScaleMax = s.BrushScaleMax;
            p.Tint = s.BrushTint;
            p.TintA = s.BrushTintA;
            p.TintB = s.BrushTintB;
            p.SlopeMin = s.BrushSlopeMin;
            p.SlopeMax = s.BrushSlopeMax;
            p.UseHeight = s.BrushUseHeight;
            p.HeightMin = s.BrushHeightMin;
            p.HeightMax = s.BrushHeightMax;
            p.LandOnPainted = s.BrushLandOnStrewn;
            p.GroupInParent = s.BrushGroup;
            p.Layers = s.Layers;
            p.TerrainLayerMode = s.BrushLayerMode;
            p.TerrainLayers = new System.Collections.Generic.List<TerrainLayer>(s.BrushLayers);
            p.TerrainLayerThreshold = s.BrushLayerThreshold;
            p.TerrainLayersAlsoOnMeshes = s.BrushLayersOnMeshes;
        }

        public static void Apply(StrewBrushPreset p, StrewSettings s)
        {
            if (p == null) return;
            if (p.Palette != null)
            {
                s.ActivePalette = p.Palette;
                s.ActiveGroup = p.PaletteGroup ?? "";
            }
            s.BrushRadius = p.Radius;
            s.BrushDensity = p.Density;
            s.BrushSpacing = p.Spacing;
            s.BrushAlignToNormal = p.AlignToNormal;
            s.BrushRandomYaw = p.RandomRotation;
            s.BrushScaleMin = p.ScaleMin;
            s.BrushScaleMax = p.ScaleMax;
            s.BrushTint = p.Tint;
            s.BrushTintA = p.TintA;
            s.BrushTintB = p.TintB;
            s.BrushSlopeMin = p.SlopeMin;
            s.BrushSlopeMax = p.SlopeMax;
            s.BrushUseHeight = p.UseHeight;
            s.BrushHeightMin = p.HeightMin;
            s.BrushHeightMax = p.HeightMax;
            s.BrushLandOnStrewn = p.LandOnPainted;
            s.BrushGroup = p.GroupInParent;
            s.Layers = p.Layers;
            s.BrushLayerMode = p.TerrainLayerMode;
            s.BrushLayers = new System.Collections.Generic.List<TerrainLayer>(p.TerrainLayers ?? new System.Collections.Generic.List<TerrainLayer>());
            s.BrushLayerThreshold = p.TerrainLayerThreshold;
            s.BrushLayersOnMeshes = p.TerrainLayersAlsoOnMeshes;
            s.ActivePreset = p;
            s.Commit();
        }

        public static bool IsModified(StrewBrushPreset p, StrewSettings s)
        {
            if (p == null) return false;
            var probe = ScriptableObject.CreateInstance<StrewBrushPreset>();
            try
            {
                probe.name = p.name;
                probe.Palette = p.Palette;
                probe.PaletteGroup = p.PaletteGroup;
                Capture(s, probe, p.Palette != null);
                return EditorJsonUtility.ToJson(probe) != EditorJsonUtility.ToJson(p);
            }
            finally
            {
                Object.DestroyImmediate(probe);
            }
        }

        public static void Overwrite(StrewBrushPreset p, StrewSettings s)
        {
            if (p == null) return;
            Undo.RecordObject(p, "Save Strew Brush Preset");
            Capture(s, p, p.Palette != null || s.ActivePalette != null);
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssetIfDirty(p);
        }

        public static StrewBrushPreset CreateAt(string path, StrewSettings s, bool includePalette = true)
        {
            StrewAssets.EnsureFolder(Path.GetDirectoryName(path));
            var p = ScriptableObject.CreateInstance<StrewBrushPreset>();
            Capture(s, p, includePalette);
            AssetDatabase.CreateAsset(p, path);
            AssetDatabase.SaveAssets();
            s.ActivePreset = p;
            s.Commit();
            return p;
        }

        public static StrewBrushPreset SaveAsWithDialog(StrewSettings s)
        {
            StrewAssets.EnsureFolder(DefaultFolder);
            var path = EditorUtility.SaveFilePanelInProject("Save Strew Brush Preset", "Strew Brush Preset", "asset", "Choose where to save the brush preset.", DefaultFolder);
            return string.IsNullOrEmpty(path) ? null : CreateAt(path, s);
        }
    }

    [CustomEditor(typeof(StrewBrushPreset))]
    public sealed class StrewBrushPresetEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            if (GUILayout.Button("Use in Strew Brush"))
            {
                StrewBrushPresets.Apply((StrewBrushPreset)target, StrewSettings.instance);
                ToolManager.SetActiveTool<StrewBrushTool>();
                SceneView.RepaintAll();
            }
            DrawDefaultInspector();
        }
    }
}
