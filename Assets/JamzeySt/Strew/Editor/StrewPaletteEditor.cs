using UnityEngine;

namespace JamzeySt.Strew.Editor
{
    [UnityEditor.CustomEditor(typeof(StrewPalette))]
    public sealed class StrewPaletteEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var palette = (StrewPalette)target;
            UnityEditor.EditorGUILayout.HelpBox($"{palette.Count} prefab(s). Drop prefabs onto the Strew Palette window to add them.", UnityEditor.MessageType.None);
            if (GUILayout.Button("Open in Strew Palette"))
            {
                StrewSettings.instance.ActivePalette = palette;
                StrewSettings.instance.Commit();
                StrewPaletteWindow.Open();
            }
            DrawDefaultInspector();
        }
    }
}
