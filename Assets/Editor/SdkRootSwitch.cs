// TEMPORARY - delete after use.
// Points Unity's Android SDK root at the user-writable copy of the SDK whose
// sdkmanager.bat is patched for an English JVM locale (the Arabic Windows
// system locale makes the stock one crash inside TableFormatter).
using UnityEditor;
using UnityEngine;

namespace CuratorStudyEditor
{
    public static class SdkRootSwitch
    {
        const string Copy = @"C:\Users\User\AndroidSDK-Quest";

        public static void Apply()
        {
#if UNITY_ANDROID
            UnityEngine.Debug.Log("SDKPROBE before = [" +
                UnityEditor.Android.AndroidExternalToolsSettings.sdkRootPath + "]");
            UnityEditor.Android.AndroidExternalToolsSettings.sdkRootPath = Copy;
            UnityEngine.Debug.Log("SDKPROBE after  = [" +
                UnityEditor.Android.AndroidExternalToolsSettings.sdkRootPath + "]");
#else
            UnityEngine.Debug.Log("SDKPROBE android module not active, trying EditorPrefs");
            UnityEngine.Debug.Log("SDKPROBE prefs before = [" + EditorPrefs.GetString("AndroidSdkRoot") + "]");
            EditorPrefs.SetString("AndroidSdkRoot", Copy);
            UnityEngine.Debug.Log("SDKPROBE prefs after  = [" + EditorPrefs.GetString("AndroidSdkRoot") + "]");
#endif
        }
    }
}
