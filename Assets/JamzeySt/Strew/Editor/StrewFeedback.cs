using System;
using UnityEditor;
using UnityEngine;

namespace JamzeySt.Strew.Editor
{
    public enum StrewMessageKind { Info, Success, Warning }

    public static class StrewFeedback
    {
        public static string Message { get; private set; } = "";
        public static StrewMessageKind Kind { get; private set; }
        public static double PostedAt { get; private set; } = -1000.0;
        public static event Action Changed;

        public static float Age => (float)(EditorApplication.timeSinceStartup - PostedAt);

        public static void Post(string message, StrewMessageKind kind = StrewMessageKind.Info, bool scene = true)
        {
            Message = message ?? "";
            Kind = kind;
            PostedAt = EditorApplication.timeSinceStartup;
            if (scene && StrewSettings.instance.SceneNotifications)
            {
                var view = SceneView.lastActiveSceneView;
                if (view != null) view.ShowNotification(new GUIContent(Message), 1.5);
            }
            try { Changed?.Invoke(); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        public static void Warn(string message) => Post(message, StrewMessageKind.Warning);
        public static void Done(string message, bool scene = true) => Post(message, StrewMessageKind.Success, scene);
    }
}
