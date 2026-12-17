// ============================================================
// QuestHandTracking.cs  (Editor only)
// Controller-free hand tracking on Quest 3S:
//  - keeps the OpenXR "Hand Interaction Profile" (XR_EXT_hand_interaction)
//    enabled for Android, so tracked hands appear to the game as hand
//    devices with an aim ray, pinch and grasp (see ControllerInput);
//  - adds the Quest manifest entries the runtime needs before it will
//    track hands for an app (permission, optional feature, frequency).
// Controllers keep working: the feature is "required=false".
// ============================================================
using System.IO;
using System.Xml;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.OpenXR.Features;

namespace CuratorStudyEditor
{
    public sealed class QuestHandTracking : IPreprocessBuildWithReport, IPostGenerateGradleAndroidProject
    {
        const string AndroidNs = "http://schemas.android.com/apk/res/android";

        public int callbackOrder => 10001;

        [InitializeOnLoadMethod]
        static void EnsureOnLoad()
        {
            // Deferred: OpenXR settings are not ready during the domain reload itself.
            EditorApplication.delayCall += () => EnsureFeature(false);
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform == BuildTarget.Android) EnsureFeature(true);
        }

        static void EnsureFeature(bool log)
        {
            var feature = FeatureHelpers.GetFeatureWithIdForBuildTarget(BuildTargetGroup.Android, QuestSetup.FeatureHandInteraction);
            if (feature == null || feature.enabled) return;
            feature.enabled = true;
            EditorUtility.SetDirty(feature);
            AssetDatabase.SaveAssets();
            if (log) UnityEngine.Debug.Log("Enabled OpenXR Hand Interaction Profile for Android (controller-free hands).");
        }

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifestPath = Path.Combine(path, "src/main/AndroidManifest.xml");
            if (!File.Exists(manifestPath)) return;
            var document = new XmlDocument();
            document.Load(manifestPath);
            var manifest = document.DocumentElement;
            var application = document.SelectSingleNode("/manifest/application") as XmlElement;
            if (manifest == null || application == null) return;

            AddOnce(document, manifest, "uses-permission", "com.oculus.permission.HAND_TRACKING", null);
            AddOnce(document, manifest, "uses-feature", "oculus.software.handtracking", ("required", "false"));
            AddOnce(document, application, "meta-data", "com.oculus.handtracking.frequency", ("value", "HIGH"));
            AddOnce(document, application, "meta-data", "com.oculus.handtracking.version", ("value", "V2.0"));
            document.Save(manifestPath);
        }

        static void AddOnce(XmlDocument document, XmlElement parent, string tag, string name, (string key, string value)? extra)
        {
            foreach (XmlNode node in parent.SelectNodes(tag))
                if (node is XmlElement existing && existing.GetAttribute("name", AndroidNs) == name) return;
            XmlElement element = document.CreateElement(tag);
            element.SetAttribute("name", AndroidNs, name);
            if (extra.HasValue) element.SetAttribute(extra.Value.key, AndroidNs, extra.Value.value);
            parent.AppendChild(element);
        }
    }
}
