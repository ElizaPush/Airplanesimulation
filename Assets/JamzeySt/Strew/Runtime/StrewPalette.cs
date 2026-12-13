using System;
using System.Collections.Generic;
using UnityEngine;

namespace JamzeySt.Strew
{
    [CreateAssetMenu(menuName = "Strew/Palette", fileName = "Strew Palette", order = 0)]
    public sealed class StrewPalette : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public GameObject Prefab;
            [Min(0f)] public float Weight = 1f;
            public string Group = "";
            [HideInInspector] public bool Linked;

            public string GroupName => Group ?? "";
        }

        [SerializeField] List<Entry> m_Entries = new List<Entry>();
        [SerializeField] List<string> m_Groups = new List<string>();
        [SerializeField, HideInInspector] string m_FolderGuid = "";
        [SerializeField] bool m_IncludeSubfolders = true;
        [SerializeField] bool m_SubfoldersAsGroups = true;
        [SerializeField] bool m_AutoSync = true;

        public string FolderGuid { get => m_FolderGuid ?? ""; set => m_FolderGuid = value ?? ""; }
        public bool HasFolder => !string.IsNullOrEmpty(m_FolderGuid);
        public bool IncludeSubfolders { get => m_IncludeSubfolders; set => m_IncludeSubfolders = value; }
        public bool SubfoldersAsGroups { get => m_SubfoldersAsGroups; set => m_SubfoldersAsGroups = value; }
        public bool AutoSync { get => m_AutoSync; set => m_AutoSync = value; }

        public IReadOnlyList<Entry> Entries => m_Entries;
        public IReadOnlyList<string> Groups => m_Groups;
        public int Count => m_Entries.Count;

        public Entry Find(GameObject prefab)
        {
            if (prefab == null) return null;
            foreach (var e in m_Entries)
                if (e.Prefab == prefab) return e;
            return null;
        }

        public bool Contains(GameObject prefab) => Find(prefab) != null;

        public bool Add(GameObject prefab) => Add(prefab, "");

        public bool Add(GameObject prefab, string group) => Add(prefab, group, false);

        public bool Add(GameObject prefab, string group, bool linked)
        {
            if (prefab == null || Contains(prefab)) return false;
            group = Clean(group);
            if (group.Length > 0) AddGroup(group);
            m_Entries.Add(new Entry { Prefab = prefab, Group = group, Linked = linked });
            return true;
        }

        public int RemoveWhere(Predicate<Entry> match) => m_Entries.RemoveAll(match);

        public bool Remove(GameObject prefab) => prefab != null && m_Entries.RemoveAll(e => e.Prefab == prefab) > 0;

        public void RemoveAt(int index)
        {
            if (index >= 0 && index < m_Entries.Count) m_Entries.RemoveAt(index);
        }

        public int RemoveMissing() => m_Entries.RemoveAll(e => e.Prefab == null);

        public bool HasGroup(string group) => !string.IsNullOrEmpty(group) && m_Groups.Contains(group);

        public bool AddGroup(string group)
        {
            group = Clean(group);
            if (group.Length == 0 || m_Groups.Contains(group)) return false;
            m_Groups.Add(group);
            return true;
        }

        public bool RenameGroup(string from, string to)
        {
            to = Clean(to);
            int i = m_Groups.IndexOf(from);
            if (i < 0 || to.Length == 0 || m_Groups.Contains(to)) return false;
            m_Groups[i] = to;
            foreach (var e in m_Entries)
                if (e.GroupName == from) e.Group = to;
            return true;
        }

        public bool RemoveGroup(string group)
        {
            if (!m_Groups.Remove(group)) return false;
            foreach (var e in m_Entries)
                if (e.GroupName == group) e.Group = "";
            return true;
        }

        public bool SetGroup(GameObject prefab, string group)
        {
            var e = Find(prefab);
            if (e == null) return false;
            group = Clean(group);
            if (group.Length > 0) AddGroup(group);
            e.Group = group;
            return true;
        }

        public bool SetWeight(GameObject prefab, float weight)
        {
            var e = Find(prefab);
            if (e == null) return false;
            e.Weight = Mathf.Max(0f, weight);
            return true;
        }

        public IEnumerable<Entry> InGroup(string group)
        {
            bool all = string.IsNullOrEmpty(group);
            foreach (var e in m_Entries)
                if (all || e.GroupName == group) yield return e;
        }

        void OnValidate()
        {
            foreach (var e in m_Entries)
            {
                if (e.Group == null) e.Group = "";
                if (e.Group.Length > 0 && !m_Groups.Contains(e.Group)) m_Groups.Add(e.Group);
            }
        }

        static string Clean(string s) => (s ?? "").Trim();
    }
}
