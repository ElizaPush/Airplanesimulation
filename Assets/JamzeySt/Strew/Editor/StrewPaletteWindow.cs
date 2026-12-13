using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JamzeySt.Strew.Editor
{
    public sealed class StrewPaletteView
    {
        readonly Action m_Repaint;

        public StrewPaletteView(Action repaint) => m_Repaint = repaint ?? (() => { });

        public bool Strip;

        const float Pad = 4f;
        const float LabelHeight = 16f;
        const float ScrollbarWidth = 14f;
        static Color SelectedColor => StrewUI.Accent;
        static readonly Color TileColor = new Color(0f, 0f, 0f, 0.18f);

        Vector2 m_Scroll;
        int m_PressIndex = -1;
        Vector2 m_PressPos;
        bool m_Logged;
        string m_Renaming;
        string m_RenameText;
        bool m_FocusRename;
        readonly List<int> m_Visible = new List<int>();
        static GUIStyle s_Badge;

        public void OnGUI()
        {
            try { DoGUI(); }
            catch (ExitGUIException) { throw; }
            catch (Exception ex)
            {
                if (!m_Logged) { m_Logged = true; Debug.LogException(ex); }
            }
        }

        void DoGUI()
        {
            var s = StrewSettings.instance;
            var e = Event.current;
            if (e.type == EventType.MouseUp) m_PressIndex = -1;

            var palette = s.ActivePalette;
            if (Strip)
            {
                GUILayout.Space(4f);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(8f);
                    EditorGUI.BeginChangeCheck();
                    var picked = (StrewPalette)EditorGUILayout.ObjectField(s.ActivePalette, typeof(StrewPalette), false, GUILayout.Width(170f), GUILayout.Height(20f));
                    if (EditorGUI.EndChangeCheck()) { s.ActivePalette = picked; s.ActiveGroup = ""; s.Commit(); }
                    if (StrewUI.PillButton("New", "Create a palette in Assets/Strew Generated")) EditorApplication.delayCall += CreateWithDialog;
                    GUILayout.Space(2f);
                    FolderButton(palette);
                    GUILayout.Space(10f);
                    if (palette != null) GroupPills(palette, s);
                    GUILayout.FlexibleSpace();
                    EditorGUI.BeginChangeCheck();
                    float size = GUILayout.HorizontalSlider(s.TileSize, 48f, 112f, GUILayout.Width(60f));
                    if (EditorGUI.EndChangeCheck()) { s.TileSize = size; s.Commit(); }
                    GUILayout.Space(8f);
                }
                GUILayout.Space(2f);
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
                {
                    EditorGUI.BeginChangeCheck();
                    var picked = (StrewPalette)EditorGUILayout.ObjectField(s.ActivePalette, typeof(StrewPalette), false, GUILayout.MinWidth(100f));
                    if (EditorGUI.EndChangeCheck()) { s.ActivePalette = picked; s.ActiveGroup = ""; s.Commit(); }
                    if (GUILayout.Button("New", EditorStyles.toolbarButton, GUILayout.Width(40f))) CreateWithDialog();
                    var folderLabel = palette != null && StrewPaletteFolders.FolderOf(palette).Length > 0 ? "Folder: " + System.IO.Path.GetFileName(StrewPaletteFolders.FolderOf(palette)) : "Folder";
                    if (GUILayout.Button(new GUIContent(folderLabel, FolderTip(palette)), EditorStyles.toolbarDropDown, GUILayout.ExpandWidth(false))) FolderMenu(palette);
                    GUILayout.FlexibleSpace();
                    EditorGUI.BeginChangeCheck();
                    float size = GUILayout.HorizontalSlider(s.TileSize, 48f, 128f, GUILayout.Width(70f));
                    if (EditorGUI.EndChangeCheck()) { s.TileSize = size; s.Commit(); }
                }
                if (palette != null) GroupBar(palette, s);
            }

            Rect area = GUILayoutUtility.GetRect(GUIContent.none, GUIStyle.none, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            string group = s.EffectiveGroup;
            HandleDrop(area, palette, group);

            m_Visible.Clear();
            if (palette != null)
                for (int i = 0; i < palette.Count; i++)
                    if (group.Length == 0 || palette.Entries[i].GroupName == group) m_Visible.Add(i);

            if (palette == null || m_Visible.Count == 0)
            {
                string msg = palette == null
                    ? "Drop prefabs or a folder here to start a palette, or press New."
                    : group.Length > 0 ? $"Drop prefabs here to add them to \"{group}\"." : "Drop prefabs or a whole folder from the Project window here.";
                if (Strip && Event.current.type == EventType.Repaint)
                {
                    var zone = new Rect(area.x + 8f, area.y + 4f, area.width - 16f, area.height - 8f);
                    bool dragging = DragAndDrop.objectReferences.Length > 0 && zone.Contains(Event.current.mousePosition);
                    StrewUI.RoundRect(zone, dragging ? StrewUI.AccentSoft : StrewUI.Track, 8f, dragging ? StrewUI.Accent : StrewUI.CardBorder, 1f);
                }
                GUI.Label(area, msg, EditorStyles.centeredGreyMiniLabel);
            }
            else
            {
                Grid(area, palette, s);
            }

            if (palette != null && !Strip) SelectedStrip(palette, s);
            if (AssetPreview.IsLoadingAssetPreviews()) m_Repaint();
        }

        void GroupBar(StrewPalette palette, StrewSettings s)
        {
            string current = s.EffectiveGroup;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Toggle(current.Length == 0, "All", EditorStyles.toolbarButton, GUILayout.ExpandWidth(false)) && current.Length != 0)
                    SetGroup(s, "");

                foreach (var g in palette.Groups)
                {
                    if (m_Renaming == g)
                    {
                        var ev = Event.current;
                        bool commit = ev.type == EventType.KeyDown && (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter);
                        bool cancel = ev.type == EventType.KeyDown && ev.keyCode == KeyCode.Escape;
                        GUI.SetNextControlName("StrewRename");
                        m_RenameText = EditorGUILayout.TextField(m_RenameText, EditorStyles.toolbarTextField, GUILayout.Width(90f));
                        if (m_FocusRename) { EditorGUI.FocusTextInControl("StrewRename"); m_FocusRename = false; }
                        if (commit || cancel)
                        {
                            string from = m_Renaming, to = m_RenameText;
                            m_Renaming = null;
                            if (commit && to != from) EditorApplication.delayCall += () => { StrewPaletteUtility.RenameGroup(palette, from, to); m_Repaint(); };
                            ev.Use();
                            GUIUtility.ExitGUI();
                        }
                        continue;
                    }

                    var r = GUILayoutUtility.GetRect(new GUIContent(g), EditorStyles.toolbarButton, GUILayout.ExpandWidth(false));
                    if (Event.current.type == EventType.ContextClick && r.Contains(Event.current.mousePosition))
                    {
                        string name = g;
                        var menu = new GenericMenu();
                        menu.AddItem(new GUIContent("Rename"), false, () => BeginRename(name));
                        menu.AddItem(new GUIContent("Delete Group (keeps the prefabs)"), false, () =>
                        {
                            StrewPaletteUtility.RemoveGroup(palette, name);
                            if (s.ActiveGroup == name) SetGroup(s, "");
                            m_Repaint();
                        });
                        menu.ShowAsContext();
                        Event.current.Use();
                    }
                    if (GUI.Toggle(r, current == g, g, EditorStyles.toolbarButton) && current != g) SetGroup(s, g);
                }

                if (GUILayout.Button(new GUIContent("+", "Add a group"), EditorStyles.toolbarButton, GUILayout.Width(22f)))
                {
                    string name = StrewPaletteUtility.UniqueGroupName(palette);
                    EditorApplication.delayCall += () =>
                    {
                        StrewPaletteUtility.AddGroup(palette, name);
                        SetGroup(s, name);
                        BeginRename(name);
                    };
                }
                GUILayout.FlexibleSpace();
            }
        }

        void GroupPills(StrewPalette palette, StrewSettings s)
        {
            string current = s.EffectiveGroup;
            var all = GUILayoutUtility.GetRect(StrewUI.PillWidth("All"), 22f, GUILayout.Width(StrewUI.PillWidth("All")), GUILayout.Height(22f));
            all.y += 1f; all.height -= 2f;
            if (StrewUI.Pill(all, "All", current.Length == 0, "Every prefab in the palette") && current.Length != 0) SetGroup(s, "");
            GUILayout.Space(4f);
            foreach (var g in palette.Groups)
            {
                if (m_Renaming == g)
                {
                    var ev = Event.current;
                    bool commit = ev.type == EventType.KeyDown && (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter);
                    bool cancel = ev.type == EventType.KeyDown && ev.keyCode == KeyCode.Escape;
                    GUI.SetNextControlName("StrewRename");
                    m_RenameText = EditorGUILayout.TextField(m_RenameText, GUILayout.Width(100f));
                    if (m_FocusRename) { EditorGUI.FocusTextInControl("StrewRename"); m_FocusRename = false; }
                    if (commit || cancel)
                    {
                        string from = m_Renaming, to = m_RenameText;
                        m_Renaming = null;
                        if (commit && to != from) EditorApplication.delayCall += () => { StrewPaletteUtility.RenameGroup(palette, from, to); m_Repaint(); };
                        ev.Use();
                        GUIUtility.ExitGUI();
                    }
                    GUILayout.Space(4f);
                    continue;
                }
                float w = StrewUI.PillWidth(g);
                var r = GUILayoutUtility.GetRect(w, 22f, GUILayout.Width(w), GUILayout.Height(22f));
                r.y += 1f; r.height -= 2f;
                if (Event.current.type == EventType.ContextClick && r.Contains(Event.current.mousePosition))
                {
                    string name = g;
                    var menu = new GenericMenu();
                    menu.AddItem(new GUIContent("Rename"), false, () => BeginRename(name));
                    menu.AddItem(new GUIContent("Delete Group (keeps the prefabs)"), false, () =>
                    {
                        StrewPaletteUtility.RemoveGroup(palette, name);
                        if (s.ActiveGroup == name) SetGroup(s, "");
                        m_Repaint();
                    });
                    menu.ShowAsContext();
                    Event.current.Use();
                }
                if (StrewUI.Pill(r, g, current == g, "Right-click to rename or delete") && current != g) SetGroup(s, g);
                GUILayout.Space(4f);
            }
            if (StrewUI.PillButton("+", "Add a group"))
            {
                string name = StrewPaletteUtility.UniqueGroupName(palette);
                EditorApplication.delayCall += () =>
                {
                    StrewPaletteUtility.AddGroup(palette, name);
                    SetGroup(s, name);
                    BeginRename(name);
                };
            }
        }

        void BeginRename(string group)
        {
            m_Renaming = group;
            m_RenameText = group;
            m_FocusRename = true;
            m_Repaint();
        }

        static void SetGroup(StrewSettings s, string group)
        {
            s.ActiveGroup = group;
            s.Commit();
            SceneView.RepaintAll();
        }

        void Grid(Rect area, StrewPalette palette, StrewSettings s)
        {
            float tile = s.TileSize;
            int cols = Mathf.Max(1, Mathf.FloorToInt((area.width - Pad - ScrollbarWidth) / (tile + Pad)));
            int rows = Mathf.CeilToInt(m_Visible.Count / (float)cols);
            var content = new Rect(0f, 0f, area.width - ScrollbarWidth, Pad + rows * (tile + LabelHeight + Pad));

            m_Scroll = GUI.BeginScrollView(area, m_Scroll, content);
            for (int v = 0; v < m_Visible.Count; v++)
            {
                int index = m_Visible[v];
                var entry = palette.Entries[index];
                var r = new Rect(Pad + (v % cols) * (tile + Pad), Pad + (v / cols) * (tile + LabelHeight + Pad), tile, tile + LabelHeight);
                if (Strip) DrawRoundTile(r, tile, entry, entry.Prefab != null && entry.Prefab == s.ActivePrefab);
                else DrawTile(r, tile, entry, entry.Prefab != null && entry.Prefab == s.ActivePrefab);
                HandleTileInput(Event.current, r, index, entry.Prefab, palette, s);
            }
            GUI.EndScrollView();
        }

        static void DrawRoundTile(Rect r, float tile, StrewPalette.Entry entry, bool selected)
        {
            if (Event.current.type != EventType.Repaint) return;
            var prefab = entry.Prefab;
            var img = new Rect(r.x, r.y, tile, tile);
            bool hover = img.Contains(Event.current.mousePosition);
            StrewUI.RoundRect(img, selected ? StrewUI.AccentSoft : hover ? StrewUI.ButtonHover : StrewUI.ButtonBg, 8f, selected ? StrewUI.Accent : StrewUI.CardBorder, selected ? 2f : 1f);
            var old = GUI.color;
            if (entry.Weight <= 0f) GUI.color = new Color(1f, 1f, 1f, 0.3f);
            Texture tex = prefab != null ? (AssetPreview.GetAssetPreview(prefab) ?? AssetPreview.GetMiniThumbnail(prefab)) : null;
            if (tex != null) GUI.DrawTexture(new Rect(img.x + 5f, img.y + 5f, img.width - 10f, img.height - 10f), tex, ScaleMode.ScaleToFit);
            GUI.color = old;
            if (!Mathf.Approximately(entry.Weight, 1f))
            {
                string badge = entry.Weight <= 0f ? "off" : "×" + entry.Weight.ToString("0.##");
                float bw = StrewUI.BadgeText.CalcSize(new GUIContent(badge)).x + 10f;
                var br = new Rect(img.xMax - bw - 4f, img.y + 4f, bw, 15f);
                StrewUI.RoundRect(br, entry.Weight <= 0f ? new Color(0.36f, 0.35f, 0.33f, 0.95f) : StrewUI.AccentDeep, 7f);
                GUI.Label(br, badge, StrewUI.BadgeText);
            }
            var label = new GUIStyle(EditorStyles.centeredGreyMiniLabel) { clipping = TextClipping.Clip };
            if (selected) label.normal.textColor = StrewUI.TextColor;
            GUI.Label(new Rect(r.x - 2f, r.y + tile, tile + 4f, LabelHeight), StrewUI.Fit(prefab != null ? prefab.name : "Missing", label, tile + 2f), label);
        }

        static void DrawTile(Rect r, float tile, StrewPalette.Entry entry, bool selected)
        {
            if (Event.current.type != EventType.Repaint) return;
            var prefab = entry.Prefab;
            var img = new Rect(r.x, r.y, tile, tile);
            EditorGUI.DrawRect(img, selected ? SelectedColor : TileColor);
            var old = GUI.color;
            if (entry.Weight <= 0f) GUI.color = new Color(1f, 1f, 1f, 0.3f);
            Texture tex = prefab != null ? (AssetPreview.GetAssetPreview(prefab) ?? AssetPreview.GetMiniThumbnail(prefab)) : null;
            if (tex != null) GUI.DrawTexture(new Rect(img.x + 2f, img.y + 2f, img.width - 4f, img.height - 4f), tex, ScaleMode.ScaleToFit);
            GUI.color = old;

            if (!Mathf.Approximately(entry.Weight, 1f))
            {
                s_Badge ??= new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.UpperRight, normal = { textColor = Color.white } };
                string badge = entry.Weight <= 0f ? "off" : "×" + entry.Weight.ToString("0.##");
                var br = new Rect(img.x, img.y + 1f, img.width - 3f, 14f);
                EditorGUI.DrawRect(new Rect(img.xMax - 34f, img.y + 1f, 33f, 14f), new Color(0f, 0f, 0f, 0.55f));
                GUI.Label(br, badge, s_Badge);
            }
            GUI.Label(new Rect(r.x, r.y + tile, tile, LabelHeight), prefab != null ? prefab.name : "Missing", EditorStyles.centeredGreyMiniLabel);
        }

        void HandleTileInput(Event e, Rect r, int index, GameObject prefab, StrewPalette palette, StrewSettings s)
        {
            if (!r.Contains(e.mousePosition)) return;
            switch (e.type)
            {
                case EventType.MouseDown when e.button == 0:
                    m_PressIndex = index;
                    m_PressPos = e.mousePosition;
                    if (prefab != null)
                    {
                        s.ActivePrefab = prefab;
                        s.Commit();
                        if (ToolManager.activeToolType != typeof(StrewBrushTool)) ToolManager.SetActiveTool<StrewPlaceTool>();
                        SceneView.RepaintAll();
                        if (e.clickCount == 2) EditorGUIUtility.PingObject(prefab);
                    }
                    e.Use();
                    break;

                case EventType.MouseDrag when m_PressIndex == index && prefab != null && (e.mousePosition - m_PressPos).sqrMagnitude > 36f:
                    DragAndDrop.PrepareStartDrag();
                    DragAndDrop.objectReferences = new Object[] { prefab };
                    DragAndDrop.paths = new[] { AssetDatabase.GetAssetPath(prefab) };
                    DragAndDrop.StartDrag(prefab.name);
                    m_PressIndex = -1;
                    e.Use();
                    break;

                case EventType.ContextClick:
                    var menu = new GenericMenu();
                    if (prefab != null)
                    {
                        menu.AddItem(new GUIContent("Ping in Project"), false, () => EditorGUIUtility.PingObject(prefab));
                        foreach (var w in new[] { 0f, 0.5f, 1f, 2f, 3f, 5f })
                        {
                            float weight = w;
                            menu.AddItem(new GUIContent("Weight/" + (w == 0f ? "Off (0)" : w.ToString("0.#"))), Mathf.Approximately(palette.Entries[index].Weight, w), () => StrewPaletteUtility.SetWeight(palette, prefab, weight));
                        }
                        menu.AddItem(new GUIContent("Move to Group/None"), palette.Entries[index].GroupName.Length == 0, () => StrewPaletteUtility.SetGroup(palette, prefab, ""));
                        foreach (var g in palette.Groups)
                        {
                            string group = g;
                            menu.AddItem(new GUIContent("Move to Group/" + g), palette.Entries[index].GroupName == g, () => StrewPaletteUtility.SetGroup(palette, prefab, group));
                        }
                    }
                    menu.AddItem(new GUIContent("Remove from Palette"), false, () => StrewPaletteUtility.RemoveAt(palette, index));
                    menu.ShowAsContext();
                    e.Use();
                    break;
            }
        }

        static void SelectedStrip(StrewPalette palette, StrewSettings s)
        {
            var entry = palette.Find(s.ActivePrefab);
            if (entry == null) return;
            float lw = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 52f;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                GUILayout.Label(entry.Prefab.name, EditorStyles.boldLabel, GUILayout.MinWidth(60f), GUILayout.MaxWidth(140f));
                EditorGUI.BeginChangeCheck();
                float w = EditorGUILayout.DelayedFloatField(new GUIContent("Weight", "How often the brush and Randomize pick it, relative to the others. 0 = never."), entry.Weight, GUILayout.Width(100f));
                if (EditorGUI.EndChangeCheck()) StrewPaletteUtility.SetWeight(palette, entry.Prefab, w);

                var names = new string[palette.Groups.Count + 1];
                names[0] = "No group";
                int current = 0;
                for (int i = 0; i < palette.Groups.Count; i++)
                {
                    names[i + 1] = palette.Groups[i];
                    if (palette.Groups[i] == entry.GroupName) current = i + 1;
                }
                EditorGUI.BeginChangeCheck();
                int picked = EditorGUILayout.Popup(current, names, GUILayout.MinWidth(70f));
                if (EditorGUI.EndChangeCheck()) StrewPaletteUtility.SetGroup(palette, entry.Prefab, picked == 0 ? "" : names[picked]);
            }
            EditorGUIUtility.labelWidth = lw;
        }

        static void HandleDrop(Rect area, StrewPalette palette, string group)
        {
            var e = Event.current;
            if ((e.type != EventType.DragUpdated && e.type != EventType.DragPerform) || !area.Contains(e.mousePosition)) return;
            var prefabs = StrewPaletteUtility.PrefabsIn(DragAndDrop.objectReferences);
            if (prefabs.Count == 0) return;
            if (palette != null && prefabs.TrueForAll(palette.Contains))
            {
                DragAndDrop.visualMode = DragAndDropVisualMode.Rejected;
                e.Use();
                return;
            }
            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (e.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                if (palette == null)
                {
                    palette = StrewPaletteUtility.CreateDefault();
                    StrewSettings.instance.ActivePalette = palette;
                    StrewSettings.instance.Commit();
                }
                StrewPaletteUtility.AddPrefabs(palette, prefabs, group);
            }
            e.Use();
        }

        static string FolderTip(StrewPalette palette)
        {
            var folder = StrewPaletteFolders.FolderOf(palette);
            if (folder.Length == 0) return "Make a palette from a folder of prefabs, or link this one to a folder";
            return "Linked to " + folder + (palette.AutoSync ? ". New prefabs dropped in that folder join the palette by themselves." : ". Click to sync.");
        }

        static void FolderButton(StrewPalette palette)
        {
            var folder = StrewPaletteFolders.FolderOf(palette);
            string label = folder.Length > 0 ? "Folder: " + StrewUI.Fit(System.IO.Path.GetFileName(folder), StrewUI.Small, 90f) : "Folder";
            if (StrewUI.PillButton(label, FolderTip(palette))) FolderMenu(palette);
        }

        static void FolderMenu(StrewPalette palette)
        {
            var menu = new GenericMenu();
            var selected = StrewPaletteFolders.SelectedFolder();
            if (selected.Length > 0) menu.AddItem(new GUIContent($"New Palette From \"{selected.Replace('/', '∕')}\""), false, () => StrewPaletteFolders.CreateFromFolderAndUse(selected));
            menu.AddItem(new GUIContent("New Palette From Folder…"), false, () =>
            {
                var f = StrewPaletteFolders.PickFolder("Make a palette from this folder of prefabs");
                if (f.Length > 0) StrewPaletteFolders.CreateFromFolderAndUse(f);
            });
            if (palette != null)
            {
                menu.AddSeparator("");
                var folder = StrewPaletteFolders.FolderOf(palette);
                if (folder.Length == 0)
                {
                    if (selected.Length > 0) menu.AddItem(new GUIContent($"Link {palette.name} to \"{selected.Replace('/', '∕')}\""), false, () => LinkAndSync(palette, selected));
                    menu.AddItem(new GUIContent($"Link {palette.name} to a Folder…"), false, () =>
                    {
                        var f = StrewPaletteFolders.PickFolder("Keep this palette in sync with a folder");
                        if (f.Length > 0) LinkAndSync(palette, f);
                    });
                }
                else
                {
                    menu.AddDisabledItem(new GUIContent("Linked to " + folder.Replace('/', '∕')));
                    menu.AddItem(new GUIContent("Sync Now"), false, () =>
                    {
                        var r = StrewPaletteFolders.Sync(palette);
                        StrewFeedback.Done(r.Changed ? $"{palette.name} synced: {r}" : $"{palette.name} already matches {folder}", false);
                    });
                    menu.AddItem(new GUIContent("Show Folder"), false, () => EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<Object>(folder)));
                    menu.AddSeparator("");
                    menu.AddItem(new GUIContent("Include Subfolders"), palette.IncludeSubfolders, () => StrewPaletteFolders.SetOptions(palette, !palette.IncludeSubfolders, palette.SubfoldersAsGroups, palette.AutoSync));
                    menu.AddItem(new GUIContent("Subfolders Become Groups"), palette.SubfoldersAsGroups, () => StrewPaletteFolders.SetOptions(palette, palette.IncludeSubfolders, !palette.SubfoldersAsGroups, palette.AutoSync));
                    menu.AddItem(new GUIContent("Keep in Sync Automatically"), palette.AutoSync, () => StrewPaletteFolders.SetOptions(palette, palette.IncludeSubfolders, palette.SubfoldersAsGroups, !palette.AutoSync));
                    menu.AddSeparator("");
                    menu.AddItem(new GUIContent("Change Folder…"), false, () =>
                    {
                        var f = StrewPaletteFolders.PickFolder("Keep this palette in sync with a folder");
                        if (f.Length > 0) LinkAndSync(palette, f);
                    });
                    menu.AddItem(new GUIContent("Unlink (keeps the prefabs)"), false, () =>
                    {
                        StrewPaletteFolders.Unlink(palette);
                        StrewFeedback.Done($"{palette.name} is no longer linked to a folder", false);
                    });
                }
            }
            menu.ShowAsContext();
        }

        static void LinkAndSync(StrewPalette palette, string folder)
        {
            StrewPaletteFolders.Link(palette, folder);
            var r = StrewPaletteFolders.Sync(palette);
            StrewFeedback.Done($"{palette.name} linked to {folder}: {r.Added} prefab{(r.Added == 1 ? "" : "s")} added", false);
        }

        static void CreateWithDialog()
        {
            StrewAssets.EnsureFolder(StrewPaletteUtility.DefaultFolder);
            var path = EditorUtility.SaveFilePanelInProject("New Strew Palette", "Strew Palette", "asset", "Choose where to save the palette.", StrewPaletteUtility.DefaultFolder);
            if (string.IsNullOrEmpty(path)) return;
            var palette = StrewPaletteUtility.Create(path);
            StrewSettings.instance.ActivePalette = palette;
            StrewSettings.instance.ActiveGroup = "";
            StrewSettings.instance.Commit();
        }
    }

    public sealed class StrewPaletteWindow : EditorWindow
    {
        StrewPaletteView m_View;

        [MenuItem(StrewInfo.MenuRoot + "Palette", priority = 1)]
        public static void Open()
        {
            var w = GetWindow<StrewPaletteWindow>();
            w.titleContent = new GUIContent("Strew Palette", EditorGUIUtility.IconContent("Prefab Icon").image);
            w.minSize = new Vector2(240f, 200f);
            w.Show();
        }

        void OnEnable()
        {
            m_View = new StrewPaletteView(Repaint);
            Undo.undoRedoPerformed += Repaint;
        }

        void OnDisable() => Undo.undoRedoPerformed -= Repaint;

        void OnGUI() => m_View.OnGUI();
    }
}
