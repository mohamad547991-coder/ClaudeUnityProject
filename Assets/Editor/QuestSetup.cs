// ============================================================
// QuestSetup.cs  (Editor only)
// One-click project setup for Meta Quest 3S. Everything the
// Unity "Project Settings" windows would need, done by code:
//
//   Curator Study > 1. Configure Project for Quest 3S
//   Curator Study > 2. Enable XR in Editor (Quest Link testing)
//   Curator Study > 3. Build Quest APK
//
// Batch mode (no UI):
//   Unity -batchmode -quit -projectPath <p> -executeMethod CuratorStudyEditor.QuestSetup.ConfigureAll
//   Unity -batchmode -quit -projectPath <p> -executeMethod CuratorStudyEditor.QuestSetup.BuildApkBatch
//
// Place at: Assets/Editor/QuestSetup.cs
// ============================================================
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Management;

namespace CuratorStudyEditor
{
    public static class QuestSetup
    {
        const string SceneDir = "Assets/Scenes";
        const string ScenePath = SceneDir + "/CuratorStudy.unity";
        const string KeepAliveDir = "Assets/Resources/ShaderKeepAlive";
        const string ApkPath = "Builds/SecurityInvestigation_Quest3S.apk";
        static bool lastBuildSucceeded;

        const string OpenXrLoader = "UnityEngine.XR.OpenXR.OpenXRLoader";
        const string FeatureMetaQuest = "com.unity.openxr.feature.metaquest";
        const string FeatureTouch = "com.unity.openxr.feature.input.oculustouch";
        const string FeatureTouchPlus = "com.unity.openxr.feature.input.metaquestplus";
        // XR_EXT_hand_interaction: tracked hands drive the same rig without controllers
        // (aim ray + pinch to select, fist to grab). Built into the OpenXR plugin.
        public const string FeatureHandInteraction = "com.unity.openxr.feature.input.handinteraction";

        // ------------------------------------------------------------
        //  Menu entry points
        // ------------------------------------------------------------

        [MenuItem("Curator Study/1. Configure Project for Quest 3S")]
        public static void ConfigureAll()
        {
            List<string> failures = new List<string>();
            Step("Player settings (Android, IL2CPP, ARM64, Vulkan)", ConfigurePlayerSettings, failures);
            Step("XR: OpenXR + Meta Quest Support + Touch controllers", () => ConfigureXr(BuildTargetGroup.Android, true), failures);
            Step("Keep URP shaders in the APK", KeepShaders, failures);
            Step("Tune the URP Mobile asset (MSAA, HDR, shadows)", TuneMobilePipeline, failures);
            Step("Create scene " + ScenePath, CreateScene, failures);
            Step("Switch active build target to Android", SwitchToAndroid, failures);

            AssetDatabase.SaveAssets();
            if (failures.Count == 0) Debug.Log("[QuestSetup] All steps finished. Next: Curator Study > 3. Build Quest APK");
            else Debug.LogWarning("[QuestSetup] Finished with " + failures.Count + " problem(s):\n - " + string.Join("\n - ", failures));

            if (Application.isBatchMode) EditorApplication.Exit(failures.Count == 0 ? 0 : 1);
        }

        [MenuItem("Curator Study/2. Enable XR in Editor (Quest Link testing)")]
        public static void EnableEditorXr()
        {
            List<string> failures = new List<string>();
            Step("XR: OpenXR loader for Windows (Quest Link)", () => ConfigureXr(BuildTargetGroup.Standalone, false), failures);
            AssetDatabase.SaveAssets();
            if (failures.Count == 0)
            {
                EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget perTarget);
                XRGeneralSettings standalone = perTarget.SettingsForBuildTarget(BuildTargetGroup.Standalone);
                standalone.InitManagerOnStart = true;
                EditorUtility.SetDirty(standalone);
                AssetDatabase.SaveAssets();
                Debug.Log("[QuestSetup] Editor XR enabled. Connect the headset with Quest Link / Air Link, make Meta Quest Link the active OpenXR runtime, then press Play.");
            }
        }

        [MenuItem("Curator Study/3. Build Quest APK")]
        public static void BuildApk()
        {
            lastBuildSucceeded = false;
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                Debug.LogError("[QuestSetup] Android Build Support is not installed. Unity Hub > Installs > (your editor) > Add modules > Android Build Support (+ OpenJDK, SDK & NDK).");
                return;
            }
            if (!File.Exists(ScenePath)) CreateScene();

            Directory.CreateDirectory(Path.GetDirectoryName(ApkPath));
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = ApkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary s = report.summary;
            lastBuildSucceeded = s.result == BuildResult.Succeeded;
            if (s.result == BuildResult.Succeeded)
                Debug.Log("[QuestSetup] APK ready: " + Path.GetFullPath(ApkPath) + "  (" + (s.totalSize / (1024 * 1024)) + " MB)");
            else
                Debug.LogError("[QuestSetup] Build " + s.result + " with " + s.totalErrors + " error(s). See the Console / Editor.log.");
        }

        /// <summary>Batch-mode wrapper: exits with a non-zero code when the build fails.</summary>
        public static void BuildApkBatch()
        {
            ConfigurePlayerSettings();
            ConfigureVoicePlugins();
            ConfigureXr(BuildTargetGroup.Android, true);
            KeepShaders();
            TuneMobilePipeline();
            string sdk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AndroidSDK-Quest");
            if (Directory.Exists(sdk)) UnityEditor.Android.AndroidExternalToolsSettings.sdkRootPath = sdk;
            AssetDatabase.SaveAssets();
            BuildApk();
            bool ok = lastBuildSucceeded && File.Exists(ApkPath);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static void ConfigureVoicePlugins()
        {
            foreach(string path in Directory.GetFiles("Assets/Plugins", "*", SearchOption.AllDirectories))
            {
                string assetPath=path.Replace('\\','/');
                if(!assetPath.EndsWith(".dll") && !assetPath.EndsWith(".so")) continue;
                var plugin=AssetImporter.GetAtPath(assetPath) as PluginImporter;
                if(plugin==null) throw new InvalidOperationException("Native plugin was not imported: "+assetPath);
                bool android=assetPath.EndsWith(".so");
                plugin.SetCompatibleWithAnyPlatform(false);
                plugin.SetCompatibleWithEditor(!android);
                plugin.SetCompatibleWithPlatform(BuildTarget.Android,android);
                plugin.SetCompatibleWithPlatform(BuildTarget.StandaloneWindows64,!android);
                if(android) plugin.SetPlatformData(BuildTarget.Android,"CPU","ARM64");
                else { plugin.SetEditorData("CPU","x86_64");plugin.SetEditorData("OS","Windows");plugin.SetPlatformData(BuildTarget.StandaloneWindows64,"CPU","x86_64"); }
                plugin.SaveAndReimport();
            }
        }

        // ------------------------------------------------------------
        //  Steps
        // ------------------------------------------------------------

        static void Step(string name, Action action, List<string> failures)
        {
            try
            {
                action();
                Debug.Log("[QuestSetup] OK: " + name);
            }
            catch (Exception ex)
            {
                failures.Add(name + " -> " + ex.Message);
                Debug.LogError("[QuestSetup] FAILED: " + name + "\n" + ex);
            }
        }

        static void ConfigurePlayerSettings()
        {
            PlayerSettings.companyName = "CuratorStudy";
            PlayerSettings.productName = "Security Investigation VR";
            PlayerSettings.bundleVersion = "4.9.0";
            PlayerSettings.Android.bundleVersionCode = 12;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
            PlayerSettings.colorSpace = ColorSpace.Linear;

            NamedBuildTarget android = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, "com.curatorstudy.vanishing");
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;   // Quest is 64-bit only
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;

            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });

            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
            EditorUserBuildSettings.buildAppBundle = false;                           // sideload an .apk
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
        }

        static void SwitchToAndroid()
        {
            if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android) return;
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
                throw new InvalidOperationException("Android Build Support module is not installed (Unity Hub > Add modules).");
            if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android))
                throw new InvalidOperationException("SwitchActiveBuildTarget(Android) returned false.");
        }

        static void ConfigureXr(BuildTargetGroup group, bool metaQuestFeature)
        {
            XRGeneralSettingsPerBuildTarget perTarget;
            EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out perTarget);
            if (perTarget == null)
            {
                Directory.CreateDirectory("Assets/XR");
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, perTarget, true);
            }

            if (!perTarget.HasSettingsForBuildTarget(group)) perTarget.CreateDefaultSettingsForBuildTarget(group);
            if (!perTarget.HasManagerSettingsForBuildTarget(group)) perTarget.CreateDefaultManagerSettingsForBuildTarget(group);

            XRGeneralSettings general = perTarget.SettingsForBuildTarget(group);
            XRManagerSettings manager = perTarget.ManagerSettingsForBuildTarget(group);
            general.InitManagerOnStart = group == BuildTargetGroup.Android;

            if (!XRPackageMetadataStore.IsLoaderAssigned(OpenXrLoader, group) &&
                !XRPackageMetadataStore.AssignLoader(manager, OpenXrLoader, group))
                throw new InvalidOperationException("Could not assign the OpenXR loader for " + group + ".");

            EditorUtility.SetDirty(perTarget);
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(manager);

            FeatureHelpers.RefreshFeatures(group);

            List<string> missing = new List<string>();
            if (metaQuestFeature) EnableFeature(group, FeatureMetaQuest, missing);
            EnableFeature(group, FeatureTouch, missing);
            EnableFeature(group, FeatureTouchPlus, missing);   // Quest 3S ships with Touch Plus controllers
            EnableFeature(group, FeatureHandInteraction, missing);   // controller-free hand tracking

            // OpenXR creates the per-platform feature objects only once that platform is the active
            // build target, so this is expected to fail until Android Build Support is installed
            // and the target switched; running the setup again then completes it.
            if (missing.Count > 0)
                throw new InvalidOperationException("OpenXR features not available yet for " + group + ": " +
                                                    string.Join(", ", missing) + ". Rerun after switching the build target.");
        }

        static void EnableFeature(BuildTargetGroup group, string featureId, List<string> missing)
        {
            UnityEngine.XR.OpenXR.Features.OpenXRFeature feature =
                FeatureHelpers.GetFeatureWithIdForBuildTarget(group, featureId);
            if (feature == null)
            {
                missing.Add(featureId);
                return;
            }
            feature.enabled = true;
            EditorUtility.SetDirty(feature);
        }

        /// <summary>
        /// Shaders are located at runtime with Shader.Find, which only works in a build when the
        /// shader (and the keyword variants we switch on in code: emission, transparency) was
        /// included. These tiny materials in a Resources folder guarantee that; without them the
        /// APK shows pink geometry and no glow.
        /// </summary>
        static void KeepShaders()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) throw new InvalidOperationException("Shader 'Universal Render Pipeline/Lit' not found (is the URP package installed?).");

            Directory.CreateDirectory(KeepAliveDir);
            MakeKeepAlive("Lit_Plain", lit, m => { });
            MakeKeepAlive("Lit_QuestInterior", lit, m => { m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); });
            MakeKeepAlive("Lit_Emission", lit, m => EnableEmission(m));
            MakeKeepAlive("Lit_Transparent", lit, m => MakeTransparent(m));
            MakeKeepAlive("Lit_TransparentEmission", lit, m => { MakeTransparent(m); EnableEmission(m); });

            Shader interior = Shader.Find("Curator/QuestInterior");
            if (interior == null) throw new InvalidOperationException("Quest interior shader missing.");
            MakeKeepAlive("QuestInterior", interior, m => { });
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) throw new InvalidOperationException("URP Unlit shader is missing; reference photos cannot be rendered.");
            MakeKeepAlive("Unlit_Photo", unlit, m => { });
            MakeKeepAlive("Unlit_PhotoTransparent", unlit, m => MakeTransparent(m));
            AddAlwaysIncluded(unlit);
            AddAlwaysIncluded(interior);
            AddAlwaysIncluded(lit);
            AddAlwaysIncluded(Shader.Find("UI/Default"));
            AddAlwaysIncluded(Shader.Find("Sprites/Default"));
        }

        static void EnableEmission(Material m)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.white);
        }

        static void MakeTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        static void MakeKeepAlive(string name, Shader shader, Action<Material> setup)
        {
            string path = KeepAliveDir + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            setup(m);
            EditorUtility.SetDirty(m);
        }

        static void AddAlwaysIncluded(Shader shader)
        {
            if (shader == null) return;
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (assets == null || assets.Length == 0) throw new InvalidOperationException("GraphicsSettings.asset not found.");

            SerializedObject so = new SerializedObject(assets[0]);
            SerializedProperty list = so.FindProperty("m_AlwaysIncludedShaders");
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader) return;

            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Standalone-VR defaults: MSAA 4x (cheap on the tile-based Quest GPU), no HDR,
        /// render scale 1.0 (the template's 0.8 looks blurry in a headset) and a short shadow distance.
        /// </summary>
        static void TuneMobilePipeline()
        {
            int tuned = 0;
            for (int i = 0; i < QualitySettings.count; i++)
            {
                if (!string.Equals(QualitySettings.names[i], "Mobile", StringComparison.OrdinalIgnoreCase)) continue;
                RenderPipelineAsset asset = QualitySettings.GetRenderPipelineAssetAt(i);
                if (asset == null) continue;

                SerializedObject so = new SerializedObject(asset);
                SetInt(so, "m_MSAA", 4);
                SetBool(so, "m_SupportsHDR", false);
                SetFloat(so, "m_RenderScale", 1f);
                SetFloat(so, "m_ShadowDistance", 8f);
                SetBool(so, "m_SoftShadowsSupported", false);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
                tuned++;
            }
            if (tuned == 0) Debug.LogWarning("[QuestSetup] No quality level named 'Mobile' with a URP asset was found; tune MSAA/HDR/shadows by hand.");
        }

        static void SetInt(SerializedObject so, string name, int v)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null) p.intValue = v; else Debug.LogWarning("[QuestSetup] URP field not found: " + name);
        }

        static void SetBool(SerializedObject so, string name, bool v)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null) p.boolValue = v; else Debug.LogWarning("[QuestSetup] URP field not found: " + name);
        }

        static void SetFloat(SerializedObject so, string name, float v)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null) p.floatValue = v; else Debug.LogWarning("[QuestSetup] URP field not found: " + name);
        }

        static void CreateScene()
        {
            Directory.CreateDirectory(SceneDir);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject bootstrap = new GameObject("Bootstrap");
            bootstrap.AddComponent<CuratorStudy.SceneBootstrap>();

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save " + ScenePath);

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }
    }
}
