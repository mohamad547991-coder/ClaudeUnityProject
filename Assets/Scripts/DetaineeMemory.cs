using System;
using System.Collections.Generic;
using UnityEngine;

namespace CuratorStudy
{
    public sealed class DetaineeMemory : MonoBehaviour
    {
        [Serializable]
        class MemoryBlob
        {
            public int totalExchanges;
            public float trust = .2f;
            public float pressure = .05f;
            public string lastIntent = "";
            public List<string> topics = new List<string>();
            public List<string> confrontedEvidence = new List<string>();
        }

        static string PKey => EvidenceManager.PPrefix + "detainee_memory_v1";
        const int MaxTopics = 24;
        public static DetaineeMemory Instance { get; private set; }
        MemoryBlob blob;
        readonly Dictionary<string, int> repeatCount = new Dictionary<string, int>();
        public IReadOnlyList<string> ConfrontedEvidence => blob.confrontedEvidence;
        public int TotalExchanges => blob.totalExchanges;
        public float Trust => blob.trust;
        public float Pressure => blob.pressure;
        public bool IsRepeating => !string.IsNullOrEmpty(blob.lastIntent) && CountFor(blob.lastIntent) > 1;
        public string LastIntent => blob.lastIntent;

        void Awake() { Instance = this; Load(); }
        void OnDestroy() { if (Instance == this) Instance = null; }

        public static DetaineeMemory Ensure()
        {
            if (Instance != null) return Instance;
            DetaineeMemory existing = FindAnyObjectByType<DetaineeMemory>();
            if (existing != null) return existing;
            return new GameObject("DetaineeMemory").AddComponent<DetaineeMemory>();
        }

        public void NoteExchange(string intent, string transcript)
        {
            if (string.IsNullOrWhiteSpace(intent)) intent = "unknown";
            blob.totalExchanges++;
            blob.lastIntent = intent;
            repeatCount.TryGetValue(intent, out int count);
            repeatCount[intent] = count + 1;
            blob.topics.Add(intent);
            if (blob.topics.Count > MaxTopics) blob.topics.RemoveAt(0);
            if (intent == "calm" || intent == "welfare" || intent == "water" || intent == "break")
            {
                blob.trust = Mathf.Clamp01(blob.trust + .08f);
                blob.pressure = Mathf.Clamp01(blob.pressure - .06f);
            }
            else if (intent == "threat")
            {
                blob.trust = Mathf.Clamp01(blob.trust - .12f);
                blob.pressure = Mathf.Clamp01(blob.pressure + .3f);
            }
            Save();
        }

        public void NoteEvidenceConfronted(string evidenceId)
        {
            if (string.IsNullOrWhiteSpace(evidenceId) || blob.confrontedEvidence.Contains(evidenceId)) return;
            blob.confrontedEvidence.Add(evidenceId);
            Save();
        }

        public void NoteUseOfForce()
        {
            blob.pressure = 1f;
            blob.trust = Mathf.Clamp01(blob.trust - .2f);
            Save();
        }

        public void NoteReassured()
        {
            blob.trust = Mathf.Clamp01(blob.trust + .1f);
            blob.pressure = Mathf.Clamp01(blob.pressure - .15f);
            Save();
        }

        public bool WasConfronted(string evidenceId) => blob.confrontedEvidence.Contains(evidenceId);
        public int CountFor(string intent) { repeatCount.TryGetValue(intent, out int count); return count; }

        public string SummaryForPrompt()
        {
            return "exchanges=" + TotalExchanges + "; trust=" + Trust.ToString("0.00") + "; pressure=" + Pressure.ToString("0.00") +
                   "; lastIntent=" + LastIntent + "; repeating=" + IsRepeating + "; confrontedEvidence=" + string.Join(",", blob.confrontedEvidence.ToArray());
        }

        public void ClearCase()
        {
            PlayerPrefs.DeleteKey(PKey);
            blob = new MemoryBlob();
            repeatCount.Clear();
            PlayerPrefs.Save();
        }

        void Save()
        {
            PlayerPrefs.SetString(PKey, JsonUtility.ToJson(blob));
            PlayerPrefs.Save();
        }

        void Load()
        {
            blob = new MemoryBlob();
            string json = PlayerPrefs.GetString(PKey, "");
            if (!string.IsNullOrEmpty(json))
            {
                try { blob = JsonUtility.FromJson<MemoryBlob>(json) ?? new MemoryBlob(); }
                catch { blob = new MemoryBlob(); }
            }
            if (blob.topics == null) blob.topics = new List<string>();
            if (blob.confrontedEvidence == null) blob.confrontedEvidence = new List<string>();
            repeatCount.Clear();
            foreach (string topic in blob.topics)
            {
                repeatCount.TryGetValue(topic, out int count);
                repeatCount[topic] = count + 1;
            }
        }
    }
}
