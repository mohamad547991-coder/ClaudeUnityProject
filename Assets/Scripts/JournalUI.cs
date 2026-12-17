// ============================================================
// JournalUI.cs
// EvidenceManager - the case file database (registration,
//                   discovery, PlayerPrefs persistence).
// (The old wrist journal that used to live here was never created
// by the current scene and has been retired.)
// ============================================================
using System.Collections.Generic;
using UnityEngine;

namespace CuratorStudy
{
    public class EvidenceManager : MonoBehaviour
    {
        public static string PPrefix
        {
            get
            {
#if UNITY_EDITOR
                if (UnityEditor.SessionState.GetBool("SecurityTrainingTest", false)) return "Curator_Test_";
#endif
                return "Curator_";
            }
        }
        public static EvidenceManager Instance { get; private set; }

        readonly List<EvidenceDef> all = new List<EvidenceDef>();
        readonly Dictionary<string, EvidenceDef> map = new Dictionary<string, EvidenceDef>();
        readonly HashSet<string> found = new HashSet<string>();

        public int Total { get { return all.Count; } }
        public int FoundCount { get { return found.Count; } }
        public IReadOnlyList<EvidenceDef> All { get { return all; } }

        void Awake()
        {
            Instance = this;
        }

        public void Register(string id, string title, string description)
        {
            EvidenceDef d = new EvidenceDef(id, title, description);
            all.Add(d);
            map[id] = d;
            if (PlayerPrefs.GetInt(PPrefix + id, 0) == 1) found.Add(id);
        }

        public bool IsFound(string id) { return found.Contains(id); }

        public bool Has(params string[] ids)
        {
            for (int i = 0; i < ids.Length; i++)
                if (!found.Contains(ids[i])) return false;
            return true;
        }

        public void Discover(string id)
        {
            if (string.IsNullOrEmpty(id) || found.Contains(id) || !map.ContainsKey(id)) return;
            found.Add(id);
            PlayerPrefs.SetInt(PPrefix + id, 1);
            PlayerPrefs.Save();
            GameEvents.RaiseEvidence(map[id]);
        }

        public void ClearSave()
        {
            for (int i = 0; i < all.Count; i++)
                PlayerPrefs.DeleteKey(PPrefix + all[i].id);
            PlayerPrefs.DeleteKey(PPrefix + "training_session");
            PlayerPrefs.DeleteKey(PPrefix + "custody_steps");
            found.Clear();
            PlayerPrefs.Save();
        }
    }
}
