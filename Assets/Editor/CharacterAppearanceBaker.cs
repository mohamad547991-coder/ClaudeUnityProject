using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CuratorStudyEditor
{
    public static class CharacterAppearanceBaker
    {
        [MenuItem("Curator Study/4. Bake Amjad UV Appearance")]
        public static void Bake()
        {
            string project = Directory.GetParent(Application.dataPath).FullName;
            string character = Path.Combine(project, "Assets/Resources/Character");
            Texture2D baseSkin = null, reference = null, output = null;
            try
            {
                MeshData skin = ReadSkin(Path.Combine(character, "FictionalAdult.bytes"));
                baseSkin = Load(Path.Combine(character, "Skin.png"));
                reference = Load(Path.Combine(character, "AmjadFace.png"));
                Color[] pixels = baseSkin.GetPixels();
                Color[] facePixels = reference.GetPixels();
                int width = baseSkin.width, height = baseSkin.height;
                int touched = 0;

                // The photo is warmer and darker than the generic base skin. Left as it was,
                // the jaw, neck, ears and hands read as a paler second person around the face,
                // so the whole base texture is first brought to the photo's own skin tone.
                // Reference: the photo's ordinary skin (no beard, no highlights), brightened the
                // same way the photo itself is below, against the base skin that stays visible
                // around the face (temples, ears, neck).
                Color photoSkin = AverageColor(facePixels, reference.width, reference.height, .30f, .80f, 1f);
                photoSkin = new Color(Mathf.Pow(photoSkin.r, .94f), Mathf.Pow(photoSkin.g, .94f), Mathf.Pow(photoSkin.b, .94f), 1f);
                Color beardColor = AverageColor(facePixels, reference.width, reference.height, 0f, .18f, .38f);
                // Only the outer sides of the head: the mouth, nostril and eye-socket interiors
                // share this texture near the centre line and are much darker and redder.
                var reds = new System.Collections.Generic.List<float>();
                var greens = new System.Collections.Generic.List<float>();
                var blues = new System.Collections.Generic.List<float>();
                ForEachHeadTexel(skin, width, height, (index, point, normal) =>
                {
                    if (point.y < .70f || point.y > .86f || Mathf.Abs(point.x) < .05f) return;
                    if (FaceMask(point) > .05f || BeardMask(point) > .05f || HairMask(point) > .05f) return;
                    reds.Add(pixels[index].r); greens.Add(pixels[index].g); blues.Add(pixels[index].b);
                });
                int baseCount = reds.Count;
                if (baseCount > 0)
                {
                    Color baseHead = new Color(Median(reds), Median(greens), Median(blues), 1f);
                    Vector3 gain = new Vector3(
                        Mathf.Clamp(photoSkin.r / Mathf.Max(.01f, baseHead.r), .5f, 1.15f),
                        Mathf.Clamp(photoSkin.g / Mathf.Max(.01f, baseHead.g), .5f, 1.15f),
                        Mathf.Clamp(photoSkin.b / Mathf.Max(.01f, baseHead.b), .5f, 1.15f));
                    for (int i = 0; i < pixels.Length; i++)
                        pixels[i] = new Color(pixels[i].r * gain.x, pixels[i].g * gain.y, pixels[i].b * gain.z, pixels[i].a);
                    Debug.Log("Amjad skin tone: photo " + photoSkin + " base " + baseHead + " gain " + gain + " from " + baseCount + " texels");
                }

                bool[] painted = ForEachHeadTexel(skin, width, height, (index, point, normal) =>
                {
                    float mask = FaceMask(point);
                    float hair = HairMask(point);
                    float beard = BeardMask(point);
                    if (mask < .001f && hair < .001f && beard < .001f) return;
                    Color colour = pixels[index];
                    if (beard >= .001f)
                    {
                        // The photographed beard only covers the front of the face. Carry it along the
                        // jaw to the sideburns and under the chin so the profile has no bare band.
                        // Fine strands (per-texel speckle over high-frequency noise) so it reads as hair.
                        float speckle = Hash(index);
                        float grain = .58f + .34f * Mathf.PerlinNoise(point.x * 900f + 40f, point.y * 900f + point.z * 150f) + .26f * speckle;
                        float patchy = .86f + .14f * Mathf.PerlinNoise(point.x * 140f + 7f, point.y * 140f + point.z * 60f);
                        Color stubble = new Color(beardColor.r * .72f * grain, beardColor.g * .72f * grain, beardColor.b * .72f * grain, 1f);
                        colour = Color.Lerp(colour, stubble, beard * .97f * patchy);
                    }
                    float sourceX = 350f - point.x * 3480f;
                    float sourceY = 358f + (.811483f - point.y) * 4000f;
                    Color photo = Sample(facePixels, reference.width, reference.height, sourceX, sourceY);
                    // The photo is projected straight on, so wherever the face turns sideways its
                    // pixels smear into streaks. Those parts take the matched skin and beard instead.
                    // Nose, eyes and mouth keep the photo whatever their angle.
                    float facing = Mathf.Lerp(1f, SmoothStep(.30f, .62f, normal.z), SmoothStep(.032f, .048f, Mathf.Abs(point.x)));
                    float blend = mask * facing * photo.a * .97f;
                    // Toward the sides the front projection smears the photo's edge pixels. Over
                    // the beard only the photo's own dark beard may show there, not pale smears.
                    float sideZone = SmoothStep(.040f, .060f, Mathf.Abs(point.x));
                    float photoLuma = .3f * photo.r + .59f * photo.g + .11f * photo.b;
                    blend *= Mathf.Lerp(1f, 1f - SmoothStep(.16f, .34f, photoLuma), beard * sideZone);
                    // The real eyeballs are separate meshes; the photo's own eye whites would
                    // otherwise land on the eyelids and corners as pale wedges.
                    float eyeDx = (Mathf.Abs(point.x) - .029f) / .022f, eyeDy = (point.y - .811f) / .016f;
                    float eyeZone = 1f - SmoothStep(.9f, 1.3f, Mathf.Sqrt(eyeDx * eyeDx + eyeDy * eyeDy));
                    float photoSat = Mathf.Max(photo.r, Mathf.Max(photo.g, photo.b)) - Mathf.Min(photo.r, Mathf.Min(photo.g, photo.b));
                    blend *= 1f - eyeZone * SmoothStep(.55f, .70f, photoLuma) * (1f - SmoothStep(.06f, .14f, photoSat));
                    if (blend >= .001f)
                    {
                        Color matched = new Color(Mathf.Pow(photo.r, .94f), Mathf.Pow(photo.g, .94f), Mathf.Pow(photo.b, .94f), 1f);
                        colour = Color.Lerp(colour, matched, blend);
                        touched++;
                    }
                    if (hair >= .001f)
                    {
                        float grain = .82f + .30f * Mathf.PerlinNoise(point.x * 450f + 100f, point.y * 450f + point.z * 70f);
                        Color shortHair = new Color(.065f,.052f,.041f) * grain;
                        colour = Color.Lerp(colour, shortHair, hair * .90f);
                    }
                    pixels[index] = colour;
                });
                // Bilinear filtering and mip levels read a few texels beyond each UV island; left
                // at the old colour they show as a pale seam line across the jaw and neck.
                Pad(pixels, width, height, painted, Coverage(skin, width, height), 12);
                output = new Texture2D(width, height, TextureFormat.RGBA32, true);
                output.SetPixels(pixels); output.Apply();
                File.WriteAllBytes(Path.Combine(character, "AmjadSkin.png"), output.EncodeToPNG());
                AssetDatabase.ImportAsset("Assets/Resources/Character/AmjadSkin.png", ImportAssetOptions.ForceUpdate);
                TextureImporter importer = AssetImporter.GetAtPath("Assets/Resources/Character/AmjadSkin.png") as TextureImporter;
                if (importer != null)
                {
                    importer.alphaSource = TextureImporterAlphaSource.None;
                    importer.mipmapEnabled = true;
                    importer.maxTextureSize = 2048;
                    importer.SaveAndReimport();
                }
                Debug.Log("Amjad UV appearance baked into the existing head UVs. Updated texels: " + touched);
            }
            finally
            {
                if (baseSkin != null) UnityEngine.Object.DestroyImmediate(baseSkin);
                if (reference != null) UnityEngine.Object.DestroyImmediate(reference);
                if (output != null) UnityEngine.Object.DestroyImmediate(output);
            }
        }

        // Calls back once for every texel covered by the head and neck triangles, with the
        // texel's position on the mesh. Texels on shared edges are visited only once, so
        // blends are never applied twice along triangle seams.
        static bool[] ForEachHeadTexel(MeshData skin, int width, int height, Action<int, Vector3, Vector3> visit)
        {
            bool[] seen = new bool[width * height];
            Vector3[] normals = SmoothNormals(skin);
            for (int triangle = 0; triangle < skin.triangles.Length; triangle += 3)
            {
                int ia = skin.triangles[triangle], ib = skin.triangles[triangle + 1], ic = skin.triangles[triangle + 2];
                Vector3 pa = skin.vertices[ia], pb = skin.vertices[ib], pc = skin.vertices[ic];
                if (Mathf.Max(pa.y, Mathf.Max(pb.y, pc.y)) < .655f || Mathf.Min(pa.y, Mathf.Min(pb.y, pc.y)) > .935f) continue;
                Vector2 a = Vector2.Scale(skin.uv[ia], new Vector2(width - 1, height - 1));
                Vector2 b = Vector2.Scale(skin.uv[ib], new Vector2(width - 1, height - 1));
                Vector2 c = Vector2.Scale(skin.uv[ic], new Vector2(width - 1, height - 1));
                int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
                int maxX = Mathf.Min(width - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
                int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
                int maxY = Mathf.Min(height - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
                float area = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
                if (Mathf.Abs(area) < .0001f) continue;
                for (int y = minY; y <= maxY; y++)
                    for (int x = minX; x <= maxX; x++)
                    {
                        int index = y * width + x;
                        if (seen[index]) continue;
                        float wa = ((b.y - c.y) * (x - c.x) + (c.x - b.x) * (y - c.y)) / area;
                        float wb = ((c.y - a.y) * (x - c.x) + (a.x - c.x) * (y - c.y)) / area;
                        float wc = 1f - wa - wb;
                        if (wa < -.001f || wb < -.001f || wc < -.001f) continue;
                        seen[index] = true;
                        Vector3 normal = (normals[ia] * wa + normals[ib] * wb + normals[ic] * wc).normalized;
                        visit(index, pa * wa + pb * wb + pc * wc, normal);
                    }
            }
            return seen;
        }

        // Vertex normals, welded across UV seams and turned outward (the nose tip faces +z).
        static Vector3[] SmoothNormals(MeshData skin)
        {
            var sums = new System.Collections.Generic.Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(Vector3 v) => new Vector3Int(Mathf.RoundToInt(v.x * 20000f), Mathf.RoundToInt(v.y * 20000f), Mathf.RoundToInt(v.z * 20000f));
            float outward = 0f;
            for (int t = 0; t < skin.triangles.Length; t += 3)
            {
                Vector3 pa = skin.vertices[skin.triangles[t]], pb = skin.vertices[skin.triangles[t + 1]], pc = skin.vertices[skin.triangles[t + 2]];
                Vector3 n = Vector3.Cross(pb - pa, pc - pa);
                Vector3 centre = (pa + pb + pc) / 3f;
                if (centre.z > .13f && Mathf.Abs(centre.x) < .02f && centre.y > .74f && centre.y < .80f) outward += n.z;
                foreach (Vector3 p in new[] { pa, pb, pc })
                {
                    Vector3Int k = Key(p);
                    sums[k] = sums.TryGetValue(k, out Vector3 sum) ? sum + n : n;
                }
            }
            float sign = outward < 0f ? -1f : 1f;
            Vector3[] normals = new Vector3[skin.vertices.Length];
            for (int i = 0; i < normals.Length; i++) normals[i] = (sums[Key(skin.vertices[i])] * sign).normalized;
            return normals;
        }

        // Every texel that any skin triangle covers (padding must never overwrite these).
        static bool[] Coverage(MeshData skin, int width, int height)
        {
            bool[] covered = new bool[width * height];
            for (int triangle = 0; triangle < skin.triangles.Length; triangle += 3)
            {
                Vector2 a = Vector2.Scale(skin.uv[skin.triangles[triangle]], new Vector2(width - 1, height - 1));
                Vector2 b = Vector2.Scale(skin.uv[skin.triangles[triangle + 1]], new Vector2(width - 1, height - 1));
                Vector2 c = Vector2.Scale(skin.uv[skin.triangles[triangle + 2]], new Vector2(width - 1, height - 1));
                float area = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
                if (Mathf.Abs(area) < .0001f) continue;
                int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
                int maxX = Mathf.Min(width - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
                int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
                int maxY = Mathf.Min(height - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
                for (int y = minY; y <= maxY; y++)
                    for (int x = minX; x <= maxX; x++)
                    {
                        float wa = ((b.y - c.y) * (x - c.x) + (c.x - b.x) * (y - c.y)) / area;
                        float wb = ((c.y - a.y) * (x - c.x) + (a.x - c.x) * (y - c.y)) / area;
                        if (wa < -.001f || wb < -.001f || 1f - wa - wb < -.001f) continue;
                        covered[y * width + x] = true;
                    }
            }
            return covered;
        }

        // Grows the painted texels outward, ring by ring, into texels no triangle uses.
        static void Pad(Color[] pixels, int width, int height, bool[] painted, bool[] covered, int rings)
        {
            bool[] filled = (bool[])painted.Clone();
            var targets = new System.Collections.Generic.List<int>();
            var colours = new System.Collections.Generic.List<Color>();
            for (int ring = 0; ring < rings; ring++)
            {
                targets.Clear(); colours.Clear();
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        int index = y * width + x;
                        if (filled[index] || covered[index]) continue;
                        Color sum = Color.black; int count = 0;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = x + dx, ny = y + dy;
                                if (nx < 0 || ny < 0 || nx >= width || ny >= height) continue;
                                int n = ny * width + nx;
                                if (filled[n]) { sum += pixels[n]; count++; }
                            }
                        if (count == 0) continue;
                        targets.Add(index); colours.Add(sum / count);
                    }
                for (int i = 0; i < targets.Count; i++) { pixels[targets[i]] = colours[i]; filled[targets[i]] = true; }
            }
        }

        // Where the front-projected photo applies (the face itself).
        static float FaceMask(Vector3 point)
        {
            float front = SmoothStep(.050f, .105f, point.z);
            float lower = SmoothStep(.694f, .716f, point.y);
            float upper = 1f - SmoothStep(.885f, .915f, point.y);
            float sides = 1f - SmoothStep(.062f, .084f, Mathf.Abs(point.x));
            return front * lower * upper * sides;
        }

        // Short scalp hair painted above the hairline (under the separate hair mesh).
        static float HairMask(Vector3 point)
        {
            float front = SmoothStep(.050f, .105f, point.z);
            float hairStart = Mathf.Lerp(.845f, .905f, front);
            return SmoothStep(hairStart, hairStart + .014f, point.y) * (1f - SmoothStep(.095f, .115f, Mathf.Abs(point.x)));
        }

        // Beard area on the sides of the jaw and under the chin, kept in front of the ears
        // and above the neckline. Mesh units: chin near y .68, ears at y .77-.82, z .03-.06.
        static float BeardMask(Vector3 point)
        {
            // Sideburns reach the hairline just in front of the ear, then the edge drops to the cheek.
            float top = .815f - Mathf.Max(0f, point.z - .06f) * .75f;
            float upper = 1f - SmoothStep(top - .010f, top + .004f, point.y);
            float bottom = .668f + Mathf.Max(0f, .10f - point.z) * .45f;
            float lower = SmoothStep(bottom - .010f, bottom + .010f, point.y);
            float zBack = Mathf.Lerp(.034f, .060f, SmoothStep(.745f, .775f, point.y));
            float back = SmoothStep(zBack, zBack + .014f, point.z);
            return upper * lower * back;
        }

        // Mean colour of the opaque photo pixels whose brightness lies in a range, taken
        // from the bottom part of the image only (bottomShare of its height; rows run upward).
        static Color AverageColor(Color[] pixels, int width, int height, float minLuma, float maxLuma, float bottomShare)
        {
            Color sum = Color.black; int count = 0;
            int rows = Mathf.Clamp(Mathf.RoundToInt(height * bottomShare), 1, height);
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < width; x++)
                {
                    Color c = pixels[y * width + x];
                    if (c.a < .9f) continue;
                    float luma = .3f * c.r + .59f * c.g + .11f * c.b;
                    if (luma < minLuma || luma > maxLuma) continue;
                    sum += c; count++;
                }
            if (count == 0) return new Color(.5f, .4f, .32f, 1f);
            sum /= count; sum.a = 1f;
            return sum;
        }

        static float Hash(int n)
        {
            unchecked
            {
                uint h = (uint)n * 747796405u + 2891336453u;
                h = ((h >> (int)((h >> 28) + 4u)) ^ h) * 277803737u;
                h = (h >> 22) ^ h;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        static float Median(System.Collections.Generic.List<float> values)
        {
            values.Sort();
            return values[values.Count / 2];
        }

        static float SmoothStep(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        static Color Sample(Color[] pixels, int width, int height, float x, float y)
        {
            x = Mathf.Clamp(x, 0f, width - 1f);
            y = Mathf.Clamp(height - 1f - y, 0f, height - 1f);
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            int x1 = Mathf.Min(width - 1, x0 + 1), y1 = Mathf.Min(height - 1, y0 + 1);
            float tx = x - x0, ty = y - y0;
            Color a = Color.Lerp(pixels[y0 * width + x0], pixels[y0 * width + x1], tx);
            Color b = Color.Lerp(pixels[y1 * width + x0], pixels[y1 * width + x1], tx);
            return Color.Lerp(a, b, ty);
        }

        static Texture2D Load(string path)
        {
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path), false))
            {
                UnityEngine.Object.DestroyImmediate(texture);
                throw new InvalidDataException("Cannot decode " + path);
            }
            return texture;
        }

        class MeshData
        {
            public Vector3[] vertices;
            public Vector2[] uv;
            public int[] triangles;
        }

        static string ReadString(BinaryReader reader) => Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));

        static MeshData ReadSkin(string path)
        {
            using (BinaryReader reader = new BinaryReader(File.OpenRead(path)))
            {
                if (reader.ReadInt32() != 3) throw new InvalidDataException("Unsupported character format");
                int bones = reader.ReadInt32();
                for (int i = 0; i < bones; i++)
                {
                    ReadString(reader); reader.ReadInt32();
                    reader.ReadBytes(24);
                }
                int meshes = reader.ReadInt32();
                for (int mesh = 0; mesh < meshes; mesh++)
                {
                    string name = ReadString(reader); reader.ReadInt32();
                    int count = reader.ReadInt32();
                    Vector3[] vertices = new Vector3[count];
                    Vector2[] uv = new Vector2[count];
                    for (int i = 0; i < count; i++)
                    {
                        vertices[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                        uv[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                        reader.ReadBytes(32);
                    }
                    int[] triangles = new int[reader.ReadInt32()];
                    for (int i = 0; i < triangles.Length; i++) triangles[i] = reader.ReadInt32();
                    int shapes = reader.ReadInt32();
                    for (int shape = 0; shape < shapes; shape++)
                    {
                        ReadString(reader); reader.ReadBytes(count * 12);
                    }
                    if (name == "Skin") return new MeshData { vertices = vertices, uv = uv, triangles = triangles };
                }
            }
            throw new InvalidDataException("Skin mesh not found");
        }
    }
}
