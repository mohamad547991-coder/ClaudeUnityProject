// ============================================================
// VRHands.cs
// HandVisual - the player's own hands. One skinned, articulated hand per
// side (palm, four fingers and a thumb with three joints each, nails, and
// the cuff of the uniform sleeve), generated in code like the rest of the
// scene so there is no imported model to break.
//
// The hand is drawn around the OpenXR grip pose, so the same model serves
// both input sources:
//  - controllers: the fingers wrap the handle; the index follows the
//    analog trigger, the other three follow the grip, the thumb lifts or
//    presses with the face buttons;
//  - tracked bare hands (XR_EXT_hand_interaction, no controllers): an open
//    relaxed hand that pinches with the pinch strength and closes into a
//    fist with the grasp strength.
// The hand hides while its side is not tracked (controller put down, hand
// out of view).
//
// Grip space (Unity axes): +Z where straight fingers point, +Y toward the
// thumb, palm facing -X on the right hand and +X on the left.
// ============================================================
using System.Collections.Generic;
using UnityEngine;

namespace CuratorStudy
{
    [DefaultExecutionOrder(60)]
    public sealed class HandVisual : MonoBehaviour
    {
        static readonly HandVisual[] instances = new HandVisual[2];

        /// <summary>The hand drawn for this input side, if any.</summary>
        public static HandVisual For(ControllerInput input)
        {
            foreach (HandVisual hand in instances) if (hand != null && hand.input == input) return hand;
            return null;
        }

        /// <summary>Follows the grip pose; UI that belongs on the hand can be parented here.</summary>
        public Transform Root => transform;
        public bool Visible => body != null && body.enabled;

        // Joint order: index, middle, ring, little (3 joints each), then the thumb.
        const int Joints = 15;
        ControllerInput input;
        Transform anchor;
        SkinnedMeshRenderer body;
        readonly Transform[] joints = new Transform[Joints];
        readonly Vector3[] flexAxis = new Vector3[Joints];
        readonly float[] curl = new float[Joints];
        float untrackedFor;
        Material[] ownedMaterials;
        Texture2D[] ownedNormalMaps;

        // Joint angles in degrees: MCP, PIP, DIP for index..little.
        static readonly float[] Open = { 5, 8, 5, 8, 11, 7, 10, 14, 8, 13, 17, 10 };
        static readonly float[] Fist = { 70, 96, 58, 78, 100, 62, 80, 102, 62, 82, 102, 60 };
        static readonly float[] Handle = { 22, 24, 12, 42, 54, 28, 46, 58, 30, 50, 60, 30 };   // wrapped round a controller
        static readonly float[] IndexTrigger = { 50, 66, 44 };
        static readonly float[] IndexPinch = { 34, 44, 30 };
        // Thumb: CMC, MCP, IP.
        static readonly float[] ThumbOpen = { 2, 5, 4 };
        static readonly float[] ThumbFist = { 24, 40, 38 };
        static readonly float[] ThumbRest = { 16, 20, 12 };
        static readonly float[] ThumbPress = { 24, 30, 22 };
        static readonly float[] ThumbPinch = { 26, 22, 18 };

        public static HandVisual Create(PlayerRig rig, ControllerInput input, bool left)
        {
            GameObject go = new GameObject(left ? "LeftHandVisual" : "RightHandVisual");
            go.transform.SetParent(rig.transform, false);
            HandVisual hand = go.AddComponent<HandVisual>();
            hand.input = input;
            hand.anchor = input.transform;
            hand.Construct(left);
            instances[left ? 0 : 1] = hand;
            return hand;
        }

        void Construct(bool left)
        {
            float sx = left ? -1f : 1f;
            Vector3 M(Vector3 v) => new Vector3(v.x * sx, v.y, v.z);

            Transform wrist = new GameObject("Wrist").transform;
            wrist.SetParent(transform, false);
            // The grip pose sits inside the closed fist, about 3 cm in front of the palm.
            wrist.localPosition = M(new Vector3(.031f, .002f, -.076f));

            HandMeshBuilder mb = new HandMeshBuilder();
            Vector3 palmar = M(Vector3.left);

            // ---- fingers ----
            Vector3[] knuckle =
            {
                new Vector3(.002f, .029f, .092f), new Vector3(.003f, .009f, .097f),
                new Vector3(.002f, -.010f, .093f), new Vector3(.000f, -.027f, .085f)
            };
            Vector3[] direction =
            {
                new Vector3(0f, .07f, 1f), new Vector3(0f, .0f, 1f), new Vector3(0f, -.05f, 1f), new Vector3(0f, -.12f, 1f)
            };
            float[,] length = { { .041f, .025f, .020f }, { .045f, .028f, .021f }, { .042f, .027f, .020f }, { .033f, .020f, .018f } };
            float[,] radius = { { .0098f, .0090f, .0080f, .0072f }, { .0102f, .0094f, .0083f, .0074f },
                                { .0096f, .0088f, .0078f, .0070f }, { .0085f, .0078f, .0070f, .0062f } };
            for (int f = 0; f < 4; f++)
            {
                Vector3 dir = M(direction[f]).normalized;
                Vector3 dorsal = -palmar;
                AddDigit(mb, wrist, f * 3, M(knuckle[f]), dir, dorsal,
                         new[] { length[f, 0], length[f, 1], length[f, 2] },
                         new[] { radius[f, 0], radius[f, 1], radius[f, 2], radius[f, 3] }, -.012f);
            }

            // ---- thumb: from the base of the palm, forward, up and across ----
            Vector3 thumbDir = M(new Vector3(-.32f, .38f, .87f)).normalized;
            Vector3 thumbBend = Vector3.ProjectOnPlane(M(new Vector3(-.45f, -.85f, 0f)), thumbDir).normalized;
            AddDigit(mb, wrist, 12, M(new Vector3(-.006f, .019f, .020f)), thumbDir, -thumbBend,
                     new[] { .040f, .031f, .026f }, new[] { .0130f, .0108f, .0098f, .0088f }, -.010f);

            AddPalm(mb, sx);
            AddForearm(mb, sx);

            // ---- skinned mesh ----
            Transform[] skinBones = new Transform[Joints + 1];
            skinBones[0] = wrist;
            for (int i = 0; i < Joints; i++) skinBones[i + 1] = joints[i];
            Matrix4x4[] bindposes = new Matrix4x4[skinBones.Length];
            for (int i = 0; i < skinBones.Length; i++) bindposes[i] = skinBones[i].worldToLocalMatrix * wrist.localToWorldMatrix;

            Mesh mesh = mb.ToMesh(left ? "LeftHandMesh" : "RightHandMesh");
            mesh.bindposes = bindposes;

            body = wrist.gameObject.AddComponent<SkinnedMeshRenderer>();
            body.sharedMesh = mesh;
            body.bones = skinBones;
            body.rootBone = wrist;
            body.quality = SkinQuality.Bone2;
            body.updateWhenOffscreen = false;
            body.localBounds = new Bounds(new Vector3(0f, 0f, -.03f), new Vector3(.26f, .26f, .52f));
            body.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            body.receiveShadows = false;
            ownedMaterials = new[]
            {
                new Material(Build.Mat("PlayerHandSkin", new Color(.74f, .55f, .43f), 0f, .30f)),
                new Material(Build.Mat("PlayerHandNail", new Color(.86f, .71f, .66f), 0f, .48f)),
                new Material(Build.Mat("PoliceShirt", new Color(.10f, .15f, .25f), 0f, .24f))
            };
            ownedMaterials[0].name = left ? "LeftPlayerHandSkin" : "RightPlayerHandSkin";
            ownedMaterials[1].name = left ? "LeftPlayerHandNail" : "RightPlayerHandNail";
            ownedMaterials[2].name = left ? "LeftPlayerHandSleeve" : "RightPlayerHandSleeve";
            ownedNormalMaps = new[]
            {
                CreateSurfaceNormal(left ? "LeftHandSkinNormal" : "RightHandSkinNormal", false),
                CreateSurfaceNormal(left ? "LeftHandClothNormal" : "RightHandClothNormal", true)
            };
            // Keep the surface detail faint and fine: strong, coarse maps read as ridged plastic.
            // Nails stay smooth.
            Build.SetBump(ownedMaterials[0], ownedNormalMaps[0], .07f);
            Build.SetBump(ownedMaterials[2], ownedNormalMaps[1], .14f);
            ownedMaterials[0].mainTextureScale = new Vector2(6f, 9f);
            ownedMaterials[2].mainTextureScale = new Vector2(12f, 18f);
            body.sharedMaterials = ownedMaterials;
            for (int i = 0; i < Joints; i++) curl[i] = i < 12 ? Open[i] : ThumbOpen[i - 12];
        }

        static Texture2D CreateSurfaceNormal(string name, bool cloth)
        {
            const int Size = 64;
            Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 2
            };
            Color[] pixels = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float u = x * Mathf.PI * 2f / Size;
                    float v = y * Mathf.PI * 2f / Size;
                    float dx, dy;
                    if (cloth)
                    {
                        dx = .26f * Mathf.Cos(u * 8f) + .06f * Mathf.Cos(u * 16f + v * 2f);
                        dy = .26f * Mathf.Cos(v * 8f) + .06f * Mathf.Cos(v * 16f - u * 2f);
                    }
                    else
                    {
                        dx = .10f * Mathf.Cos(u * 5f + Mathf.Sin(v * 3f)) + .04f * Mathf.Cos(u * 11f - v * 7f);
                        dy = .10f * Mathf.Cos(v * 6f + Mathf.Sin(u * 2f)) + .04f * Mathf.Cos(v * 13f + u * 5f);
                    }
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    pixels[y * Size + x] = new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f, 1f);
                }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        // One finger or the thumb: three joints, a tapered tube with knuckle bumps, a rounded
        // tip and a nail. Bends happen in the plane of its direction and its palm side.
        void AddDigit(HandMeshBuilder mb, Transform wrist, int first, Vector3 basePos, Vector3 dir, Vector3 dorsal,
                      float[] len, float[] rad, float startInside)
        {
            Vector3 palmSide = -dorsal;
            Vector3 axis = Vector3.Cross(dir, palmSide).normalized;   // AngleAxis(+a, axis) curls toward the palm
            Transform parent = wrist;
            Vector3 local = basePos;
            for (int j = 0; j < 3; j++)
            {
                Transform joint = new GameObject("Joint" + (first + j)).transform;
                joint.SetParent(parent, false);
                joint.localPosition = local;
                joints[first + j] = joint;
                flexAxis[first + j] = axis;
                parent = joint;
                local = dir * len[j];
            }

            int b0 = first + 1, b1 = first + 2, b2 = first + 3;     // skin bone indices (0 = wrist)
            float j1 = len[0], j2 = len[0] + len[1], total = len[0] + len[1] + len[2];
            float tipR = rad[3];
            float capStart = total - tipR;
            float Radius(float s)
            {
                if (s <= 0f) return rad[0] * 1.02f;
                if (s < j1) return Mathf.Lerp(rad[0], rad[1], Mathf.SmoothStep(0f, 1f, s / j1));
                if (s < j2) return Mathf.Lerp(rad[1], rad[2], Mathf.SmoothStep(0f, 1f, (s - j1) / len[1]));
                return Mathf.Lerp(rad[2], rad[3], Mathf.SmoothStep(0f, 1f, (s - j2) / Mathf.Max(.001f, capStart - j2)));
            }
            void Weights(float s, float r, out int a, out int b, out float t)
            {
                int[] chain = { 0, b0, b1, b2 };
                float[] at = { 0f, j1, j2 };
                int seg = s < 0f ? 0 : s < j1 ? 1 : s < j2 ? 2 : 3;
                a = chain[seg]; b = a; t = 0f;
                float h = r * .8f;
                for (int k = 0; k < 3; k++)
                    if (Mathf.Abs(s - at[k]) < h)
                    {
                        a = chain[k]; b = chain[k + 1];
                        t = Mathf.SmoothStep(0f, 1f, (s - at[k] + h) / (2f * h));
                        return;
                    }
            }
            Vector3 side = Vector3.Cross(dir, dorsal).normalized;
            const int N = 16;
            float UvV(float s) => Mathf.Clamp01((s - startInside) / (capStart + tipR - startInside));
            Vector3 Surface(float s, float r, float phi, float shrink)
            {
                float c = Mathf.Cos(phi), sn = Mathf.Sin(phi);
                float bump = 1f + Mathf.Max(0f, c) * (.07f * Mathf.Exp(-Mathf.Pow((s - j1) / .005f, 2f)) +
                                                     .05f * Mathf.Exp(-Mathf.Pow((s - j2) / .004f, 2f)));
                float rd = r * (1f - .05f * (c + 1f)) * bump * shrink;      // flatter back, fuller pad
                float rs = r * 1.04f * shrink;
                return basePos + dir * s + dorsal * (c * rd) + side * (sn * rs);
            }

            // Tube rings carry a duplicated UV seam; identical positions share smoothed normals.
            List<float> stations = new List<float>();
            for (float s = startInside; s < capStart - .0005f; s += .0035f) stations.Add(s);
            stations.Add(capStart);
            List<int> rings = new List<int>();
            foreach (float s in stations)
            {
                float r = Radius(s);
                Weights(s, r, out int a, out int b, out float t);
                rings.Add(mb.Count);
                for (int k = 0; k <= N; k++)
                {
                    float phi = k == N ? 0f : k * Mathf.PI * 2f / N;
                    mb.Add(Surface(s, r, phi, 1f), basePos + dir * s, a, b, t, 0, new Vector2(k / (float)N, UvV(s)));
                }
            }
            // rounded, slightly flattened fingertip
            for (int step = 1; step <= 3; step++)
            {
                float ang = step / 4f * Mathf.PI * .5f;
                float s = capStart + tipR * Mathf.Sin(ang) * .95f;
                rings.Add(mb.Count);
                for (int k = 0; k <= N; k++)
                {
                    float phi = k == N ? 0f : k * Mathf.PI * 2f / N;
                    Vector3 p = Surface(s, tipR, phi, Mathf.Cos(ang));
                    mb.Add(p, basePos + dir * (capStart - tipR), b2, b2, 0f, 0, new Vector2(k / (float)N, UvV(s)));
                }
            }
            int apex = mb.Add(basePos + dir * (capStart + tipR * .93f), basePos + dir * (capStart - tipR), b2, b2, 0f,
                0, new Vector2(.5f, 1f));
            for (int r = 0; r + 1 < rings.Count; r++)
                for (int k = 0; k < N; k++)
                {
                    int a = rings[r] + k, b = a + 1, c = rings[r + 1] + k, d = c + 1;
                    mb.Tri(0, a, b, d); mb.Tri(0, a, d, c);
                }
            int last = rings[rings.Count - 1];
            for (int k = 0; k < N; k++) mb.Tri(0, last + k, last + k + 1, apex);

            // nail: a thin curved plate on the back of the last segment, running onto the tip
            const int NS = 5, NP = 5;
            int nail = mb.Count;
            for (int i = 0; i < NS; i++)
            {
                float u = i / (NS - 1f);
                float s = Mathf.Lerp(j2 + len[2] * .34f, capStart + tipR * .50f, u);
                float shrink = s > capStart ? Mathf.Cos(Mathf.Asin(Mathf.Clamp01((s - capStart) / tipR))) : 1f;
                float r = (s > capStart ? tipR : Radius(s));
                for (int k = 0; k < NP; k++)
                {
                    float phi = Mathf.Lerp(-.72f, .72f, k / (NP - 1f));
                    Vector3 center = basePos + dir * Mathf.Min(s, capStart);
                    Vector3 p = Surface(s, r, phi, shrink);
                    p += (p - center).normalized * .00035f;
                    mb.Add(p, center, b2, b2, 0f, 1, new Vector2(k / (NP - 1f), u));
                }
            }
            for (int i = 0; i + 1 < NS; i++)
                for (int k = 0; k + 1 < NP; k++)
                {
                    int a = nail + i * NP + k, b = a + 1, c = a + NP, d = c + 1;
                    mb.Tri(1, a, b, d); mb.Tri(1, a, d, c);
                }
        }

        // Palm: a rounded slab, narrower at the wrist, fuller on the palm side, its far edge
        // following the arc of the knuckles.
        static void AddPalm(HandMeshBuilder mb, float sx)
        {
            Vector3 center = new Vector3(0f, .002f, .049f);
            Vector3 half = new Vector3(.0145f, .041f, .052f);
            const int Rings = 16, Seg = 28;
            const float e = .62f;
            float Pow(float v) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), e);
            Vector3 Shape(float theta, float phi)
            {
                Vector3 d = new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Sin(theta) * Mathf.Sin(phi), Mathf.Cos(theta));
                Vector3 p = new Vector3(Pow(d.x) * half.x, Pow(d.y) * half.y, Pow(d.z) * half.z);
                p.y *= Mathf.Lerp(.72f, 1f, Mathf.SmoothStep(0f, 1f, (p.z + .03f) / .06f));
                if (p.x < 0f) p.x *= 1.15f;                                  // palm pad
                if (p.z > 0f)
                {
                    float off = Mathf.Clamp01(Mathf.Abs(p.y - .006f) / .035f);
                    p.z *= (.052f - .010f * off * off) / .052f;               // knuckle arc
                }
                p += center;
                return new Vector3(p.x * sx, p.y, p.z);
            }
            Vector3 c = new Vector3(center.x * sx, center.y, center.z);
            int top = mb.Add(Shape(0f, 0f), c, 0, 0, 0f, 0, new Vector2(.5f, 1f));
            int start = mb.Count;
            for (int r = 1; r < Rings; r++)
                for (int k = 0; k <= Seg; k++)
                {
                    float phi = k == Seg ? 0f : k * Mathf.PI * 2f / Seg;
                    mb.Add(Shape(r * Mathf.PI / Rings, phi), c, 0, 0, 0f, 0,
                        new Vector2(k / (float)Seg, 1f - r / (float)Rings));
                }
            int bottom = mb.Add(Shape(Mathf.PI, 0f), c, 0, 0, 0f, 0, new Vector2(.5f, 0f));
            int stride = Seg + 1;
            for (int k = 0; k < Seg; k++) mb.Tri(0, top, start + k, start + k + 1);
            for (int r = 0; r + 2 < Rings; r++)
                for (int k = 0; k < Seg; k++)
                {
                    int a = start + r * stride + k, b = a + 1, cc = a + stride, d = cc + 1;
                    mb.Tri(0, a, b, d); mb.Tri(0, a, d, cc);
                }
            int lastRing = start + (Rings - 2) * stride;
            for (int k = 0; k < Seg; k++) mb.Tri(0, lastRing + k, lastRing + k + 1, bottom);
        }

        // Wrist and the end of the uniform sleeve, with a visible cuff edge.
        static void AddForearm(HandMeshBuilder mb, float sx)
        {
            const int N = 24;
            Vector3 Ring(float z, float ry, float rx, float k) =>
                new Vector3(Mathf.Cos(k) * rx * sx, Mathf.Sin(k) * ry + .002f, z);
            // skin of the wrist, disappearing into the palm and into the sleeve
            float[] skinZ = { .016f, .006f, -.004f, -.014f, -.024f, -.034f, -.044f, -.052f };
            List<int> skin = new List<int>();
            foreach (float z in skinZ)
            {
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(-z / .05f));
                skin.Add(mb.Count);
                for (int k = 0; k <= N; k++)
                {
                    float phi = k == N ? 0f : k * Mathf.PI * 2f / N;
                    mb.Add(Ring(z, Mathf.Lerp(.0255f, .0285f, t), Mathf.Lerp(.0172f, .0205f, t), phi),
                        new Vector3(0f, .002f, z), 0, 0, 0f, 0, new Vector2(k / (float)N, Mathf.Clamp01((z + .052f) / .068f)));
                }
            }
            for (int r = 0; r + 1 < skin.Count; r++)
                for (int k = 0; k < N; k++)
                {
                    int a = skin[r] + k, b = a + 1, c = skin[r + 1] + k, d = c + 1;
                    mb.Tri(0, a, b, d); mb.Tri(0, a, d, c);
                }
            // sleeve: cuff lip, then the cloth running back along the forearm toward the elbow
            // (long enough that its end stays out of a first-person view), rounded off at the end
            float[] clothZ = { -.038f, -.050f, -.075f, -.105f, -.140f, -.175f, -.210f, -.240f, -.262f, -.276f, -.284f };
            int lipInner = mb.Count;
            for (int k = 0; k <= N; k++)
            {
                float phi = k == N ? 0f : k * Mathf.PI * 2f / N;
                mb.Add(Ring(-.038f, .0290f, .0215f, phi), new Vector3(0f, .002f, -.07f), 0, 0, 0f, 2,
                    new Vector2(k / (float)N, 0f));
            }
            List<int> cloth = new List<int>();
            foreach (float z in clothZ)
            {
                // the forearm thickens toward the elbow; the last rings close the end like a rolled hem
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((-.038f - z) / .20f));
                float close = z < -.24f ? Mathf.Cos(Mathf.Clamp01((-.24f - z) / .046f) * Mathf.PI * .5f) : 1f;
                close = Mathf.Max(.28f, close);
                cloth.Add(mb.Count);
                for (int k = 0; k <= N; k++)
                {
                    float phi = k == N ? 0f : k * Mathf.PI * 2f / N;
                    mb.Add(Ring(z, Mathf.Lerp(.0355f, .0425f, t) * close, Mathf.Lerp(.0290f, .0370f, t) * close, phi),
                        new Vector3(0f, .002f, Mathf.Min(z + .02f, -.06f)), 0, 0, 0f, 2,
                        new Vector2(k / (float)N, .05f + .95f * Mathf.Clamp01((-.038f - z) / .246f)));
                }
            }
            for (int k = 0; k < N; k++)
            {
                int a = lipInner + k, b = a + 1, c = cloth[0] + k, d = c + 1;
                mb.Tri(2, a, b, d); mb.Tri(2, a, d, c);
            }
            for (int r = 0; r + 1 < cloth.Count; r++)
                for (int k = 0; k < N; k++)
                {
                    int a = cloth[r] + k, b = a + 1, c = cloth[r + 1] + k, d = c + 1;
                    mb.Tri(2, a, b, d); mb.Tri(2, a, d, c);
                }
            int end = mb.Add(new Vector3(0f, .002f, -.287f), new Vector3(0f, .002f, -.26f), 0, 0, 0f, 2, new Vector2(.5f, 1f));
            int lastRing = cloth[cloth.Count - 1];
            for (int k = 0; k < N; k++) mb.Tri(2, lastRing + k, lastRing + k + 1, end);
        }

        void LateUpdate()
        {
            if (input == null) return;

            if (input.GripPoseValid)
            {
                transform.localPosition = input.GripLocalPosition;
                transform.localRotation = input.GripLocalRotation;
            }
            else transform.SetPositionAndRotation(anchor.position, anchor.rotation);

            untrackedFor = input.PoseTracked ? 0f : untrackedFor + Time.unscaledDeltaTime;
            body.enabled = untrackedFor < .15f;
            if (!body.enabled) return;

            bool holdingController = input.GripPoseValid && !input.IsHandTracking;
            float trigger = input.TriggerValue, grip = input.GripValue;
            float blend = 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime);
            for (int i = 0; i < 12; i++)
            {
                int f = i / 3, j = i % 3;
                float target;
                if (holdingController)
                    target = f == 0 ? Mathf.Lerp(Handle[i], IndexTrigger[j], trigger) : Mathf.Lerp(Handle[i], Fist[i], grip);
                else
                {
                    target = Mathf.Lerp(Open[i], Fist[i], grip);
                    if (f == 0) target = Mathf.Lerp(target, Mathf.Max(target, IndexPinch[j]), trigger);
                    else if (f == 1) target += 8f * trigger * (1f - grip);
                }
                curl[i] = Mathf.Lerp(curl[i], target, blend);
            }
            for (int j = 0; j < 3; j++)
            {
                float target = holdingController
                    ? Mathf.Lerp(Mathf.Lerp(ThumbRest[j], ThumbPress[j], input.FaceHeld ? 1f : 0f), ThumbFist[j], grip * .5f)
                    : Mathf.Lerp(Mathf.Lerp(ThumbOpen[j], ThumbFist[j], grip), ThumbPinch[j], trigger * (1f - grip));
                curl[12 + j] = Mathf.Lerp(curl[12 + j], target, blend);
            }
            for (int i = 0; i < Joints; i++) joints[i].localRotation = Quaternion.AngleAxis(curl[i], flexAxis[i]);
        }

        void OnDestroy()
        {
            for (int i = 0; i < instances.Length; i++) if (instances[i] == this) instances[i] = null;
            if (body != null && body.sharedMesh != null) Destroy(body.sharedMesh);
            if (ownedMaterials != null)
                for (int i = 0; i < ownedMaterials.Length; i++) if (ownedMaterials[i] != null) Destroy(ownedMaterials[i]);
            if (ownedNormalMaps != null)
                for (int i = 0; i < ownedNormalMaps.Length; i++) if (ownedNormalMaps[i] != null) Destroy(ownedNormalMaps[i]);
        }
    }

    /// <summary>Collects the hand's vertices, UVs, two-bone weights and three submeshes
    /// (skin, nails, sleeve). Each triangle is turned to face away from the point its
    /// first vertex was built around, so mirrored (left) geometry stays outward.</summary>
    sealed class HandMeshBuilder
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> centers = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> surfaces = new List<int>();
        readonly List<BoneWeight> weights = new List<BoneWeight>();
        readonly List<int>[] triangles = { new List<int>(), new List<int>(), new List<int>() };

        public int Count => vertices.Count;

        public int Add(Vector3 position, Vector3 inside, int boneA, int boneB, float t, int submeshHint = 0)
        {
            return Add(position, inside, boneA, boneB, t, submeshHint, Vector2.zero);
        }

        public int Add(Vector3 position, Vector3 inside, int boneA, int boneB, float t, int submeshHint, Vector2 uv)
        {
            vertices.Add(position);
            centers.Add(inside);
            uvs.Add(uv);
            surfaces.Add(submeshHint);
            BoneWeight w = new BoneWeight();
            if (boneA == boneB || t <= .001f) { w.boneIndex0 = boneA; w.weight0 = 1f; }
            else if (t >= .999f) { w.boneIndex0 = boneB; w.weight0 = 1f; }
            else { w.boneIndex0 = boneA; w.weight0 = 1f - t; w.boneIndex1 = boneB; w.weight1 = t; }
            weights.Add(w);
            return vertices.Count - 1;
        }

        public void Tri(int submesh, int a, int b, int c)
        {
            Vector3 n = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            Vector3 outward = (vertices[a] + vertices[b] + vertices[c]) / 3f - (centers[a] + centers[b] + centers[c]) / 3f;
            if (Vector3.Dot(n, outward) < 0f) { int swap = b; b = c; c = swap; }
            triangles[submesh].Add(a); triangles[submesh].Add(b); triangles[submesh].Add(c);
        }

        public Mesh ToMesh(string name)
        {
            Mesh mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.boneWeights = weights.ToArray();
            mesh.subMeshCount = triangles.Length;
            for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateNormals();
            MergeSeamNormals(mesh);
            mesh.RecalculateTangents();
            ValidateTangents(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        void MergeSeamNormals(Mesh mesh)
        {
            Vector3[] normals = mesh.normals;
            Dictionary<Vector3, Vector3>[] groups = new Dictionary<Vector3, Vector3>[triangles.Length];
            for (int i = 0; i < vertices.Count; i++)
            {
                int surface = surfaces[i];
                if (groups[surface] == null) groups[surface] = new Dictionary<Vector3, Vector3>();
                Vector3 sum;
                groups[surface][vertices[i]] = groups[surface].TryGetValue(vertices[i], out sum) ? sum + normals[i] : normals[i];
            }
            for (int i = 0; i < vertices.Count; i++)
            {
                Vector3 sum = groups[surfaces[i]][vertices[i]];
                if (sum.sqrMagnitude > .00000001f) normals[i] = sum.normalized;
            }
            mesh.normals = normals;
        }

        void ValidateTangents(Mesh mesh)
        {
            Vector3[] normals = mesh.normals;
            Vector4[] tangents = mesh.tangents;
            for (int i = 0; i < vertices.Count; i++)
            {
                Vector3 normal = normals[i];
                if (!Finite(normal) || normal.sqrMagnitude < .00000001f) normal = vertices[i] - centers[i];
                if (!Finite(normal) || normal.sqrMagnitude < .00000001f) normal = Vector3.up;
                normal.Normalize();
                normals[i] = normal;

                Vector4 source = tangents[i];
                Vector3 tangent = new Vector3(source.x, source.y, source.z);
                if (Finite(tangent)) tangent = Vector3.ProjectOnPlane(tangent, normal);
                if (!Finite(tangent) || tangent.sqrMagnitude < .00000001f)
                {
                    Vector3 reference = Mathf.Abs(normal.y) < .9f ? Vector3.up : Vector3.right;
                    tangent = Vector3.Cross(reference, normal);
                }
                tangent.Normalize();
                tangents[i] = new Vector4(tangent.x, tangent.y, tangent.z, source.w < 0f ? -1f : 1f);
            }
            mesh.normals = normals;
            mesh.tangents = tangents;
        }

        static bool Finite(Vector3 value)
        {
            return !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
                   !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
                   !float.IsNaN(value.z) && !float.IsInfinity(value.z);
        }
    }
}
