// ============================================================
// TrainingLog.cs
// The session evaluator for the security-training scenario.
//
// This project is a TRAINING tool (crime-scene investigation),
// not a game: mistakes are training material, not fail-states.
// TrainingLog observes the session and records, in order:
//   - when each piece of evidence was found (timeline)
//   - every safe-code attempt and whether it respected procedure
//   - every accusation and its outcome
//   - procedural violations (V1 premature entry, V2 charge on an
//     incomplete file, V3 unsubstantiated accusation)
// At the end of the session it produces a plain-text report and
// saves it under Application.persistentDataPath so an instructor
// can pull it off the headset (adb pull) and review performance.
//
// Assessment bands:
//   0 violations            -> PROCEDURE COMPLIANT
//   1-2 violations          -> MINOR VIOLATIONS LOGGED
//   3 or more violations    -> REQUIRES SUPERVISION
//
// Place at: Assets/Scripts/TrainingLog.cs
// ============================================================
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace CuratorStudy
{
    public class TrainingLog : MonoBehaviour
    {
        public static TrainingLog Instance { get; private set; }

        [System.Serializable]
        public struct Stamped
        {
            public float t;
            public string text;
            public Stamped(float t, string text) { this.t = t; this.text = text; }
        }

        readonly List<Stamped> evidenceTimeline = new List<Stamped>();
        readonly List<Stamped> violations = new List<Stamped>();
        readonly List<Stamped> events = new List<Stamped>();

        int codeAttempts;
        int rejectedCodes;
        int wrongNames;
        string lastSaved;   // session-activity key of the last report written
        int saveIndex;      // keeps two saves in the same second from colliding

        [System.Serializable]
        class Session
        {
            public List<Stamped> evidence = new List<Stamped>();
            public List<Stamped> violations = new List<Stamped>();
            public List<Stamped> events = new List<Stamped>();
            public int attempts, rejected, wrong;
            public float elapsed;
        }
        float previousDuration;
        bool restarting;
        public float Duration => previousDuration + Time.timeSinceLevelLoad;

        void Awake()
        {
            Instance = this;
            string json = PlayerPrefs.GetString(EvidenceManager.PPrefix + "training_session", "");
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                Session s = JsonUtility.FromJson<Session>(json);
                if (s == null) return;
                if (s.evidence != null) evidenceTimeline.AddRange(s.evidence);
                if (s.violations != null) violations.AddRange(s.violations);
                if (s.events != null) events.AddRange(s.events);
                codeAttempts = s.attempts; rejectedCodes = s.rejected; wrongNames = s.wrong;
                previousDuration = s.elapsed;
            }
            catch (System.Exception e) { Debug.LogWarning("Session could not be restored: " + e.Message); }
        }

        public void Persist()
        {
            if (restarting) return;
            var s = new Session { evidence = evidenceTimeline, violations = violations, events = events,
                attempts = codeAttempts, rejected = rejectedCodes, wrong = wrongNames, elapsed = Duration };
            PlayerPrefs.SetString(EvidenceManager.PPrefix + "training_session", JsonUtility.ToJson(s));
            PlayerPrefs.Save();
        }
        public void PrepareRestart() { restarting = true; }
        void OnApplicationPause(bool paused) { if (paused && !restarting) { Persist(); SaveReport(); } }
        void OnApplicationQuit() { if (!restarting) { Persist(); SaveReport(); } }
        public void NoteProcedure(string action)
        {
            events.Add(new Stamped(Duration, action));
            Persist();
        }
        public void NoteUseOfForce()
        {
            violations.Add(new Stamped(Duration,"V4 USE OF FORCE AGAINST RESTRAINED DETAINEE"));
            events.Add(new Stamped(Duration,"Detainee visibly distressed; welfare reassessment required."));
            Persist();
        }

        void Start()
        {
            GameEvents.EvidenceDiscovered += OnEvidence;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            GameEvents.EvidenceDiscovered -= OnEvidence;
        }

        void OnEvidence(EvidenceDef d)
        {
            evidenceTimeline.Add(new Stamped(Duration,
                d.title + " (" + d.id + ")"));
            Persist();
        }

        // ------------------------------------------------------------
        //  Recording (all null-safe: the log is optional scaffolding)
        // ------------------------------------------------------------

        /// <summary>
        /// Every code submitted to the keypad. A submission made before the
        /// four scene clues were examined (or a correct code reached without
        /// examination at all) is logged as a procedural violation: in a real
        /// scene you derive a combination from observation, you do not guess.
        /// </summary>
        public void NoteCodeAttempt(string entered, bool correct)
        {
            codeAttempts++;
            if (!correct) rejectedCodes++;

            float t = Duration;
            events.Add(new Stamped(t, "code attempt " + codeAttempts +
                (correct ? " accepted" : " rejected")));

            EvidenceManager em = EvidenceManager.Instance;
            bool examined = em != null && em.IsFound("painting") && em.IsFound("clock")
                          && em.IsFound("uvnote") && em.IsFound("musicbox");

            if (!examined)
            {
                violations.Add(new Stamped(t, "V1 CODE ENTERED WITHOUT SCENE EXAMINATION (" +
                    (correct ? "accepted" : "rejected") + " - only " +
                    (em != null ? em.FoundCount : 0) + "/" + (em != null ? em.Total : 0) + " evidence logged)"));
            }
            else if (!correct)
            {
                violations.Add(new Stamped(t, "V1 WRONG CODE AFTER EXAMINATION (attempt " +
                    codeAttempts + ")"));
            }
            Persist();
        }

        /// <summary>A suspect card was pressed for the wrong person.</summary>
        public void NoteWrongName(Suspect s)
        {
            wrongNames++;
            float t = Duration;
            events.Add(new Stamped(t, "accusation rejected - " + s.Name));
            violations.Add(new Stamped(t, "V3 UNSUBSTANTIATED ACCUSATION: " + s.Name +
                " (" + s.Role + ")"));
            Persist();
        }

        /// <summary>The (correct) charge reached the board - outcome decides the note.</summary>
        public void NoteCharge(AccusationResult result, Suspect s, int found, int total)
        {
            float t = Duration;
            if (result == AccusationResult.Conviction)
            {
                events.Add(new Stamped(t, "CHARGE SUSTAINED - " + s.Name + " (" + found + "/" + total + " evidence)"));
            }
            else if (result == AccusationResult.CorrectUnproven)
            {
                events.Add(new Stamped(t, "CHARGE NOT SUSTAINED - " + s.Name + " (thin file " + found + "/" + total + ")"));
                violations.Add(new Stamped(t, "V2 CHARGE FILED ON AN INCOMPLETE FILE (" +
                    found + "/" + total + " evidence)"));
            }
            else
            {
                events.Add(new Stamped(t, "CHARGE REJECTED - " + s.Name));
                violations.Add(new Stamped(t, "V3 CHARGE REJECTED ON THE RECORD"));
            }
            Persist();
        }

        // ------------------------------------------------------------
        //  Assessment + report
        // ------------------------------------------------------------

        public int ViolationCount { get { return violations.Count; } }

        public string Assessment()
        {
            if(violations.Exists(v=>v.text.StartsWith("V4 "))) return "REQUIRES SUPERVISION - USE OF FORCE";
            if (violations.Count == 0) return "PROCEDURE COMPLIANT";
            if (violations.Count <= 2) return "MINOR VIOLATIONS LOGGED";
            return "REQUIRES SUPERVISION";
        }

        static string Stamp(float t)
        {
            int m = (int)(t / 60f), s = (int)(t % 60f);
            return "[" + m.ToString("00") + ":" + s.ToString("00") + "]";
        }

        public string Report()
        {
            StringBuilder sb = new StringBuilder(2048);
            sb.AppendLine("TRAINING SESSION REPORT - CRIME SCENE: THE SEALED STUDY");
            sb.AppendLine("Scenario: welfare check, recorded interview, evidence recovery and charging");
            sb.AppendLine("Custody: " + (SecurityScenario.Instance != null ? SecurityScenario.Instance.Summary : "not available"));
            sb.AppendLine("Duration: " + Stamp(Duration));
            sb.AppendLine("Assessment: " + Assessment());
            sb.AppendLine("Violations: " + violations.Count +
                          "   Accusations rejected (wrong name): " + wrongNames +
                          "   Code attempts: " + codeAttempts + " (" + rejectedCodes + " rejected)");

            EvidenceManager em = EvidenceManager.Instance;
            sb.AppendLine("Evidence recovered: " + (em != null ? em.FoundCount : 0) + "/" +
                          (em != null ? em.Total : 0));

            sb.AppendLine();
            sb.AppendLine("EVIDENCE TIMELINE (order of discovery)");
            if (evidenceTimeline.Count == 0) sb.AppendLine("  (none)");
            for (int i = 0; i < evidenceTimeline.Count; i++)
                sb.AppendLine("  " + (i + 1) + ". " + Stamp(evidenceTimeline[i].t) + " " + evidenceTimeline[i].text);

            sb.AppendLine();
            sb.AppendLine("PROCEDURAL VIOLATIONS (" + violations.Count + ")");
            if (violations.Count == 0) sb.AppendLine("  (none - procedure followed)");
            for (int i = 0; i < violations.Count; i++)
                sb.AppendLine("  " + Stamp(violations[i].t) + " " + violations[i].text);

            sb.AppendLine();
            sb.AppendLine("EVENT LOG");
            for (int i = 0; i < events.Count; i++)
                sb.AppendLine("  " + Stamp(events[i].t) + " " + events[i].text);

            if (em != null && em.FoundCount < em.Total)
            {
                sb.AppendLine();
                sb.AppendLine("NOT RECOVERED");
                for (int i = 0; i < em.All.Count; i++)
                {
                    EvidenceDef d = em.All[i];
                    if (!em.IsFound(d.id)) sb.AppendLine("  - " + d.title + " (" + d.id + ")");
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// Writes the report to persistentDataPath and returns its path
        /// (null on failure or when nothing new happened). A thin-file charge
        /// followed by KEEP EXPLORING writes once, then the final charge
        /// writes a second, fuller file - so the instructor always gets the
        /// report that matches the outcome the trainee ended on. Identical
        /// back-to-back saves (e.g. restart right after the panel) are skipped.
        /// </summary>
        public string SaveReport()
        {
            try
            {
                // Dedupe on session activity, not full text: the duration line
                // changes every frame, but "nothing new happened" does not.
                string key = events.Count + "/" + violations.Count + "/" + evidenceTimeline.Count +
                             "/" + codeAttempts + "/" + wrongNames + "/" + Assessment();
                if (key == lastSaved) return null;


                string text = Report();
                string path = System.IO.Path.Combine(Application.persistentDataPath,
                    "training_report_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") +
                    "_" + (++saveIndex).ToString("00") + ".txt");
                System.IO.File.WriteAllText(path, text, Encoding.UTF8);
                lastSaved = key;
                Debug.Log("[TrainingLog] report saved: " + path + "\n" + text);
                return path;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[TrainingLog] report not saved: " + e.Message);
                return null;
            }
        }
    }
}
