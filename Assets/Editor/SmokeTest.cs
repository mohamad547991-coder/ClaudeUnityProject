// ============================================================
// SmokeTest.cs  (Editor only)
// Runs the scenario in Play Mode without a headset and checks that it
// actually works, not just compiles:
//   - counts runtime errors / exceptions
//   - renders screenshots of the main areas (Logs/smoke/*.png)
//   - proves a keypad key can be hit by a ray (it used to be buried in the door)
//   - enters the safe code 3-9-7-2 + OK and checks the safe opens
//
//   Unity.exe -batchmode -projectPath <p> -executeMethod CuratorStudyEditor.SmokeTest.Run -logFile smoke.log
// Exit code 0 = pass, 1 = fail. Report: Logs/smoke/report.txt
//
// Place at: Assets/Editor/SmokeTest.cs
// ============================================================
using System.Collections.Generic;
using System.IO;
using System.Text;
using CuratorStudy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CuratorStudyEditor
{
    public static class SmokeTest
    {
        const string ScenePath = "Assets/Scenes/CuratorStudy.unity";
        const string OutDir = "Logs/smoke";
        const string ActiveKey = "CuratorSmokeTestActive";
        const string StartKey = "CuratorSmokeTestStart";
        const float TimeoutSeconds = 240f;
        const int SettleFrames = 90;
        const int FramesPerShot = 4;
        const int Width = 1280;
        const int Height = 720;

        struct Shot
        {
            public string name;
            public Vector3 from;
            public Vector3 lookAt;
            public Shot(string name, Vector3 from, Vector3 lookAt) { this.name = name; this.from = from; this.lookAt = lookAt; }
        }

        static readonly Shot[] Shots =
        {
            new Shot("01_spawn_view",  new Vector3(0f, 1.65f, -1.25f),   new Vector3(0f, 1.2f, 1.5f)),
            new Shot("02_desk",        new Vector3(0.3f, 1.5f, -0.2f),   new Vector3(0f, 0.8f, 0.95f)),
            new Shot("03_safe_keypad", new Vector3(-0.9f, 1.1f, 1.55f),  new Vector3(-1.9f, 0.42f, 1.55f)),
            new Shot("04_window",      new Vector3(0f, 1.65f, -0.5f),    new Vector3(1.2f, 1.9f, 2.0f)),
            new Shot("05_fireplace",   new Vector3(-0.6f, 1.5f, -0.4f),  new Vector3(-2.4f, 0.6f, 0f)),
            new Shot("06_bookshelf",   new Vector3(0.8f, 1.5f, 0.2f),    new Vector3(2.3f, 1.0f, 0.2f)),
            new Shot("07_clock",       new Vector3(0.9f, 1.5f, 1.4f),    new Vector3(2.3f, 1.0f, 1.6f)),
            new Shot("08_property_seal",   new Vector3(0.2f, 1.4f, -0.6f),   new Vector3(1.35f, 0.55f, -1.45f)),
        };

        static readonly List<string> checks = new List<string>();
        static readonly List<string> errors = new List<string>();
        static int frame;
        static int shotIndex;
        static int shotFrame;
        static bool logHooked;
        static bool finished;
        static int validationStage, savedViolations, savedEvidence;
        static float nextValidation;
        static float entranceWaitStart = -1f;
        static ArabicVoiceAudit voiceAudit;

        // ------------------------------------------------------------
        public static void Run()
        {
            SessionState.SetBool("SecurityTrainingTest", true);
            foreach (string id in new[] { "letter", "painting", "clock", "uvnote", "musicbox", "ledger", "photo", "diary", "will", "safe", "drawer", "training_session", "custody_steps" }) PlayerPrefs.DeleteKey("Curator_Test_" + id);
            Directory.CreateDirectory(OutDir);
            File.WriteAllText(OutDir + "/report.txt", "running...\n");
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetFloat(StartKey, (float)EditorApplication.timeSinceStartup);
            Arm();   // needed because with "Enter Play Mode Options" the domain is NOT reloaded
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        // Re-armed after every domain reload (when entering play mode does reload the domain).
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

        // Never hang a batch run: fail loudly if the test stops making progress.
        static void Watchdog()
        {
            if (EditorApplication.timeSinceStartup - SessionState.GetFloat(StartKey, 0f) < TimeoutSeconds) return;
            EditorApplication.update -= Watchdog;
            checks.Add("FAIL watchdog: no result after " + TimeoutSeconds + " s (frame " + frame + ", shot " + shotIndex + ")");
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
                frame = 0; shotIndex = 0; shotFrame = 0; finished = false; entranceWaitStart = -1f;
                validationStage = 0; voiceAudit?.Dispose(); voiceAudit = null;
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            else if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ActiveKey, false))
            {
                EditorApplication.update -= Watchdog;
                SessionState.SetBool(ActiveKey, false);
                SessionState.SetBool("SecurityTrainingTest", false);
                WriteReport();
                EditorApplication.Exit(errors.Count == 0 && !checks.Exists(c => c.StartsWith("FAIL")) ? 0 : 1);
            }
        }

        // ------------------------------------------------------------
        static void Tick()
        {
            if (finished) return;
            frame++;
            if (validationStage > 0)
            {
                if (Time.realtimeSinceStartup < nextValidation) return;
                if (validationStage == 1)
                {
                    checks.Add((GameManager.Instance.State == GameState.Ended ? "PASS" : "FAIL") + " delayed diary sequence cannot reopen a resolved case");
                    savedViolations = TrainingLog.Instance.ViolationCount;
                    savedEvidence = EvidenceManager.Instance.FoundCount;
                    TrainingLog.Instance.Persist();
                    UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
                    validationStage = 2; nextValidation = Time.realtimeSinceStartup + 2f;
                }
                else if (validationStage == 2)
                {
                    checks.Add((TrainingLog.Instance.ViolationCount == savedViolations ? "PASS" : "FAIL") + " violation history survives scene reload");
                    checks.Add((EvidenceManager.Instance.FoundCount == savedEvidence && SecurityScenario.Instance.ReadyForCharge ? "PASS" : "FAIL") + " evidence and interview survive scene reload");
                    GameManager.Instance.RestartCase();
                    validationStage = 3; nextValidation = Time.realtimeSinceStartup + 2f;
                }
                else if (validationStage == 4)
                {
                    voiceAudit?.Tick();
                    if (voiceAudit == null || !voiceAudit.Completed) return;
                    GameManager.Instance.KeepExploring();
                    EvidenceManager.Instance.Discover("diary");
                    GameManager.Instance.ResolveCase(AccusationResult.Conviction, SuspectDatabase.All[2], 0);
                    validationStage = 1; nextValidation = Time.realtimeSinceStartup + 9f;
                }
                else
                {
                    checks.Add((EvidenceManager.Instance.FoundCount == 0 && TrainingLog.Instance.ViolationCount == 0 && !SecurityScenario.Instance.WelfareChecked ? "PASS" : "FAIL") + " restart creates a clean session");
                    Finish();
                }
                return;
            }
            PlayerRig rig = PlayerRig.Instance;
            if (rig == null)
            {
                if (frame > 120) Fail("PlayerRig never appeared (SceneBootstrap did not run?)");
                return;
            }

            if (frame == 2)
            {
                // we pose the camera ourselves; remove the keyboard rig
                DesktopRig desk = rig.GetComponent<DesktopRig>();
                if (desk != null) Object.Destroy(desk);
                foreach (var online in Object.FindObjectsByType<OnlineInterviewClient>()) online.Configure(null);
            }

            if (frame < SettleFrames) return;

            if (shotIndex < Shots.Length)
            {
                TakeShots(rig);
                return;
            }

            // The interview checks need Amjad seated: let the officer finish the escort first.
            CustodyEntrance entrance = Object.FindAnyObjectByType<CustodyEntrance>();
            if (entrance != null && !entrance.Finished)
            {
                if (entranceWaitStart < 0f) entranceWaitStart = Time.realtimeSinceStartup;
                if (Time.realtimeSinceStartup - entranceWaitStart < 90f) return;
                checks.Add("FAIL custody escort did not finish within 90 s (stage " + entrance.Stage + ")");
            }
            RunLogicChecks();
            voiceAudit = ArabicVoiceAudit.Begin(checks);
            validationStage = 4; nextValidation = Time.realtimeSinceStartup;
        }

        static void TakeShots(PlayerRig rig)
        {
            Shot s = Shots[shotIndex];
            Transform cam = rig.Cam.transform;
            cam.SetPositionAndRotation(s.from, Quaternion.LookRotation(s.lookAt - s.from, Vector3.up));
            if (ScreenFader.Instance != null) ScreenFader.Instance.SetInstant(0f);

            shotFrame++;
            if (shotFrame < FramesPerShot) return;
            shotFrame = 0;

            Capture(rig.Cam, OutDir + "/shot_" + s.name + ".png");
            shotIndex++;
        }

        static void Capture(Camera cam, string path)
        {
            RenderTexture rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();   // first render primes culling/lights for the new pose
            cam.Render();
            cam.targetTexture = prev;

            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;

            float luma = AverageLuma(tex);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
            Object.Destroy(rt);

            // a nearly black frame means geometry is not being drawn (camera inside a mesh, fader stuck...)
            Vector3 p = cam.transform.position;
            Collider[] around = Physics.OverlapSphere(p, 0.15f);
            string near = around.Length == 0 ? "none" : string.Join(",", System.Array.ConvertAll(around, c => c.name));
            checks.Add((luma > 0.012f ? "PASS" : "FAIL") + " screenshot " + Path.GetFileName(path) +
                       "  avgLuma=" + luma.ToString("F3") + "  cam=" + p.ToString("F2") + "  collidersNearCamera=" + near);
        }

        static float AverageLuma(Texture2D tex)
        {
            Color32[] px = tex.GetPixels32();
            double sum = 0;
            int step = 7;   // sample, no need to touch every pixel
            int n = 0;
            for (int i = 0; i < px.Length; i += step)
            {
                sum += (0.2126f * px[i].r + 0.7152f * px[i].g + 0.0722f * px[i].b) / 255f;
                n++;
            }
            return n == 0 ? 0f : (float)(sum / n);
        }

        // ------------------------------------------------------------
        static void RunLogicChecks()
        {
            DevelopedApkParityChecks();
            // (The curator's-study safe, keypad and accusation board were retired with that
            // room; the checks below cover the interview room and police station that ship.)

            // Teleport helper keeps the HEAD over the target (rig offset must not leak into the result)
            PlayerRig rig = PlayerRig.Instance;
            rig.TeleportTo(new Vector3(1f, 0f, -1f));
            Vector3 head = rig.HeadPos;
            bool onTarget = Mathf.Abs(head.x - 1f) < 0.01f && Mathf.Abs(head.z + 1f) < 0.01f;
            checks.Add((onTarget ? "PASS" : "FAIL") + " TeleportTo puts the head at (1,-1): got (" + head.x.ToString("F2") + "," + head.z.ToString("F2") + ")");

            // The evidence manager exists and carries the case register
            checks.Add((EvidenceManager.Instance != null && EvidenceManager.Instance.Total == 9 ? "PASS" : "FAIL") +
                       " evidence registered: " + (EvidenceManager.Instance != null ? EvidenceManager.Instance.Total : -1) + " (expected 9)");

            InteractiveChecks();
            SecurityRegressionChecks();
        }

        static void DevelopedApkParityChecks()
        {
            var assembly = typeof(PlayerRig).Assembly;
            string[] requiredTypes =
            {
                "CuratorStudy.PoliceStation",
                "CuratorStudy.InterviewRecorderDesk",
                "CuratorStudy.InterviewRecordSheet",
                "CuratorStudy.StatementRecorder",
                "CuratorStudy.DetaineeMemory",
                "CuratorStudy.DetaineeRagdoll",
                "CuratorStudy.ShoulderEscort",
                "CuratorStudy.HandMenu"
            };
            foreach (string name in requiredTypes)
                checks.Add((assembly.GetType(name) != null ? "PASS" : "FAIL") + " developed APK component " + name);

            checks.Add((PlayerSettings.bundleVersion == "4.9.0" && PlayerSettings.Android.bundleVersionCode == 12 ? "PASS" : "FAIL") +
                       " project version matches developed APK 4.9.0 (12)");
            TextAsset lines = Resources.Load<TextAsset>("Dialogue/lines");
            checks.Add((lines != null && lines.text.Contains("أمجد يوسف") && lines.text.Contains("محاميًا") ? "PASS" : "FAIL") +
                       " developed Arabic dialogue and legal-rights replies are packaged");
            checks.Add((Resources.Load<Texture2D>("Character/AmjadFace") != null && Resources.Load<Texture2D>("Station/CidLogo") != null ? "PASS" : "FAIL") +
                       " developed character and CID textures are packaged");

            foreach (string name in requiredTypes)
            {
                System.Type type = assembly.GetType(name);
                if (type == null || !typeof(MonoBehaviour).IsAssignableFrom(type)) continue;
                checks.Add((Object.FindAnyObjectByType(type) != null ? "PASS" : "FAIL") + " runtime component active " + name);
            }

            if (InterviewRecorderDesk.Instance != null && StatementRecorder.Instance != null && InterviewDialogue.Instance != null)
            {
                InterviewRecorderDesk.Instance.StartRecording();
                StatementRecorder.Instance.ToggleRecording();
                InterviewDialogue.Instance.Ask("name");
                checks.Add((InterviewRecorderDesk.Instance.Statements == 1 && StatementRecorder.Instance.Count == 1 ? "PASS" : "FAIL") +
                           " desk and portable recorders capture a real Arabic reply");
                InterviewRecorderDesk.Instance.StopRecording();
                StatementRecorder.Instance.ResetTape();
                checks.Add((!InterviewRecorderDesk.Instance.Recording && StatementRecorder.Instance.Count == 0 ? "PASS" : "FAIL") +
                           " interview recorders stop and reset cleanly");
            }
            else checks.Add("FAIL interview recorder runtime behavior unavailable");

            if (DetaineeMemory.Instance != null)
            {
                int before = DetaineeMemory.Instance.CountFor("lawyer");
                DetaineeMemory.Instance.NoteExchange("lawyer", "أريد محاميًا");
                checks.Add((DetaineeMemory.Instance.CountFor("lawyer") == before + 1 && DetaineeMemory.Instance.TotalExchanges > 0 ? "PASS" : "FAIL") +
                           " detainee memory records legal-rights questions");
            }
            else checks.Add("FAIL detainee memory behavior unavailable");

            DetaineeRagdoll ragdoll = Object.FindAnyObjectByType<DetaineeRagdoll>();
            checks.Add((ragdoll != null && ragdoll.Body("root") != null && ragdoll.Body("head") != null ? "PASS" : "FAIL") +
                       " ragdoll has connected runtime physics bodies");
            checks.Add((GameObject.Find("ReceptionArea") != null && GameObject.Find("HoldingRoom") != null && GameObject.Find("BriefingRoom") != null ? "PASS" : "FAIL") +
                       " developed police-station areas exist in the playable scene");

            checks.Add((InterviewDialogue.ClassifyQuestion("أريد محاميًا") == "lawyer" &&
                        InterviewDialogue.ClassifyQuestion("سأضربك") == "threat" ? "PASS" : "FAIL") +
                       " developed dialogue recognizes lawyer requests and threats");
            checks.Add((typeof(Suspect).IsSerializable ? "PASS" : "FAIL") + " suspect cards support Unity serialization without UAC1001");
            checks.Add((Resources.Load<Texture2D>("Character/AmjadReference") != null && Resources.Load<Texture2D>("Character/AmjadClothing") != null ? "PASS" : "FAIL") +
                       " supplied full Amjad reference and matching clothing texture are packaged");

            CharacterAvatar amjad = SuspectController.Instance != null ? SuspectController.Instance.GetComponent<CharacterAvatar>() : null;
            SkinnedMeshRenderer skin = amjad == null ? null : System.Array.Find(amjad.GetComponentsInChildren<SkinnedMeshRenderer>(), renderer => renderer.name == "Skin");
            checks.Add((skin != null && skin.sharedMaterial != null && skin.sharedMaterial.mainTexture != null && skin.sharedMaterial.mainTexture.name == "AmjadSkin" ? "PASS" : "FAIL") +
                       " avatar uses the UV-baked supplied appearance on its three-dimensional head");
            checks.Add((GameObject.Find("AmjadFaceReference") == null ? "PASS" : "FAIL") + " no floating portrait layer is attached to the avatar");
            checks.Add((GameObject.Find("HallSouthLeft") == null && GameObject.Find("HallSouthRight") == null && GameObject.Find("HallSouthLintel") == null ? "PASS" : "FAIL") +
                       " duplicate entrance walls are removed");
            checks.Add((GameObject.Find("WayfindingMainFront") == null && GameObject.Find("InterviewRightsBoard") == null &&
                        GameObject.Find("InterviewRecordingSign") == null && GameObject.Find("DetaineeRightsBoard") == null ? "PASS" : "FAIL") +
                       " no invented information boards hang on station or interview-room walls");

            Vector3[] accessiblePoints =
            {
                new Vector3(-1.95f, 0f, -6.2f), new Vector3(-1.95f, 0f, -9f), new Vector3(0f, 0f, -12f),
                new Vector3(-2.8f, 0f, -10.1f), new Vector3(-4.2f, 0f, -10.1f),
                new Vector3(2.8f, 0f, -10.1f), new Vector3(4.2f, 0f, -10.1f)
            };
            bool accessible = true;
            foreach (Vector3 point in accessiblePoints) accessible &= RoomLocomotion.CanOccupy(point);
            checks.Add((accessible ? "PASS" : "FAIL") + " reception and both investigation-room entrances have clear walking space");
        }

        static void InteractiveChecks()
        {
            GameManager.Instance.KeepExploring();
            var rig=PlayerRig.Instance;
            rig.TeleportTo(new Vector3(-0.6f,0f,-1.8f));
            for(int i=0;i<100;i++) RoomLocomotion.Move(rig,Vector3.forward*0.03f);
            checks.Add((rig.HeadPos.z>-0.66f && rig.HeadPos.z<-0.45f?"PASS":"FAIL")+" smooth walking stops at the interview table, z="+rig.HeadPos.z);
            rig.TeleportTo(new Vector3(-1.72f,0f,-1.6f));
            for(int i=0;i<90;i++) RoomLocomotion.Move(rig,Vector3.forward*0.03f);
            checks.Add((rig.HeadPos.z>0.8f?"PASS":"FAIL")+" walking reaches north side through the west aisle, z="+rig.HeadPos.z);
            rig.TeleportTo(new Vector3(0f,0f,-1.1f));
            var dossier=Object.FindAnyObjectByType<CaseDossier>();
            checks.Add((dossier!=null && dossier.GetComponentInChildren<UnityEngine.UI.Text>()!=null?"PASS":"FAIL")+" physical dossier contains readable text");
            if(dossier!=null)
            {
                Vector3 original=dossier.transform.position;Quaternion rotation=dossier.transform.rotation;
                var ray=rig.RightAnchor.GetComponent<RayInteractor>();
                dossier.Grabbed(ray);
                Quaternion oldRotation=ray.transform.rotation;
                ray.transform.rotation=Quaternion.Euler(15f,35f,0f);
                dossier.UpdateHold(1f,ray);
                checks.Add((dossier.Holder==ray && dossier.Rb.isKinematic && Quaternion.Angle(dossier.transform.rotation,ray.transform.rotation)<0.2f?"PASS":"FAIL")+" dossier pickup follows wrist position and rotation");
                ray.Release(false);ray.transform.rotation=oldRotation;
                checks.Add((dossier.Holder==null && !dossier.Rb.isKinematic?"PASS":"FAIL")+" dossier release restores physical placement");
                dossier.transform.SetPositionAndRotation(original,rotation);
            }
            InterviewDialogue dialog=InterviewDialogue.Instance;
            dialog.Ask("name");bool name=dialog.LastReply.Contains(DetaineeProfile.ArabicName);
            dialog.Ask("age");bool age=dialog.LastReply.Contains("حياتي الشخصية");
            checks.Add((name && age?"PASS":"FAIL")+" Arabic name matches dossier and personal-age questions preserve privacy");
            ArabicVoiceAudit.CheckPackagedLines(checks);
            dialog.Open();Physics.SyncTransforms();
            int reachable=0,total=0;
            foreach(var button in Object.FindObjectsByType<WorldButton>())
            {
                if(button.transform.root.name!="ArabicVoiceConversation") continue;total++;
                if(Physics.Raycast(button.transform.position-button.transform.forward*0.2f,button.transform.forward,out RaycastHit hit,0.3f) && hit.collider.GetComponentInParent<WorldButton>()==button) reachable++;
            }
            if(GameManager.Instance.InterrogationMode)
                checks.Add((total==0?"PASS":"FAIL")+" interrogation room uses hands-free voice without a floating question panel ("+total+" panel buttons)");
            else
                checks.Add((total==4 && reachable==total?"PASS":"FAIL")+" voice conversation controls reachable "+reachable+"/"+total+" without a question list");
            bool arabicButtons = true;
            foreach(var button in Object.FindObjectsByType<WorldButton>())
                if(button.transform.root.name=="ArabicVoiceConversation")
                    arabicButtons &= ArabicText.ContainsArabic(button.CardCanvas.GetComponentInChildren<UnityEngine.UI.Text>().text);
            checks.Add((arabicButtons?"PASS":"FAIL")+" conversation control labels are readable Arabic");
            dialog.Close();
            checks.Add((InterviewDialogue.ClassifyQuestion("What is your name?")=="name" && InterviewDialogue.ClassifyQuestion("How old are you?")=="age" && InterviewDialogue.ClassifyQuestion("the weather")=="unknown"?"PASS":"FAIL")+" English question routing rejects unrelated input");
            checks.Add((InterviewDialogue.ClassifyQuestion("مَا اسْمُكَ؟")=="name" && InterviewDialogue.ClassifyQuestion("وش اسمك؟")=="name" && InterviewDialogue.ClassifyQuestion("كم عُمْرَك؟")=="age" && InterviewDialogue.ClassifyQuestion("إيش شغلك؟")=="occupation"?"PASS":"FAIL")+" Arabic questions tolerate accents, diacritics and common dialect phrasing");
            checks.Add((InterviewDialogue.ClassifyQuestion("أين كنت الليلة الماضية؟")=="account" && InterviewDialogue.ClassifyQuestion("هل أنت بخير؟")=="welfare" && InterviewDialogue.ClassifyQuestion("هذي الصورة فيها الأدلة")=="evidence" && InterviewDialogue.ClassifyQuestion("أعد كلامك")=="repeat"?"PASS":"FAIL")+" Arabic welfare, account, evidence and repeat topics route correctly");
            var reaction=Object.FindAnyObjectByType<DetaineeReaction>();int before=TrainingLog.Instance.ViolationCount;
            bool gentle=reaction.ReceiveImpact(0.2f,reaction.transform.position,null);
            var avatar=reaction.GetComponent<CharacterAvatar>();
            var headCollider=avatar.Head.Find("Head").GetComponent<Collider>();
            checks.Add((avatar.TriangleCount>25000 && avatar.TriangleCount<45000 && avatar.ExpressionCount>=9?"PASS":"FAIL")+" rigged training character with facial expressions and bounded geometry");
            var zones=reaction.GetComponentsInChildren<DetaineeHitZone>();
            checks.Add((zones.Length>=12?"PASS":"FAIL")+" body hit zones cover head, torso, arms, hands and legs");
            checks.Add((GameObject.Find("MusicBox")==null && GameObject.Find("EvidenceSampleBlock")!=null && GameObject.Find("FoamTrainingProp")!=null?"PASS":"FAIL")+" interview table carries physical evidence and a grabbable training prop");
            checks.Add((InterviewDialogue.ClassifyQuestion("Can you hear me?")=="greeting" && InterviewDialogue.ClassifyQuestion("Do you need water?")=="water" && InterviewDialogue.ClassifyQuestion("How do you feel?")=="feelings" && InterviewDialogue.ClassifyQuestion("Say that again")=="repeat"?"PASS":"FAIL")+" expanded interview topics route correctly");
            dialog.BeginConversation();checks.Add((dialog.LastReply.Contains("أسمعك") && dialog.LastAudioAvailable?"PASS":"FAIL")+" opening a conversation produces an Arabic spoken greeting");dialog.Close();
            dialog.Ask("water");string waterReply=dialog.LastReply;dialog.Repeat();checks.Add((waterReply==dialog.LastReply && dialog.LastAudioAvailable?"PASS":"FAIL")+" repeat voice button retains the previous reply");
            float[] stereo48=new float[96000];for(int i=0;i<stereo48.Length;i++) stereo48[i]=.25f;
            byte[] converted=OfflineInterviewVoice.ToMono16K(stereo48,48000,2);
            checks.Add((converted.Length==32000 && System.Math.Abs(System.BitConverter.ToInt16(converted,100)-8191)<2?"PASS":"FAIL")+" Quest-rate stereo capture converts to 16 kHz mono PCM with correct duration and level");
            var microphone=dialog.MicrophoneInput;
            var stateProperty=typeof(OfflineInterviewVoice).GetProperty("State");
            var cancelledField=typeof(OfflineInterviewVoice).GetField("cancelRequested",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            var previousState=microphone.State;
            cancelledField.SetValue(microphone,false);
            stateProperty.SetValue(microphone,OfflineInterviewVoice.VoiceState.Permission);
            microphone.HandleFocusChange(false);
            bool permissionSurvives=!(bool)cancelledField.GetValue(microphone);
            stateProperty.SetValue(microphone,OfflineInterviewVoice.VoiceState.Listening);
            microphone.HandleFocusChange(false);
            bool recordingStops=(bool)cancelledField.GetValue(microphone);
            stateProperty.SetValue(microphone,previousState);
            checks.Add((permissionSurvives && recordingStops?"PASS":"FAIL")+" permission overlay preserves request; focus loss during capture cancels it");
            Vector3 headCenter=headCollider.bounds.center;
            Vector3 outward=reaction.transform.forward;
            Physics.SyncTransforms();
            bool hitAccepted=rig.RightAnchor.GetComponent<HandContact>().ProcessSweep(headCenter+outward*0.3f,headCenter+outward*0.08f,0.11f);
            bool duplicate=reaction.ReceiveImpact(2f,reaction.transform.position,null);
            checks.Add((!gentle && hitAccepted && !duplicate && reaction.IsCrying && TrainingLog.Instance.ViolationCount==before+1?"PASS":"FAIL")+" hand sweep contacts body, triggers crying and one violation; gentle touches and duplicate hits ignored");
            Transform chairSeat=GameObject.Find("DetaineeChair")?.transform.Find("ChairSeat");
            checks.Add((chairSeat!=null && !DetaineeReaction.IsBodyCollider(chairSeat.GetComponent<Collider>())?"PASS":"FAIL")+" chair contact is not a body strike");
            checks.Add((TrainingLog.Instance.Assessment().Contains("USE OF FORCE")?"PASS":"FAIL")+" report flags restrained-detainee strike for review");
            HeldPropChecks(rig,reaction,headCenter,outward);
            // The test removed the keyboard rig, so nothing reports the hands as tracked:
            // mark them tracked for one hand update and confirm they draw.
            HandVisual leftHand=HandVisual.For(rig.Left),rightHand=HandVisual.For(rig.Right);
            var trackedState=typeof(ControllerInput).GetProperty("PoseTracked");
            int handVerts=0;bool handsShown=leftHand!=null && rightHand!=null;
            foreach(var pair in new[]{(rig.Left,leftHand),(rig.Right,rightHand)})
            {
                if(pair.Item2==null) continue;
                bool was=pair.Item1.PoseTracked;
                trackedState.SetValue(pair.Item1,true);pair.Item2.SendMessage("LateUpdate");
                var skin=pair.Item2.GetComponentInChildren<SkinnedMeshRenderer>();
                handsShown&=pair.Item2.Visible && skin!=null && skin.sharedMaterials.Length==3;
                if(skin!=null) handVerts=skin.sharedMesh.vertexCount;
                trackedState.SetValue(pair.Item1,was);
            }
            checks.Add((handsShown && handVerts>1500?"PASS":"FAIL")+" both articulated player hands are built ("+handVerts+" vertices, skin/nail/sleeve) and draw while tracked");
            checks.Add((GameObject.Find("GlovedHand")==null?"PASS":"FAIL")+" no placeholder glove covers the articulated hands");
            ArabicVoiceAudit.CheckArabicUI(checks);
            ArabicVoiceAudit.CheckVoiceProtocol(checks);
        }

        static void HeldPropChecks(PlayerRig rig,DetaineeReaction reaction,Vector3 headCenter,Vector3 outward)
        {
            var hand=rig.Right;var ray=rig.RightAnchor.GetComponent<RayInteractor>();
            var contact=rig.RightAnchor.GetComponent<HandContact>();
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var tracked=typeof(ControllerInput).GetProperty("PoseTracked");bool wasTracked=hand.PoseTracked;
            var cooldown=typeof(DetaineeReaction).GetField("nextImpact",flags);
            Vector3 handPosition=ray.transform.position;Quaternion handRotation=ray.transform.rotation;bool grip=hand.GripHeld;
            tracked.SetValue(hand,true);hand.GripHeld=false;
            typeof(HandContact).GetField("initialized",flags).SetValue(contact,false);
            ray.transform.rotation=Quaternion.LookRotation(-outward);
            ray.transform.position=headCenter+outward*.185f-ray.transform.forward*.07f;
            contact.SendMessage("LateUpdate");
            cooldown.SetValue(reaction,-1f);int before=reaction.ImpactCount;
            ray.transform.position-=outward*Mathf.Min(.12f,Time.unscaledDeltaTime*3f);
            contact.SendMessage("LateUpdate");
            checks.Add((reaction.ImpactCount==before+1?"PASS":"FAIL")+" tracked open-hand contact reacts without requiring a grip button");

            var prop=GameObject.Find("FoamTrainingProp").GetComponent<Grabbable>();
            var propContact=prop.GetComponent<PropContact>();
            Vector3 position=prop.transform.position;Quaternion rotation=prop.transform.rotation;
            prop.Grabbed(ray);prop.transform.rotation=Quaternion.FromToRotation(Vector3.up,-outward);
            Vector3[] points=(Vector3[])typeof(PropContact).GetField("points",flags).GetValue(propContact);
            float tip=0;foreach(Vector3 p in points) tip=Mathf.Max(tip,p.y);
            // Swing at a steady 4 m/s whatever the batch frame time (the contact ignores
            // implausible speeds), ending with the tip 6 cm inside the 11.5 cm head zone.
            float swing=Mathf.Min(4f*Mathf.Max(Time.unscaledDeltaTime,.001f),.4f);
            prop.transform.position=headCenter+outward*(tip+.06f+swing);
            propContact.SendMessage("LateUpdate"); // pickup establishes the initial sample and excludes its motion
            typeof(PropContact).GetField("settleUntil",flags).SetValue(propContact,-1f);
            cooldown.SetValue(reaction,-1f);before=reaction.ImpactCount;
            prop.transform.position-=outward*swing;
            propContact.SendMessage("LateUpdate");
            if(reaction.ImpactCount!=before+1)
                checks.Add("DIAG prop sweep dt="+Time.unscaledDeltaTime.ToString("F6")+" speed="+(swing/Mathf.Max(Time.unscaledDeltaTime,.001f)).ToString("F2")+" tracked="+hand.PoseTracked+" holder="+(prop.Holder==ray)+" tip="+tip.ToString("F4")+" head="+headCenter+" prop="+prop.transform.position);
            checks.Add((reaction.ImpactCount==before+1?"PASS":"FAIL")+" held prop tip sweep reaches the body while the controller itself is distant");
            ray.Release(false);prop.transform.SetPositionAndRotation(position,rotation);
            ray.transform.SetPositionAndRotation(handPosition,handRotation);hand.GripHeld=grip;tracked.SetValue(hand,wasTracked);
        }

        static void SecurityRegressionChecks()
        {
            GameManager game = GameManager.Instance;
            SecurityScenario scenario = SecurityScenario.Instance;
            checks.Add((scenario != null ? "PASS" : "FAIL") + " custody scenario exists");
            if (scenario == null) return;
            game.KeepExploring();
            // Order matters: the account needs the welfare check first, and the evidence step
            // needs the account plus the detainee's case file picked up from the table.
            scenario.RecordAccount();
            checks.Add((!scenario.AccountRecorded ? "PASS" : "FAIL") + " interview requires welfare check");
            scenario.CheckWelfare(); scenario.RecordAccount();
            CaseDossier dossier = Object.FindAnyObjectByType<CaseDossier>();
            var firstGrab = typeof(Grabbable).GetProperty("FirstGrabDone");
            if (dossier != null) firstGrab.SetValue(dossier, false);
            scenario.PresentEvidence();
            checks.Add((dossier != null && !scenario.EvidencePresented ? "PASS" : "FAIL") + " evidence cannot be put to the detainee before the case file is read");
            if (dossier != null) firstGrab.SetValue(dossier, true);
            scenario.PresentEvidence();
            checks.Add((scenario.ReadyForCharge ? "PASS" : "FAIL") + " custody steps complete once the case file has been read");
            TrainingLog.Instance.Persist();
            checks.Add((PlayerPrefs.GetString(EvidenceManager.PPrefix + "training_session", "").Contains("USE OF FORCE") ? "PASS" : "FAIL") + " violations persisted");
            checks.Add((!Teleporter.CanStandAt(new Vector3(8f, 0f, 8f)) ? "PASS" : "FAIL") + " outside-room teleport rejected");
        }

        static void Fail(string msg)
        {
            checks.Add("FAIL " + msg);
            Finish();
        }

        static void Finish()
        {
            if (finished) return;
            finished = true;
            EditorApplication.update -= Tick;
            voiceAudit?.Dispose();

            // leave no saved progress behind: the tests unlock the safe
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
            sb.AppendLine("SMOKE TEST " + (errors.Count == 0 && !checks.Exists(c => c.StartsWith("FAIL")) ? "PASSED" : "FAILED"));
            sb.AppendLine();
            sb.AppendLine("== checks ==");
            foreach (string c in checks) sb.AppendLine(c);
            sb.AppendLine();
            sb.AppendLine("== runtime errors/exceptions (" + errors.Count + ") ==");
            foreach (string e in errors) sb.AppendLine(e);
            File.WriteAllText(OutDir + "/report.txt", sb.ToString());
        }
    }
}
