// ============================================================
// GameManager.cs
// Central state machine: intro radio sequence, objectives HUD,
// the ending sequence, case statistics and full save/reset.
//
// Also defines the shared event bus (GameEvents) and the
// EvidenceDef struct used across the whole project.
//
// Place at: Assets/Scripts/GameManager.cs
// ============================================================
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CuratorStudy
{
    /// <summary>One piece of evidence in the case file.</summary>
    public struct EvidenceDef
    {
        public string id;
        public string title;
        public string description;

        public EvidenceDef(string id, string title, string description)
        {
            this.id = id;
            this.title = title;
            this.description = description;
        }
    }

    /// <summary>
    /// Global event bus. Static events survive scene reloads, so the
    /// bootstrap calls Reset() on every start to drop stale delegates.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<EvidenceDef> EvidenceDiscovered;
        public static event Action<bool> SafeUnlocked;
        public static event Action EndingStarted;

        public static void Reset()
        {
            EvidenceDiscovered = null;
            SafeUnlocked = null;
            EndingStarted = null;
        }

        public static void RaiseEvidence(EvidenceDef d) { EvidenceDiscovered?.Invoke(d); }
        public static void RaiseSafe(bool open) { SafeUnlocked?.Invoke(open); }
        public static void RaiseEnding() { EndingStarted?.Invoke(); }
    }

    public enum GameState { Intro, Exploring, Resolution, Ended, FreeRoam }

    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Assigned by SceneBootstrap")]
        public Light DeskLamp;
        public Light FireLight;
        public AccusationBoard Board;
        public bool InterrogationMode;

        public GameState State { get; private set; } = GameState.Intro;
        public float Elapsed => TrainingLog.Instance != null ? TrainingLog.Instance.Duration : Mathf.Max(0f, Time.timeSinceLevelLoad);

        Text objectiveText;
        Transform cam;
        float introEnd = -1f;
        bool safeOpen;
        GameObject endPanel;

        void Awake()
        {
            Instance = this;
            GameEvents.Reset();
            Application.targetFrameRate = 72;
            QualitySettings.vSyncCount = 0;
            Time.fixedDeltaTime = 1f / 72f;
        }

        void Start()
        {
            cam = PlayerRig.Instance.Cam.transform;
            if (!InterrogationMode) objectiveText = BuildObjectiveHud();
            if (InterrogationMode)
            {
                State = GameState.Exploring;
                UpdateObjective();
                return;
            }

            GameEvents.EvidenceDiscovered += OnEvidence;
            GameEvents.SafeUnlocked += OnSafe;

            AudioManager.Instance.CreateLoop2D("Rain", 0.32f);
            safeOpen = PlayerPrefs.GetInt(EvidenceManager.PPrefix + "safe", 0) == 1;

            if (EvidenceManager.Instance.IsFound("diary"))
            {
                // Returning detective: the case was already closed once.
                State = GameState.FreeRoam;
                SetObjective("SESSION RESUMED - REVIEW EVIDENCE AND CUSTODY");
            }
            else
            {
                StartCoroutine(IntroRoutine());
            }
        }

        void OnDestroy()
        {
            GameEvents.EvidenceDiscovered -= OnEvidence;
            GameEvents.SafeUnlocked -= OnSafe;
        }

        // ---------------- objective HUD ----------------

        Text BuildObjectiveHud()
        {
            // Lazy-follow HUD, ~1 m ahead and drawn on top (see LazyFollow / UIFactory.MakeOnTop).
            Canvas c = UIFactory.WorldCanvas(PlayerRig.Instance.Hud, new Vector3(0f, 0.36f, 0f), 0.8f, 0.17f, 30, "ObjectiveHud");
            UIFactory.Panel(c, new Color(0f, 0f, 0f, 0.5f));
            Text label = UIFactory.Text(c, "SURVEY THE STUDY", 40, Color.white,
                new Vector2(0.03f, 0.08f), new Vector2(0.97f, 0.92f), TextAnchor.MiddleCenter);
            UIFactory.MakeOnTop(c);
            return label;
        }

        void SetObjective(string s) { if (objectiveText != null) objectiveText.text = s; }
        void LateUpdate()
        {
            if(objectiveText==null) return;
            bool visible=!SessionMenu.IsOpen && (InterviewDialogue.Instance==null || !InterviewDialogue.Instance.IsOpen);
            objectiveText.transform.parent.gameObject.SetActive(visible);
        }

        // ---------------- intro ----------------

        IEnumerator IntroRoutine()
        {
            ScreenFader.Instance.SetInstant(1f);
            yield return new WaitForSeconds(1.0f);

            SubtitleManager sm = SubtitleManager.Instance;
            sm.Say("Control to Mercer. Secure investigation exercise. Voss is missing; Corvin is detained in the study.", 4.5f, true);
            sm.Say("Check the detainee welfare panel. Record his account, preserve the evidence, and test the account against the file.", 4.0f, true);
            sm.Say("There is a torch on the bookshelf and your eyes, officer. Make them count.", 4.5f, true);
            sm.Say("Control out. Good hunting.", 3.0f, true);

            ScreenFader.Instance.Fade(0f, 3f);
            State = GameState.Exploring;
            introEnd = Time.time;
            UpdateObjective();
        }

        // ---------------- evidence + objectives ----------------

        void OnEvidence(EvidenceDef d)
        {
            AudioManager.Instance.Play("Paper", 0.6f);
            PlayerRig.Instance.Left.Haptic(0.45f, 0.08f);
            PlayerRig.Instance.Right.Haptic(0.45f, 0.08f);
            UpdateObjective();
            // The board's PROVEN / UNPROVEN markers depend on the file, so they
            // have to follow every new piece of evidence, not just the ending.
            if (Board != null) Board.RefreshMarkers();
            if (d.id == "diary" && State != GameState.Ended) StartCoroutine(EndingRoutine());
        }

        void OnSafe(bool open)
        {
            safeOpen = open;
            UpdateObjective();
        }

        bool HasAllDigits()
        {
            EvidenceManager em = EvidenceManager.Instance;
            return em.IsFound("painting") && em.IsFound("clock") && em.IsFound("uvnote") && em.IsFound("musicbox");
        }

        /// <summary>
        /// The full conviction file: the forgery ledger, the boathouse
        /// photograph and the hidden will. Holding all three is what
        /// turns the correct accusation into a conviction, so the
        /// drawer (and the brass key inside the safe) sits on the
        /// critical path instead of being optional flavour.
        /// </summary>
        bool FullCaseFile()
        {
            EvidenceManager em = EvidenceManager.Instance;
            return em.Has("ledger", "photo", "will");
        }

        public void RefreshObjective() { UpdateObjective(); }

        void UpdateObjective()
        {
            if (State == GameState.Intro || State == GameState.Ended) return;
            if (SecurityScenario.Instance != null && !SecurityScenario.Instance.WelfareChecked)
            { SetObjective("تحقق من سلامة الموقوف / CHECK DETAINEE WELFARE"); return; }
            if (SecurityScenario.Instance != null && !SecurityScenario.Instance.AccountRecorded)
            { SetObjective("سجّل الإفادة / RECORD THE ACCOUNT"); return; }
            if (SecurityScenario.Instance != null && !SecurityScenario.Instance.EvidencePresented)
            { SetObjective("اعرض الأدلة وراجع الملف / PRESENT EVIDENCE"); return; }
            if (SecurityScenario.Instance != null && SecurityScenario.Instance.ReadyForCharge)
            { SetObjective("أكمل الإجراءات المهنية / COMPLETE THE PROCEDURE"); return; }

            EvidenceManager em = EvidenceManager.Instance;
            int n = em.FoundCount;
            if (!em.IsFound("letter")) SetObjective("SURVEY THE AREA - CLUES " + n + "/" + em.Total);
            else if (!HasAllDigits()) SetObjective("REVIEW THE CLUES - " + n + "/" + em.Total);
            else if (!safeOpen) SetObjective("OPEN THE SECURE CONTAINER");
            else if (!em.IsFound("diary")) SetObjective("REVIEW THE LOCKED RECORD");
            else if (!FullCaseFile()) SetObjective("COMPLETE THE CASE FILE - " + n + "/" + em.Total);
            else SetObjective("REVIEW THE FILE - SUBMIT YOUR FINDING");
        }

        // ---------------- ending ----------------

        IEnumerator EndingRoutine()
        {
            State = GameState.Resolution;
            yield return new WaitForSeconds(1.2f);

            SubtitleManager sm = SubtitleManager.Instance;
            sm.Say("Control to Mercer. We found tire tracks at the old boathouse.", 4.5f, true);
            sm.Say("Units are moving. Whatever is in that safe - bag it and mark it.", 4.5f, true);
            sm.Say("You did good work tonight, officer.", 4.0f, true);

            if (DeskLamp != null) StartCoroutine(DimOver(DeskLamp, 0.30f, 2.5f));
            if (FireLight != null) StartCoroutine(DimOver(FireLight, 1.0f, 2.5f));

            yield return new WaitForSeconds(6.5f);

            // The diary is only half the case. Reading it does NOT end the game:
            // the detective still has to walk to the evidence board and name a
            // suspect, and that choice (plus the state of the file) decides how
            // the case closes.
            if (Board != null) Board.RefreshMarkers();
            UpdateObjective();
            sm.Say("(control) One more thing. The board by the desk. Give me a name.", 6f, true);
            if (State == GameState.Resolution) State = GameState.Exploring;
        }

        /// <summary>
        /// Called by the evidence board when the detective charges a suspect.
        /// Chooses the ending and raises the case panel.
        /// </summary>
        public void ResolveCase(AccusationResult result, Suspect s, int wrongCount)
        {
            if (State == GameState.Ended) return;

            StopAllCoroutines();
            EvidenceManager em = EvidenceManager.Instance;
            TrainingLog log = TrainingLog.Instance;
            if (log != null) log.NoteCharge(result, s, em.FoundCount, em.Total);

            string verdict, body;

            if (result == AccusationResult.Conviction)
            {
                verdict = "CHARGE SUSTAINED";
                body = "FILE COMPLETE. The copied signatures, the boathouse photograph and Voss's will "
                     + "all point at one hand. The charge against " + s.Name + " holds.";
            }
            else if (result == AccusationResult.CorrectUnproven)
            {
                verdict = "CHARGE NOT SUSTAINED";
                body = "Right name, but Control cannot hold the charge: still missing "
                     + MissingEvidenceLine() + "Recover the evidence, then charge again.";
            }
            else // legacy path - a wrong name no longer terminates the session
            {
                verdict = "CHARGE REJECTED";
                body = s.Name + " was not supported by the file. Review the evidence log and re-charge.";
            }

            // The instructor's copy of the session: timeline, violations, outcome.
            string reportPath = log != null ? log.SaveReport() : null;
            string footer = Assessment() + "    VIOLATIONS  " + (log != null ? log.ViolationCount : 0)
                          + (reportPath != null
                              ? "\nREPORT  " + System.IO.Path.GetFileName(reportPath)
                              : "\nREPORT  see player log");

            BuildEndPanel(verdict, body, footer);
            State = GameState.Ended;
        }

        /// <summary>Human-readable list of the evidence a conviction still needs.</summary>
        string MissingEvidenceLine()
        {
            EvidenceManager em = EvidenceManager.Instance;
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            if (!em.IsFound("ledger")) sb.Append("the forgery ledger, ");
            if (!em.IsFound("photo")) sb.Append("the boathouse photograph, ");
            if (!em.IsFound("will")) sb.Append("Voss's hidden will. ");
            if (SecurityScenario.Instance != null && !SecurityScenario.Instance.ReadyForCharge) sb.Append("the completed custody interview. ");
            return sb.ToString();
        }

        IEnumerator DimOver(Light l, float target, float dur)
        {
            float start = l.intensity, t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                l.intensity = Mathf.Lerp(start, target, t / dur);
                yield return null;
            }
        }

        // Professional evaluation comes from the session log (procedure
        // followed / violations), never from clear-time or score: this is
        // training, so a slow clean session outranks a fast messy one.
        string Assessment()
        {
            return TrainingLog.Instance != null ? TrainingLog.Instance.Assessment() : "EVALUATED";
        }

        void BuildEndPanel(string verdict, string body, string footer)
        {
            EvidenceManager em = EvidenceManager.Instance;
            float minutes = Elapsed / 60f;

            Vector3 fwd = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            Vector3 pos = PlayerRig.Instance.HeadPos + fwd * 1.35f;
            pos.y = PlayerRig.Instance.HeadPos.y - 0.1f;

            if (endPanel != null) Destroy(endPanel);

            GameObject root = new GameObject("EndPanel");
            root.transform.position = pos;
            root.transform.rotation = Quaternion.LookRotation(pos - PlayerRig.Instance.HeadPos);
            endPanel = root;

            Canvas c = UIFactory.WorldCanvas(root.transform, Vector3.zero, 1.30f, 0.92f, 60, "EndCanvas");
            UIFactory.Panel(c, new Color(0.02f, 0.03f, 0.06f, 0.90f));
            UIFactory.Text(c, verdict, 50, new Color(1f, 0.85f, 0.4f),
                new Vector2(0.05f, 0.86f), new Vector2(0.95f, 0.99f), TextAnchor.MiddleCenter, true);
            UIFactory.Text(c, body, 21, new Color(0.78f, 0.81f, 0.88f),
                new Vector2(0.08f, 0.50f), new Vector2(0.92f, 0.84f), TextAnchor.UpperCenter);
            // Instructor's block: session stats, assessment band, violation
            // count and where the full report landed on the device. Three
            // lines top-anchored in 0.24-0.47, ending around y=0.28, so the
            // RESTART / KEEP EXPLORING pair at y=0.15 can never cover it.
            int m = (int)minutes, s = (int)(Elapsed % 60f);
            UIFactory.Text(c,
                "TIME  " + m + "m " + s + "s        EVIDENCE  " + em.FoundCount + "/" + em.Total + "\n" + footer,
                19, new Color(1f, 0.85f, 0.4f),
                new Vector2(0.05f, 0.24f), new Vector2(0.95f, 0.47f), TextAnchor.UpperCenter);

            // Buttons sit slightly in front of the canvas (-Z faces the player)
            // so depth sorting can never hide them behind the panel.
            WorldButton.Create(root.transform, new Vector3(-0.31f, -0.32f, -0.02f), 0.48f, 0.11f, "RESTART CASE", RestartCase);
            WorldButton.Create(root.transform, new Vector3(0.31f, -0.32f, -0.02f), 0.48f, 0.11f, "KEEP EXPLORING", KeepExploring);
        }

        public void KeepExploring()
        {
            if (endPanel != null) endPanel.SetActive(false);
            State = GameState.FreeRoam;
            EvidenceManager em = EvidenceManager.Instance;

            // After a thin-file or collapsed charge there is still something to do,
            // so point the player back at the evidence instead of a generic message.
            if (!FullCaseFile())
                SetObjective("THE FILE IS THIN - FIND " + em.FoundCount + "/" + em.Total + " EVIDENCE");
            else
                SetObjective("FREE EXPLORATION - " + em.FoundCount + "/" + em.Total + " CLUES");
        }

        public void RestartCase()
        {
            // Keep the instructor's record of an aborted session too.
            if (TrainingLog.Instance != null) TrainingLog.Instance.SaveReport();
            if (TrainingLog.Instance != null) TrainingLog.Instance.PrepareRestart();
            EvidenceManager.Instance.ClearSave();
            PlayerPrefs.DeleteKey(EvidenceManager.PPrefix + "safe");
            PlayerPrefs.DeleteKey(EvidenceManager.PPrefix + "drawer");
            PlayerPrefs.Save();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
