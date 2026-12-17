using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace CuratorStudy
{
    public static class DetaineeProfile
    {
        public const string Name = "Amjad Yusuf";
        public const string ArabicName = "أمجد يوسف";
        public const int Age = 42;
        public const string Occupation = "Former intelligence officer";
        public const string CaseId = "CID-03 / CUSTODY INTERVIEW";
    }

    public class CaseDossier : Grabbable { }

    public static class InterviewProps
    {
        static Texture2D grilleTexture;

        public static void Create()
        {
            Material leather = PropSurface("DossierLeather", new Color(0.07f,0.13f,0.16f), 0.30f, 0.10f, 0.35f);
            Material paper = PropSurface("FilePaper", new Color(0.92f,0.91f,0.85f), 0.12f, 0.035f, 0.08f, true);
            Material clip = Build.Mat("FileClip", new Color(0.42f,0.45f,0.46f), 0.65f, 0.38f);
            GameObject file = new GameObject("SuspectDossier_Grabbable");
            file.transform.SetPositionAndRotation(new Vector3(0.23f,0.847f,0.74f),Quaternion.Euler(90f,0f,-4f));
            GameObject clipboard = Build.Box("Clipboard",file.transform,Vector3.zero,new Vector3(0.30f,0.40f,0.012f),leather);
            clipboard.GetComponent<Renderer>().enabled = false;
            Build.RoundedBox("FolderCover", file.transform, new Vector3(0f,0f,0.0004f), new Vector3(0.304f,0.404f,0.0124f), leather, 0.004f, false);
            Build.RoundedBox("FolderSpine", file.transform, new Vector3(-0.148f,0f,-0.002f), new Vector3(0.012f,0.396f,0.010f), leather, 0.003f, false);
            Build.Box("PaperStackLower",file.transform,new Vector3(0.0015f,-0.0012f,-0.0069f),new Vector3(0.280f,0.375f,0.0012f),paper,false);
            Build.Box("PaperStackMiddle",file.transform,new Vector3(-0.0008f,0.0006f,-0.0075f),new Vector3(0.280f,0.375f,0.0012f),paper,false);
            Build.Box("Paper",file.transform,new Vector3(0f,0f,-0.008f),new Vector3(0.28f,0.375f,0.003f),paper,false);
            GameObject clipBase = Build.Box("Clip",file.transform,new Vector3(0f,0.192f,-0.013f),new Vector3(0.09f,0.018f,0.012f),clip,false);
            clipBase.GetComponent<Renderer>().enabled = false;
            Build.RoundedBox("ClipFace", file.transform, new Vector3(0f,0.192f,-0.0132f), new Vector3(0.092f,0.020f,0.0124f), clip, 0.003f, false);
            Build.Cylinder("ClipRivet", file.transform, new Vector3(-0.032f,0.192f,-0.020f), new Vector3(0.006f,0.0015f,0.006f), clip, false).transform.localRotation = Quaternion.Euler(90f,0f,0f);
            Build.Cylinder("ClipRivet", file.transform, new Vector3(0.032f,0.192f,-0.020f), new Vector3(0.006f,0.0015f,0.006f), clip, false).transform.localRotation = Quaternion.Euler(90f,0f,0f);
            Canvas canvas = UIFactory.WorldCanvas(file.transform,new Vector3(0f,0f,-0.011f),0.27f,0.36f,12,"DetaineeFileText");
            Texture2D reference = Resources.Load<Texture2D>("Character/AmjadReference");
            if (reference != null) ReferenceAppearance.CreateImage(file.transform,"AmjadDossierPhoto",reference,new Vector3(-.066f,.095f,-.018f),Vector3.forward,.112f,.135f);
            Color ink = new Color(0.04f,0.09f,0.13f);
            UIFactory.Text(canvas,"ملف الموقوف",57,ink,new Vector2(0.05f,0.88f),new Vector2(0.95f,0.98f),TextAnchor.MiddleRight,true);
            UIFactory.Text(canvas,DetaineeProfile.CaseId,26,ink,new Vector2(0.05f,0.81f),new Vector2(0.95f,0.88f),TextAnchor.MiddleLeft);
            UIFactory.Text(canvas,"الاسم: " + DetaineeProfile.ArabicName + "\nالصفة: ضابط سابق في مخابرات نظام الأسد\nالحالة: موقوف / لم يصدر حكم",36,ink,new Vector2(0.53f,0.57f),new Vector2(0.95f,0.80f),TextAnchor.UpperRight,true);
            UIFactory.Text(canvas,"الاتهام المنشور\nمتهم بحسب تقارير منشورة بالمشاركة في مجزرة حي التضامن بدمشق عام 2013.\n\nالمقابلة\nاطمئن عليه، ودوّن ما يقوله كما هو. الحوار التدريبي ليس شهادة حقيقية.",31,ink,new Vector2(0.05f,0.10f),new Vector2(0.95f,0.56f),TextAnchor.UpperRight);
            UIFactory.Text(canvas,"ملف تدريب — لا يمثل شهادة حقيقية / 01",25,ink,new Vector2(0.05f,0.01f),new Vector2(0.95f,0.08f),TextAnchor.MiddleCenter);
            CaseDossier grab = file.AddComponent<CaseDossier>();
            grab.DisplayName="ملف أمجد يوسف"; grab.holdDistance=0.22f; grab.Rb.mass=0.22f;
            grab.GrabText="أمجد يوسف، ضابط سابق في مخابرات نظام الأسد، متهم ولم يصدر بحقه حكم. ارفع الصفحة لقراءتها واتركها بهدوء على الطاولة.";
            grab.RegisterRenderers(file.GetComponentsInChildren<Renderer>());

            // Everything now rests on the table top (z -0.35..0.95, surface y 0.84):
            // the old positions at z>1.0 overhung the far edge and fell to the floor.
            CreateCup(new Vector3(1.02f,0.845f,0.80f));
            InterviewRecorderDesk desk = InterviewRecorderDesk.Create(null,new Vector3(-0.55f,0.88f,0.76f),0f);
            CreateDeskRecorderDetails(desk.transform);
            StatementRecorder statement = StatementRecorder.Create(null,new Vector3(0.68f,0.88f,0.72f));
            CreateStatementRecorderDetails(statement);
            InterviewRecordSheet recordSheet = InterviewRecordSheet.Create(null,new Vector3(-0.28f,0.86f,-0.02f),3f);
            CreateRecordSheetDetails(recordSheet, paper);
            Build.FurnitureWoodMaps(out Texture2D sampleAlbedo, out Texture2D sampleNormal, new Color(0.52f,0.27f,0.12f));
            Material sample = Build.MatTexScale("SampleBlock", sampleAlbedo, new Vector2(1f,2f), 0.30f);
            Build.SetBump(sample, sampleNormal, 0.40f);
            GameObject cube=Build.Box("EvidenceSampleBlock",null,new Vector3(-0.98f,0.89f,0.12f),new Vector3(0.085f,0.095f,0.085f),sample);
            Setup(cube,"Wooden sample block",0.16f);
            CreateTrainingProp();
            AddRestraintDetails();
        }

        static void CreateDeskRecorderDetails(Transform root)
        {
            Renderer oldBody = root.Find("RecorderBody").GetComponent<Renderer>();
            oldBody.enabled = false;
            Transform details = DetailRoot("RecorderDeskDetails", root);
            Material body = PropSurface("RecorderDeskHousing", new Color(.055f,.07f,.08f), .30f, .07f, .22f);
            Material metal = Build.Mat("RecorderDeskMetal", new Color(.35f,.39f,.42f), .55f, .45f);
            Texture2D grilleTexture = GrilleTexture();
            Material grille = Build.MatTexScale("RecorderDeskGrille", grilleTexture, new Vector2(3f,1f), .32f);
            Build.RoundedBox("RecorderHousing", details, new Vector3(0f,.0005f,0f), new Vector3(.254f,.057f,.184f), body, .010f, false);
            Build.Box("RecorderGrille", details, new Vector3(0f,.030f,.077f), new Vector3(.150f,.002f,.018f), grille, false);
            Build.Cylinder("RecorderMicSocket", details, new Vector3(-.127f,-.006f,.035f), new Vector3(.012f,.006f,.012f), metal, false).transform.localRotation = Quaternion.Euler(0f,0f,90f);
            Build.Cylinder("RecorderMicrophone", details, new Vector3(-.235f,-.033f,.005f), new Vector3(.080f,.007f,.080f), body, false);
            Build.Cylinder("RecorderMicrophoneGrille", details, new Vector3(-.235f,-.025f,.005f), new Vector3(.066f,.001f,.066f),
                Build.MatTex("RecorderMicrophoneGrille", grilleTexture, .32f), false);
            LineRenderer cable = details.gameObject.AddComponent<LineRenderer>();
            cable.useWorldSpace = false;
            cable.positionCount = 5;
            cable.SetPositions(new[]
            {
                new Vector3(-.133f,-.006f,.035f), new Vector3(-.145f,-.025f,.037f),
                new Vector3(-.162f,-.036f,.032f), new Vector3(-.185f,-.036f,.010f),
                new Vector3(-.195f,-.031f,.005f)
            });
            cable.startWidth = .0032f;
            cable.endWidth = .0032f;
            cable.numCornerVertices = 3;
            cable.numCapVertices = 2;
            cable.sharedMaterial = Build.LineMat();
            cable.startColor = new Color(.018f,.020f,.022f,1f);
            cable.endColor = cable.startColor;
            cable.shadowCastingMode = ShadowCastingMode.Off;
            cable.receiveShadows = false;
            SetButtonMaterial(root, 0, Build.Mat("RecorderRecordButton", new Color(.28f,.055f,.045f), 0f, .32f));
            SetButtonMaterial(root, 1, Build.Mat("RecorderStopButton", new Color(.10f,.12f,.13f), 0f, .32f));
        }

        static void CreateStatementRecorderDetails(StatementRecorder recorder)
        {
            Transform root = recorder.transform;
            root.Find("TapeBody").GetComponent<Renderer>().enabled = false;
            Transform details = DetailRoot("StatementRecorderDetails", root);
            Material body = PropSurface("TapeRecorderHousing", new Color(.09f,.105f,.11f), .28f, .07f, .20f);
            Material tape = Build.Mat("TapeRecorderTape", new Color(.045f,.035f,.026f), 0f, .25f);
            Material hub = Build.Mat("TapeRecorderHub", new Color(.32f,.35f,.37f), .55f, .40f);
            Build.RoundedBox("TapeHousing", details, new Vector3(0f,.0005f,0f), new Vector3(.242f,.046f,.162f), body, .008f, false);
            Build.Box("TapeRecorderGrille", details, new Vector3(0f,.025f,.069f), new Vector3(.150f,.002f,.016f),
                Build.MatTexScale("TapeRecorderGrille", GrilleTexture(), new Vector2(3f,1f), .32f), false);
            Build.Cylinder("TapePack", details, new Vector3(-.055f,.0395f,.02f), new Vector3(.058f,.0015f,.058f), tape, false);
            Build.Cylinder("TapePack", details, new Vector3(.055f,.0395f,.02f), new Vector3(.058f,.0015f,.058f), tape, false);
            Build.Cylinder("TapeReelHub", details, new Vector3(-.055f,.0435f,.02f), new Vector3(.020f,.0015f,.020f), hub, false);
            Build.Cylinder("TapeReelHub", details, new Vector3(.055f,.0435f,.02f), new Vector3(.020f,.0015f,.020f), hub, false);
            GameObject leftIndex = Build.Box("TapeReelIndex", root.Find("TapeReelL"), new Vector3(0f,1.75f,.34f), new Vector3(.12f,.12f,.30f), hub, false);
            GameObject rightIndex = Build.Box("TapeReelIndex", root.Find("TapeReelR"), new Vector3(0f,1.75f,.34f), new Vector3(.12f,.12f,.30f), hub, false);
            SetButtonMaterial(root, 0, Build.Mat("TapeRecordButton", new Color(.28f,.055f,.045f), 0f, .32f));
            SetButtonMaterial(root, 1, Build.Mat("TapePlayButton", new Color(.06f,.20f,.11f), 0f, .32f));
            recorder.RegisterRenderers(details.GetComponentsInChildren<Renderer>());
            recorder.RegisterRenderers(leftIndex.GetComponent<Renderer>(), rightIndex.GetComponent<Renderer>());
        }

        static void CreateRecordSheetDetails(InterviewRecordSheet sheet, Material paper)
        {
            Transform root = sheet.transform;
            root.Find("RecordClipboard").GetComponent<Renderer>().enabled = false;
            Transform details = DetailRoot("InterviewRecordDetails", root);
            Material cover = PropSurface("RecordClipboardSurface", new Color(.06f,.11f,.14f), .30f, .08f, .28f);
            Build.RoundedBox("RecordCover", details, new Vector3(0f,0f,.0004f), new Vector3(.342f,.462f,.0154f), cover, .005f, false);
            Build.RoundedBox("RecordSpine", details, new Vector3(-.168f,0f,-.004f), new Vector3(.012f,.454f,.007f), cover, .003f, false);
            Build.Box("RecordPaperLayer", details, new Vector3(.0015f,-.001f,-.008f), new Vector3(.315f,.430f,.0015f), paper, false);
            sheet.RegisterRenderers(details.GetComponentsInChildren<Renderer>());
        }

        static void SetButtonMaterial(Transform root, int index, Material material)
        {
            WorldButton[] buttons = root.GetComponentsInChildren<WorldButton>();
            if (index >= buttons.Length) return;
            Transform surface = buttons[index].transform.Find("Surface");
            if (surface != null) surface.GetComponent<Renderer>().sharedMaterial = material;
        }

        static Transform DetailRoot(string name, Transform parent)
        {
            Transform details = new GameObject(name).transform;
            details.SetParent(parent, false);
            return details;
        }

        static void AddRestraintDetails()
        {
            Material dark = Build.Mat("CuffKeyhole", new Color(.025f,.030f,.034f), .15f, .30f);
            MeshFilter[] meshes = Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None);
            foreach (MeshFilter mesh in meshes)
            {
                if (mesh.name != "Handcuff" || mesh.transform.Find("CuffRatchet") != null) continue;
                Transform cuff = mesh.transform;
                Renderer renderer = mesh.GetComponent<Renderer>();
                Material steel = renderer.sharedMaterial;
                Build.RoundedBox("CuffRatchet", cuff, new Vector3(0f,-.043f,0f), new Vector3(.032f,.022f,.018f), steel, .003f, false);
                Build.Box("CuffKeyhole", cuff, new Vector3(0f,-.043f,-.0092f), new Vector3(.009f,.004f,.001f), dark, false);
                Build.Cylinder("CuffHingePin", cuff, new Vector3(.034f,.014f,0f), new Vector3(.012f,.009f,.012f), steel, false).transform.localRotation = Quaternion.Euler(90f,0f,0f);
            }
        }

        static Material PropSurface(string name, Color tint, float smoothness, float variation, float bump, bool fibres = false)
        {
            const int size = 128;
            Color[] pixels = new Color[size * size];
            float[,] heights = new float[size,size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float broad = Mathf.PerlinNoise(x * .071f + 3.1f, y * .071f + 11.7f) - .5f;
                    float fine = Mathf.PerlinNoise(x * .43f + 17.7f, y * .43f + 9.2f) - .5f;
                    float fibre = fibres ? Mathf.Sin((y + Mathf.Sin(x * .08f) * 2f) * 1.7f) * .12f : 0f;
                    float grain = broad * .65f + fine * .35f + fibre;
                    pixels[y * size + x] = tint * (1f + grain * variation);
                    heights[y,x] = grain;
                }
            Texture2D albedo = RuntimeAssets.Own(new Texture2D(size, size, TextureFormat.RGBA32, true));
            albedo.name = name + "Albedo";
            albedo.wrapMode = TextureWrapMode.Clamp;
            albedo.filterMode = FilterMode.Trilinear;
            albedo.anisoLevel = 4;
            albedo.SetPixels(pixels);
            albedo.Apply();
            Material material = Build.MatTexScale(name, albedo, Vector2.one, smoothness);
            if (bump <= 0f) return material;
            Color[] normalPixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int xl = Mathf.Max(0, x - 1), xr = Mathf.Min(size - 1, x + 1);
                    int yd = Mathf.Max(0, y - 1), yu = Mathf.Min(size - 1, y + 1);
                    Vector3 normal = new Vector3((heights[y,xl] - heights[y,xr]) * bump, (heights[yd,x] - heights[yu,x]) * bump, 1f).normalized;
                    normalPixels[y * size + x] = new Color(normal.x * .5f + .5f, normal.y * .5f + .5f, normal.z * .5f + .5f, 1f);
                }
            Texture2D normalMap = RuntimeAssets.Own(new Texture2D(size, size, TextureFormat.RGBA32, true, true));
            normalMap.name = name + "Normal";
            normalMap.wrapMode = TextureWrapMode.Clamp;
            normalMap.filterMode = FilterMode.Trilinear;
            normalMap.SetPixels(normalPixels);
            normalMap.Apply();
            Build.SetBump(material, normalMap);
            return material;
        }

        static Texture2D GrilleTexture()
        {
            if (grilleTexture != null) return grilleTexture;
            const int size = 64;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x % 8) - 3.5f, dy = (y % 8) - 3.5f;
                    bool hole = dx * dx + dy * dy < 5f;
                    float shade = .96f + .04f * Mathf.Sin((x + y) * .35f);
                    pixels[y * size + x] = hole ? new Color(.012f,.015f,.017f) : new Color(.16f * shade,.18f * shade,.19f * shade);
                }
            Texture2D texture = RuntimeAssets.Own(new Texture2D(size, size, TextureFormat.RGBA32, true));
            texture.name = "RecorderPerforatedGrille";
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Trilinear;
            texture.anisoLevel = 4;
            texture.SetPixels(pixels);
            texture.Apply();
            grilleTexture = texture;
            return grilleTexture;
        }

        static void CreateTrainingProp()
        {
            var prop=new GameObject("FoamTrainingProp");
            prop.transform.SetPositionAndRotation(new Vector3(.80f,.88f,-.06f),Quaternion.Euler(90f,0f,62f));
            Material foam=PropSurface("TrainingFoam",new Color(.09f,.12f,.14f),.18f,.16f,.42f);
            Material grip=Build.Mat("TrainingGrip",new Color(.25f,.31f,.33f),0f,.2f);
            Build.Cylinder("PaddedEnd",prop.transform,new Vector3(0f,.12f,0f),new Vector3(.065f,.21f,.065f),foam);
            Build.Cylinder("PaddedEndCap",prop.transform,new Vector3(0f,.331f,0f),new Vector3(.060f,.004f,.060f),foam,false);
            Build.Cylinder("Grip",prop.transform,new Vector3(0f,-.15f,0f),new Vector3(.038f,.09f,.038f),grip);
            Build.Cylinder("GripCollar",prop.transform,new Vector3(0f,-.075f,0f),new Vector3(.046f,.010f,.046f),grip,false);
            for(int i=0;i<5;i++) Build.Cylinder("GripRidge",prop.transform,new Vector3(0f,-.21f+i*.03f,0f),new Vector3(.042f,.006f,.042f),foam,false);
            Setup(prop,"Padded training prop",.24f);
            var grab=prop.GetComponent<Grabbable>();grab.HoldEuler=new Vector3(90f,0f,0f);grab.holdDistance=.19f;
            grab.GrabText="PADDED TRAINING PROP: follows your wrist. Contact produces a visible reaction and is recorded in the training assessment.";
        }
        static void Setup(GameObject go,string label,float mass)
        {
            var grab=go.AddComponent<Grabbable>();grab.DisplayName=label;grab.Rb.mass=mass;
            grab.RegisterRenderers(go.GetComponentsInChildren<Renderer>());
        }
        static void CreateCup(Vector3 position)
        {
            GameObject cup=new GameObject("WaterCup");cup.transform.position=position;
            Material ceramic=Build.Mat("CupCeramic",new Color(0.90f,0.91f,0.90f),0f,0.45f);
            Build.Cylinder("CupBase",cup.transform,new Vector3(0f,0.006f,0f),new Vector3(0.085f,0.006f,0.085f),ceramic);
            for(int i=0;i<16;i++)
            {
                float angle=i*Mathf.PI/8f;
                var side=Build.Box("CupWall",cup.transform,new Vector3(Mathf.Sin(angle)*0.04f,0.055f,Mathf.Cos(angle)*0.04f),new Vector3(0.017f,0.1f,0.008f),ceramic);
                side.transform.localRotation=Quaternion.Euler(0f,i*22.5f,0f);
                side.GetComponent<Renderer>().enabled = false;
            }
            CreateCupShell(cup.transform, ceramic);
            Build.Cylinder("CupWater",cup.transform,new Vector3(0f,0.07f,0f),new Vector3(0.074f,0.002f,0.074f),
                Build.MatGlass("CupWater",new Color(0.55f,0.72f,0.80f),0.55f,0.95f),false);
            Setup(cup,"Water cup",0.2f);
        }

        static void CreateCupShell(Transform parent, Material material)
        {
            const int segments = 24;
            List<Vector3> vertices = new List<Vector3>(segments * 16);
            List<Vector3> normals = new List<Vector3>(segments * 16);
            List<Vector2> uv = new List<Vector2>(segments * 16);
            List<int> triangles = new List<int>(segments * 24);
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                Vector3 n0 = new Vector3(Mathf.Cos(a0),0f,Mathf.Sin(a0));
                Vector3 n1 = new Vector3(Mathf.Cos(a1),0f,Mathf.Sin(a1));
                Vector3 ob0 = new Vector3(n0.x * .041f,.009f,n0.z * .041f);
                Vector3 ob1 = new Vector3(n1.x * .041f,.009f,n1.z * .041f);
                Vector3 ot0 = new Vector3(n0.x * .046f,.105f,n0.z * .046f);
                Vector3 ot1 = new Vector3(n1.x * .046f,.105f,n1.z * .046f);
                Vector3 it0 = new Vector3(n0.x * .039f,.105f,n0.z * .039f);
                Vector3 it1 = new Vector3(n1.x * .039f,.105f,n1.z * .039f);
                Vector3 ib0 = new Vector3(n0.x * .0355f,.012f,n0.z * .0355f);
                Vector3 ib1 = new Vector3(n1.x * .0355f,.012f,n1.z * .0355f);
                AddQuad(vertices,normals,uv,triangles,ob0,ot0,ot1,ob1,n0,n0,n1,n1);
                AddQuad(vertices,normals,uv,triangles,ot0,it0,it1,ot1,Vector3.up,Vector3.up,Vector3.up,Vector3.up);
                AddQuad(vertices,normals,uv,triangles,it0,ib0,ib1,it1,-n0,-n0,-n1,-n1);
                AddQuad(vertices,normals,uv,triangles,ib0,ob0,ob1,ib1,Vector3.down,Vector3.down,Vector3.down,Vector3.down);
            }
            Mesh mesh = RuntimeAssets.Own(new Mesh { name = "CupShellMesh" });
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            GameObject shell = new GameObject("CupShell");
            shell.transform.SetParent(parent,false);
            shell.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = shell.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        static void AddQuad(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uv, List<int> triangles,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd)
        {
            int index = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            normals.Add(na); normals.Add(nb); normals.Add(nc); normals.Add(nd);
            uv.Add(new Vector2(0f,0f)); uv.Add(new Vector2(0f,1f)); uv.Add(new Vector2(1f,1f)); uv.Add(new Vector2(1f,0f));
            triangles.Add(index); triangles.Add(index + 1); triangles.Add(index + 2);
            triangles.Add(index); triangles.Add(index + 2); triangles.Add(index + 3);
        }
    }

    [DefaultExecutionOrder(160)]
    public class PropContact : MonoBehaviour
    {
        float nextSound;
        Grabbable prop;
        RayInteractor previousHolder;
        // Centre, 8 box corners and the two ends of the long axis (a stick's actual tips).
        readonly Vector3[] points=new Vector3[11],previous=new Vector3[11];
        Vector3 rigPosition;
        Quaternion rigRotation;
        float settleUntil;
        void Start()
        {
            prop=GetComponent<Grabbable>();
            // Measure each collider in its own space. A world-space AABB of a prop lying at an
            // angle is far wider than the prop, which put the samples beside a stick instead of on it.
            bool any=false;Bounds bounds=new Bounds(Vector3.zero,Vector3.zero);
            foreach(Collider collider in GetComponentsInChildren<Collider>())
            {
                if(!LocalShape(collider,out Bounds shape)) continue;
                Matrix4x4 toProp=transform.worldToLocalMatrix*collider.transform.localToWorldMatrix;
                for(int i=0;i<8;i++)
                {
                    Vector3 corner=toProp.MultiplyPoint3x4(shape.center+Vector3.Scale(shape.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
                    if(!any){bounds=new Bounds(corner,Vector3.zero);any=true;} else bounds.Encapsulate(corner);
                }
            }
            points[0]=bounds.center;
            for(int i=0;i<8;i++) points[i+1]=bounds.center+Vector3.Scale(bounds.extents*.85f,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
            Vector3 e=bounds.extents;
            Vector3 axis=e.x>=e.y && e.x>=e.z?new Vector3(e.x,0f,0f):e.y>=e.z?new Vector3(0f,e.y,0f):new Vector3(0f,0f,e.z);
            points[9]=bounds.center+axis*.95f;points[10]=bounds.center-axis*.95f;
        }
        static bool LocalShape(Collider collider,out Bounds shape)
        {
            switch(collider)
            {
                case BoxCollider box: shape=new Bounds(box.center,box.size);return true;
                case SphereCollider sphere: shape=new Bounds(sphere.center,Vector3.one*sphere.radius*2f);return true;
                case CapsuleCollider capsule:
                {
                    Vector3 size=Vector3.one*capsule.radius*2f;size[capsule.direction]=Mathf.Max(capsule.height,capsule.radius*2f);
                    shape=new Bounds(capsule.center,size);return true;
                }
                case MeshCollider mesh when mesh.sharedMesh!=null: shape=mesh.sharedMesh.bounds;return true;
                default: shape=default;return false;
            }
        }
        void LateUpdate()
        {
            if(prop==null || prop.Holder==null || PlayerRig.Instance==null) {previousHolder=null;return;}
            Transform rig=PlayerRig.Instance.transform;
            bool reset=previousHolder!=prop.Holder || Vector3.Distance(rigPosition,rig.position)>.20f || Quaternion.Angle(rigRotation,rig.rotation)>10f;
            if(reset) settleUntil=Time.unscaledTime+.35f;
            previousHolder=prop.Holder;rigPosition=rig.position;rigRotation=rig.rotation;
            HandContact contact=prop.Holder.GetComponent<HandContact>();
            bool canHit=Time.unscaledTime>settleUntil && prop.Holder.hand.PoseTracked && !SessionMenu.IsOpen;
            for(int i=0;i<points.Length;i++)
            {
                Vector3 local=rig.InverseTransformPoint(transform.TransformPoint(points[i]));
                if(canHit && contact!=null) contact.ProcessSweep(rig.TransformPoint(previous[i]),rig.TransformPoint(local),Time.unscaledDeltaTime,.027f);
                previous[i]=local;
            }
        }
        void OnCollisionEnter(Collision contact)
        {
            float speed=contact.relativeVelocity.magnitude;
            DetaineeReaction reaction=contact.collider.GetComponentInParent<DetaineeReaction>();
            if(reaction!=null && DetaineeReaction.IsBodyCollider(contact.collider)) reaction.ReceiveImpact(speed,contact.GetContact(0).point,null);
            if(speed<0.3f || Time.time<nextSound || AudioManager.Instance==null) return;
            nextSound=Time.time+0.18f;
            AudioManager.Instance.PlayAt("Knock",transform.position,Mathf.Clamp(speed*0.08f,0.04f,0.25f),3f);
        }
    }
}
