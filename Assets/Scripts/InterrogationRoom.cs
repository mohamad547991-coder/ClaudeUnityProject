using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CuratorStudy
{
    // A sparse interview room, with an accessible observation gallery and entry hall.
    public sealed class InterrogationRoom : MonoBehaviour
    {
        public static readonly Vector3 Seat = new Vector3(.65f, 0f, 1.75f);
        Material wall, steel, floor, lowerWall, trim, fabric;
        Transform root;

        // Shared palette: warm off-white plaster above a deep slate-teal wainscot,
        // charcoal trim, warm-grey floor tiles and light oak laminate on the table.
        public static readonly Color WallTint = new Color(.74f, .72f, .67f);
        public static readonly Color WainscotColor = new Color(.15f, .25f, .28f);
        public static readonly Color TrimColor = new Color(.13f, .14f, .15f);
        public static readonly Color FloorTint = new Color(.50f, .49f, .46f);
        public static readonly Color FloorGrout = new Color(.31f, .30f, .29f);
        static readonly Color OakTint = new Color(.58f, .49f, .38f);

        public void BuildRoom(GameManager game)
        {
            root = transform;
            Build.PlasterMaps(out Texture2D wallAlbedo, out Texture2D wallNormal, .4f, WallTint);
            wall = Build.MatTexScale("InterviewWall", wallAlbedo, new Vector2(4f,1.5f), .22f);
            Build.SetBump(wall, wallNormal, .18f);
            Build.TileMaps(out Texture2D floorAlbedo, out Texture2D floorNormal, FloorTint, FloorGrout);
            floor = Build.MatTexScale("InterviewFloor", floorAlbedo, new Vector2(4f,4f), .34f);
            Build.SetBump(floor, floorNormal, .7f);
            Build.FabricMaps(out Texture2D fabricAlbedo, out Texture2D fabricNormal, new Color(.13f,.16f,.18f));
            fabric = Build.MatTexScale("InterviewChairFabric", fabricAlbedo, Vector2.one, .26f);
            Build.SetBump(fabric, fabricNormal, .35f);
            steel = Build.Mat("InterviewSteel", new Color(.17f,.18f,.19f), .35f,.5f);
            lowerWall = Build.Mat("InterviewLowerWall", WainscotColor, 0f,.3f);
            trim = Build.Mat("InterviewTrim", TrimColor, .05f,.4f);
            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(.09f,.09f,.10f);
            RenderSettings.fogDensity = 0.010f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.42f,.42f,.42f);
            PlayerRig.Instance.Cam.backgroundColor = new Color(.12f,.12f,.13f);
            Teleporter.WalkArea = Rect.MinMaxRect(-2.75f,-4.75f,4.75f,2.75f);

            Box("Floor", new Vector3(1,-.06f,-1), new Vector3(8.2f,.12f,8.2f), floor);
            Build.RoundedBox("EntryMat",root,new Vector3(-1.95f,.006f,-2.60f),new Vector3(1.35f,.012f,.52f),Build.Mat("EntryMat",new Color(.10f,.11f,.12f),0f,.18f),.025f,false);
            Box("Ceiling", new Vector3(1,3.15f,-1), new Vector3(8.2f,.12f,8.2f), Build.Mat("InterviewCeiling", new Color(.86f,.86f,.84f),0f,.12f));
            CeilingGrid();
            Box("WallWest", new Vector3(-3.05f,1.55f,-1), new Vector3(.1f,3.1f,8.2f), wall);
            Box("WallNorth", new Vector3(1,1.55f,3.05f), new Vector3(8.2f,3.1f,.1f), wall);
            Box("GalleryEast", new Vector3(5.05f,1.55f,-1), new Vector3(.1f,3.1f,8.2f), wall);

            // Door opening x=-2.8..-1.1 leaves room for two people abreast.
            Box("EntryWallLeft", new Vector3(-2.9f,1.55f,-3.05f), new Vector3(.2f,3.1f,.1f), wall);
            Box("EntryWallRight", new Vector3(.95f,1.55f,-3.05f), new Vector3(4.1f,3.1f,.1f), wall);
            Box("EntryLintel", new Vector3(-1.95f,2.75f,-3.05f), new Vector3(1.7f,.7f,.1f), wall);
            DoorFrame();
            var hinge = new GameObject("InterviewDoorHinge").transform;
            hinge.SetParent(root,false); hinge.localPosition = new Vector3(-2.8f,0,-3.05f);
            Material doorPaint = Build.Mat("InterviewDoorPaint", new Color(.19f,.25f,.29f), .1f, .45f);
            // The leaf (x .02..1.68) is built round an open vision panel (x .75..95, y 1.24..1.86)
            // so the glass is see-through; a solid leaf behind it read as a black hole.
            Build.Box("InterviewDoor",hinge,new Vector3(.385f,1.18f,0),new Vector3(.73f,2.36f,.075f),doorPaint);
            Build.Box("InterviewDoorStile",hinge,new Vector3(1.315f,1.18f,0),new Vector3(.73f,2.36f,.075f),doorPaint);
            Build.Box("InterviewDoorRailLow",hinge,new Vector3(.85f,.62f,0),new Vector3(.20f,1.24f,.075f),doorPaint);
            Build.Box("InterviewDoorRailHigh",hinge,new Vector3(.85f,2.11f,0),new Vector3(.20f,.50f,.075f),doorPaint);
            DoorDetails(hinge);
            var door = hinge.gameObject.AddComponent<InterviewDoor>();
            var handle = hinge.gameObject.AddComponent<Interactable>();
            handle.DisplayName = "الباب"; handle.OneShot = false;
            handle.ExtraActivate = ray => door.Toggle();

            // East partition: the gallery can be reached from the entry hall.
            Box("GlassWallSouth",new Vector3(3.05f,1.55f,-2.05f),new Vector3(.1f,3.1f,2f),wall);
            Box("GlassWallNorth",new Vector3(3.05f,1.55f,2.55f),new Vector3(.1f,3.1f,1f),wall);
            Box("GlassWallSill",new Vector3(3.05f,.46f,.5f),new Vector3(.1f,.92f,3.1f),wall);
            Box("GlassWallHeader",new Vector3(3.05f,2.82f,.5f),new Vector3(.1f,.56f,3.1f),wall);
            Glass();
            InterviewTable();
            Chair("SecondDetaineeChair",new Vector3(-.72f,0,1.75f),180f);
            Chair("InvestigatorChair",new Vector3(0,0,-1.0f),0f);
            BuildEnvironmentDetails();

            Box("PendantMount",new Vector3(0,3.03f,.3f),new Vector3(.28f,.10f,.18f),steel);
            Build.Tube("PendantCableA",root,new Vector3(-.65f,3.09f,.3f),new Vector3(-.65f,2.54f,.3f),.004f,steel);
            Build.Tube("PendantCableB",root,new Vector3(.65f,3.09f,.3f),new Vector3(.65f,2.54f,.3f),.004f,steel);
            Build.RoundedBox("PendantHousing",root,new Vector3(0,2.48f,.3f),new Vector3(1.65f,.10f,.38f),steel,.03f,false);
            Build.RoundedBox("PendantDiffuser",root,new Vector3(0,2.425f,.3f),new Vector3(1.52f,.02f,.30f),
                Build.MatEmissive("PendantWhite",new Color(.95f,.95f,.92f),new Color(1f,.96f,.88f),.95f),.008f,false);
            game.DeskLamp = LightAt("TableLight",new Vector3(0,2.28f,.3f),2.2f,6.2f);
            game.DeskLamp.type = LightType.Spot;
            game.DeskLamp.spotAngle = 110f;
            game.DeskLamp.innerSpotAngle = 55f;
            game.DeskLamp.transform.rotation = Quaternion.Euler(90,0,0);
            game.DeskLamp.color = new Color(1f,.95f,.87f);
            LightAt("RoomFill",new Vector3(0,2.75f,-1.2f),.35f,7f).color = new Color(1f,.97f,.93f);
            LightAt("HallLight",new Vector3(0,2.7f,-4f),.32f,5.5f).color = new Color(1f,.97f,.92f);
            LightAt("GalleryFill",new Vector3(4,2.7f,.5f),.18f,4.5f).color = new Color(.92f,.95f,1f);
            LightAt("FaceFill",new Vector3(-.8f,1.8f,.8f),.20f,3.2f).color = new Color(1f,.93f,.86f);
            CameraProp("SurveillanceCamera01",new Vector3(-2.78f,2.72f,2.8f));
            CameraProp("SurveillanceCamera02",new Vector3(2.78f,2.72f,-2.8f));
            InterviewWallDetails();

            SecurityScenario.Create(Seat,true);
            DetaineeChair detaineeChair = FindAnyObjectByType<DetaineeChair>();
            if (detaineeChair != null) ChairUpholstery(detaineeChair.transform);
            var entrance = gameObject.AddComponent<CustodyEntrance>();
            entrance.Configure(door, SuspectController.Instance);
        }

        // Real interview rooms carry no invented notices on their walls: the walls are
        // treated with fabric acoustic panels so recordings stay clear, and a small red
        // lamp above the door shows when the room is recording.
        void InterviewWallDetails()
        {
            Build.FabricMaps(out Texture2D panelAlbedo, out Texture2D panelNormal, new Color(.22f,.27f,.30f));
            Material panelFabric = Build.MatTexScale("AcousticFabric", panelAlbedo, new Vector2(3f,5f), .15f);
            Build.SetBump(panelFabric, panelNormal, .7f);
            Material panelFrame = Build.Mat("AcousticFrame", new Color(.10f,.11f,.12f), .05f, .35f);
            // West wall, in the trainee's sightline across the table.
            for (int i = 0; i < 3; i++)
                InteriorDetails.AcousticPanel(root, new Vector3(-3.0f, 1.62f, -.30f + i * .72f), Vector3.right, .62f, 1.20f, panelFabric, panelFrame);
            // North wall, behind the detainee: a darker field lifts his face out of the wall.
            for (int i = 0; i < 3; i++)
                InteriorDetails.AcousticPanel(root, new Vector3(.02f + i * .66f, 1.68f, 3.0f), Vector3.back, .58f, 1.10f, panelFabric, panelFrame);

            Transform lamp = new GameObject("RecordingLamp").transform;
            lamp.SetParent(root,false);
            lamp.localPosition = new Vector3(-1.95f,2.52f,-2.995f);
            Build.RoundedBox("RecordingLampHousing",lamp,new Vector3(0f,0f,.02f),new Vector3(.14f,.07f,.04f),trim,.012f,false);
            Build.RoundedBox("RecordingLampLens",lamp,new Vector3(0f,0f,.042f),new Vector3(.10f,.035f,.008f),
                Build.MatEmissive("RecordingLampRed",new Color(.55f,.06f,.04f),new Color(1f,.16f,.08f),.9f),.008f,false);
        }

        void Box(string name,Vector3 pos,Vector3 size,Material mat)
        { Build.Box(name,root,pos,size,mat); }

        void InterviewTable()
        {
            // Desaturated oak and a narrow veneer band soften the dark laminated slab edge.
            Build.FurnitureWoodMaps(out Texture2D oakAlbedo, out Texture2D oakNormal, OakTint);
            Material oak = Build.MatTexScale("InterviewTableOak", oakAlbedo, new Vector2(2.5f,1f), .34f);
            Build.SetBump(oak, oakNormal, .22f);
            Material core = Build.Mat("InterviewTableEdge", new Color(.09f,.095f,.10f), .05f, .5f);
            Material rubber = Build.Mat("TableLeveler", new Color(.03f,.03f,.035f), 0f, .2f);
            Vector3 c = new Vector3(0f,0f,.30f);
            Build.RoundedBox("TableTop",root,c+new Vector3(0,.815f,0),new Vector3(2.65f,.05f,1.3f),core,.018f);
            Build.Box("TableLaminate",root,c+new Vector3(0,.8415f,0),new Vector3(2.61f,.004f,1.26f),oak,false);
            Transform edge = DetailGroup("TableEdgeBands",root);
            for(int side=-1;side<=1;side+=2)
            {
                Build.RoundedBox("TableEdgeBand",edge,c+new Vector3(0,.815f,side*.648f),new Vector3(2.52f,.022f,.006f),oak,.002f,false);
                Build.RoundedBox("TableEdgeBand",edge,c+new Vector3(side*1.323f,.815f,0),new Vector3(.006f,.022f,1.18f),oak,.002f,false);
            }
            CombineDecorative(edge,oak);
            // Steel apron frame under the top, set back from the edges.
            for(int z=-1;z<=1;z+=2)
                Build.RoundedBox("TableApron",root,c+new Vector3(0,.755f,z*.52f),new Vector3(2.30f,.07f,.035f),steel,.01f,false);
            Transform mounts = DetailGroup("TableLegMounts",root);
            for(int x=-1;x<=1;x+=2)
            {
                Build.RoundedBox("TableApronSide",root,c+new Vector3(x*1.12f,.755f,0),new Vector3(.035f,.07f,1.07f),steel,.01f,false);
                for(int z=-1;z<=1;z+=2)
                {
                    Build.RoundedBox("TableLeg",root,c+new Vector3(x*1.12f,.40f,z*.50f),new Vector3(.06f,.76f,.06f),steel,.012f);
                    Build.Cylinder("TableLeveler",root,c+new Vector3(x*1.12f,.012f,z*.50f),new Vector3(.055f,.012f,.055f),rubber,false);
                    Build.RoundedBox("TableLegMount",mounts,c+new Vector3(x*1.12f,.714f,z*.50f),new Vector3(.13f,.018f,.13f),steel,.005f,false);
                }
                Build.RoundedBox("TableStretcher",root,c+new Vector3(x*1.12f,.12f,0),new Vector3(.04f,.04f,1.0f),steel,.01f,false);
            }
            CombineDecorative(mounts,steel);
            // Bolted restraint loop on the detainee's side, standard on custody tables.
            Vector3 anchor = c+new Vector3(.65f,.8435f,.56f);
            Build.RoundedBox("TableAnchorPlate",root,anchor,new Vector3(.10f,.006f,.05f),steel,.003f,false);
            Build.Tube("TableAnchorLoopL",root,anchor+new Vector3(-.03f,0,0),anchor+new Vector3(-.03f,.035f,0),.006f,steel);
            Build.Tube("TableAnchorLoopR",root,anchor+new Vector3(.03f,0,0),anchor+new Vector3(.03f,.035f,0),.006f,steel);
            Build.Tube("TableAnchorLoopTop",root,anchor+new Vector3(-.036f,.035f,0),anchor+new Vector3(.036f,.035f,0),.006f,steel);
            Build.Cylinder("CableGrommet",root,c+new Vector3(1.03f,.844f,.37f),new Vector3(.065f,.003f,.065f),Build.Mat("Grommet",new Color(.035f,.04f,.045f)),false);
            Transform cable = DetailGroup("TableCableServiceLoop",root);
            Vector3[] route = {
                c+new Vector3(1.03f,.795f,.37f),c+new Vector3(1.03f,.705f,.37f),
                c+new Vector3(1.075f,.665f,.425f),c+new Vector3(1.12f,.665f,.50f),c+new Vector3(1.12f,.715f,.50f)
            };
            for(int i=0;i<route.Length-1;i++) Build.Tube("TableCable",cable,route[i],route[i+1],.005f,rubber);
            CombineDecorative(cable,rubber);
            Build.ShadowBlob("TableShadow",root,c,new Vector2(3.1f,1.8f),.45f);
        }

        void CeilingGrid()
        {
            // Keep the 1.2 m bays and the vent's existing bay alignment in one combined mesh.
            Material bar = Build.Mat("CeilingTBar", new Color(.70f,.71f,.70f), .05f, .3f);
            Transform grid = DetailGroup("CeilingGrid",root);
            for(float x=-2.6f;x<5.05f;x+=1.2f) Build.Box("CeilingTBarX",grid,new Vector3(x,3.084f,-1f),new Vector3(.025f,.012f,8.1f),bar,false);
            for(float z=-4.6f;z<3.05f;z+=1.2f) Build.Box("CeilingTBarZ",grid,new Vector3(1f,3.084f,z),new Vector3(8.1f,.012f,.025f),bar,false);
            for(int side=-1;side<=1;side+=2)
            {
                Build.Box("CeilingPerimeter",grid,new Vector3(1f,3.082f,-1f+side*3.985f),new Vector3(8.1f,.018f,.035f),bar,false);
                Build.Box("CeilingPerimeter",grid,new Vector3(1f+side*3.985f,3.082f,-1f),new Vector3(.035f,.018f,8.1f),bar,false);
            }
            CombineDecorative(grid,bar);
        }

        void DoorFrame()
        {
            Material frame = Build.Mat("InterviewDoorFrame", new Color(.11f,.12f,.13f), .1f, .45f);
            Transform casing = DetailGroup("DoorCasing",root);
            for(int side=-1;side<=1;side+=2)
            {
                Build.Box("DoorCasing",casing,new Vector3(-1.95f+side*.88f,1.2f,-3.05f),new Vector3(.07f,2.42f,.14f),frame,false);
                Build.Box("DoorCasingLip",casing,new Vector3(-1.95f+side*.88f,1.21f,-2.968f),new Vector3(.09f,2.46f,.025f),frame,false);
            }
            Build.Box("DoorHead",casing,new Vector3(-1.95f,2.43f,-3.05f),new Vector3(1.83f,.07f,.14f),frame,false);
            Build.Box("DoorHeadLip",casing,new Vector3(-1.95f,2.445f,-2.968f),new Vector3(1.85f,.09f,.025f),frame,false);
            CombineDecorative(casing,frame);
        }

        void DoorDetails(Transform hinge)
        {
            Material kick = Build.Mat("DoorKickPlate", new Color(.45f,.47f,.48f), .15f, .55f);
            Material glass = Build.MatGlass("DoorVisionGlass", new Color(.62f,.70f,.72f), .16f, .92f);
            Material lever = Build.Mat("DoorLever", new Color(.55f,.57f,.58f), .15f, .6f);
            Material visionTrim = Build.Mat("DoorVisionTrim",new Color(.08f,.09f,.10f),.1f,.4f);
            for(int face=-1;face<=1;face+=2)
            {
                float z = face*.0395f;
                // Bead round the opening on each face, standing just proud of the leaf.
                float bz = face*.0405f;
                Build.Box("DoorVisionTrim",hinge,new Vector3(.85f,1.877f,bz),new Vector3(.25f,.034f,.007f),visionTrim,false);
                Build.Box("DoorVisionTrim",hinge,new Vector3(.85f,1.223f,bz),new Vector3(.25f,.034f,.007f),visionTrim,false);
                Build.Box("DoorVisionTrim",hinge,new Vector3(.733f,1.55f,bz),new Vector3(.034f,.62f,.007f),visionTrim,false);
                Build.Box("DoorVisionTrim",hinge,new Vector3(.967f,1.55f,bz),new Vector3(.034f,.62f,.007f),visionTrim,false);
                Build.Box("DoorKickPlate",hinge,new Vector3(.85f,.14f,z),new Vector3(1.5f,.22f,.003f),kick,false);
                Build.Box("DoorHandleRose",hinge,new Vector3(1.50f,1.06f,z+face*.004f),new Vector3(.06f,.12f,.008f),lever,false);
                Build.Tube("DoorHandleLever",hinge,new Vector3(1.50f,1.06f,z+face*.035f),new Vector3(1.36f,1.06f,z+face*.035f),.011f,lever);
                Build.Tube("DoorHandleNeck",hinge,new Vector3(1.50f,1.06f,z),new Vector3(1.50f,1.06f,z+face*.035f),.011f,lever);
            }
            Build.Box("DoorVisionPanel",hinge,new Vector3(.85f,1.55f,0f),new Vector3(.204f,.624f,.006f),glass,false);
            for(int i=0;i<3;i++)
                Build.Tube("DoorHingeBarrel",hinge,new Vector3(.008f,.28f+i*.87f,0),new Vector3(.008f,.37f+i*.87f,0),.012f,lever);
            CombineDecorative(hinge,visionTrim);
            CombineDecorative(hinge,glass);
            CombineDecorative(hinge,kick);
            CombineDecorative(hinge,lever);
        }

        void Glass()
        {
            // Opposing single-sided faces: the opaque interior face is culled from
            // outside, and the transparent outside face is culled from inside.
            var inside = Build.MatMirrorGlass("OneWayInterior",new Color(.17f,.20f,.22f));
            var outside = Build.MatGlass("OneWayExterior",new Color(.65f,.75f,.78f),.10f);
            Face("GlassInsideOpaque",3.012f,90f,inside);
            Face("GlassOutsideTransparent",3.088f,-90f,outside);
            var barrier = new GameObject("GlassCollision");barrier.transform.SetParent(root,false);
            barrier.transform.localPosition = new Vector3(3.05f,1.73f,.5f);
            barrier.AddComponent<BoxCollider>().size = new Vector3(.09f,1.62f,3.1f);
            for(int side=-1;side<=1;side+=2)
            {
                Box("GlassVerticalFrame",new Vector3(3.05f,1.73f,.5f+side*1.55f),new Vector3(.17f,1.72f,.055f),steel);
                Box("GlassHorizontalFrame",new Vector3(3.05f,1.73f+side*.81f,.5f),new Vector3(.17f,.055f,3.15f),steel);
            }
        }
        void Face(string name,float x,float yaw,Material mat)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);quad.name = name;
            quad.transform.SetParent(root,false);
            quad.transform.localPosition = new Vector3(x,1.73f,.5f);
            quad.transform.localRotation = Quaternion.Euler(0,yaw,0);
            quad.transform.localScale = new Vector3(3.1f,1.62f,1);
            Destroy(quad.GetComponent<Collider>());
            var renderer = quad.GetComponent<MeshRenderer>();renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
        void Chair(string name,Vector3 pos,float yaw)
        {
            var chair = new GameObject(name).transform;chair.SetParent(root,false);
            chair.localPosition=pos;chair.localRotation=Quaternion.Euler(0,yaw,0);
            Build.RoundedBox("ChairSeat",chair,new Vector3(0,.45f,0),new Vector3(.52f,.09f,.50f),fabric,.035f);
            var back = Build.RoundedBox("ChairBack",chair,new Vector3(0,.81f,-.23f),new Vector3(.52f,.55f,.085f),fabric,.035f);
            back.transform.localRotation = Quaternion.Euler(-7f,0f,0f);
            Build.RoundedBox("ChairBackFrame",chair,new Vector3(0,.46f,-.22f),new Vector3(.46f,.055f,.045f),steel,.01f,false);
            for(int x=-1;x<=1;x+=2)
            {
                Build.Tube("BackSupport",chair,new Vector3(x*.205f,.38f,-.20f),new Vector3(x*.205f,.91f,-.26f),.014f,steel);
                for(int z=-1;z<=1;z+=2)
                    Build.Tube("ChairLeg",chair,new Vector3(x*.215f,.035f,z*.19f),new Vector3(x*.185f,.41f,z*.16f),.018f,steel);
                Build.Tube("ChairFoot",chair,new Vector3(x*.215f,.025f,-.21f),new Vector3(x*.215f,.025f,.21f),.022f,steel);
            }
            Build.Tube("CrossBar",chair,new Vector3(-.205f,.18f,0f),new Vector3(.205f,.18f,0f),.014f,steel);
            ChairUpholstery(chair);
            Build.ShadowBlob("ChairShadow",chair,Vector3.zero,new Vector2(.80f,.80f),.42f);
        }

        void ChairUpholstery(Transform chair)
        {
            Transform seat = chair.Find("ChairSeat");
            Transform back = chair.Find("ChairBack");
            if (seat == null || back == null) return;
            Material cloth = seat.GetComponent<MeshRenderer>().sharedMaterial;
            Material piping = Build.Mat("InterviewChairPiping",new Color(.20f,.22f,.23f),0f,.3f);
            Build.RoundedBox("ChairSeatPad",chair,new Vector3(0,.491f,.006f),new Vector3(.46f,.024f,.43f),cloth,.022f,false);
            Build.RoundedBox("ChairBackPad",back,new Vector3(0,0,.043f),new Vector3(.46f,.48f,.022f),cloth,.020f,false);
            for(int side=-1;side<=1;side+=2)
            {
                Build.Tube("ChairSeatPiping",chair,new Vector3(-.23f,.493f,.006f+side*.215f),new Vector3(.23f,.493f,.006f+side*.215f),.0035f,piping);
                Build.Tube("ChairSeatPiping",chair,new Vector3(side*.23f,.493f,-.209f),new Vector3(side*.23f,.493f,.221f),.0035f,piping);
                Build.Tube("ChairBackPiping",back,new Vector3(-.23f,side*.24f,.055f),new Vector3(.23f,side*.24f,.055f),.0035f,piping);
                Build.Tube("ChairBackPiping",back,new Vector3(side*.23f,-.24f,.055f),new Vector3(side*.23f,.24f,.055f),.0035f,piping);
            }
            CombineDecorative(chair,cloth);
            CombineDecorative(chair,piping);
        }

        void BuildEnvironmentDetails()
        {
            Material baseMat = Build.Mat("InterviewBaseboard", new Color(.08f,.085f,.09f), .05f, .35f);
            WallProfiles(baseMat);
            // ceiling supply vent
            Material ventFrame = Build.Mat("VentFrame",new Color(.80f,.80f,.79f),.1f,.3f);
            // Centred in a 1.2 m ceiling bay so no T-bar runs through it.
            Vector3 vent = new Vector3(-2.0f,0f,-1.6f);
            Build.Box("VentFrame",root,vent+new Vector3(0,3.078f,0),new Vector3(.62f,.02f,.62f),ventFrame,false);
            Build.Box("VentCore",root,vent+new Vector3(0,3.066f,0),new Vector3(.52f,.004f,.52f),Build.Mat("VentCore",new Color(.12f,.12f,.13f)),false);
            for(int i=0;i<4;i++) Build.Box("VentSlat",root,vent+new Vector3(0,3.060f-i*.004f,0),new Vector3(.50f-i*.12f,.006f,.50f-i*.12f),ventFrame,false);
            // wall clock above the trainee's eyeline on the west wall
            InteriorDetails.WallClock(root,new Vector3(-3.0f,2.32f,-1.75f),Vector3.right,.16f);
            // power outlet / cable trunk
            Material outlet = Build.Mat("Outlet",new Color(.86f,.86f,.84f),0f,.3f);
            Build.RoundedBox("Outlet",root,new Vector3(-2.988f,.35f,1.6f),new Vector3(.02f,.085f,.15f),outlet,.006f,false);
            Build.RoundedBox("LightSwitch",root,new Vector3(-.98f,1.15f,-2.99f),new Vector3(.085f,.12f,.02f),outlet,.006f,false);
            Build.Box("CableTrunk",root,new Vector3(-2.98f,.08f,1.0f),new Vector3(.025f,.04f,1.2f),baseMat,false);
            // small waste bin
            Material bin = Build.Mat("Bin",new Color(.16f,.18f,.20f),.1f,.4f);
            // North-west corner, clear of the escort's walking line along the west wall.
            Vector3 binAt = new Vector3(-2.62f,0f,2.55f);
            Build.Cylinder("Bin",root,binAt+new Vector3(0,.18f,0),new Vector3(.26f,.18f,.26f),bin);
            Build.Cylinder("BinRim",root,binAt+new Vector3(0,.36f,0),new Vector3(.275f,.008f,.275f),steel,false);
            Build.ShadowBlob("BinShadow",root,binAt,new Vector2(.42f,.42f),.4f);
            // observation side chair / note table
            Build.FurnitureWoodMaps(out Texture2D oakAlbedo, out Texture2D oakNormal, OakTint);
            Material obs = Build.MatTexScale("ObsTableOak", oakAlbedo, Vector2.one, .34f);
            Build.SetBump(obs, oakNormal, .22f);
            Build.RoundedBox("ObsTable",root,new Vector3(4.35f,.72f,2.2f),new Vector3(.9f,.045f,.55f),obs,.015f);
            for(int x=-1;x<=1;x+=2) for(int z=-1;z<=1;z+=2)
                Build.RoundedBox("ObsLeg",root,new Vector3(4.35f+x*.38f,.36f,2.2f+z*.22f),new Vector3(.045f,.72f,.045f),steel,.01f);
            Build.ShadowBlob("ObsTableShadow",root,new Vector3(4.35f,0f,2.2f),new Vector2(1.2f,.85f),.38f);
            // Under the detainee's chair (built by SecurityScenario at the seat).
            Build.ShadowBlob("DetaineeChairShadow",root,Seat,new Vector2(.85f,.85f),.42f);
            // (The loose floor cable that used to lie under the table, connected to nothing, is gone.)
        }

        void WallProfiles(Material baseMat)
        {
            Transform fields = DetailGroup("WainscotFields",root);
            WallBand("LowerWallW",fields,new Vector3(-2.988f,.45f,-1f),8f,.78f,.024f,false,lowerWall);
            WallBand("LowerWallN",fields,new Vector3(1f,.45f,2.988f),8f,.78f,.024f,true,lowerWall);
            WallBand("LowerWallE",fields,new Vector3(4.988f,.45f,-1f),8f,.78f,.024f,false,lowerWall);
            WallBand("LowerWallS",fields,new Vector3(.95f,.45f,-2.988f),4.1f,.78f,.024f,true,lowerWall);
            CombineDecorative(fields,lowerWall);

            Transform rails = DetailGroup("WainscotRails",root);
            WallBand("WallRailW",rails,new Vector3(-2.970f,.87f,-1f),8f,.045f,.038f,false,trim);
            WallBand("WallRailN",rails,new Vector3(1f,.87f,2.970f),8f,.045f,.038f,true,trim);
            WallBand("WallRailE",rails,new Vector3(4.970f,.87f,-1f),8f,.045f,.038f,false,trim);
            WallBand("WallRailS",rails,new Vector3(.95f,.87f,-2.970f),4.1f,.045f,.038f,true,trim);
            WallBand("WallRailTopW",rails,new Vector3(-2.966f,.899f,-1f),8f,.014f,.046f,false,trim);
            WallBand("WallRailTopN",rails,new Vector3(1f,.899f,2.966f),8f,.014f,.046f,true,trim);
            WallBand("WallRailTopE",rails,new Vector3(4.966f,.899f,-1f),8f,.014f,.046f,false,trim);
            WallBand("WallRailTopS",rails,new Vector3(.95f,.899f,-2.966f),4.1f,.014f,.046f,true,trim);
            WallBand("WallRailRevealW",rails,new Vector3(-2.974f,.839f,-1f),8f,.012f,.020f,false,trim);
            WallBand("WallRailRevealN",rails,new Vector3(1f,.839f,2.974f),8f,.012f,.020f,true,trim);
            WallBand("WallRailRevealE",rails,new Vector3(4.974f,.839f,-1f),8f,.012f,.020f,false,trim);
            WallBand("WallRailRevealS",rails,new Vector3(.95f,.839f,-2.974f),4.1f,.012f,.020f,true,trim);
            CombineDecorative(rails,trim);

            Transform bases = DetailGroup("LayeredBaseboards",root);
            WallBand("BaseW",bases,new Vector3(-2.98f,.06f,-1f),8f,.12f,.03f,false,baseMat);
            WallBand("BaseN",bases,new Vector3(1f,.06f,2.98f),8f,.12f,.03f,true,baseMat);
            WallBand("BaseE",bases,new Vector3(4.98f,.06f,-1f),8f,.12f,.03f,false,baseMat);
            WallBand("BaseS",bases,new Vector3(.95f,.06f,-2.98f),4.1f,.12f,.03f,true,baseMat);
            WallBand("BaseCapW",bases,new Vector3(-2.97f,.125f,-1f),8f,.018f,.05f,false,baseMat);
            WallBand("BaseCapN",bases,new Vector3(1f,.125f,2.97f),8f,.018f,.05f,true,baseMat);
            WallBand("BaseCapE",bases,new Vector3(4.97f,.125f,-1f),8f,.018f,.05f,false,baseMat);
            WallBand("BaseCapS",bases,new Vector3(.95f,.125f,-2.97f),4.1f,.018f,.05f,true,baseMat);
            WallBand("BaseShoeW",bases,new Vector3(-2.968f,.022f,-1f),8f,.044f,.055f,false,baseMat);
            WallBand("BaseShoeN",bases,new Vector3(1f,.022f,2.968f),8f,.044f,.055f,true,baseMat);
            WallBand("BaseShoeE",bases,new Vector3(4.968f,.022f,-1f),8f,.044f,.055f,false,baseMat);
            WallBand("BaseShoeS",bases,new Vector3(.95f,.022f,-2.968f),4.1f,.044f,.055f,true,baseMat);
            CombineDecorative(bases,baseMat);

            Material seam = Build.Mat("InterviewWainscotReveal",Color.Lerp(WainscotColor,TrimColor,.28f),0f,.3f);
            Transform seams = DetailGroup("WainscotSeams",root);
            foreach(float z in new[]{-3.8f,-1.4f,1f,2.55f})
                Build.Box("WainscotSeamW",seams,new Vector3(-2.973f,.46f,z),new Vector3(.006f,.64f,.012f),seam,false);
            foreach(float x in new[]{-1.8f,.6f,2.8f})
                Build.Box("WainscotSeamN",seams,new Vector3(x,.46f,2.973f),new Vector3(.012f,.64f,.006f),seam,false);
            foreach(float z in new[]{-3.8f,-1.4f,1f})
                Build.Box("WainscotSeamE",seams,new Vector3(4.973f,.46f,z),new Vector3(.006f,.64f,.012f),seam,false);
            foreach(float x in new[]{-.05f,2.1f})
                Build.Box("WainscotSeamS",seams,new Vector3(x,.46f,-2.973f),new Vector3(.012f,.64f,.006f),seam,false);
            CombineDecorative(seams,seam);
        }

        static void WallBand(string name,Transform parent,Vector3 position,float length,float height,float depth,bool alongX,Material mat)
        {
            Vector3 size = alongX ? new Vector3(length,height,depth) : new Vector3(depth,height,length);
            Build.Box(name,parent,position,size,mat,false);
        }

        static Transform DetailGroup(string name,Transform parent)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent,false);
            return group;
        }

        static void CombineDecorative(Transform parent,Material mat)
        {
            List<CombineInstance> instances = new List<CombineInstance>();
            List<GameObject> sources = new List<GameObject>();
            foreach(MeshFilter filter in parent.GetComponentsInChildren<MeshFilter>())
            {
                MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
                if (renderer == null || renderer.sharedMaterial != mat || filter.GetComponent<Collider>() != null) continue;
                instances.Add(new CombineInstance {
                    mesh = filter.sharedMesh,
                    transform = parent.worldToLocalMatrix*filter.transform.localToWorldMatrix
                });
                sources.Add(filter.gameObject);
            }
            if (instances.Count == 0) return;
            Mesh mesh = RuntimeAssets.Own(new Mesh { name = parent.name+mat.name+"Mesh" });
            mesh.CombineMeshes(instances.ToArray(),true,true);
            var combined = new GameObject(parent.name+"Combined");
            combined.transform.SetParent(parent,false);
            combined.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer combinedRenderer = combined.AddComponent<MeshRenderer>();
            combinedRenderer.sharedMaterial = mat;
            combinedRenderer.lightProbeUsage = LightProbeUsage.Off;
            combinedRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            combinedRenderer.shadowCastingMode = ShadowCastingMode.Off;
            combinedRenderer.receiveShadows = false;
            foreach(GameObject source in sources) Destroy(source);
        }

        Light LightAt(string name,Vector3 position,float intensity,float range)
        {
            var go=new GameObject(name);go.transform.SetParent(root,false);go.transform.localPosition=position;
            var light=go.AddComponent<Light>();light.type=LightType.Point;light.color=Color.white;
            light.intensity=intensity;light.range=range;light.shadows=LightShadows.None;return light;
        }
        void CameraProp(string name,Vector3 position)
        {
            var camera=new GameObject(name).transform;camera.SetParent(root,false);camera.localPosition=position;
            camera.rotation=Quaternion.LookRotation(new Vector3(0,.8f,.3f)-position);
            Build.Box("Mount",camera,new Vector3(0,0,-.13f),new Vector3(.08f,.09f,.24f),steel,false);
            Build.RoundedBox("CameraHousing",camera,Vector3.zero,new Vector3(.20f,.15f,.32f),
                Build.Mat("CameraGrey",new Color(.82f,.82f,.80f),0f,.5f),.035f,false);
            Build.RoundedBox("CameraHood",camera,new Vector3(0,.085f,.04f),new Vector3(.23f,.015f,.36f),
                Build.Mat("CameraGrey",new Color(.82f,.82f,.80f),0f,.5f),.006f,false);
            var lens=Build.Cylinder("CameraLens",camera,new Vector3(0,0,.18f),new Vector3(.085f,.025f,.085f),
                Build.Mat("CameraLensBlack",new Color(.015f,.02f,.025f),0f,.9f),false);
            lens.transform.localRotation=Quaternion.Euler(90,0,0);
            Build.Sphere("CameraIndicator",camera,new Vector3(.065f,-.035f,.166f),.009f,
                Build.MatEmissive("CameraLED",Color.red,Color.red,.5f),false);
        }
    }
}
