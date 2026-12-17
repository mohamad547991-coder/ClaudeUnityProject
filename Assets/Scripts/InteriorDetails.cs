using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace CuratorStudy
{
    // Small, believable interior pieces shared by the interview room and the station.
    // None of them carries invented wall text: real interview rooms and offices show
    // clocks, acoustic panels, switched-off screens and ordinary computer desktops.
    public static class InteriorDetails
    {
        /// <summary>Round wall clock with a layered bezel, sixty batched markers and a glass lens.</summary>
        public static void WallClock(Transform parent, Vector3 position, Vector3 facing, float radius = .17f)
        {
            Transform clock = new GameObject("WallClock").transform;
            clock.SetParent(parent, false);
            clock.localPosition = position;
            clock.localRotation = Quaternion.LookRotation(facing.normalized, Vector3.up);
            Material bezel = Build.Mat("ClockBezel", new Color(.028f, .032f, .038f), .15f, .62f);
            Material bezelEdge = Build.Mat("ClockBezelEdge", new Color(.10f, .115f, .13f), .15f, .72f);
            Material face = Build.Mat("ClockFaceWhite", new Color(.93f, .93f, .90f), 0f, .24f);
            Material ink = Build.Mat("ClockInk", new Color(.018f, .020f, .024f), 0f, .24f);
            Material accent = Build.Mat("ClockSecondHand", new Color(.62f, .07f, .045f), 0f, .34f);
            Material glass = Build.MatGlass("ClockGlass", new Color(.78f, .86f, .90f), .055f, .96f);
            DetailMesh mesh = new DetailMesh(6);
            RevolvedProfile(mesh, 0, new[]
            {
                new Vector2(radius * 1.04f, .003f),
                new Vector2(radius * 1.09f, .006f),
                new Vector2(radius * 1.10f, .012f),
                new Vector2(radius * 1.10f, .025f),
                new Vector2(radius * 1.075f, .034f),
                new Vector2(radius * .955f, .041f),
                new Vector2(radius * .915f, .036f),
                new Vector2(radius * .915f, .023f),
                new Vector2(radius * .94f, .015f)
            }, 48);
            Disc(mesh, 0, new Vector3(0f, 0f, .003f), radius * 1.04f, 48, false);
            RevolvedProfile(mesh, 1, new[]
            {
                new Vector2(radius * .957f, .037f),
                new Vector2(radius * .957f, .040f),
                new Vector2(radius * .946f, .0435f),
                new Vector2(radius * .930f, .042f),
                new Vector2(radius * .925f, .038f),
                new Vector2(radius * .936f, .035f)
            }, 48);
            Disc(mesh, 2, new Vector3(0f, 0f, .030f), radius * .925f, 48, true);
            for (int i = 0; i < 60; i++)
            {
                float angle = i * 6f * Mathf.Deg2Rad;
                Vector3 direction = new Vector3(-Mathf.Sin(angle), Mathf.Cos(angle), 0f);
                Vector3 across = new Vector3(direction.y, -direction.x, 0f);
                bool quarter = i % 15 == 0;
                bool hour = i % 5 == 0;
                float length = radius * (quarter ? .19f : hour ? .13f : .065f);
                float width = radius * (quarter ? .055f : hour ? .034f : .013f);
                Vector3 center = direction * (radius * .885f - length * .5f) + new Vector3(0f, 0f, .0312f);
                OrientedRectangle(mesh, 3, center, across, direction, width, length);
            }
            Hand(mesh, 3, 305f, radius * .53f, radius * .066f, radius * .14f, .0345f);
            Hand(mesh, 3, 60f, radius * .79f, radius * .042f, radius * .12f, .037f);
            Hand(mesh, 4, 200f, radius * .82f, radius * .014f, radius * .20f, .0395f);
            Disc(mesh, 3, new Vector3(0f, 0f, .0406f), radius * .055f, 24, true);
            Disc(mesh, 4, new Vector3(0f, 0f, .0413f), radius * .025f, 16, true);
            Lens(mesh, 5, new Vector3(0f, 0f, .044f), radius * .915f, radius * .018f, 48, 3);
            mesh.Finish(clock.gameObject, new[] { bezel, bezelEdge, face, ink, accent, glass });
        }

        /// <summary>Fabric-wrapped acoustic panel with a radiused substrate, rolled edge and fabric welt.</summary>
        public static void AcousticPanel(Transform parent, Vector3 position, Vector3 facing, float width, float height, Material fabric, Material frame)
        {
            Transform panel = new GameObject("AcousticPanel").transform;
            panel.SetParent(parent, false);
            panel.localPosition = position;
            panel.localRotation = Quaternion.LookRotation(facing.normalized, Vector3.up);
            DetailMesh mesh = new DetailMesh(2);
            RoundedSlab(mesh, 0, new Vector3(0f, 0f, .013f), new Vector3(width + .02f, height + .02f, .026f), .006f, .002f);
            RoundedSlab(mesh, 1, new Vector3(0f, 0f, .034f), new Vector3(width, height, .036f), .014f, .005f);
            RoundedWelt(mesh, 1, new Vector3(0f, 0f, .0518f), new Vector2(width, height), .014f, .010f, .0008f);
            mesh.Finish(panel.gameObject, new[] { frame, fabric });
        }

        /// <summary>A wall-mounted display with a slim radiused bezel, static glass sheen and standby LED.</summary>
        public static void WallScreenOff(Transform parent, Vector3 position, Vector3 facing, float width, float height)
        {
            Transform screen = new GameObject("WallDisplay").transform;
            screen.SetParent(parent, false);
            screen.localPosition = position;
            screen.localRotation = Quaternion.LookRotation(facing.normalized, Vector3.up);
            Material bezel = Build.Mat("DisplayBezel", new Color(.025f, .028f, .033f), .10f, .52f);
            Material bezelEdge = Build.Mat("DisplayBezelEdge", new Color(.065f, .070f, .078f), .15f, .62f);
            Material glass = Build.MatMirrorGlass("DisplayGlassOffSheen", new Color(.025f, .030f, .040f));
            Material mount = Build.Mat("DisplayMount", new Color(.10f, .10f, .11f), .1f, .4f);
            Material standby = Build.MatEmissive("DisplayStandbyRed", new Color(.4f, .03f, .02f), new Color(1f, .15f, .08f), .6f);
            DetailMesh mesh = new DetailMesh(5);
            RoundedSlab(mesh, 0, new Vector3(0f, 0f, .015f), new Vector3(width * .35f, height * .35f, .03f), .008f, .002f);
            RoundedSlab(mesh, 1, new Vector3(0f, 0f, .045f), new Vector3(width, height, .035f), .01f, .004f);
            Vector2 glassSize = new Vector2(width - .03f, height - .042f);
            RoundedSlab(mesh, 3, new Vector3(0f, .006f, .0635f), new Vector3(glassSize.x, glassSize.y, .002f), .006f, .0006f);
            RoundedWelt(mesh, 2, new Vector3(0f, .006f, .0633f), glassSize, .006f, 0f, .0008f);
            Vector3 led = new Vector3(width * .42f, -height * .5f + .012f, .0632f);
            Disc(mesh, 2, led, .0048f, 16, true);
            Lens(mesh, 4, new Vector3(led.x, led.y, .0638f), .0032f, .0011f, 16, 2);
            mesh.Finish(screen.gameObject, new[] { mount, bezel, bezelEdge, glass, standby });
        }

        sealed class DetailMesh
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Vector3> normals = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int>[] groups;

            public DetailMesh(int materialCount)
            {
                groups = new List<int>[materialCount];
                for (int i = 0; i < materialCount; i++) groups[i] = new List<int>();
            }

            public int VertexCount { get { return vertices.Count; } }

            public int Vertex(Vector3 position, Vector3 normal, Vector2 texture)
            {
                int index = vertices.Count;
                vertices.Add(position);
                normals.Add(normal.normalized);
                uv.Add(texture);
                return index;
            }

            public void Triangle(int material, int a, int b, int c)
            {
                groups[material].Add(a);
                groups[material].Add(b);
                groups[material].Add(c);
            }

            public void Finish(GameObject target, Material[] materials)
            {
                Mesh mesh = RuntimeAssets.Own(new Mesh { name = target.name + "Mesh" });
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uv);
                mesh.subMeshCount = groups.Length;
                for (int i = 0; i < groups.Length; i++) mesh.SetTriangles(groups[i], i);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                target.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = target.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = materials;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        struct RoundedLoop
        {
            public Vector3[] Points;
            public Vector2[] Outward;
            public float[] Distance;
            public float Perimeter;
        }

        static void Quad(DetailMesh mesh, int material, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            int start = mesh.Vertex(a, normal, new Vector2(0f, 0f));
            mesh.Vertex(b, normal, new Vector2(1f, 0f));
            mesh.Vertex(c, normal, new Vector2(1f, 1f));
            mesh.Vertex(d, normal, new Vector2(0f, 1f));
            mesh.Triangle(material, start, start + 1, start + 2);
            mesh.Triangle(material, start, start + 2, start + 3);
        }

        static void Disc(DetailMesh mesh, int material, Vector3 center, float radius, int segments, bool front)
        {
            Vector3 normal = front ? Vector3.forward : Vector3.back;
            int middle = mesh.Vertex(center, normal, new Vector2(.5f, .5f));
            int ring = mesh.VertexCount;
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                float x = Mathf.Cos(angle), y = Mathf.Sin(angle);
                mesh.Vertex(center + new Vector3(x * radius, y * radius, 0f), normal, new Vector2(x * .5f + .5f, y * .5f + .5f));
            }
            for (int i = 0; i < segments; i++)
            {
                if (front) mesh.Triangle(material, middle, ring + i, ring + i + 1);
                else mesh.Triangle(material, middle, ring + i + 1, ring + i);
            }
        }

        static void Lens(DetailMesh mesh, int material, Vector3 center, float radius, float bulge, int segments, int rings)
        {
            int middle = mesh.Vertex(center + Vector3.forward * bulge, Vector3.forward, new Vector2(.5f, .5f));
            int[][] ringsIndices = new int[rings][];
            float radiusSquared = radius * radius;
            for (int ring = 1; ring <= rings; ring++)
            {
                float r = radius * ring / rings;
                float z = bulge * (1f - r * r / radiusSquared);
                ringsIndices[ring - 1] = new int[segments + 1];
                for (int i = 0; i <= segments; i++)
                {
                    float angle = i * Mathf.PI * 2f / segments;
                    float x = Mathf.Cos(angle) * r, y = Mathf.Sin(angle) * r;
                    Vector3 normal = new Vector3(2f * bulge * x / radiusSquared, 2f * bulge * y / radiusSquared, 1f);
                    ringsIndices[ring - 1][i] = mesh.Vertex(center + new Vector3(x, y, z), normal,
                        new Vector2(x / radius * .5f + .5f, y / radius * .5f + .5f));
                }
            }
            for (int i = 0; i < segments; i++)
                mesh.Triangle(material, middle, ringsIndices[0][i], ringsIndices[0][i + 1]);
            for (int ring = 1; ring < rings; ring++)
                for (int i = 0; i < segments; i++)
                {
                    int a = ringsIndices[ring - 1][i], b = ringsIndices[ring][i];
                    int c = ringsIndices[ring][i + 1], d = ringsIndices[ring - 1][i + 1];
                    mesh.Triangle(material, a, b, c);
                    mesh.Triangle(material, a, c, d);
                }
        }

        static void RevolvedProfile(DetailMesh mesh, int material, Vector2[] profile, int segments)
        {
            Vector2[] sideNormals = new Vector2[profile.Length];
            for (int i = 0; i < profile.Length; i++)
            {
                Vector2 delta = profile[(i + 1) % profile.Length] - profile[i];
                sideNormals[i] = new Vector2(delta.y, -delta.x).normalized;
            }
            int[,] indices = new int[profile.Length + 1, segments + 1];
            for (int p = 0; p <= profile.Length; p++)
            {
                int index = p % profile.Length;
                Vector2 normal = (sideNormals[index] + sideNormals[(index + profile.Length - 1) % profile.Length]).normalized;
                for (int i = 0; i <= segments; i++)
                {
                    float angle = i * Mathf.PI * 2f / segments;
                    float x = Mathf.Cos(angle), y = Mathf.Sin(angle);
                    Vector3 position = new Vector3(profile[index].x * x, profile[index].x * y, profile[index].y);
                    indices[p, i] = mesh.Vertex(position, new Vector3(normal.x * x, normal.x * y, normal.y),
                        new Vector2(i / (float)segments, p / (float)profile.Length));
                }
            }
            for (int p = 0; p < profile.Length; p++)
                for (int i = 0; i < segments; i++)
                {
                    mesh.Triangle(material, indices[p, i], indices[p, i + 1], indices[p + 1, i + 1]);
                    mesh.Triangle(material, indices[p, i], indices[p + 1, i + 1], indices[p + 1, i]);
                }
        }

        static void OrientedRectangle(DetailMesh mesh, int material, Vector3 center, Vector3 across, Vector3 along, float width, float length)
        {
            Vector3 x = across * (width * .5f), y = along * (length * .5f);
            Quad(mesh, material, center - x - y, center + x - y, center + x + y, center - x + y, Vector3.forward);
        }

        static void Hand(DetailMesh mesh, int material, float degrees, float length, float width, float tail, float frontZ)
        {
            float angle = degrees * Mathf.Deg2Rad;
            Vector3 along = new Vector3(-Mathf.Sin(angle), Mathf.Cos(angle), 0f);
            Vector3 across = new Vector3(along.y, -along.x, 0f);
            Vector2[] shape =
            {
                new Vector2(-width * .38f, -tail),
                new Vector2(width * .38f, -tail),
                new Vector2(width * .50f, length * .18f),
                new Vector2(0f, length),
                new Vector2(-width * .50f, length * .18f)
            };
            int[] front = new int[shape.Length];
            int[] back = new int[shape.Length];
            for (int i = 0; i < shape.Length; i++)
            {
                Vector3 point = across * shape[i].x + along * shape[i].y;
                Vector2 texture = new Vector2(shape[i].x / width + .5f, shape[i].y / length);
                front[i] = mesh.Vertex(point + Vector3.forward * frontZ, Vector3.forward, texture);
                back[i] = mesh.Vertex(point + Vector3.forward * (frontZ - .0012f), Vector3.back, texture);
            }
            for (int i = 1; i < shape.Length - 1; i++)
            {
                mesh.Triangle(material, front[0], front[i], front[i + 1]);
                mesh.Triangle(material, back[0], back[i + 1], back[i]);
            }
            for (int i = 0; i < shape.Length; i++)
            {
                int next = (i + 1) % shape.Length;
                Vector3 a = across * shape[i].x + along * shape[i].y + Vector3.forward * frontZ;
                Vector3 b = across * shape[next].x + along * shape[next].y + Vector3.forward * frontZ;
                Vector3 edge = (b - a).normalized;
                Vector3 normal = new Vector3(edge.y, -edge.x, 0f);
                Quad(mesh, material, a, a - Vector3.forward * .0012f, b - Vector3.forward * .0012f, b, normal);
            }
        }

        static RoundedLoop MakeRoundedLoop(Vector3 center, Vector2 halfSize, float radius, float inset, float z)
        {
            const int cornerSegments = 4;
            float halfWidth = halfSize.x - inset, halfHeight = halfSize.y - inset;
            float r = Mathf.Max(.0001f, radius - inset);
            Vector2[] corners =
            {
                new Vector2(halfWidth - r, -halfHeight + r),
                new Vector2(halfWidth - r, halfHeight - r),
                new Vector2(-halfWidth + r, halfHeight - r),
                new Vector2(-halfWidth + r, -halfHeight + r)
            };
            RoundedLoop loop = new RoundedLoop
            {
                Points = new Vector3[4 * (cornerSegments + 1)],
                Outward = new Vector2[4 * (cornerSegments + 1)],
                Distance = new float[4 * (cornerSegments + 1)]
            };
            int index = 0;
            for (int corner = 0; corner < 4; corner++)
                for (int segment = 0; segment <= cornerSegments; segment++)
                {
                    float angle = (-90f + corner * 90f + segment * 90f / cornerSegments) * Mathf.Deg2Rad;
                    Vector2 outward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    Vector2 point = corners[corner] + outward * r;
                    loop.Points[index] = new Vector3(center.x + point.x, center.y + point.y, z);
                    loop.Outward[index] = outward;
                    if (index > 0) loop.Distance[index] = loop.Distance[index - 1] + Vector3.Distance(loop.Points[index - 1], loop.Points[index]);
                    index++;
                }
            loop.Perimeter = loop.Distance[loop.Points.Length - 1] + Vector3.Distance(loop.Points[loop.Points.Length - 1], loop.Points[0]);
            return loop;
        }

        static void RoundedSlab(DetailMesh mesh, int material, Vector3 center, Vector3 size, float radius, float bevel)
        {
            Vector3 half = size * .5f;
            radius = Mathf.Clamp(radius, .001f, Mathf.Min(half.x, half.y));
            bevel = Mathf.Clamp(bevel, .0001f, Mathf.Min(half.z * .9f, radius * .75f));
            float back = center.z - half.z, front = center.z + half.z;
            float[] insets = { bevel, 0f, 0f, bevel };
            float[] depths = { back, back + bevel, front - bevel, front };
            RoundedLoop[] loops = new RoundedLoop[4];
            for (int i = 0; i < loops.Length; i++)
                loops[i] = MakeRoundedLoop(center, new Vector2(half.x, half.y), radius, insets[i], depths[i]);
            for (int strip = 0; strip < 3; strip++)
            {
                RoundedLoop a = loops[strip], b = loops[strip + 1];
                int count = a.Points.Length;
                int[] lower = new int[count + 1], upper = new int[count + 1];
                float dz = depths[strip + 1] - depths[strip];
                float nz = insets[strip + 1] - insets[strip];
                for (int i = 0; i <= count; i++)
                {
                    int index = i % count;
                    Vector2 outward = (a.Outward[index] + b.Outward[index]).normalized;
                    Vector3 normal = new Vector3(outward.x * dz, outward.y * dz, nz).normalized;
                    float distanceA = i == count ? a.Perimeter : a.Distance[index];
                    float distanceB = i == count ? b.Perimeter : b.Distance[index];
                    lower[i] = mesh.Vertex(a.Points[index], normal,
                        new Vector2(distanceA / size.x, (a.Points[index].z - center.z) / size.y + .5f));
                    upper[i] = mesh.Vertex(b.Points[index], normal,
                        new Vector2(distanceB / size.x, (b.Points[index].z - center.z) / size.y + .5f));
                }
                for (int i = 0; i < count; i++)
                {
                    mesh.Triangle(material, lower[i], lower[i + 1], upper[i + 1]);
                    mesh.Triangle(material, lower[i], upper[i + 1], upper[i]);
                }
            }
            RoundedCap(mesh, material, loops[3], center, size, true);
            RoundedCap(mesh, material, loops[0], center, size, false);
        }

        static void RoundedCap(DetailMesh mesh, int material, RoundedLoop loop, Vector3 center, Vector3 size, bool front)
        {
            Vector3 normal = front ? Vector3.forward : Vector3.back;
            Vector3 middlePoint = new Vector3(center.x, center.y, loop.Points[0].z);
            int middle = mesh.Vertex(middlePoint, normal, new Vector2(.5f, .5f));
            int[] ring = new int[loop.Points.Length + 1];
            for (int i = 0; i <= loop.Points.Length; i++)
            {
                Vector3 point = loop.Points[i % loop.Points.Length];
                ring[i] = mesh.Vertex(point, normal, new Vector2((point.x - center.x) / size.x + .5f, (point.y - center.y) / size.y + .5f));
            }
            for (int i = 0; i < loop.Points.Length; i++)
            {
                if (front) mesh.Triangle(material, middle, ring[i], ring[i + 1]);
                else mesh.Triangle(material, middle, ring[i + 1], ring[i]);
            }
        }

        static void RoundedWelt(DetailMesh mesh, int material, Vector3 center, Vector2 size, float radius, float inset, float thickness)
        {
            const int sides = 6;
            RoundedLoop loop = MakeRoundedLoop(center, size * .5f, radius, inset, center.z);
            int count = loop.Points.Length;
            int[,] indices = new int[count + 1, sides + 1];
            for (int i = 0; i <= count; i++)
            {
                int index = i % count;
                float distance = i == count ? loop.Perimeter : loop.Distance[index];
                Vector3 outward = new Vector3(loop.Outward[index].x, loop.Outward[index].y, 0f);
                for (int side = 0; side <= sides; side++)
                {
                    float angle = side * Mathf.PI * 2f / sides;
                    Vector3 normal = outward * Mathf.Cos(angle) + Vector3.forward * Mathf.Sin(angle);
                    indices[i, side] = mesh.Vertex(loop.Points[index] + normal * thickness, normal,
                        new Vector2(distance / size.x, side / (float)sides));
                }
            }
            for (int i = 0; i < count; i++)
                for (int side = 0; side < sides; side++)
                {
                    mesh.Triangle(material, indices[i, side], indices[i + 1, side], indices[i + 1, side + 1]);
                    mesh.Triangle(material, indices[i, side], indices[i + 1, side + 1], indices[i, side + 1]);
                }
        }

        /// <summary>
        /// Draws an ordinary operating-system desktop on a monitor canvas: wallpaper,
        /// taskbar, and two application windows with placeholder lines instead of text.
        /// </summary>
        public static void DesktopScreen(Canvas canvas, int variant)
        {
            Color wallpaper = variant % 2 == 0 ? new Color(.10f, .22f, .34f) : new Color(.12f, .26f, .30f);
            Rect(canvas, wallpaper, Vector2.zero, Vector2.one);
            Rect(canvas, new Color(1f, 1f, 1f, .05f), new Vector2(0f, .55f), new Vector2(1f, 1f));
            Rect(canvas, new Color(.05f, .06f, .08f, .92f), Vector2.zero, new Vector2(1f, .085f));
            Rect(canvas, new Color(.30f, .62f, .92f), new Vector2(.015f, .018f), new Vector2(.045f, .068f));
            for (int i = 0; i < 4; i++)
                Rect(canvas, new Color(.75f, .80f, .86f, .55f), new Vector2(.08f + i * .045f, .022f), new Vector2(.11f + i * .045f, .064f));
            Rect(canvas, new Color(.85f, .88f, .9f, .6f), new Vector2(.88f, .03f), new Vector2(.975f, .056f));
            Window(canvas, new Vector2(.06f, .17f), new Vector2(.66f, .90f), variant);
            Window(canvas, new Vector2(.52f, .12f), new Vector2(.95f, .62f), variant + 1);
        }

        static void Window(Canvas canvas, Vector2 min, Vector2 max, int variant)
        {
            Rect(canvas, new Color(0f, 0f, 0f, .25f), min + new Vector2(.006f, -.012f), max + new Vector2(.006f, -.012f));
            Rect(canvas, new Color(.95f, .96f, .97f), min, max);
            float bar = (max.y - min.y) * .11f;
            Rect(canvas, variant % 2 == 0 ? new Color(.17f, .36f, .58f) : new Color(.22f, .25f, .29f), new Vector2(min.x, max.y - bar), max);
            float width = max.x - min.x, height = max.y - min.y - bar;
            // A table of placeholder rows (no fake words).
            int rows = 6;
            for (int r = 0; r < rows; r++)
            {
                float y0 = min.y + height * (.86f - r * .14f);
                float shade = r == 0 ? .55f : .78f;
                Color line = new Color(shade, shade + .02f, shade + .04f);
                float lengthA = .30f + .25f * Mathf.PerlinNoise(variant * 3.1f, r * .7f);
                float lengthB = .15f + .20f * Mathf.PerlinNoise(r * 1.3f, variant * .9f);
                Rect(canvas, line, new Vector2(min.x + width * .05f, y0), new Vector2(min.x + width * (.05f + lengthA), y0 + height * .055f));
                Rect(canvas, line, new Vector2(min.x + width * .58f, y0), new Vector2(min.x + width * (.58f + lengthB), y0 + height * .055f));
            }
        }

        static Image Rect(Canvas canvas, Color color, Vector2 min, Vector2 max)
        {
            GameObject go = new GameObject("ScreenShape");
            go.transform.SetParent(canvas.transform, false);
            Image image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = min; rt.anchorMax = max;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            return image;
        }
    }
}
