using System;
using System.Collections.Generic;
using UnityEngine;

namespace CuratorStudy
{
    public static class CharacterWardrobe
    {
        const string AppliedSuffix = "_Wardrobe";

        public static void Apply(CharacterAvatar avatar, bool amjadAppearance)
        {
            if (avatar == null) return;

            foreach (SkinnedMeshRenderer renderer in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.name != "Clothing") continue;
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;

                for (int i = 0; i < materials.Length; i++)
                {
                    Material source = materials[i];
                    if (source == null || source.name.EndsWith(AppliedSuffix, StringComparison.Ordinal)) continue;

                    Material detailed = RuntimeAssets.Own(new Material(source));
                    detailed.name = source.name + AppliedSuffix;
                    Tint(detailed, amjadAppearance
                        ? new Color(.975f, .965f, .945f, 1f)
                        : new Color(.975f, .98f, .99f, 1f));
                    BlendSmoothness(detailed, amjadAppearance ? .27f : .29f, .35f);
                    materials[i] = detailed;
                    changed = true;
                }

                if (changed) renderer.sharedMaterials = materials;
                if (amjadAppearance) CrewNeckSweatshirt.Apply(avatar, renderer, materials[0]);
            }
        }

        static void Tint(Material material, Color tint)
        {
            string property = material.HasProperty("_BaseColor") ? "_BaseColor" : material.HasProperty("_Color") ? "_Color" : null;
            if (property == null) return;
            Color color = material.GetColor(property);
            material.SetColor(property, new Color(color.r * tint.r, color.g * tint.g, color.b * tint.b, color.a));
        }

        static void BlendSmoothness(Material material, float target, float weight)
        {
            string property = material.HasProperty("_Smoothness") ? "_Smoothness" : material.HasProperty("_Glossiness") ? "_Glossiness" : null;
            if (property == null) return;
            material.SetFloat(property, Mathf.Lerp(material.GetFloat(property), target, weight));
        }

        /// <summary>
        /// Amjad's reference photo shows a crew-neck sweatshirt with broad black and beige
        /// stripes and a black ribbed neckband. The stock garment is a collared shirt with pin
        /// stripes, so this removes the collar, closes the V opening, lowers the neckline to the
        /// base of the neck, adds a rib band, and maps the stripes around the torso and along
        /// the sleeves. Everything works in bind-pose space, so the garment keeps its skinning.
        /// </summary>
        static class CrewNeckSweatshirt
        {
            const float AxisZ = .022f;          // neck axis (bind space)
            const float StripePair = .054f;     // one black and one beige stripe, as in the photo
            const int ArmPairs = 5;
            const int RibCount = 96;
            const int Segments = 64;            // neckline samples round the neck

            enum Part { Keep, Collar, Front, Back, Sleeve }

            public static void Apply(CharacterAvatar avatar, SkinnedMeshRenderer clothing, Material baseMaterial)
            {
                SkinnedMeshRenderer skinRenderer = null;
                foreach (SkinnedMeshRenderer r in avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (r.name == "Skin") skinRenderer = r;
                Mesh mesh = clothing.sharedMesh;
                if (skinRenderer == null || mesh == null || mesh.subMeshCount != 1 || baseMaterial == null) return;
                Mesh skinMesh = skinRenderer.sharedMesh;

                Vector3[] v = mesh.vertices;
                Vector2[] uv = mesh.uv;
                BoneWeight[] bw = mesh.boneWeights;
                int[] tri = mesh.triangles;
                Matrix4x4[] bind = mesh.bindposes;
                Vector3[] skinV = skinMesh.vertices;
                BoneWeight[] skinW = skinMesh.boneWeights;

                int[] island = Islands(v.Length, tri, out int islandCount);
                Part[] part = Classify(v, island, islandCount, out float[] side);

                CloseOpening(v, tri, island, islandCount, part, side);

                // Radius of the shirt just below the crew line and of the bare neck above it,
                // sampled round the neck and smoothed so the band runs evenly.
                NecklineRadii(v, tri, island, part, skinV, out float[] lineR);

                // Lower everything above the crew line onto it, at the smoothed shirt radius.
                for (int i = 0; i < v.Length; i++)
                {
                    Part p = part[island[i]];
                    if (p != Part.Front && p != Part.Back) continue;
                    float theta = Theta(v[i]);
                    float line = Neckline(theta);
                    if (v[i].y <= line) continue;
                    v[i] = Polar(theta, Around(lineR, theta), line);
                }

                var pos = new List<Vector3>(v);
                var uvs = new List<Vector2>(uv);
                var weights = new List<BoneWeight>(bw);
                var keep = new List<int>();
                var shirt = new List<int>();
                var band = new List<int>();

                StripeUVs(v, island, islandCount, part, side, bind, clothing.bones, uvs);
                for (int t = 0; t < tri.Length; t += 3)
                {
                    Part p = part[island[tri[t]]];
                    if (p == Part.Collar) continue;
                    if (p == Part.Keep) { keep.Add(tri[t]); keep.Add(tri[t + 1]); keep.Add(tri[t + 2]); continue; }
                    if (p == Part.Sleeve) AddWrapped(tri[t], tri[t + 1], tri[t + 2], ArmPairs, pos, uvs, weights, shirt);
                    else { shirt.Add(tri[t]); shirt.Add(tri[t + 1]); shirt.Add(tri[t + 2]); }
                }

                BuildBand(pos, uvs, weights, band, lineR, v, part, island, skinV, skinW);

                mesh.Clear();
                mesh.SetVertices(pos);
                mesh.SetUVs(0, uvs);
                mesh.boneWeights = weights.ToArray();
                mesh.bindposes = bind;
                mesh.subMeshCount = 3;
                mesh.SetTriangles(keep, 0);
                mesh.SetTriangles(shirt, 1);
                mesh.SetTriangles(band, 2);
                mesh.RecalculateNormals();
                CharacterAvatar.WeldCoincidentNormals(mesh, 35f);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();

                Material stripes = RuntimeAssets.Own(new Material(baseMaterial));
                stripes.name = baseMaterial.name + "_CrewStripes";
                SetBase(stripes, StripeTexture());
                Material rib = RuntimeAssets.Own(new Material(baseMaterial));
                rib.name = baseMaterial.name + "_CrewRib";
                SetBase(rib, RibTexture());
                if (rib.HasProperty("_Smoothness")) rib.SetFloat("_Smoothness", .18f);
                clothing.sharedMaterials = new[] { baseMaterial, stripes, rib };

                HideCoveredSkin(skinMesh, skinV);
            }

            // ---- garment parts -------------------------------------------------------------

            static int[] Islands(int count, int[] tri, out int islands)
            {
                int[] parent = new int[count];
                for (int i = 0; i < count; i++) parent[i] = i;
                int Find(int a) { while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; } return a; }
                for (int t = 0; t < tri.Length; t += 3)
                {
                    int a = Find(tri[t]);
                    parent[Find(tri[t + 1])] = a;
                    parent[Find(tri[t + 2])] = a;
                }
                var ids = new Dictionary<int, int>();
                int[] island = new int[count];
                for (int i = 0; i < count; i++)
                {
                    int root = Find(i);
                    if (!ids.TryGetValue(root, out int id)) { id = ids.Count; ids.Add(root, id); }
                    island[i] = id;
                }
                islands = ids.Count;
                return island;
            }

            static Part[] Classify(Vector3[] v, int[] island, int count, out float[] side)
            {
                var minY = new float[count]; var maxY = new float[count]; var maxX = new float[count];
                var sumX = new float[count]; var sumZ = new float[count]; var n = new int[count];
                for (int i = 0; i < count; i++) { minY[i] = float.MaxValue; maxY[i] = float.MinValue; }
                for (int i = 0; i < v.Length; i++)
                {
                    int k = island[i];
                    minY[k] = Mathf.Min(minY[k], v[i].y); maxY[k] = Mathf.Max(maxY[k], v[i].y);
                    maxX[k] = Mathf.Max(maxX[k], Mathf.Abs(v[i].x));
                    sumX[k] += v[i].x; sumZ[k] += v[i].z; n[k]++;
                }
                var part = new Part[count];
                side = new float[count];
                for (int k = 0; k < count; k++)
                {
                    side[k] = Mathf.Sign(sumX[k] / Mathf.Max(1, n[k]));
                    if (minY[k] > .60f) part[k] = Part.Collar;
                    else if (minY[k] < -.30f) part[k] = Part.Keep;
                    else if (maxX[k] > .40f) part[k] = Part.Sleeve;
                    else if (maxY[k] > .55f) part[k] = sumZ[k] / Mathf.Max(1, n[k]) > .02f ? Part.Front : Part.Back;
                    else part[k] = Part.Keep;
                }
                return part;
            }

            // The two front panels open into a V above y≈.58. Each panel's inner edge is moved
            // to where it sits below the opening, fading out over 8 cm toward the side seams.
            static void CloseOpening(Vector3[] v, int[] tri, int[] island, int islands, Part[] part, float[] side)
            {
                const float Min = .50f, Step = .003f; const int Bins = 76;
                var edgeUse = new Dictionary<long, int>();
                for (int t = 0; t < tri.Length; t += 3)
                    for (int e = 0; e < 3; e++)
                    {
                        int a = tri[t + e], b = tri[t + (e + 1) % 3];
                        long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                        edgeUse[key] = edgeUse.TryGetValue(key, out int c) ? c + 1 : 1;
                    }
                var boundary = new HashSet<int>();
                foreach (var kv in edgeUse)
                    if (kv.Value == 1) { boundary.Add((int)(kv.Key >> 32)); boundary.Add((int)(kv.Key & 0xffffffff)); }

                int top = -1; float topZ = float.MinValue;
                for (int k = 0; k < islands; k++)
                {
                    if (part[k] != Part.Front) continue;
                    float z = 0f; int n = 0;
                    for (int i = 0; i < v.Length; i++)
                        if (island[i] == k && Mathf.Abs(v[i].x) < .02f && v[i].y > .40f && v[i].y < .52f) { z += v[i].z; n++; }
                    if (n > 0 && z / n > topZ) { topZ = z / n; top = k; }
                }

                for (int k = 0; k < islands; k++)
                {
                    if (part[k] != Part.Front) continue;
                    float s = side[k];
                    var edge = new float[Bins]; var has = new bool[Bins];
                    foreach (int i in boundary)
                    {
                        if (island[i] != k || v[i].z <= 0f || Mathf.Abs(v[i].x) > .09f) continue;
                        int b = Mathf.FloorToInt((v[i].y - Min) / Step);
                        if (b < 0 || b >= Bins) continue;
                        // Inner edge: the boundary point nearest the opposite panel.
                        float x = v[i].x;
                        if (!has[b] || (s < 0f ? x > edge[b] : x < edge[b])) { edge[b] = x; has[b] = true; }
                    }
                    if (!FillLine(edge, has)) continue;
                    float target = 0f; int count = 0;
                    for (int b = 0; b < Bins && Min + b * Step < .545f; b++) { target += edge[b]; count++; }
                    target /= Mathf.Max(1, count);

                    for (int i = 0; i < v.Length; i++)
                    {
                        if (island[i] != k || v[i].y < .545f) continue;
                        float fb = Mathf.Clamp((v[i].y - Min) / Step, 0f, Bins - 1.001f);
                        int b0 = Mathf.FloorToInt(fb);
                        float e = Mathf.Lerp(edge[b0], edge[b0 + 1], fb - b0);
                        float shift = s < 0f ? Mathf.Max(0f, target - e) : Mathf.Min(0f, target - e);
                        float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(v[i].x - e) / .08f);
                        if (w <= 0f) continue;
                        v[i].x += shift * w;
                        if (k == top) v[i].z += .003f * w;   // the overlapping panel stays in front
                    }
                }
            }

            static bool FillLine(float[] values, bool[] has)
            {
                int first = Array.IndexOf(has, true);
                if (first < 0) return false;
                int last = Array.LastIndexOf(has, true);
                for (int i = 0; i < first; i++) values[i] = values[first];
                for (int i = last + 1; i < values.Length; i++) values[i] = values[last];
                int prev = first;
                for (int i = first + 1; i <= last; i++)
                {
                    if (!has[i]) continue;
                    for (int j = prev + 1; j < i; j++) values[j] = Mathf.Lerp(values[prev], values[i], (j - prev) / (float)(i - prev));
                    prev = i;
                }
                return true;
            }

            // Height of the crew neckline around the neck: low at the front (just above the
            // chest), rising to where the shoulders meet the neck at the sides and back.
            static float Neckline(float theta)
            {
                float a = Mathf.Abs(theta);
                float[] at = { 0f, 30f, 60f, 90f, 120f, 150f, 180f };
                float[] h = { .618f, .623f, .645f, .676f, .676f, .670f, .668f };
                for (int i = 1; i < at.Length; i++)
                    if (a <= at[i]) return Mathf.Lerp(h[i - 1], h[i], Mathf.SmoothStep(0f, 1f, (a - at[i - 1]) / (at[i] - at[i - 1])));
                return h[h.Length - 1];
            }

            static float Theta(Vector3 p) => Mathf.Atan2(p.x, p.z - AxisZ) * Mathf.Rad2Deg;
            static float Radius(Vector3 p) => new Vector2(p.x, p.z - AxisZ).magnitude;
            static Vector3 Polar(float theta, float r, float y)
            {
                float a = theta * Mathf.Deg2Rad;
                return new Vector3(Mathf.Sin(a) * r, y, AxisZ + Mathf.Cos(a) * r);
            }

            // ---- neckline radii ----------------------------------------------------------------

            // lineR: where the shirt surface crosses just under the crew line, so the lowered top
            // edge stays on the garment's own surface (a median radius left a jagged ledge over
            // the trapezius). It is kept between 8 mm and 60 mm outside the neck.
            static void NecklineRadii(Vector3[] v, int[] tri, int[] island, Part[] part, Vector3[] skin, out float[] lineR)
            {
                lineR = new float[Segments];
                var neckR = new float[Segments];
                var crossings = new List<Vector2>();   // (theta, radius)
                for (int t = 0; t < tri.Length; t += 3)
                {
                    Part p = part[island[tri[t]]];
                    if (p != Part.Front && p != Part.Back) continue;
                    for (int e = 0; e < 3; e++)
                    {
                        Vector3 a = v[tri[t + e]], b = v[tri[t + (e + 1) % 3]];
                        float la = Neckline(Theta(a)) - .003f, lb = Neckline(Theta(b)) - .003f;
                        float da = a.y - la, db = b.y - lb;
                        if (da * db > 0f || Mathf.Approximately(da, db)) continue;
                        Vector3 c = Vector3.Lerp(a, b, da / (da - db));
                        crossings.Add(new Vector2(Theta(c), Radius(c)));
                    }
                }
                var near = new List<float>();
                for (int s = 0; s < Segments; s++)
                {
                    float theta = SegmentTheta(s);
                    float line = Neckline(theta);
                    float best = -1f;
                    foreach (Vector2 c in crossings)
                        if (Mathf.Abs(Mathf.DeltaAngle(c.x, theta)) < 5f && c.y > .04f && (best < 0f || c.y < best)) best = c.y;
                    lineR[s] = best;
                    near.Clear();
                    for (int i = 0; i < skin.Length; i++)
                    {
                        if (skin[i].y < line + .012f || skin[i].y > line + .05f || Radius(skin[i]) > .10f) continue;
                        if (Mathf.Abs(Mathf.DeltaAngle(Theta(skin[i]), theta)) < 12f) near.Add(Radius(skin[i]));
                    }
                    neckR[s] = Median(near);
                }
                FillRing(lineR, .08f); FillRing(neckR, .055f);
                for (int pass = 0; pass < 3; pass++) { Smooth(lineR); Smooth(neckR); }
                for (int s = 0; s < Segments; s++) lineR[s] = Mathf.Clamp(lineR[s], neckR[s] + .008f, neckR[s] + .060f);
                Smooth(lineR);
            }

            static float SegmentTheta(int s) => -180f + 360f * s / Segments;

            static float Around(float[] ring, float theta)
            {
                float f = Mathf.Repeat((theta + 180f) / 360f * Segments, Segments);
                int a = Mathf.FloorToInt(f) % Segments;
                return Mathf.Lerp(ring[a], ring[(a + 1) % Segments], f - Mathf.Floor(f));
            }

            static float Median(List<float> values)
            {
                if (values.Count == 0) return -1f;
                values.Sort();
                return values[values.Count / 2];
            }

            static void FillRing(float[] ring, float fallback)
            {
                bool any = false;
                foreach (float r in ring) if (r > 0f) any = true;
                if (!any) { for (int i = 0; i < ring.Length; i++) ring[i] = fallback; return; }
                for (int pass = 0; pass < ring.Length; pass++)
                {
                    bool missing = false;
                    for (int i = 0; i < ring.Length; i++)
                    {
                        if (ring[i] > 0f) continue;
                        float l = ring[(i + ring.Length - 1) % ring.Length], r = ring[(i + 1) % ring.Length];
                        if (l > 0f || r > 0f) ring[i] = l > 0f && r > 0f ? (l + r) * .5f : Mathf.Max(l, r);
                        else missing = true;
                    }
                    if (!missing) break;
                }
            }

            static void Smooth(float[] ring)
            {
                var copy = (float[])ring.Clone();
                int n = ring.Length;
                for (int i = 0; i < n; i++) ring[i] = (copy[(i + n - 1) % n] + 2f * copy[i] + copy[(i + 1) % n]) * .25f;
            }

            // ---- stripes ---------------------------------------------------------------------

            static void StripeUVs(Vector3[] v, int[] island, int islands, Part[] part, float[] side,
                Matrix4x4[] bind, Transform[] bones, List<Vector2> uvs)
            {
                Vector3 BindPosition(string bone)
                {
                    for (int b = 0; b < bones.Length; b++)
                        if (bones[b] != null && bones[b].name == bone) return bind[b].inverse.MultiplyPoint3x4(Vector3.zero);
                    return Vector3.zero;
                }

                var angle = new float[v.Length];
                var length = new float[v.Length];
                for (int k = 0; k < islands; k++)
                {
                    Part p = part[k];
                    if (p == Part.Front || p == Part.Back)
                    {
                        // Torso panels: straight vertical stripes, as knitted, running up over the
                        // shoulders; a black stripe sits on the centre front.
                        for (int i = 0; i < v.Length; i++)
                            if (island[i] == k) uvs[i] = new Vector2(v[i].x / StripePair + .25f, v[i].y * 2.5f);
                        continue;
                    }
                    if (p != Part.Sleeve) continue;

                    // Sleeves: stripes run along the arm. Angles are taken round the upper arm and
                    // the forearm separately, with the reference carried over the elbow bend.
                    string suffix = side[k] > 0f ? ".L" : ".R";
                    Vector3 shoulder = BindPosition("upperarm01" + suffix);
                    Vector3 elbow = BindPosition("lowerarm01" + suffix);
                    Vector3 wrist = BindPosition("wrist" + suffix);
                    Vector3 d1 = (elbow - shoulder).normalized, d2 = (wrist - elbow).normalized;
                    float upper = Vector3.Distance(shoulder, elbow);
                    Vector3 ref1 = Vector3.ProjectOnPlane(Vector3.forward, d1).normalized;
                    Vector3 ref2 = Vector3.ProjectOnPlane(Quaternion.FromToRotation(d1, d2) * ref1, d2).normalized;
                    float cs = 0f, sn = 0f;
                    for (int i = 0; i < v.Length; i++)
                    {
                        if (island[i] != k) continue;
                        float t1 = Vector3.Dot(v[i] - shoulder, d1);
                        float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(upper - .035f, upper + .035f, t1));
                        float a1 = Vector3.SignedAngle(ref1, Vector3.ProjectOnPlane(v[i] - shoulder, d1), d1);
                        float a2 = Vector3.SignedAngle(ref2, Vector3.ProjectOnPlane(v[i] - elbow, d2), d2);
                        angle[i] = (a1 + Mathf.DeltaAngle(a1, a2) * w) * Mathf.Deg2Rad;
                        length[i] = Mathf.Lerp(t1, upper + Vector3.Dot(v[i] - elbow, d2), w);
                        cs += Mathf.Cos(angle[i]); sn += Mathf.Sin(angle[i]);
                    }
                    float mean = Mathf.Atan2(sn, cs);
                    for (int i = 0; i < v.Length; i++)
                    {
                        if (island[i] != k) continue;
                        float a = angle[i];
                        while (a - mean > Mathf.PI) a -= 2f * Mathf.PI;
                        while (a - mean < -Mathf.PI) a += 2f * Mathf.PI;
                        uvs[i] = new Vector2(a / (2f * Mathf.PI) * ArmPairs + .25f, length[i] * 2.5f);
                    }
                }
            }

            // A triangle that straddles the angle seam gets its own copies of the low vertices.
            static void AddWrapped(int a, int b, int c, int pairs, List<Vector3> pos, List<Vector2> uvs, List<BoneWeight> weights, List<int> output)
            {
                int[] idx = { a, b, c };
                float lo = Mathf.Min(uvs[a].x, Mathf.Min(uvs[b].x, uvs[c].x));
                float hi = Mathf.Max(uvs[a].x, Mathf.Max(uvs[b].x, uvs[c].x));
                if (hi - lo > pairs * .5f)
                {
                    float mid = (lo + hi) * .5f;
                    for (int k = 0; k < 3; k++)
                    {
                        if (uvs[idx[k]].x >= mid) continue;
                        pos.Add(pos[idx[k]]);
                        uvs.Add(uvs[idx[k]] + new Vector2(pairs, 0f));
                        weights.Add(weights[idx[k]]);
                        idx[k] = pos.Count - 1;
                    }
                }
                output.Add(idx[0]); output.Add(idx[1]); output.Add(idx[2]);
            }

            // ---- rib neckband -----------------------------------------------------------------

            static void BuildBand(List<Vector3> pos, List<Vector2> uvs, List<BoneWeight> weights, List<int> band,
                float[] lineR, Vector3[] shirtV, Part[] part, int[] island, Vector3[] skinV, BoneWeight[] skinW)
            {
                // Rings from the inside of the shirt, over the folded rib, to an edge tucked just
                // under the neck skin so the band meets the neck without a visible seam.
                float[] lift = { -.007f, .001f, .015f, .024f, .021f };
                int rings = lift.Length;
                var neck = new float[rings, Segments];
                for (int r = 2; r < rings; r++)
                {
                    var ring = new float[Segments];
                    for (int s = 0; s < Segments; s++)
                        ring[s] = NeckAt(skinV, SegmentTheta(s), Neckline(SegmentTheta(s)) + lift[r]);
                    FillRing(ring, .055f);
                    Smooth(ring); Smooth(ring);
                    for (int s = 0; s < Segments; s++) neck[r, s] = ring[s];
                }
                int start = pos.Count;
                for (int s = 0; s <= Segments; s++)
                {
                    int k = s % Segments;
                    float theta = SegmentTheta(k);
                    float line = Neckline(theta);
                    float shirt = lineR[k];
                    float[] radius =
                    {
                        shirt - .003f,
                        shirt + .003f,
                        Mathf.Max(neck[2, k] + .008f, Mathf.Lerp(neck[2, k], shirt, .45f)),
                        neck[3, k] + .0045f,
                        neck[4, k] - .002f,
                    };
                    for (int r = 0; r < rings; r++)
                    {
                        Vector3 p = Polar(theta, radius[r], line + lift[r]);
                        pos.Add(p);
                        uvs.Add(new Vector2((float)s / Segments * RibCount, r * .25f));
                        weights.Add(r < 2 ? NearestShirt(p, shirtV, part, island, weights) : Nearest(p, skinV, skinW));
                    }
                }
                for (int s = 0; s < Segments; s++)
                    for (int r = 0; r < rings - 1; r++)
                    {
                        int a = start + s * rings + r, b = start + (s + 1) * rings + r;
                        int c = b + 1, d = a + 1;
                        band.Add(a); band.Add(b); band.Add(c);
                        band.Add(a); band.Add(c); band.Add(d);
                    }
            }

            // Radius of the neck at one height and azimuth: the innermost skin there, since the
            // shoulders slope out past the neck at the same height toward the sides and back.
            static float NeckAt(Vector3[] skin, float theta, float y)
            {
                float best = -1f;
                for (int i = 0; i < skin.Length; i++)
                {
                    if (Mathf.Abs(skin[i].y - y) > .005f) continue;
                    float r = Radius(skin[i]);
                    if (r < .035f || r > .11f || Mathf.Abs(Mathf.DeltaAngle(Theta(skin[i]), theta)) > 8f) continue;
                    if (best < 0f || r < best) best = r;
                }
                return best;
            }

            static BoneWeight NearestShirt(Vector3 p, Vector3[] v, Part[] part, int[] island, List<BoneWeight> weights)
            {
                int best = 0; float bestD = float.MaxValue;
                for (int i = 0; i < v.Length; i++)
                {
                    Part q = part[island[i]];
                    if (q != Part.Front && q != Part.Back) continue;
                    float d = (v[i] - p).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = i; }
                }
                return weights[best];
            }

            static BoneWeight Nearest(Vector3 p, Vector3[] v, BoneWeight[] w)
            {
                int best = 0; float bestD = float.MaxValue;
                for (int i = 0; i < v.Length; i++)
                {
                    float d = (v[i] - p).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = i; }
                }
                return w[best];
            }

            // The chest and shoulder skin that showed inside the V and under the collar is now
            // covered by the closed neckline; dropping it stops it poking through the knit.
            static void HideCoveredSkin(Mesh skin, Vector3[] v)
            {
                int[] tri = skin.GetTriangles(0);
                var kept = new List<int>(tri.Length);
                bool Covered(Vector3 p) => p.y > .45f && Radius(p) < .20f && p.y < Neckline(Theta(p)) + .003f;
                for (int t = 0; t < tri.Length; t += 3)
                {
                    if (Covered(v[tri[t]]) && Covered(v[tri[t + 1]]) && Covered(v[tri[t + 2]])) continue;
                    kept.Add(tri[t]); kept.Add(tri[t + 1]); kept.Add(tri[t + 2]);
                }
                skin.SetTriangles(kept, 0);
            }

            // ---- textures ---------------------------------------------------------------------

            static void SetBase(Material material, Texture2D texture)
            {
                foreach (string property in new[] { "_BaseMap", "_MainTex" })
                {
                    if (!material.HasProperty(property)) continue;
                    material.SetTexture(property, texture);
                    material.SetTextureScale(property, Vector2.one);
                    material.SetTextureOffset(property, Vector2.zero);
                }
            }

            // One black and one beige stripe across u, with a fine jersey knit.
            static Texture2D StripeTexture()
            {
                const int W = 128, H = 64;
                Color black = new Color(.17f, .16f, .15f), beige = new Color(.73f, .65f, .50f);
                var px = new Color[W * H];
                for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + .5f) / W;
                    float edge = Mathf.Min(Mathf.Abs(u - .5f), Mathf.Min(u, 1f - u)) * W;   // px to nearest stripe edge
                    float inBlack = u < .5f ? 1f : 0f;
                    float soft = Mathf.Clamp01(edge / 1.4f);
                    float mix = Mathf.Lerp(.5f, inBlack, soft);
                    float knit = .955f + .045f * Mathf.Cos(x * Mathf.PI * 2f / 2.5f) + .02f * Mathf.Cos(y * Mathf.PI * 2f / 3f);
                    float grain = .97f + .06f * Hash(x, y);
                    Color c = Color.Lerp(beige, black, mix) * (knit * grain);
                    c.a = 1f;
                    px[y * W + x] = c;
                }
                return MakeTexture("CrewStripes", W, H, px);
            }

            static Texture2D RibTexture()
            {
                const int W = 16, H = 16;
                var px = new Color[W * H];
                for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float rib = .5f + .5f * Mathf.Cos((x + .5f) / W * Mathf.PI * 2f);
                    float g = (.075f + .055f * rib) * (.96f + .08f * Hash(x, y));
                    px[y * W + x] = new Color(g, g * .97f, g * .94f, 1f);
                }
                return MakeTexture("CrewRib", W, H, px);
            }

            static Texture2D MakeTexture(string name, int w, int h, Color[] px)
            {
                var texture = RuntimeAssets.Own(new Texture2D(w, h, TextureFormat.RGBA32, true, false));
                texture.name = name;
                texture.wrapMode = TextureWrapMode.Repeat;
                texture.filterMode = FilterMode.Trilinear;
                texture.anisoLevel = 4;
                texture.SetPixels(px);
                texture.Apply(true, true);
                return texture;
            }

            static float Hash(int x, int y)
            {
                unchecked
                {
                    uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ 0x5bd1e995u;
                    h ^= h >> 15; h *= 0x2c1b3c6du; h ^= h >> 12;
                    return (h & 0xffff) / 65535f;
                }
            }
        }
    }
}
