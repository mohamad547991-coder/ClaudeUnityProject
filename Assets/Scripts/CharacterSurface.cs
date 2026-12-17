using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace CuratorStudy
{
    public static class CharacterSurface
    {
        const int NormalSize = 256;
        const string MaterialSuffix = "_CharacterSurface";
        static Shader litShader;
        static Texture2D skinNormal;
        static Texture2D clothingNormal;

        public static void Apply(Transform avatarRoot, bool amjadAppearance)
        {
            if (avatarRoot == null) return;
            Shader shader = LitShader();
            if (shader == null) return;

            foreach (SkinnedMeshRenderer renderer in avatarRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                float smoothness;
                float normalScale;
                bool cutout;
                Texture2D normal = null;
                switch (renderer.name)
                {
                    case "Skin":
                        smoothness = .36f;
                        normalScale = .20f;
                        cutout = false;
                        normal = NormalTexture(false);
                        break;
                    case "Clothing":
                        smoothness = .24f;
                        normalScale = .20f;
                        cutout = false;
                        normal = NormalTexture(true);
                        break;
                    case "Eyes":
                        smoothness = .78f;
                        normalScale = 0f;
                        cutout = false;
                        break;
                    case "Hair":
                        smoothness = .30f;
                        normalScale = 0f;
                        cutout = true;
                        break;
                    case "Teeth":
                        smoothness = .64f;
                        normalScale = 0f;
                        cutout = false;
                        break;
                    case "Lashes":
                    case "Brows":
                        smoothness = .26f;
                        normalScale = 0f;
                        cutout = true;
                        break;
                    default:
                        continue;
                }

                Material[] current = renderer.sharedMaterials;
                if (current == null || current.Length == 0) continue;
                Material[] replacements = new Material[current.Length];
                for (int i = 0; i < current.Length; i++)
                {
                    replacements[i] = SurfaceMaterial(
                        current[i], shader, avatarRoot.name, renderer.name, i,
                        amjadAppearance, smoothness, normal, normalScale, cutout);
                }
                renderer.sharedMaterials = replacements;
            }
        }

        static Shader LitShader()
        {
            if (litShader != null) return litShader;
            litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) litShader = Shader.Find("Standard");
            return litShader;
        }

        static Material SurfaceMaterial(
            Material source, Shader shader, string rootName, string part, int slot,
            bool amjadAppearance, float smoothness, Texture2D normal, float normalScale, bool cutout)
        {
            Texture baseTexture = BaseTexture(source, part, amjadAppearance);
            Color baseColor = BaseColor(source);
            Vector2 scale = BaseScale(source);
            Vector2 offset = BaseOffset(source);
            float cutoff = FloatProperty(source, "_Cutoff", .35f);
            float cull = FloatProperty(source, "_Cull", cutout ? 0f : 2f);

            bool reuse = source != null && source.shader == shader &&
                source.name.EndsWith(MaterialSuffix, StringComparison.Ordinal);
            Material material = reuse ? source : RuntimeAssets.Own(new Material(shader));
            material.name = rootName + "_" + part + "_" + slot + MaterialSuffix;

            SetTexture(material, "_BaseMap", baseTexture);
            SetTexture(material, "_MainTex", baseTexture);
            SetColor(material, "_BaseColor", baseColor);
            SetColor(material, "_Color", baseColor);
            SetScale(material, "_BaseMap", scale);
            SetScale(material, "_MainTex", scale);
            SetOffset(material, "_BaseMap", offset);
            SetOffset(material, "_MainTex", offset);

            SetFloat(material, "_Metallic", 0f);
            SetFloat(material, "_Smoothness", smoothness);
            SetFloat(material, "_Glossiness", smoothness);
            if (normal != null)
            {
                SetTexture(material, "_BumpMap", normal);
                SetFloat(material, "_BumpScale", normalScale);
                material.EnableKeyword("_NORMALMAP");
            }
            else
            {
                SetTexture(material, "_BumpMap", null);
                SetFloat(material, "_BumpScale", 0f);
                material.DisableKeyword("_NORMALMAP");
            }

            ConfigureSurface(material, cutout, cutoff, cull);
            return material;
        }

        static Texture BaseTexture(Material source, string part, bool amjadAppearance)
        {
            Texture texture = null;
            if (source != null)
            {
                if (source.HasProperty("_BaseMap")) texture = source.GetTexture("_BaseMap");
                if (texture == null && source.HasProperty("_MainTex")) texture = source.GetTexture("_MainTex");
            }

            Texture2D supplied = null;
            if (amjadAppearance && part == "Skin") supplied = Resources.Load<Texture2D>("Character/AmjadSkin");
            else if (amjadAppearance && part == "Clothing") supplied = Resources.Load<Texture2D>("Character/AmjadClothing");
            else if (part == "Eyes") supplied = Resources.Load<Texture2D>("Character/EyesBrown");
            return supplied != null ? supplied : texture;
        }

        static Color BaseColor(Material source)
        {
            if (source == null) return Color.white;
            if (source.HasProperty("_BaseColor")) return source.GetColor("_BaseColor");
            if (source.HasProperty("_Color")) return source.GetColor("_Color");
            return Color.white;
        }

        static Vector2 BaseScale(Material source)
        {
            if (source == null) return Vector2.one;
            if (source.HasProperty("_BaseMap")) return source.GetTextureScale("_BaseMap");
            if (source.HasProperty("_MainTex")) return source.GetTextureScale("_MainTex");
            return Vector2.one;
        }

        static Vector2 BaseOffset(Material source)
        {
            if (source == null) return Vector2.zero;
            if (source.HasProperty("_BaseMap")) return source.GetTextureOffset("_BaseMap");
            if (source.HasProperty("_MainTex")) return source.GetTextureOffset("_MainTex");
            return Vector2.zero;
        }

        static float FloatProperty(Material source, string property, float fallback)
        {
            return source != null && source.HasProperty(property) ? source.GetFloat(property) : fallback;
        }

        static void ConfigureSurface(Material material, bool cutout, float cutoff, float cull)
        {
            SetFloat(material, "_Surface", 0f);
            SetFloat(material, "_Blend", 0f);
            SetFloat(material, "_Mode", cutout ? 1f : 0f);
            SetFloat(material, "_AlphaClip", cutout ? 1f : 0f);
            SetFloat(material, "_Cutoff", Mathf.Clamp01(cutoff));
            SetFloat(material, "_Cull", cull);
            SetFloat(material, "_SrcBlend", (float)BlendMode.One);
            SetFloat(material, "_DstBlend", (float)BlendMode.Zero);
            SetFloat(material, "_SrcBlendAlpha", (float)BlendMode.One);
            SetFloat(material, "_DstBlendAlpha", (float)BlendMode.Zero);
            SetFloat(material, "_ZWrite", 1f);

            if (cutout) material.EnableKeyword("_ALPHATEST_ON");
            else material.DisableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_ALPHABLEND_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", cutout ? "TransparentCutout" : "Opaque");
            material.renderQueue = cutout ? (int)RenderQueue.AlphaTest : (int)RenderQueue.Geometry;
            material.SetShaderPassEnabled("ShadowCaster", true);
        }

        static Texture2D NormalTexture(bool clothing)
        {
            if (clothing)
            {
                if (clothingNormal == null) clothingNormal = CreateNormal("CharacterClothWeaveNormal256", true);
                return clothingNormal;
            }
            if (skinNormal == null) skinNormal = CreateNormal("CharacterSkinMicroNormal256", false);
            return skinNormal;
        }

        static Texture2D CreateNormal(string name, bool clothing)
        {
            float[] heights = new float[NormalSize * NormalSize];
            for (int y = 0; y < NormalSize; y++)
            {
                for (int x = 0; x < NormalSize; x++)
                {
                    float height;
                    if (clothing)
                    {
                        float px = x * Mathf.PI * 2f / 16f;
                        float py = y * Mathf.PI * 2f / 16f;
                        float warp = Mathf.Sin(px) * (.72f + .28f * Mathf.Cos(py));
                        float weft = Mathf.Sin(py) * (.72f - .28f * Mathf.Cos(px));
                        float fibre = ValueNoise(x, y, 64, 193) - .5f;
                        height = .62f * (warp + weft) + .10f * fibre;
                    }
                    else
                    {
                        float broad = ValueNoise(x, y, 16, 47) - .5f;
                        float pores = ValueNoise(x, y, 48, 101) - .5f;
                        height = .68f * broad + .32f * pores;
                    }
                    heights[y * NormalSize + x] = height;
                }
            }

            Color[] pixels = new Color[heights.Length];
            float strength = clothing ? .72f : 2.2f;
            for (int y = 0; y < NormalSize; y++)
            {
                int down = (y - 1 + NormalSize) % NormalSize;
                int up = (y + 1) % NormalSize;
                for (int x = 0; x < NormalSize; x++)
                {
                    int left = (x - 1 + NormalSize) % NormalSize;
                    int right = (x + 1) % NormalSize;
                    float dx = (heights[y * NormalSize + right] - heights[y * NormalSize + left]) * strength;
                    float dy = (heights[up * NormalSize + x] - heights[down * NormalSize + x]) * strength;
                    Vector3 normal = new Vector3(-dx, -dy, 1f).normalized;
                    pixels[y * NormalSize + x] = new Color(
                        normal.x * .5f + .5f,
                        normal.y * .5f + .5f,
                        normal.z * .5f + .5f,
                        1f);
                }
            }

            Texture2D texture = RuntimeAssets.Own(new Texture2D(
                NormalSize, NormalSize, TextureFormat.RGBA32, true, true));
            texture.name = name;
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 1;
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            return texture;
        }

        static float ValueNoise(int x, int y, int cells, int seed)
        {
            float px = (float)x * cells / NormalSize;
            float py = (float)y * cells / NormalSize;
            int x0 = Mathf.FloorToInt(px);
            int y0 = Mathf.FloorToInt(py);
            float tx = Mathf.SmoothStep(0f, 1f, px - x0);
            float ty = Mathf.SmoothStep(0f, 1f, py - y0);
            float a = Lattice(x0, y0, cells, seed);
            float b = Lattice(x0 + 1, y0, cells, seed);
            float c = Lattice(x0, y0 + 1, cells, seed);
            float d = Lattice(x0 + 1, y0 + 1, cells, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        static float Lattice(int x, int y, int cells, int seed)
        {
            x = (x % cells + cells) % cells;
            y = (y % cells + cells) % cells;
            unchecked
            {
                uint hash = (uint)(x + y * cells + seed);
                hash ^= hash >> 16;
                hash *= 0x7feb352du;
                hash ^= hash >> 15;
                hash *= 0x846ca68bu;
                hash ^= hash >> 16;
                return (hash & 0x00ffffffu) / 16777216f;
            }
        }

        static void SetTexture(Material material, string property, Texture texture)
        {
            if (material.HasProperty(property)) material.SetTexture(property, texture);
        }

        static void SetColor(Material material, string property, Color color)
        {
            if (material.HasProperty(property)) material.SetColor(property, color);
        }

        static void SetFloat(Material material, string property, float value)
        {
            if (material.HasProperty(property)) material.SetFloat(property, value);
        }

        static void SetScale(Material material, string property, Vector2 scale)
        {
            if (material.HasProperty(property)) material.SetTextureScale(property, scale);
        }

        static void SetOffset(Material material, string property, Vector2 offset)
        {
            if (material.HasProperty(property)) material.SetTextureOffset(property, offset);
        }
    }
}
