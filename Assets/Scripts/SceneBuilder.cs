// ============================================================
// SceneBuilder.cs
// A tiny "level kit" used by SceneBootstrap: cached materials,
// primitive and bevelled-furniture factories (with colliders), the
// controller proxy, the ray dot, plus the two procedurally painted
// textures (the raven painting and the hidden UV ink digit).
//
// Quest 3S changes:
//  - Materials use "Universal Render Pipeline/Lit" when a URP asset
//    is active (falls back to "Standard" on the built-in pipeline).
//    The old code used "Standard" only, which renders pink in URP.
//  - Decorative primitives skip shadows / probes (cheap on mobile GPU).
//  - Rigidbody damping works on both Unity 2022 and Unity 6.
//
// Place at: Assets/Scripts/SceneBuilder.cs
// ============================================================
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CuratorStudy
{
    public static class Build
    {
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        static readonly Dictionary<Vector4, Mesh> roundedBoxCache = new Dictionary<Vector4, Mesh>();
        static Shader litShader;
        public static void ClearCache() { cache.Clear(); roundedBoxCache.Clear(); litShader = null; }

        // ---------------- shader selection ----------------

        static bool UsingSrp { get { return GraphicsSettings.currentRenderPipeline != null; } }

        static Shader Lit()
        {
            if (litShader != null) return litShader;
            if (UsingSrp) litShader = Shader.Find("Curator/QuestInterior");
            if (UsingSrp && litShader == null) litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) litShader = Shader.Find("Standard");
            return litShader;
        }

        static void SetFloatIf(Material m, string prop, float v)
        {
            if (m.HasProperty(prop)) m.SetFloat(prop, v);
        }

        static Material NewLit(string name, Color albedo, float metallic, float smooth)
        {
            Material m = new Material(Lit());
            m.name = name;
            metallic = Mathf.Clamp01(metallic);
            // Runtime interiors have no baked reflection probes. Retain direct highlights
            // on metals and smoother dielectrics while rough cloth and plaster stay cheap.
            if (m.HasProperty("_EnvironmentReflections"))
            {
                m.SetFloat("_EnvironmentReflections", 0f);
                m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            }
            if (m.HasProperty("_SpecularHighlights"))
            {
                bool highlights = metallic > 0f || smooth >= .35f;
                m.SetFloat("_SpecularHighlights", highlights ? 1f : 0f);
                if (highlights) m.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
                else m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }
            RuntimeAssets.Own(m);
            m.color = albedo;                    // _BaseColor (URP) or _Color (Standard)
            SetFloatIf(m, "_Metallic", metallic);
            SetFloatIf(m, "_Smoothness", smooth);  // URP Lit
            SetFloatIf(m, "_Glossiness", smooth);  // Standard
            return m;
        }

        static void SetEmission(Material m, Color emission)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        static void MakeTransparent(Material m)
        {
            if (m.HasProperty("_Surface"))   // URP Lit
            {
                m.SetFloat("_Surface", 1f);
                SetFloatIf(m, "_Blend", 0f);
                SetFloatIf(m, "_SrcBlend", (float)BlendMode.SrcAlpha);
                SetFloatIf(m, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                SetFloatIf(m, "_SrcBlendAlpha", (float)BlendMode.One);
                SetFloatIf(m, "_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                SetFloatIf(m, "_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetShaderPassEnabled("ShadowCaster", false);
            }
            else                              // Standard
            {
                m.SetFloat("_Mode", 3f);
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_ALPHABLEND_ON");
            }
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        // ---------------- materials ----------------

        public static Material Mat(string name, Color albedo, float metallic = 0f, float smooth = 0.55f)
        {
            Material m;
            if (cache.TryGetValue(name, out m)) return m;
            m = NewLit(name, albedo, metallic, smooth);
            cache[name] = m;
            return m;
        }

        public static Material MatTex(string name, Texture2D tex, float smooth = 0.5f)
        {
            Material m;
            if (cache.TryGetValue(name, out m)) return m;
            m = NewLit(name, Color.white, 0f, smooth);
            m.mainTexture = tex;                 // _BaseMap (URP) or _MainTex (Standard)
            cache[name] = m;
            return m;
        }

        public static Material MatEmissive(string name, Color albedo, Color emission, float intensity = 1f, float smooth = 0.5f)
        {
            Material m;
            if (cache.TryGetValue(name, out m)) return m;
            m = NewLit(name, albedo, 0f, smooth);
            if (intensity > 0f) SetEmission(m, emission * intensity);
            cache[name] = m;
            return m;
        }

        /// <summary>Albedo + emission share one texture: the violet 'ink' glows, the wood only faintly.</summary>
        public static Material MatGlowTex(string name, Texture2D tex, Color emissionColor, float intensity)
        {
            Material m;
            if (cache.TryGetValue(name, out m)) return m;
            m = NewLit(name, Color.white, 0f, 0.4f);
            m.mainTexture = tex;
            SetEmission(m, emissionColor * intensity);
            m.SetTexture("_EmissionMap", tex);
            cache[name] = m;
            return m;
        }

        /// <summary>Semi-transparent emissive material for the UV beam.</summary>
        public static Material MatBeam(string name, Color color)
        {
            Material m = NewLit(name, color, 0f, 0f);
            MakeTransparent(m);
            SetEmission(m, color * 1.8f);
            return m;
        }

        /// <summary>Textured material with a tiling scale, for repeating floors and walls.</summary>
        public static Material MatTexScale(string name, Texture2D tex, Vector2 scale, float smooth = 0.5f)
        {
            Material m = MatTex(name, tex, smooth);
            m.mainTextureScale = scale;
            if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", scale);   // belt and braces on URP
            return m;
        }

        /// <summary>Tinted window glass: a faint sheen that never blocks light (no shadow pass).</summary>
        public static Material MatGlass(string name, Color tint, float alpha, float smooth = 0.85f)
        {
            Material m;
            if (cache.TryGetValue(name, out m)) return m;
            m = NewLit(name, tint, 0f, smooth);
            MakeTransparent(m);
            m.color = new Color(tint.r, tint.g, tint.b, alpha);
            cache[name] = m;
            return m;
        }

        /// <summary>Faint translucent volume for a fake light shaft (moonbeam). Alpha only, no shadow pass.</summary>
        public static Material MatShaft(string name, Color color, float alpha)
        {
            Material m;
            if (cache.TryGetValue(name, out m)) return m;
            m = NewLit(name, color, 0f, 0f);
            MakeTransparent(m);
            m.color = new Color(color.r, color.g, color.b, alpha);
            SetEmission(m, color * 1.2f);
            cache[name] = m;
            return m;
        }

        public static Material LineMat()
        {
            return RuntimeAssets.Own(new Material(Shader.Find("Sprites/Default")));
        }

        // ---------------- primitives ----------------

        /// <summary>
        /// Decorative primitives (no collider) are small details, so they also skip
        /// shadow casting/receiving and probe sampling to save GPU time on the headset.
        /// </summary>
        static void Prep(GameObject go, Material mat, bool collider)
        {
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (!collider)
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                Object.Destroy(go.GetComponent<Collider>());
            }
        }

        public static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 localSize, Material mat, bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localSize;
            Prep(go, mat, collider);
            return go;
        }

        public static GameObject Cylinder(string name, Transform parent, Vector3 localPos, Vector3 localSize, Material mat, bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localSize;
            Prep(go, mat, collider);
            // The primitive's capsule collider turns a flat disc into a ball (a cup base rested
            // on a 4 cm sphere and hovered above the table); collide with the real shape.
            CapsuleCollider capsule = go.GetComponent<CapsuleCollider>();
            if (collider && capsule != null)
            {
                Object.DestroyImmediate(capsule);
                MeshCollider shape = go.AddComponent<MeshCollider>();
                shape.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
                shape.convex = true;
            }
            return go;
        }

        public static GameObject Sphere(string name, Transform parent, Vector3 localPos, float radius, Material mat, bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * radius * 2f;
            Prep(go, mat, collider);
            return go;
        }

        public static GameObject RoundedBox(string name, Transform parent, Vector3 localPos, Vector3 localSize, Material mat, float radius = .025f, bool collider = true)
        {
            GameObject go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            radius = Mathf.Clamp(radius, .001f, Mathf.Min(localSize.x, Mathf.Min(localSize.y, localSize.z)) * .45f);
            Vector4 key = new Vector4(localSize.x, localSize.y, localSize.z, radius);
            Mesh mesh;
            if (!roundedBoxCache.TryGetValue(key, out mesh) || mesh == null)
            {
                mesh = RoundedBoxMesh(name, localSize, radius);
                roundedBoxCache[key] = mesh;
            }
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (collider) go.AddComponent<BoxCollider>().size = localSize;
            else { renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false; }
            return go;
        }

        static Mesh RoundedBoxMesh(string name, Vector3 size, float radius)
        {
            Vector3 half = size * .5f;
            Vector3 inner = half - Vector3.one * radius;
            const int segments = 4;
            Vector3[] faceNormals = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down };
            Vector3[] horizontal = { Vector3.right, Vector3.left, Vector3.back, Vector3.forward, Vector3.right, Vector3.right };
            Vector3[] vertical = { Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.back, Vector3.forward };
            List<Vector3> vertices = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<Vector4> tangents = new List<Vector4>();
            List<Vector2> uv = new List<Vector2>();
            List<int> triangles = new List<int>();
            for (int face = 0; face < 6; face++)
            {
                Vector3 n = faceNormals[face], u = horizontal[face], v = vertical[face];
                float uExtent = Mathf.Abs(Vector3.Dot(u, half));
                float vExtent = Mathf.Abs(Vector3.Dot(v, half));
                int[,] grid = new int[segments + 1, segments + 1];
                for (int y = 0; y <= segments; y++)
                    for (int x = 0; x <= segments; x++)
                    {
                        float fu = x / (float)segments, fv = y / (float)segments;
                        Vector3 point = Vector3.Scale(n, half) + u * ((fu * 2f - 1f) * uExtent) + v * ((fv * 2f - 1f) * vExtent);
                        Vector3 core = new Vector3(Mathf.Clamp(point.x, -inner.x, inner.x), Mathf.Clamp(point.y, -inner.y, inner.y), Mathf.Clamp(point.z, -inner.z, inner.z));
                        Vector3 normal = (point - core).normalized;
                        Vector3 rounded = core + normal * radius;
                        Vector3 tangent = (u - normal * Vector3.Dot(normal, u)).normalized;
                        float handedness = Vector3.Dot(Vector3.Cross(normal, tangent), v) < 0f ? -1f : 1f;
                        int index = vertices.Count;
                        vertices.Add(rounded);
                        normals.Add(normal);
                        tangents.Add(new Vector4(tangent.x, tangent.y, tangent.z, handedness));
                        uv.Add(new Vector2(Vector3.Dot(rounded, u) / (2f * uExtent) + .5f, Vector3.Dot(rounded, v) / (2f * vExtent) + .5f));
                        grid[x, y] = index;
                    }
                for (int y = 0; y < segments; y++)
                    for (int x = 0; x < segments; x++)
                    {
                        int a = grid[x, y], b = grid[x + 1, y], c = grid[x, y + 1], d = grid[x + 1, y + 1];
                        triangles.Add(a); triangles.Add(b); triangles.Add(c);
                        triangles.Add(b); triangles.Add(d); triangles.Add(c);
                    }
            }
            Mesh mesh = RuntimeAssets.Own(new Mesh { name = name + "Mesh" });
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTangents(tangents);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public static GameObject Tube(string name, Transform parent, Vector3 a, Vector3 b, float radius, Material mat, bool collider = false)
        {
            GameObject go = Cylinder(name, parent, (a + b) * .5f, new Vector3(radius * 2f, (b - a).magnitude * .5f, radius * 2f), mat, collider);
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
            return go;
        }

        static Texture2D blobTexture;

        /// <summary>
        /// Dark mirrored glass (an observation window seen from the lit side). The shader has
        /// no reflections, so a painted sheen does the job: brighter towards the ceiling light,
        /// with two soft diagonal streaks, so it reads as glass rather than a blackboard.
        /// </summary>
        public static Material MatMirrorGlass(string name, Color tint)
        {
            Material m;
            if (cache.TryGetValue(name, out m)) return m;
            const int W = 256, H = 128;
            Texture2D tex = NewTex(W, H, TextureWrapMode.Clamp);
            Color[] px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + .5f) / W, v = (y + .5f) / H;
                    float sheen = .78f + .42f * v * v;
                    // Diagonal streaks: the window is about twice as wide as it is tall.
                    float d = u * 2f + v * .9f;
                    float streak = Mathf.Exp(-Mathf.Pow((d - .95f) / .10f, 2f)) * .22f
                                 + Mathf.Exp(-Mathf.Pow((d - 1.28f) / .05f, 2f)) * .12f;
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u) * 2f, Mathf.Min(v, 1f - v)) ;
                    float vignette = .86f + .14f * Mathf.Clamp01(edge * 8f);
                    float k = (sheen + streak) * vignette;
                    px[y * W + x] = new Color(tint.r * k, tint.g * k, tint.b * k, 1f);
                }
            tex.SetPixels(px); tex.Apply();
            m = NewLit(name, Color.white, 0f, .95f);
            m.mainTexture = tex;
            cache[name] = m;
            return m;
        }

        /// <summary>
        /// Soft contact shadow: a floor quad with a radial alpha falloff. The interior shader
        /// has no shadow maps, so these blobs are what visually plant furniture and people
        /// on the floor. Cheap enough for the headset (one shared texture and material).
        /// </summary>
        public static GameObject ShadowBlob(string name, Transform parent, Vector3 localPos, Vector2 size, float strength = .55f)
        {
            if (blobTexture == null)
            {
                const int N = 64;
                blobTexture = NewTex(N, N, TextureWrapMode.Clamp);
                Color[] px = new Color[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float dx = (x + .5f) / N * 2f - 1f, dy = (y + .5f) / N * 2f - 1f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - d);
                        px[y * N + x] = new Color(0f, 0f, 0f, a * a * (3f - 2f * a));
                    }
                blobTexture.SetPixels(px); blobTexture.Apply();
            }
            string key = "ContactShadow" + Mathf.RoundToInt(strength * 100f);
            Material m;
            if (!cache.TryGetValue(key, out m))
            {
                m = NewLit(key, Color.black, 0f, 0f);
                MakeTransparent(m);
                m.mainTexture = blobTexture;
                m.color = new Color(0f, 0f, 0f, strength);
                m.renderQueue = (int)RenderQueue.Transparent - 50;
                cache[key] = m;
            }
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos + Vector3.up * .004f;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            Prep(go, m, false);
            return go;
        }

        public static Rigidbody Rb(GameObject go, float mass, float drag = 0.15f)
        {
            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
#if UNITY_6000_0_OR_NEWER
            rb.linearDamping = drag;
            rb.angularDamping = 1.6f;
#else
            rb.drag = drag;
            rb.angularDrag = 1.6f;
#endif
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            return rb;
        }

        /// <summary>Small glowing sphere that marks where the interaction ray lands.</summary>
        public static Transform Dot(Transform parent)
        {
            GameObject go = Sphere("RayDot", null, Vector3.zero, 0.006f,
                MatEmissive("DotGlow", new Color(0.05f, 0.05f, 0.05f), new Color(0.55f, 0.75f, 1f), 1.3f), false);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            return go.transform;
        }

        /// <summary>A simple dark wand standing in for the controller on each anchor.</summary>
        // ---------------- painted textures ----------------

        /// <summary>"Storm at Dawn": gradient sky, a pale moon, three raven silhouettes.</summary>
        public static Texture2D RavenTexture()
        {
            const int W = 256, H = 256;
            Texture2D tex = NewTex(W, H);
            Color[] px = new Color[W * H];

            for (int y = 0; y < H; y++)
            {
                float v = y / (float)H;
                Color sky = Color.Lerp(new Color(0.13f, 0.17f, 0.24f), new Color(0.04f, 0.055f, 0.09f), v);
                for (int x = 0; x < W; x++)
                {
                    Color c = sky;

                    // moon with a soft halo
                    float dxm = x - 200f, dym = y - 195f;
                    float dm = Mathf.Sqrt(dxm * dxm + dym * dym);
                    if (dm < 15f) c = new Color(0.85f, 0.86f, 0.8f);
                    else if (dm < 20f) c = Color.Lerp(c, new Color(0.6f, 0.62f, 0.6f), 1f - (dm - 15f) / 5f);

                    if (RavenShape(x, y, 86f, 118f) || RavenShape(x, y, 126f, 152f) || RavenShape(x, y, 168f, 108f))
                        c = new Color(0.02f, 0.025f, 0.04f);

                    px[y * W + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        static bool RavenShape(float x, float y, float cx, float cy)
        {
            float dx = x - cx, dy = y - cy;
            if ((dx * dx) / 60f + (dy * dy) / 20f < 1f) return true;                 // body
            if ((dx + 8f) * (dx + 8f) + (dy - 4f) * (dy - 4f) < 13f) return true;    // head
            if (Mathf.Abs(dy - 6.5f) < 1.3f && dx > -13.5f && dx < -7f) return true; // beak
            if (Mathf.Abs(dy - 0.55f * dx) < 2.2f && dx > -2f && dx < 17f) return true; // upper wing
            if (Mathf.Abs(dy + 0.35f * dx) < 2.0f && dx > -2f && dx < 15f) return true; // lower wing
            return false;
        }

        /// <summary>Desk wood grain with a big violet "7" that only glows once revealed by UV.</summary>
        public static Texture2D InkTexture()
        {
            const int W = 128, H = 128;
            Texture2D tex = NewTex(W, H);
            Color wood = new Color(0.34f, 0.24f, 0.15f);
            Color ink = new Color(0.6f, 0.38f, 1f);
            Color[] px = new Color[W * H];

            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    Color c = wood * (0.93f + 0.07f * Mathf.Sin(x * 0.35f) * Mathf.Cos(y * 0.13f));
                    if (DigitSeven(x, y)) c = ink;
                    px[y * W + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        static bool DigitSeven(int x, int y)
        {
            if (y > 92 && y < 106 && x > 28 && x < 98) return true; // top bar
            float t = (100f - y) / 82f;                             // diagonal stroke
            float cx = 98f - t * 58f;
            if (y > 16 && y < 102 && Mathf.Abs(x - cx) < 7.5f) return true;
            return false;
        }

        /// <summary>
        /// Repeatable dark-oak plank floor: 8 rows of staggered boards per tile with
        /// joints, per-board tone variation, directional grain, and a matching height
        /// field so the grooves catch light (normal map).
        /// </summary>
        public static void PlankMaps(out Texture2D albedo, out Texture2D normal, float bump = 1.4f)
        {
            const int W = 512, H = 512;
            int rowH = H / 8, segW = W / 4, k = Mathf.Max(1, W / 256);
            Color plank = new Color(0.30f, 0.20f, 0.12f);
            Color seam = new Color(0.15f, 0.095f, 0.055f);
            Color[] px = new Color[W * H];
            float[,] h = new float[H, W];

            for (int y = 0; y < H; y++)
            {
                int row = y / rowH;
                int off = (row * 96 * k) % W;      // stagger the joints row by row
                int yy = y - row * rowH;
                for (int x = 0; x < W; x++)
                {
                    int xx = (x + off) % W;
                    int seg = xx / segW;

                    Color c = plank * (0.88f + 0.18f * Hash01(row * 7 + seg * 13));
                    c *= 0.96f + 0.05f * Mathf.Sin(xx * 0.25f * (256f / W) + Hash01(row * 3 + seg) * 40f + yy * 0.6f * (256f / W));
                    bool isSeam = (yy < k || yy > rowH - 2 * k || xx % segW < 2 * k);
                    if (isSeam) c = seam;
                    px[y * W + x] = c;

                    // height: ramp down into the grooves, plus grain and board unevenness
                    float edge = 3f * k;
                    float d = Mathf.Min(Mathf.Min(xx % segW, segW - xx % segW), Mathf.Min(yy, rowH - yy));
                    float hh = d < edge ? 0.35f + 0.65f * (d / edge) : 1f;
                    hh += 0.05f * Mathf.Sin(xx * (0.35f * 256f / W) + yy * (0.9f * 256f / W) + Hash01(row * 3 + seg) * 6.28f);
                    hh += 0.05f * (Hash01(row * 7 + seg * 13) - 0.5f);
                    h[y, x] = hh;
                }
            }
            albedo = NewTex(W, H, TextureWrapMode.Repeat);
            albedo.SetPixels(px);
            albedo.Apply();
            normal = NormalMapFrom(h, W, H, bump, TextureWrapMode.Repeat);
        }

        /// <summary>
        /// Repeatable painted plaster in the original wall tone: soft mottling for colour
        /// and a fine orange-peel noise for the bump, so wall light stops looking flat.
        /// </summary>
        public static void PlasterMaps(out Texture2D albedo, out Texture2D normal, float bump = 0.5f, Color? tint = null)
        {
            const int W = 256, H = 256;
            Color wall = tint ?? new Color(0.30f, 0.28f, 0.26f);
            Color[] px = new Color[W * H];
            float[,] h = new float[H, W];

            for (int y = 0; y < H; y++)
            {
                float v = TAU2 * y / H;
                for (int x = 0; x < W; x++)
                {
                    float u = TAU2 * x / W;
                    float broad = .5f * (Mathf.Sin(3f * u + 2f * v + .7f) + Mathf.Cos(2f * u - 5f * v + 1.9f));
                    float middle = Mathf.Sin(11f * u + 7f * v + 1.1f) * Mathf.Cos(5f * u - 9f * v + .4f);
                    float peel = Mathf.Sin(29f * u + 17f * v) * Mathf.Cos(23f * u - 31f * v + 1.7f);
                    px[y * W + x] = wall * (1f + broad * .016f + middle * .005f + peel * .002f);
                    h[y, x] = .5f + middle * .055f + peel * .025f;
                }
            }
            albedo = NewTex(W, H, TextureWrapMode.Repeat);
            albedo.SetPixels(px);
            albedo.Apply();
            normal = NormalMapFrom(h, W, H, bump, TextureWrapMode.Repeat);
        }

        public static void TileMaps(out Texture2D albedo, out Texture2D normal, Color? tint = null, Color? grout = null)
        {
            Color face = tint ?? new Color(.43f, .46f, .46f);
            Color joint = grout ?? new Color(.28f, .31f, .32f);
            const int W = 512, H = 512, Tiles = 4;
            int tile = W / Tiles;
            Color[] px = new Color[W * H];
            float[,] h = new float[H, W];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int tx = x / tile, ty = y / tile;
                    int dx = x % tile, dy = y % tile;
                    int edge = Mathf.Min(Mathf.Min(dx, tile - 1 - dx), Mathf.Min(dy, tile - 1 - dy));
                    float variation = .975f + .05f * Hash01(tx * 17 + ty * 41);
                    float u = TAU2 * x / W, v = TAU2 * y / H;
                    float grain = Mathf.Sin(17f * u + 11f * v + tx) * Mathf.Cos(13f * v - 5f * u + ty) * .008f;
                    Color c = face * (variation + grain);
                    if (edge < 2) c = joint;
                    else if (edge < 4) c *= .90f + edge * .025f;
                    px[y * W + x] = c;
                    h[y, x] = edge < 2 ? .25f : edge < 4 ? .55f : .92f + grain;
                }
            albedo = NewTex(W, H, TextureWrapMode.Repeat);
            albedo.SetPixels(px); albedo.Apply();
            normal = NormalMapFrom(h, W, H, .8f, TextureWrapMode.Repeat);
        }

        public static void FurnitureWoodMaps(out Texture2D albedo, out Texture2D normal, Color? tint = null)
        {
            Color wood = tint ?? new Color(.30f, .235f, .17f);
            const int W = 256, H = 256;
            Color[] px = new Color[W * H];
            float[,] h = new float[H, W];
            for (int y = 0; y < H; y++)
            {
                float v = TAU2 * y / H;
                for (int x = 0; x < W; x++)
                {
                    float u = TAU2 * x / W;
                    float warp = v + .11f * Mathf.Sin(2f * u) + .035f * Mathf.Sin(5f * u + 2f * v);
                    float broad = Mathf.Sin(3f * warp + .3f * Mathf.Sin(2f * u));
                    float grain = Mathf.Sin(7f * warp + .35f * Mathf.Sin(3f * warp + u));
                    float fine = Mathf.Sin(31f * warp + .2f * Mathf.Sin(4f * u));
                    px[y * W + x] = wood * (1f + broad * .018f + grain * .032f + fine * .006f);
                    h[y, x] = .5f + broad * .018f + grain * .035f + fine * .006f;
                }
            }
            albedo = NewTex(W, H, TextureWrapMode.Repeat);
            albedo.SetPixels(px); albedo.Apply();
            normal = NormalMapFrom(h, W, H, .35f, TextureWrapMode.Repeat);
        }

        public static void FabricMaps(out Texture2D albedo, out Texture2D normal, Color tint)
        {
            const int W = 128, H = 128;
            Color[] px = new Color[W * H];
            float[,] h = new float[H, W];
            for (int y = 0; y < H; y++)
            {
                float v = TAU2 * y / H;
                for (int x = 0; x < W; x++)
                {
                    float u = TAU2 * x / W;
                    float warp = Mathf.Sin(24f * u), weft = Mathf.Sin(24f * v);
                    float interlace = Mathf.Sin(12f * u) * Mathf.Sin(12f * v);
                    float slub = Mathf.Sin(3f * u + 5f * v) * Mathf.Sin(7f * u - 2f * v);
                    px[y * W + x] = tint * (1f + (warp + weft) * .009f + interlace * .007f + slub * .004f);
                    h[y, x] = .5f + (warp + weft) * .035f + interlace * .025f;
                }
            }
            albedo = NewTex(W, H, TextureWrapMode.Repeat);
            albedo.SetPixels(px); albedo.Apply();
            normal = NormalMapFrom(h, W, H, .35f, TextureWrapMode.Repeat);
        }

        /// <summary>A worn oriental rug: guard bands, gold accent, a diamond medallion, field motifs.</summary>
        public static void RugMaps(out Texture2D albedo, out Texture2D normal, float bump = 0.5f)
        {
            const int W = 512, H = 512;   // maps 1:1 onto the 3.4 x 2.6 rug
            float s = W / 256f;           // keeps the border proportions at any size
            int cell = Mathf.RoundToInt(48 * s);
            Color field = new Color(0.25f, 0.14f, 0.16f);   // the room's original rug colour
            Color deep = new Color(0.17f, 0.08f, 0.10f);
            Color gold = new Color(0.45f, 0.32f, 0.16f);
            Color cream = new Color(0.55f, 0.46f, 0.34f);
            Color[] px = new Color[W * H];
            float[,] h = new float[H, W];

            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    int b = Mathf.Min(Mathf.Min(x, W - 1 - x), Mathf.Min(y, H - 1 - y));
                    float bf = b / s;
                    Color c = field;
                    if (bf < 6) c = deep;                 // outer guard band
                    else if (bf < 12) c = gold;
                    else if (bf < 16) c = deep;
                    else if (bf < 22) c = cream;
                    else if (bf < 26) c = deep;

                    float mx = (x - W * 0.5f) / (W * 0.30f);
                    float my = (y - H * 0.5f) / (H * 0.34f);
                    float d = Mathf.Abs(mx) + Mathf.Abs(my);
                    if (d < 1f) c = deep;                // central medallion
                    else if (d < 1.14f) c = gold;
                    else if (bf > 30)                    // small motifs in the field
                    {
                        float qx = Mathf.Abs((x % cell) - cell * 0.5f) / (10f * s);
                        float qy = Mathf.Abs((y % cell) - cell * 0.5f) / (10f * s);
                        if (qx + qy < 1f) c = Color.Lerp(field, gold, 0.5f);
                    }
                    c *= 0.94f + 0.06f * Hash01(x * 3 + y * 7);   // weave grain
                    px[y * W + x] = c;

                    // pile: crosshatch threads + noise, so the rug reads as fabric up close
                    float th = 0.5f * Mathf.Sin(TAU2 * x / (4f * s)) + 0.5f * Mathf.Sin(TAU2 * y / (4f * s));
                    h[y, x] = th * 0.4f + Hash01(x * 3 + y * 7) * 0.6f;
                }
            }
            albedo = NewTex(W, H);
            albedo.SetPixels(px);
            albedo.Apply();
            normal = NormalMapFrom(h, W, H, bump, TextureWrapMode.Clamp);
        }

        /// <summary>Soot-stained firebox brick: rows with mortar recessed (colour + bump).</summary>
        public static void BrickMaps(out Texture2D albedo, out Texture2D normal, float bump = 1.6f)
        {
            const int W = 256, H = 256;
            int segW = W / 4, rowH = H / 8;
            Color[] px = new Color[W * H];
            float[,] h = new float[H, W];

            for (int y = 0; y < H; y++)
            {
                int row = y / rowH;
                int off = (row % 2) * (segW / 2);       // running bond
                int yy = y - row * rowH;
                for (int x = 0; x < W; x++)
                {
                    int xx = (x + off) % W;
                    int brickIdx = row * 7 + (xx / segW) * 13;
                    float d = Mathf.Min(Mathf.Min(xx % segW, segW - xx % segW), Mathf.Min(yy, rowH - yy));
                    bool mortar = d < 3f;

                    Color c = mortar
                        ? new Color(0.11f, 0.10f, 0.09f) * (0.9f + 0.2f * Hash01(x * 5 + y * 11))
                        : new Color(0.19f, 0.12f, 0.09f) * (0.85f + 0.3f * Hash01(brickIdx));
                    c *= 1.05f - 0.55f * (y / (float)H);          // soot gathers at the top
                    px[y * W + x] = c;

                    h[y, x] = mortar ? 0.3f : 0.92f + 0.08f * Hash01(brickIdx + 1);
                    if (!mortar) h[y, x] += 0.06f * (Hash01(x * 3 + y * 11) - 0.5f);
                }
            }
            albedo = NewTex(W, H);
            albedo.SetPixels(px);
            albedo.Apply();
            normal = NormalMapFrom(h, W, H, bump, TextureWrapMode.Clamp);
        }

        /// <summary>Night storm sky seen through the window: layered clouds, stars, horizon glow.</summary>
        public static Texture2D StormSkyTexture()
        {
            const int W = 512, H = 512;
            Texture2D tex = NewTex(W, H);
            Color[] px = new Color[W * H];

            for (int y = 0; y < H; y++)
            {
                float v = y / (float)H;
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)W;
                    // Perlin is fine here: the sky never tiles
                    float n = Mathf.PerlinNoise(u * 5f, v * 7f) * 0.55f
                            + Mathf.PerlinNoise(u * 13f + 4.7f, v * 17f + 9.1f) * 0.30f
                            + Mathf.PerlinNoise(u * 31f + 2.3f, v * 37f + 5.5f) * 0.15f;
                    float cloud = Mathf.Clamp01((n - 0.34f) * 3.2f);   // 0 = gap, 1 = thick

                    Color c = Color.Lerp(new Color(0.012f, 0.018f, 0.038f), new Color(0.10f, 0.115f, 0.16f), cloud);

                    if (cloud < 0.35f)   // stars only in the gaps, 2x2 so mips keep them
                    {
                        int sx = x >> 1, sy = y >> 1;
                        if (Hash01(sx * 7919 + sy * 104729) > 0.9975f)
                            c = new Color(0.9f, 0.92f, 1f);
                    }

                    float glow = Mathf.Clamp01(1f - v * 4.5f);   // city light on the horizon
                    c += new Color(0.14f, 0.09f, 0.05f) * glow * (0.4f + 0.6f * (1f - cloud));
                    px[y * W + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        /// <summary>Framed wall print: still harbour water, a jetty with posts, a pale moon.</summary>
        public static Texture2D PrintTexture()
        {
            const int W = 256, H = 256;
            Texture2D tex = NewTex(W, H);
            Color[] px = new Color[W * H];
            float horizon = H * 0.58f;

            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    Color c;
                    if (y > horizon)
                    {
                        float t = (y - horizon) / (H - horizon);
                        c = Color.Lerp(new Color(0.16f, 0.19f, 0.24f), new Color(0.07f, 0.09f, 0.13f), t);
                        if (Mathf.Sin(y * 1.7f + Mathf.Sin(x * 0.08f) * 2f) > 0.93f)
                            c = Color.Lerp(c, new Color(0.30f, 0.34f, 0.40f), 0.5f);   // ripples
                    }
                    else
                    {
                        float t = y / horizon;
                        c = Color.Lerp(new Color(0.32f, 0.30f, 0.34f), new Color(0.14f, 0.16f, 0.24f), t);
                    }

                    if (y > horizon - 6f && y < horizon + 2f && x > 40 && x < 190)
                        c = new Color(0.05f, 0.05f, 0.07f);                       // jetty deck
                    for (int p = 0; p < 4; p++)
                    {
                        float postX = 60 + p * 38;
                        if (x > postX && x < postX + 5 && y > horizon - 26 && y < horizon + 14)
                            c = new Color(0.05f, 0.05f, 0.07f);                   // mooring posts
                    }

                    float dxm = x - 208f, dym = y - 46f;
                    if (dxm * dxm + dym * dym < 190f) c = new Color(0.78f, 0.78f, 0.72f);   // moon

                    px[y * W + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        const float TAU2 = Mathf.PI * 2f;

        /// <summary>
        /// Builds a tangent-space normal map from a height field. RGB carries the normal
        /// (mobile/GLES path) while alpha stays 1 so URP's RGorAG desktop path - which
        /// computes x = red * alpha - recovers the same value. Editor and headset thus
        /// light the surface identically.
        /// </summary>
        static Texture2D NormalMapFrom(float[,] h, int w, int ht, float strength, TextureWrapMode wrap)
        {
            Texture2D tex = new Texture2D(w, ht, TextureFormat.RGBA32, true, true);
            RuntimeAssets.Own(tex);
            tex.wrapMode = wrap; tex.filterMode = FilterMode.Trilinear; tex.anisoLevel = 2;
            Color[] px = new Color[w * ht];
            for (int y = 0; y < ht; y++)
            {
                int yd = (y - 1 + ht) % ht, yu = (y + 1) % ht;
                for (int x = 0; x < w; x++)
                {
                    int xl = (x - 1 + w) % w, xr = (x + 1) % w;
                    float dx = (h[y, xr] - h[y, xl]) * strength;
                    float dy = (h[yu, x] - h[yd, x]) * strength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    px[y * w + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        /// <summary>Attaches a tangent-space normal map to any built material.</summary>
        public static void SetBump(Material m, Texture2D normal, float scale = 1f)
        {
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", scale);
            m.EnableKeyword("_NORMALMAP");
        }

        /// <summary>Deterministic 0..1 hash used for per-pixel/per-plank variation.</summary>
        static float Hash01(int i)
        {
            unchecked
            {
                uint h = (uint)i;
                h ^= h >> 16; h *= 0x7feb352du;
                h ^= h >> 15; h *= 0x846ca68bu;
                h ^= h >> 16;
                return (h & 0xFFFFFFu) / 16777216f;
            }
        }

        static Texture2D NewTex(int w, int h, TextureWrapMode wrap = TextureWrapMode.Clamp)
        {
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, true); // mipmaps: less shimmer in VR
            RuntimeAssets.Own(t);
            t.wrapMode = wrap;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 8;   // sharper at grazing angles: counters softness on Quest
            return t;
        }
    }

    /// <summary>
    /// Rigidbody velocity API renamed in Unity 6 (velocity -> linearVelocity).
    /// These helpers compile on both.
    /// </summary>
    public static class RigidbodyCompat
    {
        public static void SetLinearVelocity(this Rigidbody rb, Vector3 v)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = v;
#else
            rb.velocity = v;
#endif
        }
    }
}
