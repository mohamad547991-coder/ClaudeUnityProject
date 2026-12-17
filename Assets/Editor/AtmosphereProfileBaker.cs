using CuratorStudy;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CuratorStudyEditor
{
    public static class AtmosphereProfileBaker
    {
        const string ProfilePath = "Assets/Resources/Atmosphere.asset";

        [MenuItem("Curator Study/7. Bake Visual Atmosphere")]
        public static void Bake()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "Atmosphere";
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }

            CinematicAtmosphere.ConfigureProfile(profile);
            foreach (VolumeComponent component in profile.components)
            {
                if (component == null) continue;
                component.name = component.GetType().Name;
                if (!AssetDatabase.Contains(component)) AssetDatabase.AddObjectToAsset(component, profile);
                EditorUtility.SetDirty(component);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            Debug.Log("Saved the visual atmosphere profile to " + ProfilePath);
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
    }
}
