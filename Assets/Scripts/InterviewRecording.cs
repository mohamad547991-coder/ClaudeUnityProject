using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CuratorStudy
{
    public static class InterviewRecord
    {
        [Serializable]
        public struct Entry
        {
            public string stamp;
            public string arabic;
            public string training;
        }

        const int MaxEntries = 40;
        static readonly List<Entry> entries = new List<Entry>();
        public const string WaterGiven = "قُدّم الماء للموقوف وشرب";
        public static IReadOnlyList<Entry> Entries => entries;
        public static event Action Changed;

        public static void Note(string arabic, string training)
        {
            if (string.IsNullOrWhiteSpace(arabic)) return;
            if (entries.Count >= MaxEntries) entries.RemoveAt(0);
            entries.Add(new Entry { stamp = DateTime.Now.ToString("HH:mm:ss"), arabic = arabic, training = training });
            if (!string.IsNullOrWhiteSpace(training) && TrainingLog.Instance != null) TrainingLog.Instance.NoteProcedure(training);
            Changed?.Invoke();
        }

        public static bool Has(string arabic) => entries.Exists(entry => entry.arabic == arabic);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForPlay()
        {
            entries.Clear();
            Changed = null;
        }
    }

    public sealed class InterviewRecorderDesk : MonoBehaviour
    {
        public static InterviewRecorderDesk Instance { get; private set; }
        public bool Recording { get; private set; }
        public float Elapsed => Recording ? Time.time - startedAt : lastLength;
        public int Statements { get; private set; }
        public bool QuestionsBeforeRecording { get; private set; }
        Text display;
        Renderer led;
        Material ledOn, ledOff;
        float startedAt, lastLength, nextDisplay;

        public static InterviewRecorderDesk Create(Transform parent, Vector3 position, float yaw)
        {
            GameObject root = new GameObject("InterviewRecorderDesk");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Material body = Build.Mat("RecorderDeskBody", new Color(.055f, .07f, .08f), .1f, .3f);
            Material metal = Build.Mat("RecorderDeskMetal", new Color(.35f, .39f, .42f), .55f, .45f);
            Build.Box("RecorderBody", root.transform, Vector3.zero, new Vector3(.25f, .055f, .18f), body);
            Build.Box("RecorderDisplayFrame", root.transform, new Vector3(0f, .031f, .025f), new Vector3(.15f, .008f, .075f), metal, false);
            var recorder = root.AddComponent<InterviewRecorderDesk>();
            Canvas canvas = UIFactory.WorldCanvas(root.transform, new Vector3(0f, .036f, .022f), .14f, .065f, 30, "RecorderDisplay");
            canvas.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            recorder.display = UIFactory.Text(canvas, "", 30, new Color(.45f, .9f, .8f), Vector2.zero, Vector2.one, TextAnchor.MiddleCenter);
            recorder.ledOn = Build.MatEmissive("RecorderLedOn", Color.red, Color.red, 1.2f);
            recorder.ledOff = Build.Mat("RecorderLedOff", new Color(.12f, .015f, .015f));
            recorder.led = Build.Sphere("RecordingLed", root.transform, new Vector3(.105f, .035f, -.055f), .009f, recorder.ledOff, false).GetComponent<Renderer>();
            WorldButton.Create(root.transform, new Vector3(-.075f, .055f, -.075f), .07f, .04f, "تسجيل", recorder.StartRecording);
            WorldButton.Create(root.transform, new Vector3(.025f, .055f, -.075f), .07f, .04f, "إيقاف", recorder.StopRecording);
            recorder.UpdateDisplay();
            return recorder;
        }

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }
        void OnEnable()
        {
            InterviewDialogue.DetaineeLine += OnLine;
            InterviewDialogue.TraineeQuestion += OnQuestion;
        }
        void OnDisable()
        {
            InterviewDialogue.DetaineeLine -= OnLine;
            InterviewDialogue.TraineeQuestion -= OnQuestion;
        }

        public void StartRecording()
        {
            if (Recording) return;
            Recording = true;
            startedAt = Time.time;
            Statements = 0;
            QuestionsBeforeRecording = false;
            InterviewRecord.Note("بدء تسجيل المقابلة", "Interview recording started.");
            UpdateDisplay();
        }

        public void StopRecording()
        {
            if (!Recording) return;
            lastLength = Elapsed;
            Recording = false;
            InterviewRecord.Note("إيقاف التسجيل بعد " + Format(lastLength), "Interview recording stopped.");
            UpdateDisplay();
        }

        void OnLine(string text, AudioClip clip)
        {
            if (!Recording) return;
            Statements++;
            InterviewRecord.Note("أمجد يوسف: " + text, "Detainee statement recorded.");
        }

        void OnQuestion(string intent)
        {
            if (Recording || intent == "repeat" || QuestionsBeforeRecording) return;
            QuestionsBeforeRecording = true;
            InterviewRecord.Note("طُرحت أسئلة قبل بدء تسجيل المقابلة", "A question was asked before recording started.");
        }

        void Update()
        {
            if (Time.unscaledTime < nextDisplay) return;
            nextDisplay = Time.unscaledTime + .2f;
            UpdateDisplay();
        }

        void UpdateDisplay()
        {
            if (display != null) display.text = (Recording ? "جارٍ التسجيل" : "متوقف") + "\n" + Format(Elapsed) + "  •  " + Statements;
            if (led != null) led.sharedMaterial = Recording ? ledOn : ledOff;
        }

        public static string Format(float seconds)
        {
            seconds = Mathf.Max(0f, seconds);
            return Mathf.FloorToInt(seconds / 60f).ToString("00") + ":" + Mathf.FloorToInt(seconds % 60f).ToString("00");
        }
    }

    public sealed class InterviewRecordSheet : Grabbable
    {
        Text checklist, log;
        float nextRefresh;
        readonly Dictionary<string, string> doneAt = new Dictionary<string, string>();

        public static InterviewRecordSheet Create(Transform parent, Vector3 position, float yaw)
        {
            GameObject root = new GameObject("InterviewRecordSheet");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;
            root.transform.localRotation = Quaternion.Euler(90f, yaw, 0f);
            Build.Box("RecordClipboard", root.transform, Vector3.zero, new Vector3(.34f, .46f, .015f), Build.Mat("RecordClipboard", new Color(.06f, .11f, .14f)));
            Build.Box("RecordPaper", root.transform, new Vector3(0f, 0f, -.01f), new Vector3(.315f, .43f, .003f), Build.Mat("RecordPaper", new Color(.91f, .90f, .84f)), false);
            Canvas canvas = UIFactory.WorldCanvas(root.transform, new Vector3(0f, 0f, -.014f), .30f, .41f, 25, "InterviewRecordCanvas");
            Color ink = new Color(.035f, .07f, .09f);
            UIFactory.Text(canvas, "سجل المقابلة — غرفة الاستجواب ٣", 31, ink, new Vector2(.03f, .92f), new Vector2(.97f, .99f), TextAnchor.MiddleRight, true);
            var sheet = root.AddComponent<InterviewRecordSheet>();
            sheet.checklist = UIFactory.Text(canvas, "", 23, ink, new Vector2(.03f, .57f), new Vector2(.97f, .91f), TextAnchor.UpperRight);
            sheet.log = UIFactory.Text(canvas, "", 19, ink, new Vector2(.03f, .03f), new Vector2(.97f, .56f), TextAnchor.UpperRight);
            sheet.DisplayName = "سجل المقابلة";
            sheet.GrabText = "سجل المقابلة: الإجراءات وأوقاتها وكل ما حدث في الغرفة.";
            sheet.Rb.mass = .18f;
            sheet.holdDistance = .23f;
            sheet.RegisterRenderers(root.GetComponentsInChildren<Renderer>());
            sheet.Refresh();
            return sheet;
        }

        void OnEnable() { InterviewRecord.Changed += Refresh; }
        void OnDisable() { InterviewRecord.Changed -= Refresh; }
        void Update()
        {
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 1f;
            Refresh();
        }

        string Row(string key, string label, bool done)
        {
            if (done && !doneAt.ContainsKey(key)) doneAt[key] = DateTime.Now.ToString("HH:mm:ss");
            return (done ? "✓ " : "○ ") + label + (done ? "  " + doneAt[key] : "");
        }

        public void Refresh()
        {
            if (checklist == null || log == null) return;
            SecurityScenario scenario = SecurityScenario.Instance;
            bool recording = InterviewRecorderDesk.Instance != null && InterviewRecorderDesk.Instance.Recording;
            checklist.text = Row("recording", "تسجيل المقابلة", recording || InterviewRecord.Has("بدء تسجيل المقابلة")) + "\n" +
                Row("welfare", "الاطمئنان على الموقوف وعلى القيود", scenario != null && scenario.WelfareChecked) + "\n" +
                Row("account", "تسجيل أقوال الموقوف", scenario != null && scenario.AccountRecorded) + "\n" +
                Row("evidence", "عرض الملف على الموقوف", scenario != null && scenario.EvidencePresented) + "\n" +
                Row("water", "تقديم الماء", InterviewRecord.Has(InterviewRecord.WaterGiven));
            int start = Mathf.Max(0, InterviewRecord.Entries.Count - 7);
            var lines = new List<string>();
            for (int i = start; i < InterviewRecord.Entries.Count; i++)
            {
                InterviewRecord.Entry entry = InterviewRecord.Entries[i];
                string text = entry.arabic.Length > 68 ? entry.arabic.Substring(0, 68) + "…" : entry.arabic;
                lines.Add(entry.stamp + "  " + text);
            }
            log.text = "الأحداث\n" + (lines.Count == 0 ? "لا شيء بعد." : string.Join("\n", lines.ToArray()));
        }
    }

    public sealed class StatementRecorder : Grabbable
    {
        [Serializable]
        public struct Entry
        {
            public string stamp;
            public string text;
            public AudioClip clip;
        }

        public static StatementRecorder Instance { get; private set; }
        public readonly List<Entry> Tape = new List<Entry>();
        public int Count => Tape.Count;
        public bool Recording { get; private set; }
        public bool Playing { get; private set; }
        const int MaxEntries = 24;
        Transform reelL, reelR;
        Renderer ledRenderer;
        Material ledOn, ledOff;
        Text counter;
        Coroutine playRoutine;
        AudioSource playback;

        public static StatementRecorder Create(Transform parent, Vector3 localPos)
        {
            GameObject root = new GameObject("StatementRecorder");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            Material body = Build.Mat("TapeRecorderBody", new Color(.09f, .105f, .11f), .15f, .28f);
            Material steel = Build.Mat("TapeRecorderReels", new Color(.45f, .48f, .50f), .65f, .42f);
            Build.Box("TapeBody", root.transform, Vector3.zero, new Vector3(.24f, .045f, .16f), body);
            var recorder = root.AddComponent<StatementRecorder>();
            recorder.reelL = Build.Cylinder("TapeReelL", root.transform, new Vector3(-.055f, .03f, .02f), new Vector3(.065f, .008f, .065f), steel, false).transform;
            recorder.reelR = Build.Cylinder("TapeReelR", root.transform, new Vector3(.055f, .03f, .02f), new Vector3(.065f, .008f, .065f), steel, false).transform;
            recorder.ledOn = Build.MatEmissive("TapeLedOn", Color.red, Color.red, 1.2f);
            recorder.ledOff = Build.Mat("TapeLedOff", new Color(.12f, .015f, .015f));
            recorder.ledRenderer = Build.Sphere("TapeLed", root.transform, new Vector3(.105f, .028f, -.055f), .008f, recorder.ledOff, false).GetComponent<Renderer>();
            Canvas canvas = UIFactory.WorldCanvas(root.transform, new Vector3(0f, .03f, -.052f), .09f, .035f, 25, "TapeCounter");
            canvas.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            recorder.counter = UIFactory.Text(canvas, "00", 28, Color.white, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter);
            WorldButton.Create(root.transform, new Vector3(-.065f, .05f, -.07f), .075f, .04f, "تسجيل", recorder.ToggleRecording);
            WorldButton.Create(root.transform, new Vector3(.065f, .05f, -.07f), .075f, .04f, "تشغيل", recorder.TogglePlayback);
            recorder.DisplayName = "جهاز تسجيل الأقوال";
            recorder.GrabText = "جهاز تسجيل محمول. الزر الأحمر يبدأ التسجيل، والأخضر يعيد تشغيل الأقوال المسجلة.";
            recorder.Rb.mass = .35f;
            recorder.holdDistance = .20f;
            recorder.RegisterRenderers(root.GetComponentsInChildren<Renderer>());
            recorder.playback = root.AddComponent<AudioSource>();
            recorder.playback.spatialBlend = .7f;
            recorder.playback.maxDistance = 5f;
            recorder.UpdateCounter();
            return recorder;
        }

        protected override void Awake() { base.Awake(); Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }
        void OnEnable() { InterviewDialogue.DetaineeLine += OnLine; }
        void OnDisable() { InterviewDialogue.DetaineeLine -= OnLine; }

        void Update()
        {
            if (Recording || Playing)
            {
                float speed = (Recording ? 70f : 150f) * Time.deltaTime;
                if (reelL != null) reelL.Rotate(0f, speed, 0f, Space.Self);
                if (reelR != null) reelR.Rotate(0f, -speed, 0f, Space.Self);
            }
            if (ledRenderer != null) ledRenderer.sharedMaterial = Recording ? ledOn : ledOff;
        }

        public void ToggleRecording()
        {
            if (Playing) StopPlayback();
            Recording = !Recording;
            InterviewRecord.Note(Recording ? "بدء تسجيل شريط الأقوال" : "إيقاف شريط الأقوال", Recording ? "Portable statement recorder armed." : "Portable statement recorder stopped.");
            UpdateCounter();
        }

        public void TogglePlayback()
        {
            if (Playing) { StopPlayback(); return; }
            if (Tape.Count == 0)
            {
                SubtitleManager.Instance?.SayImmediate("لا يوجد تسجيل بعد — ابدأ التسجيل أولًا.", 4f);
                return;
            }
            Recording = false;
            playRoutine = StartCoroutine(PlayTape());
        }

        void StopPlayback()
        {
            if (playRoutine != null) StopCoroutine(playRoutine);
            playRoutine = null;
            Playing = false;
            if (playback != null) playback.Stop();
        }

        IEnumerator PlayTape()
        {
            Playing = true;
            foreach (Entry entry in Tape)
            {
                SubtitleManager.Instance?.SayImmediate(entry.text, entry.clip == null ? 4f : entry.clip.length + .5f);
                if (entry.clip != null)
                {
                    playback.clip = entry.clip;
                    playback.Play();
                    yield return new WaitForSeconds(entry.clip.length + .15f);
                }
                else yield return new WaitForSeconds(Mathf.Clamp(entry.text.Length / 14f, 2f, 8f));
            }
            Playing = false;
            playRoutine = null;
        }

        public void ResetTape()
        {
            StopPlayback();
            Recording = false;
            Tape.Clear();
            UpdateCounter();
        }

        void OnLine(string text, AudioClip clip)
        {
            if (!Recording || string.IsNullOrWhiteSpace(text)) return;
            if (Tape.Count >= MaxEntries) Tape.RemoveAt(0);
            Tape.Add(new Entry { stamp = DateTime.Now.ToString("HH:mm:ss"), text = text, clip = clip });
            UpdateCounter();
        }

        void UpdateCounter()
        {
            if (counter != null) counter.text = Count.ToString("00");
        }
    }
}
