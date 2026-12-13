using System.Collections.Generic;
using UnityEngine;

namespace JamzeySt.Strew
{
    public enum StrewLayerMode { Any, OnlyOn, NeverOn }

    [CreateAssetMenu(menuName = "Strew/Brush Preset", fileName = "Strew Brush Preset", order = 1)]
    public sealed class StrewBrushPreset : ScriptableObject
    {
        [Tooltip("Empty keeps whatever palette is active.")]
        public StrewPalette Palette;
        public string PaletteGroup = "";

        [Min(0.1f)] public float Radius = 5f;
        [Min(0.001f)] public float Density = 0.5f;
        [Min(0f)] public float Spacing = 1f;
        public bool AlignToNormal;
        public bool RandomRotation = true;
        [Min(0.01f)] public float ScaleMin = 0.8f;
        [Min(0.01f)] public float ScaleMax = 1.2f;
        public bool Tint;
        public Color TintA = Color.white;
        public Color TintB = new Color(0.78f, 0.74f, 0.6f, 1f);
        [Range(0f, 90f)] public float SlopeMin;
        [Range(0f, 90f)] public float SlopeMax = 60f;
        public bool UseHeight;
        public float HeightMin = -100f;
        public float HeightMax = 100f;
        public bool LandOnPainted;
        public bool GroupInParent = true;
        public int Layers = ~0;
        public StrewLayerMode TerrainLayerMode = StrewLayerMode.Any;
        public List<TerrainLayer> TerrainLayers = new List<TerrainLayer>();
        [Range(0f, 1f)] public float TerrainLayerThreshold = 0.5f;
        public bool TerrainLayersAlsoOnMeshes = true;
    }
}
