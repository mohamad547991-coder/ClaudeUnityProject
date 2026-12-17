using UnityEngine;
using UnityEngine.Rendering;

namespace CuratorStudy
{
    public static class InterviewAtmosphereFX
    {
        const string RootName = "InterviewAtmosphereFX";
        const int TextureResolution = 32;

        public static void Build(Transform parent)
        {
            if (parent != null)
            {
                if (parent.Find(RootName) != null) return;
            }
            else if (GameObject.Find(RootName) != null)
            {
                return;
            }

            GameObject root = new GameObject(RootName);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0f, 1.8f, 0.3f);

            ParticleSystem particles = root.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = particles.main;
            main.duration = 5f;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.004f, 0.009f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.009f);
            main.startColor = Color.white;
            main.gravityModifier = new ParticleSystem.MinMaxCurve(0f);
            main.maxParticles = 24;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.cullingMode = ParticleSystemCullingMode.Pause;

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.enabled = true;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(3f);
            emission.rateOverDistance = new ParticleSystem.MinMaxCurve(0f);

            ParticleSystem.ShapeModule shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(1.2f, 0.9f, 0.6f);
            shape.randomDirectionAmount = 1f;

            ParticleSystem.CollisionModule collision = particles.collision;
            collision.enabled = false;

            Gradient fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.2f),
                    new GradientAlphaKey(1f, 0.75f),
                    new GradientAlphaKey(0f, 1f)
                });
            ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(fade);

            ParticleSystemRenderer renderer = root.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortMode = ParticleSystemSortMode.None;
            renderer.sharedMaterial = CreateMaterial(CreateDustTexture());
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.enableGPUInstancing = false;
            renderer.maxParticleSize = 0.01f;

            particles.Play();
        }

        static Texture2D CreateDustTexture()
        {
            Texture2D texture = RuntimeAssets.Own(new Texture2D(
                TextureResolution, TextureResolution, TextureFormat.RGBA32, true, false));
            texture.name = "InterviewDustRadial";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 1;

            Color[] pixels = new Color[TextureResolution * TextureResolution];
            for (int y = 0; y < TextureResolution; y++)
            {
                float v = ((y + 0.5f) / TextureResolution) * 2f - 1f;
                for (int x = 0; x < TextureResolution; x++)
                {
                    float u = ((x + 0.5f) / TextureResolution) * 2f - 1f;
                    float alpha = Mathf.Clamp01(1f - u * u - v * v);
                    alpha *= alpha;
                    pixels[y * TextureResolution + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            return texture;
        }

        static Material CreateMaterial(Texture2D texture)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            Material material = RuntimeAssets.Own(new Material(shader));
            material.name = "InterviewDustUnlit";
            SetTexture(material, "_BaseMap", texture);
            SetTexture(material, "_MainTex", texture);

            Color tint = new Color(0.72f, 0.68f, 0.58f, 0.055f);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
            if (material.HasProperty("_Color")) material.SetColor("_Color", tint);
            SetFloat(material, "_Surface", 1f);
            SetFloat(material, "_Blend", 0f);
            SetFloat(material, "_ColorMode", 0f);
            SetFloat(material, "_AlphaClip", 0f);
            SetFloat(material, "_ZWrite", 0f);
            SetFloat(material, "_SrcBlend", (float)BlendMode.SrcAlpha);
            SetFloat(material, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            SetFloat(material, "_SrcBlendAlpha", (float)BlendMode.One);
            SetFloat(material, "_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            SetFloat(material, "_SoftParticlesEnabled", 0f);
            SetFloat(material, "_CameraFadingEnabled", 0f);
            SetFloat(material, "_DistortionEnabled", 0f);

            if (material.HasProperty("_Surface")) material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.DisableKeyword("_ALPHAMODULATE_ON");
            material.DisableKeyword("_COLOROVERLAY_ON");
            material.DisableKeyword("_COLORCOLOR_ON");
            material.DisableKeyword("_COLORADDSUBDIFF_ON");
            material.DisableKeyword("_SOFTPARTICLES_ON");
            material.DisableKeyword("_FADING_ON");
            material.DisableKeyword("_DISTORTION_ON");
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetShaderPassEnabled("ShadowCaster", false);
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        static void SetTexture(Material material, string property, Texture texture)
        {
            if (material.HasProperty(property)) material.SetTexture(property, texture);
        }

        static void SetFloat(Material material, string property, float value)
        {
            if (material.HasProperty(property)) material.SetFloat(property, value);
        }
    }
}
