using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace JamzeySt.Strew.Editor
{
    public static class StrewTerrainLayers
    {
        public static float Weight(Terrain terrain, Vector3 world, TerrainLayer layer)
        {
            if (terrain == null || layer == null) return 0f;
            var td = terrain.terrainData;
            if (td == null) return 0f;
            var layers = td.terrainLayers;
            int idx = System.Array.IndexOf(layers, layer);
            if (idx < 0 || idx >= td.alphamapLayers) return 0f;
            var local = world - terrain.transform.position;
            float u = Mathf.Clamp01(local.x / td.size.x), v = Mathf.Clamp01(local.z / td.size.z);
            int x = Mathf.Clamp(Mathf.RoundToInt(u * (td.alphamapWidth - 1)), 0, td.alphamapWidth - 1);
            int y = Mathf.Clamp(Mathf.RoundToInt(v * (td.alphamapHeight - 1)), 0, td.alphamapHeight - 1);
            return td.GetAlphamaps(x, y, 1, 1)[0, 0, idx];
        }

        public static bool Passes(in StrewHit hit, StrewLayerMode mode, IList<TerrainLayer> layers, float threshold, bool onMeshes)
        {
            if (mode == StrewLayerMode.Any || layers == null || layers.Count == 0) return true;
            var terrain = hit.Object != null ? hit.Object.GetComponent<Terrain>() : null;
            if (terrain == null) return onMeshes;
            float best = 0f;
            foreach (var l in layers) best = Mathf.Max(best, Weight(terrain, hit.Point, l));
            return mode == StrewLayerMode.OnlyOn ? best >= threshold : best < threshold;
        }

        public static List<TerrainLayer> InScene()
        {
            var list = new List<TerrainLayer>();
            foreach (var t in StageUtility.GetCurrentStageHandle().FindComponentsOfType<Terrain>())
            {
                if (t == null || t.terrainData == null) continue;
                foreach (var l in t.terrainData.terrainLayers)
                    if (l != null && !list.Contains(l)) list.Add(l);
            }
            return list;
        }
    }
}
