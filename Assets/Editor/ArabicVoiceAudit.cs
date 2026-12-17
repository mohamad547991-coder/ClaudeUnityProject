using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using CuratorStudy;
using UnityEngine;
using UnityEngine.UI;

namespace CuratorStudyEditor
{
    /// <summary>
    /// Exercises the real UnityWebRequest/audio response path against a local fixture.
    /// No microphone is recorded, no configuration is saved, and no cloud service is called.
    /// </summary>
    public sealed class ArabicVoiceAudit : IDisposable
    {
        const string FixtureToken = "arabic-local-fixture-token-2026";
        const string Transcript = "ما اسمك؟";
        const string Answer = "اسمي أمجد يوسف.";
        List<string> checks;
        HttpListener listener;
        OnlineInterviewClient client;
        IEnumerator runner;
        public bool Completed { get; private set; }

        sealed class RequestCapture
        {
            public string method, path, authorization, contentType, body;
        }
        [Serializable] sealed class DialogueLine { public string id = "", text = ""; }
        [Serializable] sealed class DialogueLines { public DialogueLine[] lines = null; }

        public static ArabicVoiceAudit Begin(List<string> output)
        {
            var audit = new ArabicVoiceAudit();
            audit.checks = output;
            audit.runner = audit.Run();
            return audit;
        }
        public void Tick()
        {
            if (Completed) return;
            try { if (!runner.MoveNext() && !Completed) Complete(); }
            catch (Exception error)
            {
                checks.Add("FAIL Arabic voice fixture: " + error.GetType().Name + " " + error.Message);
                Complete();
            }
        }
        static void Check(List<string> output, bool valid, string description)
            => output.Add((valid ? "PASS " : "FAIL ") + description);

        public static void CheckPackagedLines(List<string> output)
        {
            var asset = Resources.Load<TextAsset>("Dialogue/lines");
            DialogueLines data = asset == null ? null : JsonUtility.FromJson<DialogueLines>(asset.text);
            int count = 0; bool valid = data != null && data.lines != null;
            var names = new HashSet<string>();
            var silent = new List<string>();
            if (valid)
                foreach (DialogueLine line in data.lines)
                {
                    AudioClip clip = Resources.Load<AudioClip>("Dialogue/" + line.id);
                    valid &= names.Add(line.id) && ArabicText.ContainsArabic(line.text);
                    if (clip == null || clip.length <= .1f) silent.Add(line.id);
                    count++;
                }
            // Names the lines still waiting for a baked voice (Tools/Bake-ArabicDialogue.ps1).
            Check(output, valid && count > 0 && silent.Count == 0 && names.Contains("connection_lost"),
                "all " + count + " packaged Arabic replies have a voice clip, including connection fallback" +
                (silent.Count > 0 ? " (no audio yet: " + string.Join(", ", silent) + ")" : ""));
        }

        public static void CheckArabicUI(List<string> output)
        {
            Check(output, ArabicText.Shape("سلام") == "\uFEE1\uFEFC\uFEB3", "Arabic contextual joining and connected lam-alef form");
            Check(output, ArabicText.Shape("لا لأ لإ لآ") == "\uFEF5 \uFEF9 \uFEF7 \uFEFB", "all four lam-alef variants retain correct visual forms");
            Check(output, ArabicText.Shape("ب\u200cت") == "\uFE95\uFE8F" && ArabicText.Shape("ب\u200dت") == "\uFE96\uFE91", "Arabic joining controls break or preserve connections");
            Check(output, ArabicText.Shape("سَلام").Contains("\uFEB3\u064E"), "Arabic diacritic remains attached to its glyph");
            Check(output, ArabicText.Shape("عمري 42 سنة، الملف ١٢٣٤").Contains("42") && ArabicText.Shape("عمري 42 سنة، الملف ١٢٣٤").Contains("١٢٣٤"), "Western and Arabic-Indic numbers remain ordered");
            Check(output, ArabicText.Shape("الجهاز (Quest 3S) جاهز").Contains("(Quest 3S)"), "mixed Arabic, Latin product name and paired punctuation stay readable");
            Check(output, ArabicText.Shape("Hello Quest 3S") == "Hello Quest 3S", "English UI text is unchanged");
            Font font = ArabicText.Font;
            Check(output, font != null && font.HasCharacter('\uFE91') && font.HasCharacter('\uFEFC') && font.HasCharacter('\u061F') && font.HasCharacter('Q'), "bundled Arabic font contains contextual glyphs, punctuation and Latin fallback");

            var root = new GameObject("ArabicLayoutFixture");
            Canvas canvas = UIFactory.WorldCanvas(root.transform, Vector3.zero, .6f, .4f, 80, "ArabicLayoutCanvas");
            Text label = UIFactory.Text(canvas, "English", 42, Color.white, Vector2.zero, Vector2.one, TextAnchor.UpperLeft);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(.5f, .5f);
            label.rectTransform.sizeDelta = new Vector2(280f, 240f);
            string logical = "أسمعك بوضوح. اسألني عن اسمي وعمري وما حدث في هذه القضية.";
            Font originalFont = label.font;
            label.text = logical;
            Canvas.ForceUpdateCanvases();
            var arabicLabel = label as ArabicLegacyText;
            bool dynamic = arabicLabel != null && label.text == logical && label.font == font && label.alignment == TextAnchor.UpperRight
                && arabicLabel.VisualText != logical && arabicLabel.VisualText.Contains("\n");
            string details = " width=" + label.rectTransform.rect.width + " logical=" + (label.text == logical)
                + " font=" + (label.font == font) + " alignment=" + label.alignment
                + " lines=" + (arabicLabel == null ? 0 : arabicLabel.VisualText.Split('\n').Length);
            label.text = "Quest 3S";
            dynamic &= label.text == "Quest 3S" && label.font == originalFont && label.alignment == TextAnchor.UpperLeft;
            Check(output, dynamic, "dynamic Arabic text keeps logical getters, wraps each RTL line and restores English presentation" + (dynamic ? "" : details));
            UnityEngine.Object.Destroy(root);
        }

        public static void CheckVoiceProtocol(List<string> output)
        {
            Check(output, OnlineInterviewClient.IsAllowedEndpoint("http://127.0.0.1:17842")
                && OnlineInterviewClient.IsAllowedEndpoint("http://192.168.1.20:17842")
                && OnlineInterviewClient.IsAllowedEndpoint("http://172.16.0.5:17842")
                && OnlineInterviewClient.IsAllowedEndpoint("https://voice.example.org")
                && !OnlineInterviewClient.IsAllowedEndpoint("http://8.8.8.8:17842")
                && !OnlineInterviewClient.IsAllowedEndpoint("http://voice.example.org")
                && !OnlineInterviewClient.IsAllowedEndpoint("https://user:secret@voice.example.org")
                && !OnlineInterviewClient.IsAllowedEndpoint("https://voice.example.org?token=hidden"),
                "voice endpoint accepts private LAN HTTP/HTTPS and rejects public HTTP or URL credentials");
            byte[] pcm = OneSecondPcm(); byte[] wav = VoiceWave.Encode(pcm);
            AudioClip clip = VoiceWave.Decode(wav);
            Check(output, clip.channels == 1 && clip.frequency == 16000 && clip.samples == 16000 && Mathf.Abs(clip.length - 1f) < .001f,
                "voice wire WAV preserves one second of 16 kHz mono audio");
            UnityEngine.Object.Destroy(clip);
            byte[] truncated = new byte[wav.Length - 1]; Array.Copy(wav, truncated, truncated.Length);
            byte[] invalidChannels = (byte[])wav.Clone(); invalidChannels[22] = 0; invalidChannels[23] = 0;
            byte[] invalidRate = (byte[])wav.Clone(); Array.Clear(invalidRate, 24, 4);
            Check(output, Rejects(() => VoiceWave.Decode(new byte[3])) && Rejects(() => VoiceWave.Decode(truncated))
                && Rejects(() => VoiceWave.Decode(invalidChannels)) && Rejects(() => VoiceWave.Decode(invalidRate)),
                "malformed, truncated and unsupported voice WAV responses are rejected");
        }
        static bool Rejects(Action action)
        {
            try { action(); return false; }
            catch (InvalidDataException) { return true; }
            catch (ArgumentException) { return true; }
        }
        static byte[] OneSecondPcm()
        {
            byte[] pcm = new byte[32000];
            for (int i = 0; i < 16000; i++)
            {
                short value = (short)(Math.Sin(i * 2d * Math.PI * 220d / 16000d) * 8191d);
                pcm[i * 2] = (byte)value; pcm[i * 2 + 1] = (byte)(value >> 8);
            }
            return pcm;
        }

        IEnumerator Run()
        {
            var dialogue = InterviewDialogue.Instance;
            client = dialogue.GetComponent<OnlineInterviewClient>();
            client.Configure(null);
            bool rejectedToken = !client.Configure(new OnlineInterviewClient.Configuration { endpoint = "http://127.0.0.1:17842", token = "short" });
            Check(checks, rejectedToken && !client.Configured, "voice configuration rejects an invalid pairing token");
            byte[] pcm = OneSecondPcm(); byte[] wav = VoiceWave.Encode(pcm);
            int port;
            try
            {
                var reserve = new TcpListener(IPAddress.Loopback, 0); reserve.Start();
                port = ((IPEndPoint)reserve.LocalEndpoint).Port; reserve.Stop();
                listener = new HttpListener(); listener.Prefixes.Add("http://127.0.0.1:" + port + "/"); listener.Start();
            }
            catch (Exception error)
            {
                checks.Add("FAIL local Arabic voice fixture could not start: " + error.GetType().Name + " " + error.Message);
                Complete(); yield break;
            }
            Task<RequestCapture[]> server = Task.Run(() => ServeFixture(wav));
            bool configured = client.Configure(new OnlineInterviewClient.Configuration { endpoint = "http://127.0.0.1:" + port, token = FixtureToken });
            Check(checks, configured, "voice client accepts injected local fixture without saving configuration");
            bool received = false; string failure = null;
            client.SendVoice(pcm, (reply, audio) =>
            {
                received = true;
                dialogue.ReceiveOnlineReply(reply, audio);
            }, error => failure = error);
            float deadline = Time.realtimeSinceStartup + 20f;
            while (!received && failure == null && Time.realtimeSinceStartup < deadline) yield return null;
            Check(checks, received && failure == null && dialogue.LastReply == Answer && dialogue.LastAudioAvailable
                && dialogue.MicrophoneInput.LastHeard == Transcript && !client.Busy,
                "real UnityWebRequest Arabic voice exchange delivers transcript, spoken reply and dialogue audio");

            bool malformedAccepted = false; string malformedFailure = null;
            client.SendVoice(pcm, (reply, audio) => { malformedAccepted = true; UnityEngine.Object.Destroy(audio); }, error => malformedFailure = error);
            deadline = Time.realtimeSinceStartup + 20f;
            while (!malformedAccepted && malformedFailure == null && Time.realtimeSinceStartup < deadline) yield return null;
            Check(checks, !malformedAccepted && malformedFailure != null && malformedFailure.Contains("غير صالح") && !client.Busy,
                "real network exchange rejects a malformed reply WAV and returns Arabic error feedback");
            deadline = Time.realtimeSinceStartup + 5f;
            while (!server.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            if (server.IsCompleted && !server.IsFaulted && !server.IsCanceled)
            {
                RequestCapture[] requests = server.Result;
                bool headers = requests.Length == 2, schema = headers;
                foreach (RequestCapture request in requests)
                {
                    headers &= request.method == "POST" && request.path == "/v1/voice"
                        && request.authorization == "Bearer " + FixtureToken && request.contentType.StartsWith("application/json");
                    var body = JsonUtility.FromJson<OnlineInterviewClient.VoiceRequest>(request.body);
                    schema &= body != null && body.sessionId != null && body.sessionId.Length == 32 && body.context != null
                        && body.context.stress >= 0 && body.context.stress <= 1
                        && body.audioWavBase64 == Convert.ToBase64String(wav)
                        && request.body.Contains("welfareChecked") && request.body.Contains("accountRecorded")
                        && request.body.Contains("evidencePresented") && request.body.Contains("caseEnded")
                        && request.body.Contains("evidenceReady") && request.body.Contains("isCrying");
                }
                Check(checks, headers, "voice requests use authenticated POST JSON against the configured endpoint");
                Check(checks, schema, "voice requests include PCM WAV, stable session ID and the investigation/emotion context schema");
            }
            else checks.Add("FAIL local voice fixture completed both HTTP requests: " + (server.Exception == null ? "timeout" : server.Exception.GetBaseException().Message));
            Complete();
        }

        RequestCapture[] ServeFixture(byte[] wav)
        {
            var requests = new List<RequestCapture>();
            for (int i = 0; i < 2; i++)
            {
                HttpListenerContext context = listener.GetContext();
                var request = context.Request;
                string body;
                using (var reader = new StreamReader(request.InputStream, Encoding.UTF8)) body = reader.ReadToEnd();
                requests.Add(new RequestCapture
                {
                    method = request.HttpMethod, path = request.Url.AbsolutePath,
                    authorization = request.Headers["Authorization"], contentType = request.ContentType ?? "", body = body
                });
                bool authorized = request.Headers["Authorization"] == "Bearer " + FixtureToken;
                byte[] replyWav = i == 0 ? wav : new byte[] { 1, 2, 3 };
                string json = "{\"transcript\":\"" + Transcript + "\",\"reply\":\"" + Answer
                    + "\",\"emotion\":\"calm\",\"audioWavBase64\":\"" + Convert.ToBase64String(replyWav) + "\"}";
                byte[] response = Encoding.UTF8.GetBytes(json);
                context.Response.StatusCode = authorized ? 200 : 401;
                context.Response.ContentType = "application/json; charset=utf-8";
                context.Response.ContentLength64 = response.Length;
                context.Response.OutputStream.Write(response, 0, response.Length);
                context.Response.Close();
            }
            return requests.ToArray();
        }
        void Complete()
        {
            client?.Configure(null);
            client?.CancelPending();
            listener?.Close(); listener = null;
            Completed = true;
        }
        public void Dispose() => Complete();
    }
}
