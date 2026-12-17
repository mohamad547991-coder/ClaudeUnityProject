using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CuratorStudy
{
    public static class CinematicAtmosphere
    {
        static Volume activeVolume;
        static VolumeProfile activeProfile;
        static string activeProfileResourceName;

        public static Volume Build(Transform parent, string profileResourceName)
        {
            if (activeVolume == null)
            {
                GameObject go = new GameObject("GlobalVolume");
                activeVolume = go.AddComponent<Volume>();
            }

            activeVolume.transform.SetParent(parent != null ? parent : null, false);
            activeVolume.isGlobal = true;
            activeVolume.priority = 0f;
            activeVolume.weight = 1f;

            if (activeProfile == null || activeProfileResourceName != profileResourceName)
            {
                VolumeProfile source = string.IsNullOrEmpty(profileResourceName)
                    ? null
                    : Resources.Load<VolumeProfile>(profileResourceName);
                activeProfile = CreateRuntimeProfile(source);
                activeProfileResourceName = profileResourceName;
            }

            activeVolume.profile = activeProfile;
            AddDefaults(activeProfile);
            ApplyRenderSettings();
            return activeVolume;
        }

        static VolumeProfile CreateRuntimeProfile(VolumeProfile source)
        {
            VolumeProfile copy = ScriptableObject.CreateInstance<VolumeProfile>();
            copy.name = "RuntimeAtmosphereProfile";
            if (source == null) return copy;

            for (int i = 0; i < source.components.Count; i++)
            {
                VolumeComponent component = source.components[i];
                if (component != null) copy.components.Add(Object.Instantiate(component));
            }
            return copy;
        }

        static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T component)) return component;
            return profile.Add<T>(true);
        }

        static void Disable<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T component)) component.active = false;
        }

        static void AddDefaults(VolumeProfile profile)
        {
            Bloom bloom = GetOrAdd<Bloom>(profile);
            bloom.active = true;
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.15f);
            bloom.scatter.Override(0.55f);
            bloom.tint.Override(Color.white);
            bloom.highQualityFiltering.Override(false);

            ColorAdjustments color = GetOrAdd<ColorAdjustments>(profile);
            color.active = true;
            color.postExposure.Override(0.15f);
            color.contrast.Override(6f);
            color.saturation.Override(-3f);
            color.hueShift.Override(0f);
            color.colorFilter.Override(Color.white);

            Vignette vignette = GetOrAdd<Vignette>(profile);
            vignette.active = true;
            vignette.intensity.Override(0.12f);
            vignette.smoothness.Override(0.40f);
            vignette.color.Override(Color.black);

            Disable<FilmGrain>(profile);
            Disable<DepthOfField>(profile);
            Disable<SplitToning>(profile);
            Disable<LiftGammaGain>(profile);
        }

        public static void ConfigureProfile(VolumeProfile profile)
        {
            if (profile != null) AddDefaults(profile);
        }

        static void ApplyRenderSettings()
        {
            // Ambient colours are given in display (gamma) space and the project renders in
            // linear space, so 0.32 here is only ~0.085 of light. These values give about
            // 0.45 / 0.31 / 0.13 linear: an evenly lit station under ceiling fluorescents,
            // with the spot and fill lights adding shape on top.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.70f, 0.70f, 0.71f);
            RenderSettings.ambientEquatorColor = new Color(0.60f, 0.60f, 0.60f);
            RenderSettings.ambientGroundColor = new Color(0.40f, 0.39f, 0.38f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.18f, 0.18f, 0.18f);
            RenderSettings.fogDensity = 0.0035f;
            RenderSettings.fogMode = FogMode.Exponential;
        }
    }
}
