using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CuratorStudy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace CuratorStudyEditor
{
    public static class VisualUpgradeAudit
    {
        const string ScenePath = "Assets/Scenes/CuratorStudy.unity";
        const string OutDir = "Logs/visual_upgrade";
        const string ActiveKey = "CuratorVisualUpgradeAuditActive";
        const string StartKey = "CuratorVisualUpgradeAuditStart";
        const string CompleteKey = "CuratorVisualUpgradeAuditComplete";
        const float TimeoutSeconds = 240f;
        const int SettleFrames = 90;

        static readonly List<string> checks = new List<string>();
        static readonly List<string> errors = new List<string>();
        static int frame;
        static bool logHooked;
        static bool finished;

        [MenuItem("Curator Study/6. Run Visual Upgrade Audit")]
        public static void Run()
        {
            if (!Application.isBatchMode) EditorSceneManager.SaveOpenScenes();
            SessionState.SetBool("SecurityTrainingTest", true);
            foreach (string id in new[] { "letter", "painting", "clock", "uvnote", "musicbox", "ledger", "photo", "diary", "will", "safe", "drawer", "training_session", "custody_steps" })
                PlayerPrefs.DeleteKey(EvidenceManager.PPrefix + id);

            checks.Clear();
            errors.Clear();
            frame = 0;
            finished = false;
            Directory.CreateDirectory(OutDir);
            File.WriteAllText(OutDir + "/report.txt", "running...\n");
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(CompleteKey, false);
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
            EditorApplication.update -= Tick;
            finished = true;
            checks.Add("FAIL watchdog: no result after " + TimeoutSeconds + " s (frame " + frame + ")");
            SessionState.SetBool(ActiveKey, false);
            SessionState.SetBool(CompleteKey, false);
            SessionState.SetBool("SecurityTrainingTest", false);
            WriteReport();
            if (Application.isBatchMode) EditorApplication.Exit(2);
            else EditorApplication.isPlaying = false;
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
                errors.Add("[" + type + "] " + condition + "\n    " + (stack ?? "").Replace("\n", "\n    "));
        }

        static void OnPlayModeState(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                frame = 0;
                finished = false;
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            else if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ActiveKey, false))
            {
                EditorApplication.update -= Watchdog;
                EditorApplication.update -= Tick;
                if (!SessionState.GetBool(CompleteKey, false))
                    Check(false, "play mode remained active until every audit check completed");
                SessionState.SetBool(ActiveKey, false);
                SessionState.SetBool(CompleteKey, false);
                SessionState.SetBool("SecurityTrainingTest", false);
                WriteReport();
                if (Application.isBatchMode) EditorApplication.Exit(Passed() ? 0 : 1);
                else Debug.Log("VISUAL UPGRADE AUDIT " + (Passed() ? "PASSED" : "FAILED") + ": Logs/visual_upgrade/report.txt");
            }
        }

        static void Tick()
        {
            if (finished) return;
            frame++;
            PlayerRig rig = PlayerRig.Instance;
            if (rig == null)
            {
                if (frame > 120)
                {
                    Check(false, "PlayerRig appeared after scene startup");
                    Finish();
                }
                return;
            }

            if (frame == 2)
            {
                foreach (CustodyEntrance entrance in Object.FindObjectsByType<CustodyEntrance>())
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
            try
            {
                RunChecks();
            }
            catch (Exception exception)
            {
                Check(false, "audit handles missing or invalid runtime state gracefully: " + exception.GetType().Name + ": " + exception.Message);
            }
            Finish();
        }

        static void RunChecks()
        {
            CharacterAvatar amjad = FindAmjad();
            Check(amjad != null, "Amjad is present with a runtime CharacterAvatar");
            CheckAmjadBoneWeights(amjad);
            CheckCharacterAndHandMeshes();
            CheckAmjadMaterials(amjad);
            Check(amjad != null && amjad.GetComponent("CharacterMotionLayer") != null,
                "Amjad has CharacterMotionLayer attached (resolved by type name)");
            CheckLighting(amjad);
            CheckVolumes();
            CheckParticles();
            CheckMetalProbe();
            CheckCoreAndSecurity(amjad);
        }

        static CharacterAvatar FindAmjad()
        {
            if (SuspectController.Instance != null)
            {
                CharacterAvatar avatar = SuspectController.Instance.GetComponent<CharacterAvatar>();
                if (avatar != null) return avatar;
            }
            DetaineeReaction reaction = Object.FindAnyObjectByType<DetaineeReaction>();
            return reaction != null ? reaction.GetComponent<CharacterAvatar>() : null;
        }

        static void CheckAmjadBoneWeights(CharacterAvatar amjad)
        {
            if (amjad == null)
            {
                Check(false, "Amjad normalized bone weights can be inspected");
                return;
            }
            SkinnedMeshRenderer[] renderers = amjad.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Check(renderers.Length > 0, "Amjad has SkinnedMeshRenderers for bone-weight validation (count=" + renderers.Length + ")");
            foreach (SkinnedMeshRenderer renderer in renderers)
            {
                string detail;
                bool valid = ValidBoneWeights(renderer, out detail);
                Check(valid, "Amjad/" + renderer.name + " has valid normalized bone weights" + (valid ? "" : ": " + detail));
            }
        }

        static bool ValidBoneWeights(SkinnedMeshRenderer renderer, out string detail)
        {
            detail = "";
            if (renderer == null || renderer.sharedMesh == null)
            {
                detail = "missing renderer or mesh";
                return false;
            }
            Transform[] bones = renderer.bones;
            if (bones == null || bones.Length == 0)
            {
                detail = "no skinning bones are assigned";
                return false;
            }
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null)
                {
                    detail = "bone " + i + " is missing";
                    return false;
                }
            }

            BoneWeight[] weights = renderer.sharedMesh.boneWeights;
            if (weights.Length != renderer.sharedMesh.vertexCount || weights.Length == 0)
            {
                detail = "weight count " + weights.Length + " does not match vertex count " + renderer.sharedMesh.vertexCount;
                return false;
            }
            for (int i = 0; i < weights.Length; i++)
            {
                BoneWeight weight = weights[i];
                if (!Finite(weight.weight0) || !Finite(weight.weight1) || !Finite(weight.weight2) || !Finite(weight.weight3) ||
                    weight.weight0 < 0f || weight.weight1 < 0f || weight.weight2 < 0f || weight.weight3 < 0f)
                {
                    detail = "vertex " + i + " has a negative or non-finite weight";
                    return false;
                }
                float sum = weight.weight0 + weight.weight1 + weight.weight2 + weight.weight3;
                if (!Finite(sum) || Mathf.Abs(sum - 1f) > 0.001f)
                {
                    detail = "vertex " + i + " weight sum is " + sum.ToString("F6");
                    return false;
                }
                if ((weight.weight0 > 0f && !ValidBoneIndex(weight.boneIndex0, bones.Length)) ||
                    (weight.weight1 > 0f && !ValidBoneIndex(weight.boneIndex1, bones.Length)) ||
                    (weight.weight2 > 0f && !ValidBoneIndex(weight.boneIndex2, bones.Length)) ||
                    (weight.weight3 > 0f && !ValidBoneIndex(weight.boneIndex3, bones.Length)))
                {
                    detail = "vertex " + i + " references a bone outside the renderer bone array";
                    return false;
                }
            }
            return true;
        }

        static bool ValidBoneIndex(int index, int count)
        {
            return index >= 0 && index < count;
        }

        static void CheckCharacterAndHandMeshes()
        {
            int characterMeshes = 0;
            foreach (CharacterAvatar character in Object.FindObjectsByType<CharacterAvatar>(FindObjectsInactive.Exclude))
            {
                foreach (SkinnedMeshRenderer renderer in character.GetComponentsInChildren<SkinnedMeshRenderer>(false))
                {
                    characterMeshes++;
                    CheckMesh(renderer, "character " + character.name + "/" + renderer.name);
                }
            }
            Check(characterMeshes > 0, "active character SkinnedMeshRenderers are available (count=" + characterMeshes + ")");

            int handMeshes = 0;
            foreach (HandVisual hand in Object.FindObjectsByType<HandVisual>(FindObjectsInactive.Exclude))
            {
                foreach (SkinnedMeshRenderer renderer in hand.GetComponentsInChildren<SkinnedMeshRenderer>(false))
                {
                    handMeshes++;
                    CheckMesh(renderer, "player hand " + hand.name + "/" + renderer.name);
                }
            }
            Check(handMeshes > 0, "active player-hand SkinnedMeshRenderers are available (count=" + handMeshes + ")");
        }

        static void CheckMesh(SkinnedMeshRenderer renderer, string label)
        {
            if (renderer == null || renderer.sharedMesh == null)
            {
                Check(false, label + " has a mesh with finite coordinates, normals and tangents: missing mesh");
                return;
            }
            Mesh mesh = renderer.sharedMesh;
            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Vector4[] tangents = mesh.tangents;
            if (vertices.Length == 0 || normals.Length != vertices.Length || tangents.Length != vertices.Length)
            {
                Check(false, label + " has one normal and tangent per vertex (vertices=" + vertices.Length +
                    ", normals=" + normals.Length + ", tangents=" + tangents.Length + ")");
                return;
            }
            for (int i = 0; i < vertices.Length; i++)
            {
                if (!Finite(vertices[i]))
                {
                    Check(false, label + " has finite vertex coordinates: vertex " + i + " is non-finite");
                    return;
                }
                if (!Finite(normals[i]) || normals[i].sqrMagnitude <= 0.00000001f)
                {
                    Check(false, label + " has finite nonzero normals: normal " + i + " is invalid");
                    return;
                }
                if (!Finite(tangents[i]))
                {
                    Check(false, label + " has finite tangent coordinates: tangent " + i + " is non-finite");
                    return;
                }
            }
            Check(true, label + " has finite vertices, one finite tangent per vertex, and finite nonzero normals (vertices=" + vertices.Length + ")");
        }

        static void CheckAmjadMaterials(CharacterAvatar amjad)
        {
            CheckSurface(amjad, "Skin", 0.20f, 0.48f);
            CheckSurface(amjad, "Clothing", 0.12f, 0.48f);

            SkinnedMeshRenderer eyes = FindPart(amjad, "Eyes");
            SkinnedMeshRenderer skin = FindPart(amjad, "Skin");
            if (eyes == null)
            {
                Check(false, "Amjad Eyes have a dedicated material and controlled smoothness: Eyes renderer is missing");
                return;
            }
            Material eyeMaterial = eyes.sharedMaterial;
            Material skinMaterial = skin != null ? skin.sharedMaterial : null;
            Check(eyeMaterial != null && skinMaterial != null && eyeMaterial != skinMaterial && eyeMaterial.name != skinMaterial.name,
                "Amjad Eyes use a dedicated material rather than the generic Skin material (eye=" + MaterialName(eyeMaterial) +
                ", skin=" + MaterialName(skinMaterial) + ")");
            float smoothness;
            bool smooth = TrySmoothness(eyeMaterial, out smoothness) && smoothness >= 0.60f && smoothness <= 0.95f;
            Check(smooth, "Amjad Eyes smoothness is within 0.60-0.95 (" + MaterialSummary(eyeMaterial) + ")");
        }

        static void CheckSurface(CharacterAvatar amjad, string part, float minimumSmoothness, float maximumSmoothness)
        {
            SkinnedMeshRenderer renderer = FindPart(amjad, part);
            if (renderer == null)
            {
                Check(false, "Amjad " + part + " renderer exists for material validation");
                return;
            }
            Material[] materials = renderer.sharedMaterials;
            Check(materials.Length > 0, "Amjad " + part + " has at least one material");
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                string label = "Amjad " + part + " material[" + i + "] " + MaterialName(material);
                Check(material != null && material.HasProperty("_BumpMap") && material.GetTexture("_BumpMap") != null,
                    label + " has a real normal map (" + MaterialSummary(material) + ")");
                float metallic;
                bool nonmetallic = TryMetallic(material, out metallic) && metallic >= 0f && metallic <= 0.15f;
                Check(nonmetallic, label + " is nonmetallic (metallic 0.00-0.15; " + MaterialSummary(material) + ")");
                float smoothness;
                bool controlled = TrySmoothness(material, out smoothness) && smoothness >= minimumSmoothness && smoothness <= maximumSmoothness;
                Check(controlled, label + " smoothness is within " + minimumSmoothness.ToString("F2") + "-" +
                    maximumSmoothness.ToString("F2") + " (" + MaterialSummary(material) + ")");
            }
        }

        static SkinnedMeshRenderer FindPart(CharacterAvatar amjad, string part)
        {
            if (amjad == null) return null;
            foreach (SkinnedMeshRenderer renderer in amjad.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (renderer.name == part) return renderer;
            return null;
        }

        static string MaterialName(Material material)
        {
            return material != null ? material.name : "null";
        }

        static string MaterialSummary(Material material)
        {
            if (material == null) return "material=null";
            float metallic, smoothness;
            string metal = TryMetallic(material, out metallic) ? metallic.ToString("F3") : "missing";
            string smooth = TrySmoothness(material, out smoothness) ? smoothness.ToString("F3") : "missing";
            Texture normal = material.HasProperty("_BumpMap") ? material.GetTexture("_BumpMap") : null;
            return "metallic=" + metal + ", smoothness=" + smooth + ", normalMap=" + (normal != null ? normal.name : "none") + ")";
        }

        static bool TryMetallic(Material material, out float value)
        {
            value = 0f;
            if (material == null || !material.HasProperty("_Metallic")) return false;
            value = material.GetFloat("_Metallic");
            return Finite(value);
        }

        static bool TrySmoothness(Material material, out float value)
        {
            value = 0f;
            if (material == null) return false;
            if (material.HasProperty("_Smoothness")) value = material.GetFloat("_Smoothness");
            else if (material.HasProperty("_Glossiness")) value = material.GetFloat("_Glossiness");
            else return false;
            return Finite(value);
        }

        static void CheckLighting(CharacterAvatar amjad)
        {
            SkinnedMeshRenderer skin = FindPart(amjad, "Skin");
            Light[] lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude);
            int shadowLights = 0;
            int relevantLights = 0;
            List<string> names = new List<string>();
            foreach (Light light in lights)
            {
                if (!light.isActiveAndEnabled || light.lightmapBakeType != LightmapBakeType.Realtime || light.shadows == LightShadows.None) continue;
                shadowLights++;
                names.Add(light.name);
                if (LightReachesInterview(light, skin)) relevantLights++;
            }
            Check(relevantLights >= 1, "at least one enabled realtime shadow-casting light reaches Amjad in the interview (relevant=" + relevantLights + ")");
            Check(shadowLights <= 2, "the scene contains no more than two enabled realtime shadow-casting lights (count=" + shadowLights +
                ", names=" + (names.Count > 0 ? string.Join(", ", names.ToArray()) : "none") + ")");
            CheckMobilePixelLights();
        }

        static bool LightReachesInterview(Light light, SkinnedMeshRenderer skin)
        {
            if (skin == null || (light.cullingMask & (1 << skin.gameObject.layer)) == 0) return false;
            if (light.type == LightType.Directional) return true;
            if (light.type != LightType.Point && light.type != LightType.Spot) return false;
            Bounds bounds = skin.bounds;
            Vector3 position = light.transform.position;
            if ((bounds.ClosestPoint(position) - position).sqrMagnitude > light.range * light.range) return false;
            if (light.type == LightType.Spot)
            {
                Vector3 direction = bounds.center - position;
                if (Vector3.Angle(light.transform.forward, direction) > light.spotAngle * 0.5f) return false;
            }
            return true;
        }

        static void CheckMobilePixelLights()
        {
            int mobile = Array.IndexOf(QualitySettings.names, "Mobile");
            if (mobile < 0)
            {
                Check(false, "Mobile quality level exists for per-pixel light-budget validation");
                return;
            }
            int previous = QualitySettings.GetQualityLevel();
            try
            {
                QualitySettings.SetQualityLevel(mobile, false);
                int perPixel = QualitySettings.pixelLightCount;
                Check(perPixel <= 4, "Mobile quality permits no more than four per-pixel lights (count=" + perPixel + ")");
            }
            finally
            {
                QualitySettings.SetQualityLevel(previous, false);
            }
        }

        static void CheckVolumes()
        {
            List<Volume> globals = new List<Volume>();
            foreach (Volume volume in Object.FindObjectsByType<Volume>(FindObjectsInactive.Exclude))
                if (volume.isGlobal && volume.isActiveAndEnabled && volume.weight > 0f) globals.Add(volume);
            Check(globals.Count > 0, "an enabled global post-processing Volume is active (count=" + globals.Count + ")");

            foreach (Volume volume in globals)
            {
                VolumeProfile profile = volume.profile;
                if (profile == null)
                {
                    Check(false, "active global Volume " + volume.name + " has a VolumeProfile");
                    continue;
                }
                string label = "global Volume " + volume.name;

                bool exposureValid = true;
                string exposure = "neutral (not overridden)";
                ColorAdjustments color;
                if (profile.TryGet<ColorAdjustments>(out color) && color.active && color.postExposure.overrideState)
                {
                    float value = color.postExposure.value;
                    exposureValid = Finite(value) && value >= -0.5f && value <= 0.5f;
                    exposure = value.ToString("F3") + " EV";
                }
                Check(exposureValid, label + " post exposure is within -0.5 to 0.5 EV (" + exposure + ")");

                bool vignetteValid = true;
                string vignette = "absent, disabled, or not overridden";
                Vignette vignetteComponent;
                if (profile.TryGet<Vignette>(out vignetteComponent) && vignetteComponent.active && vignetteComponent.intensity.overrideState)
                {
                    float value = vignetteComponent.intensity.value;
                    vignetteValid = Finite(value) && value <= 0.20f;
                    vignette = value.ToString("F3");
                }
                Check(vignetteValid, label + " vignette intensity is at most 0.20 (" + vignette + ")");

                bool bloomValid = true;
                string bloom = "absent, disabled, or not overridden";
                Bloom bloomComponent;
                if (profile.TryGet<Bloom>(out bloomComponent) && bloomComponent.active && bloomComponent.intensity.overrideState)
                {
                    float value = bloomComponent.intensity.value;
                    bloomValid = Finite(value) && value <= 0.25f;
                    bloom = value.ToString("F3");
                }
                Check(bloomValid, label + " Bloom intensity is at most 0.25 (" + bloom + ")");

                FilmGrain grain;
                bool grainDisabled = !profile.TryGet<FilmGrain>(out grain) || !grain.active;
                Check(grainDisabled, label + " FilmGrain is disabled or absent for VR");
                DepthOfField depth;
                bool depthDisabled = !profile.TryGet<DepthOfField>(out depth) || !depth.active;
                Check(depthDisabled, label + " DepthOfField is disabled or absent for VR");
            }
        }

        static void CheckParticles()
        {
            ParticleSystem[] systems = Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude);
            int lightweightAmbient = 0;
            List<string> collisions = new List<string>();
            List<string> shadows = new List<string>();
            foreach (ParticleSystem system in systems)
            {
                ParticleSystem.MainModule main = system.main;
                ParticleSystem.EmissionModule emission = system.emission;
                ParticleSystem.CollisionModule collision = system.collision;
                ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
                bool collisionFree = !collision.enabled;
                bool shadowFree = renderer != null && renderer.shadowCastingMode == ShadowCastingMode.Off;
                if (!collisionFree) collisions.Add(system.name);
                if (!shadowFree) shadows.Add(system.name);
                float rate = emission.rateOverTime.constant;
                if (emission.enabled && main.maxParticles > 0 && main.maxParticles <= 64 && Finite(rate) && rate > 0f && rate <= 8f && collisionFree && shadowFree)
                    lightweightAmbient++;
            }
            Check(lightweightAmbient >= 1, "at least one lightweight ambient ParticleSystem has maxParticles<=64 and 0<rateOverTime.constant<=8 (qualifying=" +
                lightweightAmbient + ", total=" + systems.Length + ")");
            Check(collisions.Count == 0, "no active ParticleSystem enables collision modules (violations=" +
                (collisions.Count > 0 ? string.Join(", ", collisions.ToArray()) : "none") + ")");
            Check(shadows.Count == 0, "no active ParticleSystemRenderer casts shadows (violations=" +
                (shadows.Count > 0 ? string.Join(", ", shadows.ToArray()) : "none") + ")");
        }

        static void CheckMetalProbe()
        {
            Material probe = null;
            try
            {
                probe = Build.Mat("VisualUpgradeMetalProbe", new Color(0.55f, 0.55f, 0.55f, 1f), 0.72f, 0.40f);
                float metallic;
                bool preserved = TryMetallic(probe, out metallic) && metallic >= 0.65f;
                Check(preserved, "Build.Mat VisualUpgradeMetalProbe preserves metallic>=0.65 from requested 0.72 (" + MaterialSummary(probe) + ")");
            }
            finally
            {
                if (probe != null) Object.Destroy(probe);
            }
        }

        static void CheckCoreAndSecurity(CharacterAvatar amjad)
        {
            if (amjad == null)
            {
                Check(false, "rigged training character with facial expressions and bounded geometry: Amjad is missing");
                Check(false, "body hit zones cover head, torso, arms, hands and legs: Amjad is missing");
            }
            else
            {
                Check(amjad.TriangleCount > 25000 && amjad.TriangleCount < 45000 && amjad.ExpressionCount >= 9,
                    "rigged training character with facial expressions and bounded geometry (triangles=" + amjad.TriangleCount +
                    ", expressions=" + amjad.ExpressionCount + ")");
                DetaineeHitZone[] zones = amjad.GetComponentsInChildren<DetaineeHitZone>(true);
                Check(zones.Length >= 12, "body hit zones cover head, torso, arms, hands and legs (count=" + zones.Length + ")");
                Transform headBone = amjad.Head;
                Transform head = headBone != null ? headBone.Find("Head") : null;
                Collider headCollider = head != null ? head.GetComponent<Collider>() : null;
                Check(headCollider != null && headCollider.enabled, "Amjad retains an enabled head interaction collider");
            }

            InterviewDialogue dialogue = InterviewDialogue.Instance;
            if (dialogue == null)
            {
                Check(false, "Arabic name and privacy interaction remains available");
            }
            else
            {
                dialogue.Ask("name");
                bool name = dialogue.LastReply != null && dialogue.LastReply.Contains(DetaineeProfile.ArabicName);
                dialogue.Ask("age");
                bool age = dialogue.LastReply != null && dialogue.LastReply.Contains("حياتي الشخصية");
                Check(name && age, "Arabic name matches dossier and personal-age questions preserve privacy");
            }
            Check(InterviewDialogue.ClassifyQuestion("مَا اسْمُكَ؟") == "name" &&
                InterviewDialogue.ClassifyQuestion("وش اسمك؟") == "name" &&
                InterviewDialogue.ClassifyQuestion("كم عُمْرَك؟") == "age" &&
                InterviewDialogue.ClassifyQuestion("إيش شغلك؟") == "occupation",
                "Arabic interaction tolerates diacritics and common dialect phrasing");

            if (GameManager.Instance != null) GameManager.Instance.KeepExploring();
            if (amjad != null)
            {
                DetaineeReaction reaction = amjad.GetComponent<DetaineeReaction>();
                if (reaction != null) reaction.ReceiveImpact(2f, reaction.transform.position + Vector3.up, null);
            }
            SecurityRegressionChecks();
        }

        static void SecurityRegressionChecks()
        {
            GameManager game = GameManager.Instance;
            SecurityScenario scenario = SecurityScenario.Instance;
            Check(scenario != null, "custody scenario exists");
            if (scenario == null) return;
            Check(game != null, "security regression GameManager exists");
            if (game == null) return;
            game.KeepExploring();
            scenario.RecordAccount();
            Check(!scenario.AccountRecorded, "interview requires welfare check");
            scenario.CheckWelfare();
            scenario.RecordAccount();
            CaseDossier dossier = Object.FindAnyObjectByType<CaseDossier>();
            var firstGrab = typeof(Grabbable).GetProperty("FirstGrabDone");
            if (dossier != null && firstGrab != null) firstGrab.SetValue(dossier, false);
            scenario.PresentEvidence();
            Check(dossier != null && firstGrab != null && !scenario.EvidencePresented,
                "evidence cannot be put to the detainee before the case file is read");
            if (dossier != null && firstGrab != null) firstGrab.SetValue(dossier, true);
            scenario.PresentEvidence();
            Check(scenario.ReadyForCharge, "custody steps complete once the case file has been read");
            if (TrainingLog.Instance != null) TrainingLog.Instance.Persist();
            Check(PlayerPrefs.GetString(EvidenceManager.PPrefix + "training_session", "").Contains("USE OF FORCE"), "violations persisted");
            Check(!Teleporter.CanStandAt(new Vector3(8f, 0f, 8f)), "outside-room teleport rejected");
        }

        static void Check(bool condition, string description)
        {
            checks.Add((condition ? "PASS " : "FAIL ") + description);
        }

        static bool Finite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        static bool Finite(Vector3 value)
        {
            return Finite(value.x) && Finite(value.y) && Finite(value.z);
        }

        static bool Finite(Vector4 value)
        {
            return Finite(value.x) && Finite(value.y) && Finite(value.z) && Finite(value.w);
        }

        static void Finish()
        {
            if (finished) return;
            finished = true;
            EditorApplication.update -= Tick;

            if (TrainingLog.Instance != null) TrainingLog.Instance.PrepareRestart();
            if (EvidenceManager.Instance != null) EvidenceManager.Instance.ClearSave();
            PlayerPrefs.DeleteKey(EvidenceManager.PPrefix + "safe");
            PlayerPrefs.DeleteKey(EvidenceManager.PPrefix + "drawer");
            PlayerPrefs.Save();

            SessionState.SetBool(CompleteKey, true);
            EditorApplication.isPlaying = false;
        }

        static bool Passed()
        {
            return errors.Count == 0 && !checks.Exists(check => check.StartsWith("FAIL"));
        }

        static void WriteReport()
        {
            StringBuilder report = new StringBuilder();
            report.AppendLine("VISUAL UPGRADE AUDIT " + (Passed() ? "PASSED" : "FAILED"));
            report.AppendLine();
            report.AppendLine("== checks ==");
            foreach (string check in checks) report.AppendLine(check);
            report.AppendLine();
            report.AppendLine("== runtime errors/exceptions (" + errors.Count + ") ==");
            foreach (string error in errors) report.AppendLine(error);
            Directory.CreateDirectory(OutDir);
            File.WriteAllText(OutDir + "/report.txt", report.ToString());
        }
    }
}
