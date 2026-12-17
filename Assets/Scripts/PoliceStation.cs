using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace CuratorStudy
{
    public sealed class PoliceStation : MonoBehaviour
    {
        public static readonly Vector3 Reception = new Vector3(0f, 0f, -14.5f);
        public static readonly Vector3[] Destinations =
        {
            Reception,
            new Vector3(-5f, 0f, -8f),
            new Vector3(5f, 0f, -8f),
            new Vector3(5f, 0f, -15.5f)
        };

        Transform shell, decor;
        Material wall, metal, floor, navy, timber, fabric, black, paper, glow, lowerWall, trim, ceiling;
        readonly List<Light> localLights = new List<Light>();
        float nextLightUpdate;

        sealed class DetailBatch
        {
            sealed class MeshData
            {
                public readonly List<Vector3> Vertices = new List<Vector3>();
                public readonly List<Vector2> Uv = new List<Vector2>();
                public readonly List<int> Triangles = new List<int>();
            }

            static readonly Vector3[] FaceNormals = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down };
            static readonly Vector3[] FaceHorizontal = { Vector3.right, Vector3.left, Vector3.back, Vector3.forward, Vector3.right, Vector3.right };
            static readonly Vector3[] FaceVertical = { Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.back, Vector3.forward };
            static readonly Vector2[] FaceCorners = { new Vector2(-1f,-1f), new Vector2(1f,-1f), new Vector2(-1f,1f), new Vector2(1f,1f) };
            readonly Dictionary<Material, MeshData> meshes = new Dictionary<Material, MeshData>();

            MeshData For(Material material)
            {
                if (!meshes.TryGetValue(material, out MeshData data))
                {
                    data = new MeshData();
                    meshes.Add(material, data);
                }
                return data;
            }

            static int Vertex(MeshData data, Vector3 point, Vector2 uv)
            {
                int index = data.Vertices.Count;
                data.Vertices.Add(point);
                data.Uv.Add(uv);
                return index;
            }

            static void Quad(MeshData data, int a, int b, int c, int d)
            {
                data.Triangles.Add(a); data.Triangles.Add(b); data.Triangles.Add(c);
                data.Triangles.Add(b); data.Triangles.Add(d); data.Triangles.Add(c);
            }

            public void Box(Material material, Vector3 center, Vector3 size)
            {
                MeshData data = For(material);
                Vector3 half = size * .5f;
                for (int face = 0; face < 6; face++)
                {
                    Vector3 n = FaceNormals[face], u = FaceHorizontal[face], v = FaceVertical[face];
                    int start = data.Vertices.Count;
                    for (int corner = 0; corner < 4; corner++)
                    {
                        Vector2 c = FaceCorners[corner];
                        Vector3 point = center + Vector3.Scale(n, half)
                            + u * (c.x * Mathf.Abs(Vector3.Dot(u, half)))
                            + v * (c.y * Mathf.Abs(Vector3.Dot(v, half)));
                        Vertex(data, point, c * .5f + Vector2.one * .5f);
                    }
                    Quad(data, start, start + 1, start + 2, start + 3);
                }
            }

            public void Tube(Material material, Vector3 a, Vector3 b, float radius, int segments = 8)
            {
                Vector3 axis = b - a;
                float length = axis.magnitude;
                if (length < .0001f) return;
                axis /= length;
                Vector3 reference = Mathf.Abs(Vector3.Dot(axis, Vector3.up)) > .95f ? Vector3.forward : Vector3.up;
                Vector3 u = Vector3.Cross(axis, reference).normalized;
                Vector3 v = Vector3.Cross(axis, u).normalized;
                MeshData data = For(material);
                int start = data.Vertices.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float angle = i * Mathf.PI * 2f / segments;
                    Vector3 radial = u * Mathf.Cos(angle) + v * Mathf.Sin(angle);
                    Vertex(data, a + radial * radius, new Vector2(i / (float)segments, 0f));
                    Vertex(data, b + radial * radius, new Vector2(i / (float)segments, 1f));
                }
                for (int i = 0; i < segments; i++)
                {
                    int ring = start + i * 2;
                    Quad(data, ring, ring + 2, ring + 1, ring + 3);
                }
                Cap(data, a, u, v, radius, segments, false);
                Cap(data, b, u, v, radius, segments, true);
            }

            static void Cap(MeshData data, Vector3 center, Vector3 u, Vector3 v, float radius, int segments, bool top)
            {
                int middle = Vertex(data, center, new Vector2(.5f,.5f));
                int ring = data.Vertices.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float angle = i * Mathf.PI * 2f / segments;
                    float x = Mathf.Cos(angle), y = Mathf.Sin(angle);
                    Vertex(data, center + (u * x + v * y) * radius, new Vector2(x * .5f + .5f, y * .5f + .5f));
                }
                for (int i = 0; i < segments; i++)
                {
                    if (top)
                    {
                        data.Triangles.Add(middle); data.Triangles.Add(ring + i); data.Triangles.Add(ring + i + 1);
                    }
                    else
                    {
                        data.Triangles.Add(middle); data.Triangles.Add(ring + i + 1); data.Triangles.Add(ring + i);
                    }
                }
            }

            public void Cylinder(Material material, Vector3 center, float radius, float height, int segments = 12)
            {
                Tube(material, center - Vector3.up * (height * .5f), center + Vector3.up * (height * .5f), radius, segments);
            }

            public void Leaf(Material material, Vector3 origin, Vector3 direction, float length, float halfWidth, float roll)
            {
                Vector3 forward = direction.normalized;
                if (forward.sqrMagnitude < .5f) return;
                Vector3 side = Vector3.Cross(Vector3.up, forward);
                if (side.sqrMagnitude < .001f) side = Vector3.right;
                side.Normalize();
                Vector3 normal = Vector3.Cross(forward, side).normalized;
                Quaternion twist = Quaternion.AngleAxis(roll, forward);
                side = twist * side;
                normal = twist * normal;
                MeshData data = For(material);
                const int segments = 6;
                int front = data.Vertices.Count;
                int firstTriangle = data.Triangles.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float t = i / (float)segments;
                    float shape = Mathf.Sin(t * Mathf.PI);
                    float width = Mathf.Max(.0015f, halfWidth * shape * (1f - .18f * t));
                    Vector3 center = origin + forward * (length * t) + normal * (shape * length * .07f - t * t * length * .06f);
                    Vertex(data, center - side * width - normal * (width * .16f), new Vector2(0f,t));
                    Vertex(data, center + normal * (width * .18f), new Vector2(.5f,t));
                    Vertex(data, center + side * width - normal * (width * .16f), new Vector2(1f,t));
                }
                for (int i = 0; i < segments; i++)
                {
                    int a = front + i * 3;
                    Quad(data, a, a + 3, a + 1, a + 4);
                    Quad(data, a + 1, a + 4, a + 2, a + 5);
                }
                int back = data.Vertices.Count;
                int frontVertices = back - front;
                int frontTriangles = data.Triangles.Count - firstTriangle;
                for (int i = 0; i < frontVertices; i++)
                    Vertex(data, data.Vertices[front + i], data.Uv[front + i]);
                for (int i = 0; i < frontTriangles; i += 3)
                {
                    data.Triangles.Add(data.Triangles[firstTriangle + i] - front + back);
                    data.Triangles.Add(data.Triangles[firstTriangle + i + 2] - front + back);
                    data.Triangles.Add(data.Triangles[firstTriangle + i + 1] - front + back);
                }
            }

            public void Flush(string name, Transform parent)
            {
                foreach (KeyValuePair<Material, MeshData> pair in meshes)
                {
                    MeshData data = pair.Value;
                    Mesh mesh = RuntimeAssets.Own(new Mesh { name = name + "Mesh" });
                    mesh.SetVertices(data.Vertices);
                    mesh.SetUVs(0, data.Uv);
                    mesh.SetTriangles(data.Triangles, 0);
                    mesh.RecalculateNormals();
                    mesh.RecalculateTangents();
                    mesh.RecalculateBounds();
                    GameObject go = new GameObject(name + "_" + pair.Key.name);
                    go.transform.SetParent(parent, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = pair.Key;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    renderer.lightProbeUsage = LightProbeUsage.Off;
                    renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
                meshes.Clear();
            }
        }

        public void BuildStation(Material wallMaterial, Material steel, Material floorMaterial)
        {
            shell = new GameObject("StationArchitecture").transform;
            shell.SetParent(transform, false);
            decor = new GameObject("StationDecor").transform;
            decor.SetParent(transform, false);
            if (wallMaterial == null)
            {
                Build.PlasterMaps(out Texture2D wallAlbedo, out Texture2D wallNormal, .4f, InterrogationRoom.WallTint);
                wallMaterial = Build.MatTexScale("StationWall", wallAlbedo, new Vector2(5f,2f), .2f);
                Build.SetBump(wallMaterial, wallNormal, .18f);
            }
            if (floorMaterial == null)
            {
                Build.TileMaps(out Texture2D floorAlbedo, out Texture2D floorNormal, InterrogationRoom.FloorTint, InterrogationRoom.FloorGrout);
                floorMaterial = Build.MatTexScale("StationFloor", floorAlbedo, new Vector2(8f,6.5f), .34f);
                Build.SetBump(floorMaterial, floorNormal, .7f);
            }
            Build.FurnitureWoodMaps(out Texture2D woodAlbedo, out Texture2D woodNormal);
            timber = Build.MatTexScale("StationTimber", woodAlbedo, new Vector2(1.5f,1f), .38f);
            Build.SetBump(timber, woodNormal, .5f);
            Build.FabricMaps(out Texture2D fabricAlbedo, out Texture2D fabricNormal, new Color(.11f,.15f,.19f));
            fabric = Build.MatTexScale("StationFabric", fabricAlbedo, new Vector2(2f,2f), .3f);
            Build.SetBump(fabric, fabricNormal, .6f);
            wall = wallMaterial;
            metal = steel != null ? steel : Build.Mat("StationSteel", new Color(.19f, .20f, .21f), .35f, .5f);
            floor = floorMaterial;
            lowerWall = Build.Mat("StationLowerWall", InterrogationRoom.WainscotColor, 0f,.3f);
            trim = Build.Mat("StationTrim", InterrogationRoom.TrimColor, .05f,.4f);
            navy = Build.Mat("StationNavy", new Color(.07f, .12f, .17f), .1f, .4f);
            ceiling = Build.Mat("StationCeiling", new Color(.86f, .86f, .84f), 0f, .12f);
            black = Build.Mat("StationBlack", new Color(.018f, .025f, .03f), .1f, .25f);
            paper = Build.Mat("StationPaper", new Color(.9f, .89f, .83f), 0f, .15f);
            glow = Build.MatEmissive("StationLight", new Color(.85f, .9f, .92f), Color.white, .7f);
            Architecture();
            ReceptionArea();
            Offices();
            BriefingRoom();
            StaffRoom();
            EvidenceRoom();
            HoldingRoom();
            Observation();
            Washroom();
            Teleporter.WalkArea = Rect.MinMaxRect(-7.55f, -17.55f, 7.55f, 2.55f);
        }

        GameObject Box(string name, Vector3 p, Vector3 size, Material mat, bool collision = true, bool rounded = false)
        {
            return Build.Box(name, shell, p, size, mat, collision);
        }

        void Wall(string name, Vector3 p, Vector3 size) { Box(name, p, size, wall); }
        void FloorPatch(string name, float x, float z, float width, float depth) { Box(name, new Vector3(x, -.025f, z), new Vector3(width, .05f, depth), floor); }

        Transform Area(string name)
        {
            Transform area = new GameObject(name).transform;
            area.SetParent(decor, false);
            return area;
        }

        void Architecture()
        {
            FloorPatch("StationFloor", 0f, -11.55f, 16f, 13f);
            Box("StationCeiling", new Vector3(0f, 3.16f, -11.55f), new Vector3(16f, .12f, 13f), ceiling);
            Wall("StationWest", new Vector3(-8.05f, 1.55f, -11.55f), new Vector3(.1f, 3.1f, 13.1f));
            Wall("StationEast", new Vector3(8.05f, 1.55f, -11.55f), new Vector3(.1f, 3.1f, 13.1f));
            Wall("StationSouth", new Vector3(0f, 1.55f, -18.05f), new Vector3(16.1f, 3.1f, .1f));
            Wall("StationNorthLeft", new Vector3(-5.45f, 1.55f, -5.08f), new Vector3(5.3f, 3.1f, .1f));
            Wall("StationNorthRight", new Vector3(3.45f, 1.55f, -5.08f), new Vector3(9.1f, 3.1f, .1f));
            Wall("StationNorthLintel", new Vector3(-1.95f, 2.75f, -5.08f), new Vector3(1.8f, .7f, .1f));
            Wall("WestPartitionA", new Vector3(-3.35f, 1.55f, -7.25f), new Vector3(.1f, 3.1f, 4.3f));
            Wall("WestPartitionB", new Vector3(-3.35f, 1.55f, -16f), new Vector3(.1f, 3.1f, 4f));
            Wall("EastPartitionA", new Vector3(3.35f, 1.55f, -7.25f), new Vector3(.1f, 3.1f, 4.3f));
            Wall("EastPartitionB", new Vector3(3.35f, 1.55f, -16f), new Vector3(.1f, 3.1f, 4f));
            Wall("WestRoomDivider", new Vector3(-5.7f, 1.55f, -11.5f), new Vector3(4.6f, 3.1f, .1f));
            Wall("EastRoomDividerA", new Vector3(7f, 1.55f, -11.5f), new Vector3(2f, 3.1f, .1f));
            Wall("EastRoomDividerB", new Vector3(4f, 1.55f, -11.5f), new Vector3(1.2f, 3.1f, .1f));
            // Short returns beside the office and briefing doors: the rooms were open to the
            // corridor through a 0.6 m slot between the door frame and the room divider.
            Wall("WestPartitionReturn", new Vector3(-3.35f, 1.55f, -11.17f), new Vector3(.1f, 3.1f, .76f));
            Wall("EastPartitionReturn", new Vector3(3.35f, 1.55f, -11.17f), new Vector3(.1f, 3.1f, .76f));
            // Each leaf slides into a pocket in the wall beside it (slide = +1 or -1 along the
            // frame's x); finishFace is the side of that wall carrying the wainscot.
            Doorway("ReceptionDoor", new Vector3(-1.95f, 0f, -5.12f), 0f, 1.8f, 1.65f, "الاستقبال", true, 1, -1);
            Doorway("OfficeDoor", new Vector3(-3.35f, 0f, -10.1f), 90f, 1.6f, 1.25f, "التحقيقات", true, -1, -1);
            Doorway("BriefingDoor", new Vector3(3.35f, 0f, -10.1f), 90f, 1.6f, 1.25f, "قاعة الإحاطة", true, -1, 1);
            Doorway("HoldingDoor", new Vector3(5.3f, 0f, -11.5f), 0f, 1.6f, 1.25f, "باب الحجز", false, 1, -1);
            for (int z = -7; z >= -17; z -= 3) CeilingLight(new Vector3(0f, 3.02f, z), Color.white, .8f, 6f);
            ArchitecturalFinish();
            CeilingGrid();
        }

        // Suspended-ceiling T-bar grid matching the interview room: without it the station
        // ceiling read as one flat grey slab that seemed to float above the partitions.
        void CeilingGrid()
        {
            Material bar = Build.Mat("CeilingTBar", new Color(.70f,.71f,.70f), .05f, .3f);
            DetailBatch grid = new DetailBatch();
            for (float x = -7.2f; x < 7.5f; x += 1.2f)
            {
                grid.Box(bar, new Vector3(x, 3.094f, -11.55f), new Vector3(.025f, .012f, 12.9f));
                grid.Box(ceiling, new Vector3(x, 3.087f, -11.55f), new Vector3(.012f, .006f, 12.9f));
            }
            for (float z = -17.4f; z < -5.3f; z += 1.2f)
            {
                grid.Box(bar, new Vector3(0f, 3.094f, z), new Vector3(15.9f, .012f, .025f));
                grid.Box(ceiling, new Vector3(0f, 3.087f, z), new Vector3(15.9f, .006f, .012f));
            }
            for (int side = -1; side <= 1; side += 2)
            {
                grid.Box(ceiling, new Vector3(side * 7.97f, 3.075f, -11.55f), new Vector3(.055f, .05f, 13f));
                grid.Box(ceiling, new Vector3(0f, 3.075f, -11.55f + side * 6.47f), new Vector3(16f, .05f, .055f));
            }
            grid.Flush("StationCeilingGrid", decor);
        }

        void FinishWall(DetailBatch finish, Vector3 p, Vector3 size)
        {
            finish.Box(lowerWall,new Vector3(p.x,.45f,p.z),new Vector3(size.x,.78f,size.z));
            finish.Box(trim,new Vector3(p.x,.06f,p.z),new Vector3(size.x,.12f,size.z));
            finish.Box(trim,new Vector3(p.x,.87f,p.z),new Vector3(size.x,.045f,size.z));
            Vector3 profile = size.z > size.x ? new Vector3(.014f,0f,0f) : new Vector3(0f,0f,.014f);
            finish.Box(trim,new Vector3(p.x,.124f,p.z),new Vector3(size.x,.016f,size.z)+profile);
            finish.Box(trim,new Vector3(p.x,.896f,p.z),new Vector3(size.x,.014f,size.z)+profile);
            finish.Box(lowerWall,new Vector3(p.x,.841f,p.z),new Vector3(size.x,.012f,size.z)+profile*.5f);
        }

        void ArchitecturalFinish()
        {
            DetailBatch finish = new DetailBatch();
            FinishWall(finish,new Vector3(-7.988f,0f,-11.55f),new Vector3(.024f,0f,13f));
            FinishWall(finish,new Vector3(7.988f,0f,-11.55f),new Vector3(.024f,0f,13f));
            FinishWall(finish,new Vector3(0f,0f,-17.988f),new Vector3(16f,0f,.024f));
            FinishWall(finish,new Vector3(-5.45f,0f,-5.145f),new Vector3(5.3f,0f,.024f));
            FinishWall(finish,new Vector3(3.45f,0f,-5.145f),new Vector3(9.1f,0f,.024f));
            FinishWall(finish,new Vector3(-3.415f,0f,-7.25f),new Vector3(.024f,0f,4.3f));
            FinishWall(finish,new Vector3(-3.415f,0f,-16f),new Vector3(.024f,0f,4f));
            FinishWall(finish,new Vector3(-3.415f,0f,-11.17f),new Vector3(.024f,0f,.76f));
            FinishWall(finish,new Vector3(3.415f,0f,-11.17f),new Vector3(.024f,0f,.76f));
            FinishWall(finish,new Vector3(3.415f,0f,-7.25f),new Vector3(.024f,0f,4.3f));
            FinishWall(finish,new Vector3(3.415f,0f,-16f),new Vector3(.024f,0f,4f));
            FinishWall(finish,new Vector3(-5.7f,0f,-11.565f),new Vector3(4.6f,0f,.024f));
            FinishWall(finish,new Vector3(7f,0f,-11.565f),new Vector3(2f,0f,.024f));
            FinishWall(finish,new Vector3(4f,0f,-11.565f),new Vector3(1.2f,0f,.024f));
            for (int side = -1; side <= 1; side += 2)
                finish.Box(trim, new Vector3(side * 7.97f, .46f, -17.97f), new Vector3(.045f,.92f,.045f));
            finish.Flush("StationArchitecturalFinish", decor);
        }

        void Doorway(string name, Vector3 position, float yaw, float span, float opening, string label, bool open, int slide, int finishFace)
        {
            Transform frame = Area(name);
            frame.localPosition = position;
            frame.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Build.Box("DoorLintel", frame, new Vector3(0f, 2.55f, 0f), new Vector3(span, .55f, .14f), metal);
            DetailBatch casing = new DetailBatch();
            for (int side = -1; side <= 1; side += 2)
            {
                Build.Box("DoorJamb", frame, new Vector3(side * (opening * .5f + .055f), 1.15f, 0f), new Vector3(.11f, 2.3f, .14f), metal);
                casing.Box(trim, new Vector3(side * (opening * .5f + .13f), 1.17f, 0f), new Vector3(.04f,2.34f,.19f));
                for (int face = -1; face <= 1; face += 2)
                    casing.Box(metal, new Vector3(side * (opening * .5f + .055f), 1.15f, face * .078f), new Vector3(.082f,2.26f,.018f));
            }
            casing.Box(trim, new Vector3(0f,2.32f,0f), new Vector3(opening + .30f,.055f,.19f));
            casing.Box(metal, new Vector3(0f,.006f,0f), new Vector3(opening,.012f,.18f));
            // Pocket: a thickened run of wall the open leaf disappears into. Before, open leaves
            // stood half outside the wall or hung in the next doorway as dark slabs.
            float pocketStart = opening * .5f + .11f, pocketEnd = opening * 1.5f + .24f;
            float pocketX = slide * (pocketStart + pocketEnd) * .5f;
            Build.Box("DoorPocket", frame, new Vector3(pocketX, 1.55f, 0f), new Vector3(pocketEnd - pocketStart, 3.1f, .17f), wall);
            FinishWall(casing, new Vector3(pocketX, 0f, finishFace * .097f), new Vector3(pocketEnd - pocketStart, 0f, .024f));
            casing.Flush(name + "FrameDetail", frame);
            Transform leaf = new GameObject("SlidingDoor").transform;
            leaf.SetParent(frame, false);
            Build.Box("DoorLeaf", leaf, new Vector3(0f, 1.15f, 0f), new Vector3(opening, 2.3f, .075f), navy);
            Material inset = Build.Mat("StationDoorInset", new Color(.105f,.16f,.19f), .08f,.36f);
            // Vision strip: sheened glass rather than flat black, which read as a slot cut in the door.
            Material vision = Build.MatMirrorGlass("StationDoorVision", new Color(.30f,.35f,.38f));
            DetailBatch panels = new DetailBatch();
            for (int face = -1; face <= 1; face += 2)
            {
                float z = face * .044f;
                panels.Box(inset, new Vector3(0f,1.42f,z), new Vector3(opening - .16f,1.34f,.012f));
                panels.Box(metal, new Vector3(0f,.29f,z), new Vector3(opening - .14f,.40f,.014f));
                for (int side = -1; side <= 1; side += 2)
                    panels.Box(trim, new Vector3(side * (opening * .5f - .035f),1.15f,z), new Vector3(.035f,2.18f,.016f));
                float visionX = -opening * .26f;
                panels.Box(metal, new Vector3(visionX,1.57f,z + face * .009f), new Vector3(.16f,.66f,.012f));
                panels.Box(vision, new Vector3(visionX,1.57f,z + face * .017f), new Vector3(.11f,.59f,.009f));
                float pullX = opening * .34f;
                panels.Box(metal, new Vector3(pullX,1.06f,z + face * .009f), new Vector3(.075f,.25f,.012f));
                panels.Box(black, new Vector3(pullX,1.06f,z + face * .017f), new Vector3(.038f,.19f,.009f));
            }
            panels.Flush(name + "LeafDetail", leaf);
            StationDoor door = leaf.gameObject.AddComponent<StationDoor>();
            door.Configure(slide * (opening + .15f), open);
            Interactable interact = leaf.gameObject.AddComponent<Interactable>();
            interact.DisplayName = label;
            interact.OneShot = false;
            interact.ExtraActivate = ray => door.Toggle();
        }

        void ReceptionArea()
        {
            Transform area = Area("ReceptionArea");
            Desk(new Vector3(0f, 0f, -14.8f), true);   // receptionist sits on the south side
            Texture2D logo = Resources.Load<Texture2D>("Station/CidLogo");
            if (logo != null)
            {
                // Hung clear of the dado rail (0.87 m) instead of overlapping it.
                Build.Box("ReceptionLogoBacking", area, new Vector3(-2.1f, 1.62f, -17.99f), new Vector3(1.02f, 1.34f, .025f), navy, false);
                ReferenceAppearance.CreateImage(area,"ReceptionCidLogo",logo,new Vector3(-2.1f,1.62f,-17.97f),Vector3.forward,.9f,1.22f,true);
            }
            // Waiting benches on the visitors' side, facing the desk (they used to stand
            // behind the receptionist).
            Bench(new Vector3(-2.65f, 0f, -12.9f), 90f);
            Bench(new Vector3(2.65f, 0f, -12.9f), -90f);
            Monitor(new Vector3(0f, 1.03f, -14.8f), 0f, 0);
            OfficeSeat(new Vector3(0f,0f,-15.75f),0f);
            Plant(new Vector3(3f, 0f, -17f));
            Plant(new Vector3(-3f, 0f, -17f));
            Build.RoundedBox("ReceptionWallPanelBacking", area, new Vector3(0f,1.35f,-17.966f), new Vector3(2.70f,.92f,.025f), navy,.012f,false);
            DetailBatch backdrop = new DetailBatch();
            for (int i = 0; i < 13; i++)
                backdrop.Box(timber, new Vector3(-1.20f + i * .20f,1.35f,-17.94f), new Vector3(.15f,.84f,.035f));
            backdrop.Box(trim, new Vector3(0f,.885f,-17.935f), new Vector3(2.72f,.035f,.045f));
            backdrop.Box(trim, new Vector3(0f,1.815f,-17.935f), new Vector3(2.72f,.035f,.045f));
            backdrop.Flush("ReceptionWallSlats", area);
            InteriorDetails.WallClock(decor, new Vector3(0f, 2.35f, -18.0f), Vector3.forward, .19f);
            CeilingLight(new Vector3(0f,3.02f,-14.4f),new Color(1f,.96f,.88f),1.15f,7f);
        }

        void Offices()
        {
            Area("Offices");
            Desk(new Vector3(-5.5f, 0f, -7.5f));
            Desk(new Vector3(-5.5f, 0f, -10f));
            Monitor(new Vector3(-5.5f, 1.03f, -7.5f), 180f, 1);
            Monitor(new Vector3(-5.5f, 1.03f, -10f), 180f, 2);
            Cabinet(new Vector3(-7.45f, 0f, -9.3f), 4, 90f);
            OfficeSeat(new Vector3(-5.5f, 0f, -6.65f), 180f);
            OfficeSeat(new Vector3(-5.5f, 0f, -8.95f), 180f);
            WindowWithBlinds(new Vector3(-7.98f, 1.65f, -7.7f), 2.1f);
        }

        void BriefingRoom()
        {
            Area("BriefingRoom");
            Build.RoundedBox("BriefingTable", decor, new Vector3(5.6f, .72f, -8f), new Vector3(3.2f, .10f, 1.35f), timber,.035f);
            for(int x=-1;x<=1;x+=2) for(int z=-1;z<=1;z+=2)
                Build.RoundedBox("BriefingTableLeg",decor,new Vector3(5.6f+x*1.35f,.345f,-8f+z*.48f),new Vector3(.085f,.69f,.085f),metal,.015f);
            Build.RoundedBox("BriefingTableSpine",decor,new Vector3(5.6f,.36f,-8f),new Vector3(2.7f,.07f,.07f),metal,.015f,false);
            Build.RoundedBox("BriefingTableGrommet",decor,new Vector3(5.6f,.774f,-8f),new Vector3(.18f,.008f,.09f),black,.015f,false);
            for (int i = -1; i <= 1; i++)
            {
                OfficeSeat(new Vector3(5.6f + i * .85f, 0f, -6.95f), 180f);
                OfficeSeat(new Vector3(5.6f + i * .85f, 0f, -9.05f), 0f);
            }
            InteriorDetails.WallScreenOff(decor, new Vector3(5.6f, 1.72f, -5.13f), Vector3.back, 1.9f, 1.08f);
            Grounding(new Vector3(5.6f, 0f, -8f), 3.9f, 2.1f, .40f);
            Cabinet(new Vector3(7.45f, 0f, -9.5f), 3, -90f);
        }

        void StaffRoom()
        {
            Area("StaffRoom");
            for (int i = 0; i < 5; i++)
            {
                Vector3 p=new Vector3(-7.35f+i*.55f,0f,-17.65f);
                Build.RoundedBox("Locker",decor,p+new Vector3(0f,1f,0f),new Vector3(.5f,2f,.5f),metal,.018f);
                Build.RoundedBox("LockerDoor",decor,p+new Vector3(0f,1.02f,.255f),new Vector3(.45f,1.88f,.025f),metal,.01f,false);
                Build.RoundedBox("LockerHandle",decor,p+new Vector3(.15f,1.02f,.285f),new Vector3(.025f,.16f,.03f),black,.008f,false);
                for(int vent=0;vent<3;vent++) Build.Box("LockerVent",decor,p+new Vector3(0f,1.62f+vent*.07f,.275f),new Vector3(.28f,.022f,.012f),black,false);
            }
            Bench(new Vector3(-5.5f, 0f, -14.5f));
            Grounding(new Vector3(-6.25f, 0f, -17.55f), 3.2f, .8f, .40f);
        }

        void EvidenceRoom()
        {
            Area("EvidenceRoom");
            Cabinet(new Vector3(7.45f, 0f, -12.7f), 5, -90f);
            Cabinet(new Vector3(7.45f, 0f, -14f), 5, -90f);
            Desk(new Vector3(4.6f, 0f, -13f));
            Build.RoundedBox("EvidenceCarton", decor, new Vector3(4.6f, .92f, -13f), new Vector3(.45f, .28f, .35f), paper,.015f);
            Build.Box("EvidenceCartonTape",decor,new Vector3(4.6f,1.063f,-13f),new Vector3(.07f,.006f,.35f),timber,false);
            Build.RoundedBox("EvidenceCartonLabel",decor,new Vector3(4.6f,.94f,-12.818f),new Vector3(.24f,.10f,.006f),navy,.005f,false);
        }

        void HoldingRoom()
        {
            Transform area = Area("HoldingRoom");
            for (int i = 0; i < 12; i++)
                Build.Cylinder("CellBar", area, new Vector3(3.65f + i * .32f, 1.2f, -15.25f), new Vector3(.035f, 1.2f, .035f), metal);
            Build.RoundedBox("CellTopRail",area,new Vector3(5.41f,2.40f,-15.25f),new Vector3(3.62f,.065f,.07f),metal,.015f);
            Build.RoundedBox("CellBottomRail",area,new Vector3(5.41f,.055f,-15.25f),new Vector3(3.62f,.07f,.07f),metal,.015f);
            Build.Box("CellCrossBar",area,new Vector3(5.41f,1.12f,-15.25f),new Vector3(3.62f,.055f,.09f),metal,false);
            Build.Box("CellHeader",area,new Vector3(5.7f,2.77f,-15.25f),new Vector3(4.6f,.66f,.14f),wall,false);
            Build.Box("CellHeaderTrim",area,new Vector3(5.7f,2.43f,-15.25f),new Vector3(4.6f,.035f,.16f),trim,false);
            Bench(new Vector3(5.8f, 0f, -17.2f));
            CellPrisoner.Create(new Vector3(5.8f, 0f, -17.2f));
        }

        void Observation()
        {
            Area("Observation");
            // Stands on the observation note table, facing the observer at the glass.
            Monitor(new Vector3(4.55f, .966f, 2.2f), 90f, 3);
        }

        void Washroom()
        {
            Area("Washroom");
            Build.RoundedBox("WashBasin", decor, new Vector3(-7.25f, .85f, -13.3f), new Vector3(.65f, .16f, .45f), paper,.045f);
            Build.RoundedBox("BasinBowl",decor,new Vector3(-7.25f,.936f,-13.28f),new Vector3(.43f,.018f,.27f),Build.Mat("BasinInterior",new Color(.32f,.38f,.39f)),.04f,false);
            Build.Box("BasinPipe", decor, new Vector3(-7.25f, .43f, -13.3f), new Vector3(.12f, .75f, .12f), metal);
            Build.Tube("TapStem",decor,new Vector3(-7.25f,.88f,-13.47f),new Vector3(-7.25f,1.10f,-13.47f),.018f,metal);
            Build.Tube("TapSpout",decor,new Vector3(-7.25f,1.10f,-13.47f),new Vector3(-7.25f,1.10f,-13.28f),.018f,metal);
        }

        // The desk is drawn for someone sitting on its north (+z) side; sitterSouth turns it
        // round so the drawers face the sitter and the modesty panel faces visitors.
        void Desk(Vector3 p, bool sitterSouth = false)
        {
            float f = sitterSouth ? -1f : 1f;
            Vector3 At(float x, float y, float z) => p + new Vector3(x * f, y, z * f);
            Material edge = Build.Mat("StationDeskEdge", new Color(.17f,.115f,.075f), 0f,.34f);
            DetailBatch details = new DetailBatch();
            Build.RoundedBox("DeskTop", decor, At(0f, .76f, 0f), new Vector3(1.8f, .09f, .8f), timber,.025f);
            for (int x = -1; x <= 1; x += 2)
            {
                Build.RoundedBox("DeskSide", decor, At(x * .78f, .38f, 0f), new Vector3(.10f, .75f, .72f), timber,.018f);
                details.Box(black, At(x*.78f,.025f,0f), new Vector3(.13f,.05f,.74f));
                details.Box(edge, At(x*.833f,.43f,0f), new Vector3(.009f,.48f,.52f));
                if (sitterSouth)
                    details.Box(navy, At(x*.839f,.43f,0f), new Vector3(.008f,.36f,.40f));
            }
            Build.RoundedBox("DeskModestyPanel",decor,At(0f,.46f,-.31f),new Vector3(1.48f,.46f,.045f),timber,.012f,false);
            details.Box(sitterSouth ? navy : edge, At(0f,.46f,-.337f), new Vector3(1.30f,.32f,.012f));
            if (sitterSouth)
            {
                for (int i = 0; i < 11; i++)
                    details.Box(timber, At(-.55f + i * .11f,.46f,-.347f), new Vector3(.032f,.28f,.012f));
                details.Box(metal, At(0f,.645f,-.346f), new Vector3(1.30f,.014f,.012f));
            }
            for(int i=0;i<2;i++)
            {
                float y = .55f - i * .19f;
                Build.RoundedBox("DeskDrawer",decor,At(.55f,y,.375f),new Vector3(.38f,.17f,.035f),timber,.01f,false);
                details.Box(black, At(.55f,y,.399f), new Vector3(.22f,.065f,.009f));
                details.Tube(metal, At(.46f,y,.423f), At(.64f,y,.423f), .009f);
                for (int side = -1; side <= 1; side += 2)
                    details.Tube(metal, At(.55f + side * .085f,y,.399f), At(.55f + side * .085f,y,.423f), .006f);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                details.Box(edge, At(0f,.76f,side*.397f), new Vector3(1.70f,.045f,.012f));
                details.Box(edge, At(side*.894f,.76f,0f), new Vector3(.012f,.045f,.70f));
            }
            details.Cylinder(black, At(-.58f,.811f,-.22f), .0225f,.01f);
            for (int sheet = 0; sheet < 3; sheet++)
                details.Box(paper, At(-.55f,.823f+sheet*.007f,.05f), new Vector3(.28f,.006f,.36f));
            details.Cylinder(metal, At(.58f,.88f,.05f), .035f,.18f);
            details.Cylinder(black, At(.58f,.971f,.05f), .029f,.004f);
            for (int pen = 0; pen < 3; pen++)
                details.Tube(pen == 1 ? black : navy,
                    At(.58f+(pen-1)*.018f,.91f,.05f+(pen%2)*.012f),
                    At(.58f+(pen-1)*.018f,1.055f+pen*.012f,.05f+(pen%2)*.012f), .0035f, 6);
            details.Flush(sitterSouth ? "ReceptionDeskDetail" : "OfficeDeskDetail", decor);
            Grounding(p, 2.2f, 1.25f, .45f);
        }

        void OfficeSeat(Vector3 p, float yaw)
        {
            Transform chair = new GameObject("OfficeSeat").transform;
            chair.SetParent(decor, false);
            chair.localPosition = p;
            chair.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Material seam = Build.Mat("StationUpholsterySeam", new Color(.065f,.09f,.12f), 0f,.28f);
            DetailBatch details = new DetailBatch();
            Build.RoundedBox("Seat", chair, new Vector3(0f, .45f, 0f), new Vector3(.52f, .11f, .50f), fabric,.04f);
            Build.RoundedBox("SeatCushion", chair, new Vector3(0f,.505f,.01f), new Vector3(.48f,.055f,.45f), fabric,.025f,false);
            var back = Build.RoundedBox("Back", chair, new Vector3(0f, .81f, -.22f), new Vector3(.52f, .60f, .09f), fabric,.035f);
            back.transform.localRotation = Quaternion.Euler(-7f,0f,0f);
            Build.RoundedBox("BackCushion", back.transform, new Vector3(0f,0f,.052f), new Vector3(.45f,.50f,.035f), fabric,.025f,false);
            Build.RoundedBox("SeatMechanism",chair,new Vector3(0f,.37f,0f),new Vector3(.30f,.06f,.28f),black,.015f,false);
            details.Tube(metal,new Vector3(0f,.34f,-.15f),new Vector3(0f,.78f,-.27f),.022f);
            Build.Cylinder("Pedestal", chair, new Vector3(0f, .22f, 0f), new Vector3(.055f, .20f, .055f), metal);
            details.Cylinder(metal, new Vector3(0f,.09f,0f), .06f,.055f);
            for(int i=0;i<5;i++)
            {
                float angle=i*Mathf.PI*2f/5f;
                Vector3 end=new Vector3(Mathf.Sin(angle)*.31f,.055f,Mathf.Cos(angle)*.31f);
                details.Tube(metal,new Vector3(0f,.09f,0f),end,.022f);
                details.Cylinder(black,end+Vector3.down*.025f,.025f,.04f);
            }
            Build.ShadowBlob("SeatShadow", chair, Vector3.zero, new Vector2(.85f, .85f), .40f);
            for(int side=-1;side<=1;side+=2)
            {
                details.Tube(metal,new Vector3(side*.25f,.39f,-.03f),new Vector3(side*.28f,.64f,-.03f),.014f);
                Build.RoundedBox("ArmPad",chair,new Vector3(side*.28f,.65f,.01f),new Vector3(.075f,.055f,.30f),fabric,.02f,false);
                details.Box(seam, new Vector3(side*.225f,.531f,.01f), new Vector3(.008f,.008f,.39f));
            }
            details.Box(seam, new Vector3(0f,.531f,.226f), new Vector3(.40f,.008f,.008f));
            details.Box(seam, new Vector3(0f,.531f,-.206f), new Vector3(.40f,.008f,.008f));
            details.Flush("OfficeSeatDetail", chair);
        }

        void Bench(Vector3 p, float yaw = 0f)
        {
            Transform bench = new GameObject("StationBench").transform;
            bench.SetParent(decor,false); bench.localPosition=p; bench.localRotation=Quaternion.Euler(0f,yaw,0f);
            Material seam = Build.Mat("StationUpholsterySeam", new Color(.065f,.09f,.12f), 0f,.28f);
            DetailBatch details = new DetailBatch();
            for(int side=-1;side<=1;side+=2)
            {
                Build.RoundedBox("BenchSeat",bench,new Vector3(side*.445f,.43f,0f),new Vector3(.87f,.12f,.50f),fabric,.04f);
                var back=Build.RoundedBox("BenchBack",bench,new Vector3(side*.445f,.81f,-.22f),new Vector3(.87f,.58f,.09f),fabric,.035f);
                back.transform.localRotation=Quaternion.Euler(-6f,0f,0f);
                details.Tube(metal,new Vector3(side*.73f,.035f,-.18f),new Vector3(side*.73f,.39f,-.15f),.025f);
                details.Tube(metal,new Vector3(side*.73f,.035f,.18f),new Vector3(side*.73f,.39f,.15f),.025f);
                details.Tube(metal,new Vector3(side*.73f,.31f,-.18f),new Vector3(side*.73f,.92f,-.26f),.018f);
                details.Cylinder(black,new Vector3(side*.73f,.025f,-.18f),.029f,.025f);
                details.Cylinder(black,new Vector3(side*.73f,.025f,.18f),.029f,.025f);
                details.Box(seam,new Vector3(side*.445f,.478f,.246f),new Vector3(.75f,.012f,.008f));
                details.Box(seam,new Vector3(side*.445f,.478f,-.246f),new Vector3(.75f,.012f,.008f));
            }
            Build.RoundedBox("BenchFrame",bench,new Vector3(0f,.34f,0f),new Vector3(1.68f,.055f,.38f),metal,.015f,false);
            details.Flush("StationBenchDetail", bench);
            Build.ShadowBlob("BenchShadow", bench, Vector3.zero, new Vector2(2.1f, .85f), .40f);
        }

        // yaw turns the drawer fronts (local +z) to face into the room.
        void Cabinet(Vector3 p, int drawers, float yaw = 0f)
        {
            Transform cabinet = new GameObject("FilingCabinet").transform;
            cabinet.SetParent(decor, false);
            cabinet.localPosition = p;
            cabinet.localRotation = Quaternion.Euler(0f, yaw, 0f);
            float height = drawers * .34f;
            Material bodyPaint = Build.Mat("StationCabinetEnamel", new Color(.25f,.28f,.28f), .08f,.38f);
            Material facePaint = Build.Mat("StationDrawerEnamel", new Color(.34f,.37f,.36f), .08f,.40f);
            DetailBatch details = new DetailBatch();
            Build.RoundedBox("Cabinet", cabinet, Vector3.up * (height * .5f), new Vector3(.65f, height, .6f), bodyPaint,.018f);
            details.Box(black, new Vector3(0f,.035f,0f), new Vector3(.57f,.07f,.52f));
            details.Box(facePaint, new Vector3(0f,height+.012f,0f), new Vector3(.67f,.024f,.62f));
            for (int side = -1; side <= 1; side += 2)
            {
                details.Box(black, new Vector3(side*.328f,height*.5f,0f), new Vector3(.008f,height-.14f,.48f));
                details.Box(bodyPaint, new Vector3(side*.334f,height*.5f,0f), new Vector3(.006f,height-.20f,.42f));
            }
            Grounding(p, .95f, .9f, .38f);
            for (int i = 0; i < drawers; i++)
            {
                float y=.17f+i*.34f;
                Build.RoundedBox("DrawerFace",cabinet,new Vector3(0f,y,.306f),new Vector3(.585f,.315f,.025f),facePaint,.008f,false);
                details.Box(black,new Vector3(0f,y+.052f,.324f),new Vector3(.25f,.072f,.009f));
                details.Tube(metal,new Vector3(-.09f,y+.055f,.35f),new Vector3(.09f,y+.055f,.35f),.009f);
                for (int side = -1; side <= 1; side += 2)
                    details.Tube(metal,new Vector3(side*.085f,y+.055f,.326f),new Vector3(side*.085f,y+.055f,.35f),.006f);
                details.Box(black,new Vector3(0f,y-.065f,.327f),new Vector3(.16f,.052f,.012f));
                details.Box(paper,new Vector3(0f,y-.065f,.335f),new Vector3(.12f,.025f,.003f));
            }
            details.Flush("FilingCabinetDetail", cabinet);
        }

        void Monitor(Vector3 p, float yaw, int variant)
        {
            Transform monitor = new GameObject("StationMonitor").transform;
            monitor.SetParent(decor, false);
            monitor.localPosition = p;
            monitor.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Build.RoundedBox("MonitorFrame", monitor, Vector3.zero, new Vector3(.55f, .34f, .035f), black,.012f, false);
            Build.RoundedBox("MonitorBack", monitor, new Vector3(0f, 0f, .03f), new Vector3(.34f, .22f, .04f), black,.02f, false);
            Build.Tube("MonitorStand",monitor,new Vector3(0f,-.20f,.06f),new Vector3(0f,-.02f,.05f),.016f,metal);
            Build.RoundedBox("MonitorBase",monitor,new Vector3(0f,-.215f,.055f),new Vector3(.24f,.016f,.17f),metal,.008f,false);
            // An ordinary desktop instead of invented headline text.
            Canvas canvas = UIFactory.WorldCanvas(monitor, new Vector3(0f, .006f, -.0185f), .52f, .30f, 20, "MonitorScreen");
            InteriorDetails.DesktopScreen(canvas, variant);
        }

        void WindowWithBlinds(Vector3 p, float width)
        {
            Build.Box("WindowGlass", decor, p, new Vector3(.025f, 1.25f, width), Build.MatGlass("StationWindow", new Color(.5f, .65f, .72f), .25f), false);
            for (int i = 0; i < 9; i++) Build.Box("BlindSlat", decor, p + new Vector3(.03f, -.55f + i * .14f, 0f), new Vector3(.025f, .025f, width), metal, false);
        }

        void Plant(Vector3 p)
        {
            Build.Cylinder("PlantPot", decor, p + new Vector3(0f, .22f, 0f), new Vector3(.32f, .22f, .32f), timber);
            Grounding(p, .55f, .55f, .40f);
            Build.Cylinder("PlantPotRim",decor,p+new Vector3(0f,.44f,0f),new Vector3(.36f,.025f,.36f),timber,false);
            Build.Cylinder("PlantSoil",decor,p+new Vector3(0f,.466f,0f),new Vector3(.30f,.006f,.30f),Build.Mat("StationSoil",new Color(.055f,.04f,.025f)),false);
            Material green = Build.Mat("StationPlant", new Color(.08f, .25f, .14f),0f,.35f);
            Material young = Build.Mat("StationPlantNewGrowth", new Color(.12f,.30f,.16f),0f,.38f);
            DetailBatch foliage = new DetailBatch();
            for (int i = 0; i < 10; i++)
            {
                float angle = i * 2.399963f;
                float radial = i < 7 ? .12f + (i % 3) * .035f : .055f;
                float height = i < 7 ? .64f + (i % 4) * .07f : .84f + (i - 7) * .065f;
                Vector3 tip = new Vector3(Mathf.Cos(angle)*radial,height,Mathf.Sin(angle)*radial);
                foliage.Tube(green,p+new Vector3(0f,.45f,0f),p+tip,.005f);
                Vector3 direction = new Vector3(Mathf.Cos(angle),i < 7 ? .34f : .72f,Mathf.Sin(angle));
                foliage.Leaf(i % 4 == 0 ? young : green,p+tip,direction,.29f+(i%3)*.035f,.057f+(i%2)*.009f,i%2==0?-16f:12f);
            }
            foliage.Flush("StationPlantFoliage", decor);
        }

        void CeilingLight(Vector3 p, Color tint, float intensity, float range)
        {
            Build.RoundedBox("CeilingLightHousing",decor,p+Vector3.up*.018f,new Vector3(1.28f,.065f,.39f),metal,.018f,false);
            Build.RoundedBox("CeilingLightPanel", decor, p+Vector3.down*.022f, new Vector3(1.16f, .025f, .29f), glow,.012f, false);
            GameObject go = new GameObject("StationLocalLight");
            go.transform.SetParent(decor, false);
            go.transform.localPosition = p + Vector3.down * .08f;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = tint;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            localLights.Add(light);
        }

        void Grounding(Vector3 p, float width, float depth, float strength = .42f)
        {
            Build.ShadowBlob("ContactShade", decor, new Vector3(p.x, 0f, p.z), new Vector2(width, depth), strength);
        }

        void Update()
        {
            if (Time.unscaledTime < nextLightUpdate || PlayerRig.Instance == null) return;
            nextLightUpdate = Time.unscaledTime + 1f;
            Vector3 position = PlayerRig.Instance.HeadPos;
            foreach (Light light in localLights)
                if (light != null) light.enabled = (light.transform.position - position).sqrMagnitude < 144f;
        }

        public void EnableReviewLights()
        {
            foreach (Light light in localLights) if (light != null) { light.enabled = true; light.intensity = 1.15f; }
        }
    }

    public sealed class StationDoor : MonoBehaviour
    {
        public bool IsOpen { get; private set; }
        public bool HasOpenBars { get; private set; }
        Vector3 closedPosition;
        float travel;
        bool moving;

        public void Configure(float distance, bool open)
        {
            closedPosition = transform.localPosition;
            travel = distance;
            SetImmediate(open);
        }

        public void SetImmediate(bool open)
        {
            IsOpen = open;
            transform.localPosition = closedPosition + Vector3.right * (open ? travel : 0f);
        }

        public void Toggle()
        {
            if (!moving) StartCoroutine(Slide(!IsOpen));
        }

        IEnumerator Slide(bool open)
        {
            moving = true;
            Vector3 start = transform.localPosition;
            Vector3 end = closedPosition + Vector3.right * (open ? travel : 0f);
            float t = 0f;
            while (t < .45f)
            {
                t += Time.deltaTime;
                transform.localPosition = Vector3.Lerp(start, end, Mathf.SmoothStep(0f, 1f, t / .45f));
                yield return null;
            }
            IsOpen = open;
            transform.localPosition = end;
            moving = false;
        }
    }

    public sealed class CellPrisoner : MonoBehaviour
    {
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        AudioSource voice;

        public static CellPrisoner Create(Vector3 position)
        {
            GameObject root = new GameObject("CellPrisoner_Samer");
            root.transform.position = position;
            root.transform.rotation = Quaternion.identity;
            CharacterAvatar avatar = root.AddComponent<CharacterAvatar>();
            avatar.Build();
            CellPrisoner prisoner = root.AddComponent<CellPrisoner>();
            Interactable interact = root.AddComponent<Interactable>();
            interact.DisplayName = "سامر — سجين في الانتظار";
            interact.OneShot = false;
            interact.ExtraActivate = ray => prisoner.Speak("greeting");
            return prisoner;
        }

        void Awake()
        {
            voice = gameObject.AddComponent<AudioSource>();
            voice.spatialBlend = 1f;
            voice.maxDistance = 6f;
            foreach (string id in new[] { "greeting", "welfare", "waiting" }) clips[id] = Resources.Load<AudioClip>("CellPrisoner/" + id);
        }

        public void Speak(string id)
        {
            clips.TryGetValue(id, out AudioClip clip);
            if (clip == null) return;
            voice.clip = clip;
            voice.Play();
            SubtitleManager.Instance?.SayImmediate("سامر: " + (id == "greeting" ? "مرحبًا. هل تعرف متى سيسمعون كلامي؟" : id == "welfare" ? "أنا بخير، لكن الانتظار طويل." : "ما زلت أنتظر منذ الصباح."), clip.length + 1f);
        }
    }
}
