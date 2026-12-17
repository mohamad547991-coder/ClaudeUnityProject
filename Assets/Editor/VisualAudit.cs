// ============================================================
// VisualAudit.cs  (Editor only)
// A measurement-driven visual inspection of the room. It captures
// the eight established views PLUS close-ups of every surface the
// realism pass touched, and computes per-shot numbers a human eye
// would otherwise have to judge:
//
//   luma   average brightness            dark%  crushed shadows
//   std    contrast                      blow%  clipped highlights
//   p05/p95 tonal range                  sat    colourfulness
//   edge   Sobel detail density          flat%  flat, textureless area
//   cast   red-blue colour cast          grid   8x8 luma map (structure)
//
// It also dumps scene stats (lights, probe users, bump maps) so
// recommendations rest on data, not impressions.
//
//   Unity.exe -batchmode -projectPath <p> -executeMethod CuratorStudyEditor.VisualAudit.Run -logFile audit.log
// Exit code 0 = clean run, 1 = runtime errors, 2 = watchdog.
// Report: Logs/audit/report.txt   Screenshots: Logs/audit/*.png
//
// Place at: Assets/Editor/VisualAudit.cs
// ============================================================
using System.Collections.Generic;
using System.IO;
using System.Text;
using CuratorStudy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CuratorStudyEditor
{
    public static class VisualAudit
    {
        const string ScenePath = "Assets/Scenes/CuratorStudy.unity";
        const string OutDir = "Logs/audit";
        const string ActiveKey = "CuratorVisualAuditActive";
        const string StartKey = "CuratorVisualAuditStart";
        const float TimeoutSeconds = 300f;
        const int SettleFrames = 90;
        const int FramesPerShot = 4;
        const int Width = 1280;
        const int Height = 720;

        enum CharacterFraming { None, SeatedBody, Face, Handcuffs, Interview, StandingBody, Profile, ThreeQuarter, Torso, Neckline }

        struct Shot
        {
            public string name;
            public Vector3 from;
            public Vector3 lookAt;
            public CharacterFraming framing;
            public Shot(string name, Vector3 from, Vector3 lookAt)
            {
                this.name = name;
                this.from = from;
                this.lookAt = lookAt;
                framing = CharacterFraming.None;
            }
            public Shot(string name, CharacterFraming framing)
            {
                this.name = name;
                this.framing = framing;
                from = lookAt = Vector3.zero;
            }
        }

        // The first eight mirror SmokeTest (so numbers can be compared run to run);
        // the rest target the surfaces changed by the realism pass.
        static readonly Shot[] Shots =
        {
            new Shot("01_spawn_view",    new Vector3(0f, 1.65f, -1.25f),   new Vector3(0f, 1.2f, 1.5f)),
            new Shot("02_desk",          new Vector3(0.3f, 1.5f, -0.2f),   new Vector3(0f, 0.8f, 0.95f)),
            new Shot("03_safe_keypad",   new Vector3(-0.9f, 1.1f, 1.55f),  new Vector3(-1.9f, 0.42f, 1.55f)),
            new Shot("04_window",        new Vector3(0f, 1.65f, -0.5f),    new Vector3(1.2f, 1.9f, 2.0f)),
            new Shot("05_fireplace",     new Vector3(-0.6f, 1.5f, -0.4f),  new Vector3(-2.4f, 0.6f, 0f)),
            new Shot("06_bookshelf",     new Vector3(0.8f, 1.5f, 0.2f),    new Vector3(2.3f, 1.0f, 0.2f)),
            new Shot("07_clock",         new Vector3(0.9f, 1.5f, 1.4f),    new Vector3(2.3f, 1.0f, 1.6f)),
            new Shot("08_property_seal",     new Vector3(0.2f, 1.4f, -0.6f),   new Vector3(1.35f, 0.55f, -1.45f)),
            new Shot("09_ceiling",       new Vector3(0f, 1.5f, 0.2f),      new Vector3(0f, 2.95f, 0.35f)),
            new Shot("10_door_wall",     new Vector3(0.7f, 1.5f, -0.4f),   new Vector3(-1.2f, 1.35f, -2.05f)),
            new Shot("11_floor_grain",   new Vector3(0.4f, 0.9f, 0.0f),    new Vector3(0.8f, 0.0f, 0.7f)),
            new Shot("12_knob_brass",    new Vector3(-0.75f, 1.3f, -1.35f),new Vector3(-1.58f, 1.05f, -2.0f)),
            new Shot("13_rug_closeup",   new Vector3(-0.6f, 1.1f, 1.5f),   new Vector3(0.2f, 0.0f, 0.6f)),
            new Shot("14_fire_closeup",  new Vector3(-1.6f, 1.0f, 0.55f),  new Vector3(-2.4f, 0.35f, 0.0f)),
            new Shot("15_wall_grazing",  new Vector3(-2.3f, 1.6f, -1.75f), new Vector3(2.5f, 1.5f, 1.2f)),
            new Shot("16_armchair",      new Vector3(-0.4f, 1.45f, -0.5f), new Vector3(0.95f, 0.6f, 0.3f)),
            new Shot("17_sw_corner",     new Vector3(-0.6f, 1.5f, 0.4f),   new Vector3(-2.0f, 1.0f, -1.75f)),
            new Shot("18_accuse_board",  new Vector3(0.3f, 1.55f, -1.15f), new Vector3(0.6f, 1.42f, -1.95f)),
            new Shot("19_dossier_close", new Vector3(0.25f, 1.62f, -1.55f),new Vector3(0.05f, 1.5f, -1.955f)),
            new Shot("20_suspect_3d", CharacterFraming.SeatedBody),
            new Shot("22_custody_panel", new Vector3(1.45f, 1.4f, -0.85f), new Vector3(2.39f, 1.32f, -0.91f)),
            new Shot("23_handcuffs", CharacterFraming.Handcuffs),
            new Shot("21_suspect_face", CharacterFraming.Face),
            new Shot("24_desk_file", new Vector3(0.25f,1.15f,0.4f),new Vector3(0.23f,0.81f,0.74f)),
            new Shot("25_held_dossier", new Vector3(0f,1.45f,-0.7f),new Vector3(0f,1.45f,-0.2f)),
            new Shot("26_interview", CharacterFraming.Interview),
            new Shot("27_distress", CharacterFraming.Face),
            new Shot("28_custody_fullbody", CharacterFraming.StandingBody),
            new Shot("29_amjad_reference", new Vector3(.65f,1.45f,.45f),new Vector3(.65f,1.25f,1.75f)),
            new Shot("30_interview_wide", new Vector3(-1.9f,1.65f,-1.8f),new Vector3(.3f,1.0f,.6f)),
            new Shot("31_entry_hall", new Vector3(-1.95f,1.65f,-3.7f),new Vector3(-1.95f,1.4f,-5.7f)),
            new Shot("32_reception_approach", new Vector3(-1.95f,1.65f,-6.2f),new Vector3(0f,1.3f,-14.8f)),
            new Shot("33_reception_desk", new Vector3(0f,1.6f,-12.3f),new Vector3(0f,1.1f,-15.3f)),
            new Shot("34_reception_logo", new Vector3(0f,1.7f,-14.2f),new Vector3(0f,1.6f,-17.9f)),
            new Shot("35_station_corridor", new Vector3(0f,1.65f,-8f),new Vector3(0f,1.3f,-17f)),
            new Shot("36_investigation_office", new Vector3(-4.1f,1.55f,-8.0f),new Vector3(-5.6f,1f,-8.2f)),
            new Shot("37_briefing_room", new Vector3(4.1f,1.55f,-10.0f),new Vector3(5.7f,1f,-8f)),
            new Shot("38_holding_room", new Vector3(4.0f,1.6f,-13f),new Vector3(5.8f,1.1f,-16.5f)),
            new Shot("39_holding_detail",new Vector3(5.8f,1.5f,-13.9f),new Vector3(5.8f,1.0f,-17.2f)),
            new Shot("39b_reception_door",new Vector3(-3.2f,1.6f,-7.4f),new Vector3(-.8f,1.2f,-5.1f)),
            new Shot("39c_office_door",new Vector3(-1.2f,1.6f,-11.8f),new Vector3(-3.35f,1.3f,-9.2f)),
            new Shot("39d_holding_door",new Vector3(4.2f,1.6f,-9.6f),new Vector3(5.8f,1.2f,-11.5f)),
            new Shot("40_amjad_face", CharacterFraming.Face),
            new Shot("40b_amjad_profile", CharacterFraming.Profile),
            new Shot("40c_amjad_three_quarter", CharacterFraming.ThreeQuarter),
            new Shot("40d_amjad_sweatshirt", CharacterFraming.Torso),
            new Shot("40e_amjad_neckline", CharacterFraming.Neckline),
            // The player's own hands over the interview table: first-person view, then a side view of the model.
            new Shot("41_player_hands",new Vector3(0f,1.28f,-.86f),new Vector3(0f,.92f,-.22f)),
            new Shot("42_player_hands_side",new Vector3(.58f,1.04f,-.12f),new Vector3(0f,.94f,-.24f)),
        };

        struct Metrics
        {
            public float luma, std, p05, p95, dark, blown, sat, edge, flat, cast;
            public string grid;   // 8 rows of 8 digits
        }

        static readonly List<string> findings = new List<string>();
        static readonly List<string> errors = new List<string>();
        static readonly StringBuilder table = new StringBuilder();
        static readonly StringBuilder grids = new StringBuilder();
        static int frame;
        static int shotIndex;
        static int shotFrame;
        static bool standingRequested;
        static bool standingFailed;
        static float standingRequestedAt;
        static bool logHooked;
        static bool finished;

        // ------------------------------------------------------------
        [MenuItem("Curator Study/5. Run Interior Visual Audit")]
        public static void Run()
        {
            SessionState.SetBool("SecurityTrainingTest", true);
            findings.Clear(); errors.Clear(); table.Clear(); grids.Clear();
            Directory.CreateDirectory(OutDir);
            foreach (string f in Directory.GetFiles(OutDir, "shot_*.png")) File.Delete(f);
            File.WriteAllText(OutDir + "/report.txt", "running...\n");
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetFloat(StartKey, (float)EditorApplication.timeSinceStartup);
            Arm();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Resume()
        {
            if (SessionState.GetBool(ActiveKey, false)) Arm();
        }

        static void Arm()
        {
            HookLog();
            EditorApplication.playModeStateChanged -= OnPlayModeState;
            EditorApplication.playModeStateChanged += OnPlayModeState;
            EditorApplication.update -= Watchdog;
            EditorApplication.update += Watchdog;
        }

        static void Watchdog()
        {
            if (EditorApplication.timeSinceStartup - SessionState.GetFloat(StartKey, 0f) < TimeoutSeconds) return;
            EditorApplication.update -= Watchdog;
            findings.Add("FAIL watchdog: no result after " + TimeoutSeconds + " s (frame " + frame + ", shot " + shotIndex + ")");
            SessionState.SetBool(ActiveKey, false);
            WriteReport();
            EditorApplication.Exit(2);
        }

        static void HookLog()
        {
            if (logHooked) return;
            logHooked = true;
            Application.logMessageReceived += OnLog;
        }

        static void OnLog(string condition, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                errors.Add("[" + type + "] " + condition + "\n    " + stack.Replace("\n", "\n    "));
        }

        static void OnPlayModeState(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                frame = 0; shotIndex = 0; shotFrame = 0; finished = false;
                standingRequested = standingFailed = false; standingRequestedAt = 0f;
                table.AppendLine("shot                 luma    std    p05    p95  dark%  blow%    sat   edge  flat%   cast");
                table.AppendLine("------------------------------------------------------------------------------");
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            else if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ActiveKey, false))
            {
                EditorApplication.update -= Watchdog;
                SessionState.SetBool(ActiveKey, false);
                SessionState.SetBool("SecurityTrainingTest", false);
                WriteReport();
                if (Application.isBatchMode) EditorApplication.Exit(errors.Count == 0 ? 0 : 1);
            }
        }

        // ------------------------------------------------------------
        static void Tick()
        {
            if (finished) return;
            frame++;
            PlayerRig rig = PlayerRig.Instance;
            if (rig == null)
            {
                if (frame > 120) { findings.Add("FAIL PlayerRig never appeared"); Finish(); }
                return;
            }

            if (frame == 2)
            {
                foreach (var entrance in Object.FindObjectsByType<CustodyEntrance>())
                {
                    entrance.StopAllCoroutines();
                    entrance.enabled = false;
                }
                if (SuspectController.Instance != null) SuspectController.Instance.CompleteEntrance();
                GameObject officer = GameObject.Find("EscortingPoliceOfficer");
                if (officer != null) officer.SetActive(false);
                DesktopRig desk = rig.GetComponent<DesktopRig>();
                if (desk != null) Object.Destroy(desk);
            }

            if (frame < SettleFrames) return;

            while (shotIndex < Shots.Length && !Selected(Shots[shotIndex].name)) shotIndex++;
            if (shotIndex < Shots.Length)
            {
                TakeShot(rig);
                return;
            }

            SceneStats();
            Finish();
        }

        /// <summary>Parks both hands above the interview table (the desktop rig would
        /// otherwise pin them to the camera) with the right index pinching, so the
        /// hand model can be judged from outside. Restores the desktop rig afterwards.</summary>
        static void PoseHandsForAudit(PlayerRig rig, bool on)
        {
            // The keyboard rig was removed at frame 2, so a small driver reports both hands
            // as tracked (right index pinching) just before the hands update.
            AuditHandDriver driver = rig.GetComponent<AuditHandDriver>();
            if (!on) { if (driver != null) Object.Destroy(driver); return; }
            if (driver == null) driver = rig.gameObject.AddComponent<AuditHandDriver>();
            // Grip space: +Z along the fingers, palm toward -X (right) / +X (left).
            // Positive roll turns the right palm (-X) downward, negative roll the left palm (+X).
            rig.RightAnchor.SetPositionAndRotation(new Vector3(.16f, .94f, -.26f), Quaternion.Euler(12f, -10f, 58f));
            rig.LeftAnchor.SetPositionAndRotation(new Vector3(-.17f, .93f, -.28f), Quaternion.Euler(10f, 12f, -62f));
        }

        static CharacterAvatar FindAvatar()
        {
            if (SuspectController.Instance != null)
            {
                CharacterAvatar avatar = SuspectController.Instance.GetComponent<CharacterAvatar>();
                if (avatar != null) return avatar;
            }
            DetaineeReaction reaction = Object.FindAnyObjectByType<DetaineeReaction>();
            return reaction != null ? reaction.GetComponent<CharacterAvatar>() : null;
        }

        static void PlaceCamera(Transform cam, Vector3 from, Vector3 lookAt)
        {
            cam.SetPositionAndRotation(from, Quaternion.LookRotation(lookAt - from, Vector3.up));
        }

        static bool TryFrameCharacterShot(CharacterFraming framing, Transform cam)
        {
            CharacterAvatar avatar = FindAvatar();
            if (avatar == null || avatar.Head == null) return false;

            Vector3 forward = avatar.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            else forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Transform headCenterBone = avatar.Head.Find("Head");
            Vector3 head = headCenterBone != null ? headCenterBone.position : avatar.Head.position + Vector3.up * .055f + forward * .025f;
            Vector3 chest = avatar.Chest != null ? avatar.Chest.position : Vector3.Lerp(avatar.transform.position, head, .65f);
            Vector3 from, lookAt;

            switch (framing)
            {
                case CharacterFraming.SeatedBody:
                    lookAt = Vector3.Lerp(chest, head, .35f);
                    from = lookAt + forward * 1.65f + right * .65f + Vector3.up * .25f;
                    break;
                case CharacterFraming.Face:
                    lookAt = head;
                    from = lookAt + forward * .52f + right * .06f + Vector3.up * .025f;
                    break;
                case CharacterFraming.Handcuffs:
                    Transform leftWrist = avatar.Bone("wrist.L");
                    Transform rightWrist = avatar.Bone("wrist.R");
                    if (leftWrist == null || rightWrist == null) return false;
                    lookAt = (leftWrist.position + rightWrist.position) * .5f;
                    from = lookAt + forward * .62f + right * .20f + Vector3.up * .20f;
                    break;
                case CharacterFraming.Interview:
                    lookAt = Vector3.Lerp(chest, head, .55f);
                    from = lookAt + forward * 1.25f + right * .30f + Vector3.up * .10f;
                    break;
                case CharacterFraming.Profile:
                    lookAt = head;
                    from = lookAt + right * .50f + forward * .05f + Vector3.up * .02f;
                    break;
                case CharacterFraming.ThreeQuarter:
                    lookAt = head - Vector3.up * .03f;
                    from = lookAt + forward * .40f - right * .30f + Vector3.up * .03f;
                    break;
                case CharacterFraming.Neckline:
                    lookAt = Vector3.Lerp(chest, head, .62f);
                    from = lookAt + forward * .26f + right * .20f + Vector3.up * .16f;
                    break;
                case CharacterFraming.Torso:
                    lookAt = Vector3.Lerp(chest, head, .40f);
                    from = lookAt + forward * .85f + right * .12f + Vector3.up * .06f;
                    break;
                case CharacterFraming.StandingBody:
                    lookAt = Vector3.Lerp(avatar.transform.position, head, .52f);
                    from = lookAt + forward * 2.35f + right * .45f + Vector3.up * .15f;
                    break;
                default:
                    return false;
            }

            PlaceCamera(cam, from, lookAt);
            return true;
        }

        static bool PrepareStandingShot()
        {
            SuspectController controller = SuspectController.Instance;
            if (controller == null)
            {
                standingFailed = true;
                findings.Add("FAIL 28_custody_fullbody could not start the standing transition: SuspectController is missing");
                return false;
            }
            if (!standingRequested)
            {
                standingRequested = true;
                standingRequestedAt = Time.unscaledTime;
                controller.OrderStandUp();
                return false;
            }
            if (controller.Current == SuspectController.State.Standing) return true;

            float timeout = Mathf.Max(5f, controller.StandUpDuration + 2f);
            if (controller.Current == SuspectController.State.StandingUp && Time.unscaledTime - standingRequestedAt < timeout) return false;
            standingFailed = true;
            findings.Add("FAIL 28_custody_fullbody standing transition did not complete (state=" + controller.Current + ")");
            return false;
        }

        // "-auditShots 40,29" limits a run to shots whose names start with those prefixes.
        static bool Selected(string shot)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-auditShots");
            if (at < 0 || at + 1 >= args.Length) return true;
            foreach (string prefix in args[at + 1].Split(','))
                if (prefix.Length > 0 && shot.StartsWith(prefix, System.StringComparison.Ordinal)) return true;
            return false;
        }

        static void TakeShot(PlayerRig rig)
        {
            Shot s = Shots[shotIndex];
            Transform cam = rig.Cam.transform;
            if (s.framing == CharacterFraming.None) PlaceCamera(cam, s.from, s.lookAt);
            else if (!TryFrameCharacterShot(s.framing, cam))
            {
                findings.Add("FAIL " + s.name + " could not resolve Amjad's live avatar bones");
                Finish();
                return;
            }
            if (ScreenFader.Instance != null) ScreenFader.Instance.SetInstant(0f);
            // Clean scene previews omit the head-following objective/caption overlay.
            // The dialogue panel, physical case file and wall controls remain visible.
            foreach(Canvas overlay in rig.Hud.GetComponentsInChildren<Canvas>(true)) overlay.enabled=false;

            if (s.framing == CharacterFraming.StandingBody && !PrepareStandingShot())
            {
                if (standingFailed) Finish();
                return;
            }

            shotFrame++;
            if(shotFrame==1 && s.name=="29_amjad_reference")
            {
                DetaineeReaction actor = Object.FindAnyObjectByType<DetaineeReaction>();
                if (actor != null) actor.ResetAfterTransition();
            }
            if(shotFrame==1 && s.name=="25_held_dossier")
            {
                var dossier=Object.FindAnyObjectByType<CaseDossier>();dossier.Rb.isKinematic=true;
                dossier.transform.SetPositionAndRotation(new Vector3(0f,1.45f,-0.2f),Quaternion.identity);
            }
            if(shotFrame==1 && s.name=="26_interview") {InterviewDialogue.Instance.Ask("name");InterviewDialogue.Instance.Open();}
            if(shotFrame==1 && s.name=="27_distress")
            {
                InterviewDialogue.Instance.Close();
                GameManager.Instance.KeepExploring();
                var actor=Object.FindAnyObjectByType<DetaineeReaction>();actor.ReceiveImpact(2f,actor.transform.position,null);
            }
            if (s.framing != CharacterFraming.None && !TryFrameCharacterShot(s.framing, cam))
            {
                findings.Add("FAIL " + s.name + " lost Amjad's live avatar bones after shot setup");
                Finish();
                return;
            }
            if (s.name.StartsWith("4") && s.name.Contains("player_hands")) PoseHandsForAudit(rig, true);
            if (shotFrame < FramesPerShot) return;
            shotFrame = 0;
            if (s.name == "42_player_hands_side") PoseHandsForAudit(rig, false);

            Capture(rig.Cam, s.name);
            if (s.framing == CharacterFraming.StandingBody)
            {
                SuspectController controller = SuspectController.Instance;
                if (controller != null) controller.ResetToSeat();
                standingRequested = false;
            }
            shotIndex++;
        }

        static void Capture(Camera cam, string name)
        {
            RenderTexture rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();
            cam.targetTexture = prev;

            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;

            File.WriteAllBytes(OutDir + "/shot_" + name + ".png", tex.EncodeToPNG());
            Metrics m = Analyze(tex);
            Object.Destroy(tex);
            rt.Release();
            Object.Destroy(rt);

            table.AppendLine(string.Format(
                "{0,-18} {1,6:F3} {2,6:F3} {3,6:F3} {4,6:F3} {5,6:F2} {6,6:F2} {7,6:F3} {8,6:F1} {9,6:F2} {10,6:F3}",
                name, m.luma, m.std, m.p05, m.p95, m.dark * 100f, m.blown * 100f, m.sat, m.edge * 1000f, m.flat * 100f, m.cast));

            grids.AppendLine("[" + name + "]");
            string[] rows = m.grid.Split('\n');
            foreach (string r in rows) grids.AppendLine("   " + r.Replace('0', '.'));
            grids.AppendLine();

            // ---- rule-based findings (a candidate list for recommendations) ----
            if (m.luma < 0.15f) findings.Add(name + ": underexposed (luma " + m.luma.ToString("F3") + " < 0.15)");
            if (m.luma > 0.55f) findings.Add(name + ": washed out (luma " + m.luma.ToString("F3") + " > 0.55)");
            if (m.dark > 0.30f) findings.Add(name + ": crushed shadows (" + (m.dark * 100f).ToString("F0") + "% near black)");
            if (m.blown > 0.03f) findings.Add(name + ": clipped highlights (" + (m.blown * 100f).ToString("F1") + "% pure white)");
            if (m.std < 0.10f) findings.Add(name + ": low contrast (std " + m.std.ToString("F3") + " < 0.10)");
            if (m.p95 - m.p05 < 0.30f) findings.Add(name + ": narrow tonal range (p95-p05 = " + (m.p95 - m.p05).ToString("F3") + ")");
            if (m.edge * 1000f < 6f) findings.Add(name + ": low detail density (edge " + (m.edge * 1000f).ToString("F1") + " < 6)");
            if (m.flat > 0.45f) findings.Add(name + ": flat/textureless area " + (m.flat * 100f).ToString("F0") + "% > 45%");
            if (m.sat < 0.06f) findings.Add(name + ": dull colour (sat " + m.sat.ToString("F3") + " < 0.06)");
            if (m.cast > 0.08f) findings.Add(name + ": warm cast (R-B +" + m.cast.ToString("F3") + ")");
            if (m.cast < -0.05f) findings.Add(name + ": cold cast (R-B " + m.cast.ToString("F3") + ")");
        }

        static Metrics Analyze(Texture2D tex)
        {
            int w = tex.width, h = tex.height;
            Color32[] px = tex.GetPixels32();
            int n = px.Length;
            float[] lum = new float[n];
            int[] hist = new int[256];
            int dark = 0, blown = 0;
            double sum = 0, sum2 = 0, satSum = 0, castSum = 0;

            for (int i = 0; i < n; i++)
            {
                Color32 c = px[i];
                float l = (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / 255f;
                lum[i] = l;
                sum += l; sum2 += (double)l * l;
                int b = c.r > c.g ? c.r : c.g; if (c.b > b) b = c.b;
                int mn = c.r < c.g ? c.r : c.g; if (c.b < mn) mn = c.b;
                satSum += b == 0 ? 0 : (b - mn) / (float)b;
                castSum += (c.r - c.b) / 255f;
                hist[(int)(l * 255f) < 255 ? (int)(l * 255f) : 255]++;
                if (l < 0.04f) dark++;
                if (l > 0.97f) blown++;
            }

            Metrics m;
            m.luma = (float)(sum / n);
            m.std = Mathf.Sqrt(Mathf.Max(0f, (float)(sum2 / n) - m.luma * m.luma));
            m.dark = dark / (float)n;
            m.blown = blown / (float)n;
            m.sat = (float)(satSum / n);
            m.cast = (float)(castSum / n);
            m.p05 = Percentile(hist, n, 0.05f);
            m.p95 = Percentile(hist, n, 0.95f);

            // half-res working buffer for structure metrics
            int hw = w / 2, hh = h / 2;
            float[] hl = new float[hw * hh];
            for (int y = 0; y < hh; y++)
                for (int x = 0; x < hw; x++)
                    hl[y * hw + x] = lum[(y * 2) * w + x * 2];

            // Sobel edge density
            double eSum = 0; int eN = 0;
            for (int y = 1; y < hh - 1; y++)
            {
                for (int x = 1; x < hw - 1; x++)
                {
                    float o = hl[(y - 1) * hw + x - 1], oc = hl[(y - 1) * hw + x], orr = hl[(y - 1) * hw + x + 1];
                    float mo = hl[y * hw + x - 1], mr = hl[y * hw + x + 1];
                    float uo = hl[(y + 1) * hw + x - 1], uc = hl[(y + 1) * hw + x], ur = hl[(y + 1) * hw + x + 1];
                    float gx = (orr + 2f * mr + ur) - (o + 2f * mo + uo);
                    float gy = (uo + 2f * uc + ur) - (o + 2f * oc + orr);
                    eSum += Mathf.Sqrt(gx * gx + gy * gy);
                    eN++;
                }
            }
            m.edge = eN == 0 ? 0f : (float)(eSum / eN);

            // flat blocks: 16x16 half-res patches with almost no variation
            int bs = 16, bx = hw / bs, by = hh / bs, flat = 0;
            for (int byi = 0; byi < by; byi++)
            {
                for (int bxi = 0; bxi < bx; bxi++)
                {
                    double s = 0, s2b = 0;
                    for (int yy = 0; yy < bs; yy++)
                    {
                        int row = (byi * bs + yy) * hw + bxi * bs;
                        for (int xx = 0; xx < bs; xx++)
                        {
                            float v = hl[row + xx];
                            s += v; s2b += (double)v * v;
                        }
                    }
                    int cnt = bs * bs;
                    float mean = (float)(s / cnt);
                    float sd = Mathf.Sqrt(Mathf.Max(0f, (float)(s2b / cnt) - mean * mean));
                    if (sd < 0.010f) flat++;
                }
            }
            m.flat = flat / (float)(bx * by);

            // 8x8 luma grid so the structure of the frame is readable as text
            StringBuilder g = new StringBuilder(80);
            for (int cy = 7; cy >= 0; cy--)   // top row first
            {
                for (int cx = 0; cx < 8; cx++)
                {
                    double s = 0; int c2 = 0;
                    int x0 = cx * (hw / 8), y0 = cy * (hh / 8);
                    for (int yy = 0; yy < hh / 8; yy += 3)
                        for (int xx = 0; xx < hw / 8; xx += 3)
                        { s += hl[(y0 + yy) * hw + x0 + xx]; c2++; }
                    float mean = (float)(s / c2);
                    int digit = Mathf.Min(9, Mathf.RoundToInt(mean * 10f));
                    g.Append(digit);
                    g.Append(' ');
                }
                g.Append('\n');
            }
            m.grid = g.ToString().TrimEnd('\n');
            return m;
        }

        static float Percentile(int[] hist, int total, float p)
        {
            int target = Mathf.CeilToInt(total * p), acc = 0;
            for (int i = 0; i < 256; i++)
            {
                acc += hist[i];
                if (acc >= target) return i / 255f;
            }
            return 1f;
        }

        // ------------------------------------------------------------
        static void SceneStats()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine();

            Renderer[] rends = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include);
            int probeUsers = 0, bumpUsers = 0;
            HashSet<string> mats = new HashSet<string>();
            foreach (Renderer r in rends)
            {
                Material m = r.sharedMaterial;
                if (m == null) continue;
                mats.Add(m.name);
                if (r.reflectionProbeUsage != ReflectionProbeUsage.Off) probeUsers++;
                if (m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null) bumpUsers++;
            }
            sb.AppendLine("renderers=" + rends.Length + "  uniqueMaterials=" + mats.Count +
                          "  probeUsers=" + probeUsers + "  bumpMappedRenderers=" + bumpUsers);

            Light[] lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include);
            sb.AppendLine("lights=" + lights.Length);
            foreach (Light l in lights)
                sb.AppendLine("   " + l.name.PadRight(14) + " " + l.type + "  int=" + l.intensity.ToString("F2") +
                              "  range=" + l.range.ToString("F1") + "  shadows=" + l.shadows +
                              "  color=" + l.color.ToString("F2"));

            ReflectionProbe[] probes = Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include);
            sb.AppendLine("reflectionProbes=" + probes.Length);
            foreach (ReflectionProbe p in probes)
                sb.AppendLine("   " + p.name + " position=" + p.transform.position.ToString("F1") + " boxProjection=" + p.boxProjection +
                              " size=" + p.size.ToString("F1"));

            sb.AppendLine();
            sb.AppendLine("== 8x8 luma grids (0..9, '.' = black) ==");
            sb.Append(grids);
            sb.AppendLine();
            sb.AppendLine("== findings / recommendation candidates (" + findings.Count + ") ==");
            foreach (string f in findings) sb.AppendLine(" - " + f);
            sb.AppendLine();
            sb.AppendLine("== runtime errors/exceptions (" + errors.Count + ") ==");
            foreach (string e in errors) sb.AppendLine(e);
            File.WriteAllText(OutDir + "/scene_stats.txt", sb.ToString());
        }

        static void Finish()
        {
            if (finished) return;
            finished = true;
            EditorApplication.update -= Tick;

            if (standingRequested && SuspectController.Instance != null) SuspectController.Instance.ResetToSeat();
            standingRequested = false;
            if (TrainingLog.Instance != null) TrainingLog.Instance.PrepareRestart();
            if (EvidenceManager.Instance != null) EvidenceManager.Instance.ClearSave();
            PlayerPrefs.DeleteKey(EvidenceManager.PPrefix + "safe");
            PlayerPrefs.DeleteKey(EvidenceManager.PPrefix + "drawer");
            PlayerPrefs.Save();

            EditorApplication.isPlaying = false;
        }

        static void WriteReport()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("VISUAL AUDIT " + (errors.Count == 0 ? "COMPLETED" : "COMPLETED WITH ERRORS"));
            sb.AppendLine();
            sb.AppendLine("== metrics ==");
            sb.Append(table);
            File.WriteAllText(OutDir + "/report.txt", sb.ToString());
        }
    }
    /// <summary>Audit-only: marks both hands tracked and the right index pinching just
    /// before HandVisual (execution order 60) poses them.</summary>
    [DefaultExecutionOrder(55)]
    sealed class AuditHandDriver : MonoBehaviour
    {
        static readonly System.Reflection.PropertyInfo Tracked = typeof(ControllerInput).GetProperty("PoseTracked");
        static readonly System.Reflection.PropertyInfo Trigger = typeof(ControllerInput).GetProperty("TriggerValue");
        void LateUpdate()
        {
            PlayerRig rig = GetComponent<PlayerRig>();
            if (rig == null) return;
            Tracked.SetValue(rig.Left, true); Tracked.SetValue(rig.Right, true);
            Trigger.SetValue(rig.Right, 1f);
        }
    }
}
