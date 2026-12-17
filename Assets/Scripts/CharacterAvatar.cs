using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace CuratorStudy
{
    // CC0 base adult mesh with the supplied Amjad skin and reference appearance.
    public sealed class CharacterAvatar : MonoBehaviour
    {
        readonly Dictionary<string,Transform> bones = new Dictionary<string,Transform>();
        readonly List<SkinnedMeshRenderer> skins = new List<SkinnedMeshRenderer>();
        readonly List<Expression> expressions = new List<Expression>();
        struct Expression { public SkinnedMeshRenderer skin; public int index; public string name; }
        Transform chest;
        Transform leftEye,rightEye;
        CharacterMotionLayer motionLayer;
        Quaternion chestRest;
        float nextBlink=2f, blinkAt=-10f;
        Vector3 rootRest;
        // Captured rest-pose definitions so we can blend between seated/standing/walking without
        // permanently destroying the rig. Each captured value is restored before the next pose.
        readonly Dictionary<string, Quaternion> boneRestRotation = new Dictionary<string, Quaternion>();
        readonly Dictionary<string, Vector3> boneRestPosition = new Dictionary<string, Vector3>();
        // Walk-cycle offsets driven by SuspectController when the detainee is being escorted.
        public float WalkPhase;
        public float WalkSpeed;
        public bool IsWalking => WalkSpeed > 0.001f;
        public Transform Head => bones["head"];
        public Transform Chest => bones["spine03"];
        public Transform Root => bones["root"];
        public Transform Bone(string name) => bones[name];
        public int TriangleCount { get; private set; }
        public int ExpressionCount => expressions.Count;
        // Captured after Build(): the avatar's standing height in metres (root to head top).
        public float StandingHeight { get; private set; }
        public enum Pose { Seated, Standing }
        public Pose CurrentPose { get; private set; } = Pose.Seated;
        // Current pose-blend (0 seated, 1 standing). Updated by SetPoseBlend so face/breath
        // animation can blend on top of whatever skeletal pose is active this frame.
        public float PoseBlend { get; private set; }
        // Cached chest rest rotation for the active pose-blend; AnimateFace multiplies the
        // breathing wobble on top of this instead of the original seated-only chestRest.
        Quaternion chestBlendRest;
        bool amjadAppearance;
        // Free-standing characters (police officers) keep their arms at their sides and swing
        // them while walking; restrained detainees keep their wrists together in front.
        public bool Unrestrained { get; private set; }

        public void Build(bool amjadAppearance = false)
        {
            this.amjadAppearance = amjadAppearance;
            var data=Resources.Load<TextAsset>("Character/FictionalAdult");
            if(data==null) throw new FileNotFoundException("Fictional character asset is missing");
            using(var reader=new BinaryReader(new MemoryStream(data.bytes)))
            {
                if(reader.ReadInt32()!=3) throw new InvalidDataException("Unsupported character format");
                int count=reader.ReadInt32();
                Transform[] skeleton=new Transform[count];Matrix4x4[] bind=new Matrix4x4[count];
                for(int i=0;i<count;i++)
                {
                    string name=ReadString(reader);int parent=reader.ReadInt32();Vector3 point=ReadVector(reader);ReadVector(reader);
                    var bone=new GameObject(name).transform;bone.SetParent(parent<0?transform:skeleton[parent],false);
                    bone.position=transform.TransformPoint(point);bone.rotation=transform.rotation;
                    skeleton[i]=bone;bones[name]=bone;bind[i]=bone.worldToLocalMatrix*transform.localToWorldMatrix;
                }
                int meshCount=reader.ReadInt32();
                for(int m=0;m<meshCount;m++)
                {
                    string name=ReadString(reader);bool alpha=reader.ReadInt32()!=0;int n=reader.ReadInt32();
                    Vector3[] vertices=new Vector3[n];Vector2[] uv=new Vector2[n];BoneWeight[] weights=new BoneWeight[n];
                    for(int v=0;v<n;v++)
                    {
                        vertices[v]=ReadVector(reader);uv[v]=new Vector2(reader.ReadSingle(),reader.ReadSingle());
                        weights[v]=new BoneWeight { boneIndex0=reader.ReadInt32(),weight0=reader.ReadSingle(),boneIndex1=reader.ReadInt32(),weight1=reader.ReadSingle(),boneIndex2=reader.ReadInt32(),weight2=reader.ReadSingle(),boneIndex3=reader.ReadInt32(),weight3=reader.ReadSingle() };
                    }
                    int[] triangles=new int[reader.ReadInt32()];for(int i=0;i<triangles.Length;i++) triangles[i]=reader.ReadInt32();
                    TriangleCount+=triangles.Length/3;
                    Mesh mesh=RuntimeAssets.Own(new Mesh {name=(amjadAppearance?"Amjad_":"Character_")+name,vertices=vertices,uv=uv,triangles=triangles,boneWeights=weights,bindposes=bind});
                    FinalizeMesh(mesh,name=="Skin" || name=="Clothing");
                    var go=new GameObject(name);go.transform.SetParent(transform,false);
                    var skin=go.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=mesh;skin.bones=skeleton;skin.rootBone=skeleton[0];
                    skin.quality=SkinQuality.Bone4;skin.updateWhenOffscreen=false;
                    // Bounds include seated poses, breathing and modest recoil without per-frame rebaking.
                    skin.localBounds=new Bounds(new Vector3(0f,.95f,.1f),new Vector3(1.4f,2.3f,1.6f));
                    Texture2D surface = Resources.Load<Texture2D>("Character/"+name);
                    if(name=="Skin" && amjadAppearance && Resources.Load<Texture2D>("Character/AmjadSkin")!=null) surface=Resources.Load<Texture2D>("Character/AmjadSkin");
                    if(name=="Clothing" && amjadAppearance && Resources.Load<Texture2D>("Character/AmjadClothing")!=null) surface=Resources.Load<Texture2D>("Character/AmjadClothing");
                    // The stock irises are a saturated red-brown that reads as red under the room
                    // lights; EyesBrown is the same texture with natural dark-brown irises.
                    if(name=="Eyes" && Resources.Load<Texture2D>("Character/EyesBrown")!=null) surface=Resources.Load<Texture2D>("Character/EyesBrown");
                    Material material=CuratorStudy.Build.MatTex((amjadAppearance?"Amjad_":"Character_")+name,surface,.32f);
                    if(name=="Hair") material.SetColor("_BaseColor",new Color(.23f,.16f,.10f));
                    // Teeth sit in the mouth's shadow; the stock bright white read as a grin.
                    if(name=="Teeth") material.SetColor("_BaseColor",new Color(.66f,.62f,.55f));
                    if(alpha) {material.SetFloat("_Cutoff",.35f);material.SetFloat("_Cull",0f);}
                    skin.sharedMaterial=material;skins.Add(skin);
                    // The photo-baked head carries Amjad's own brows and his short buzz cut with
                    // its receding hairline, so the stock brows and the thick hair mesh are hidden.
                    if(amjadAppearance && (name=="Brows" || name=="Hair")) skin.enabled=false;
                    int shapes=reader.ReadInt32();
                    for(int s=0;s<shapes;s++)
                    {
                        string shape=ReadString(reader);Vector3[] delta=new Vector3[n];for(int v=0;v<n;v++) delta[v]=ReadVector(reader);
                        mesh.AddBlendShapeFrame(shape,100f,delta,null,null);
                        expressions.Add(new Expression {skin=skin,index=s,name=shape});
                    }
                }
            }
            rootRest = Root.localPosition;
            PoseSeated();
            // Capture rest-pose rotations/positions BEFORE anything else moves them, so pose blending
            // and the walk cycle can restore a known-good skeleton each frame.
            foreach(var kv in bones)
            {
                boneRestRotation[kv.Key]=kv.Value.localRotation;
                boneRestPosition[kv.Key]=kv.Value.localPosition;
            }
            StandingHeight = 1.75f;
            chest=Chest;chestRest=chest.localRotation;
            // Initialise the pose-blended chest rest to the seated pose so AnimateFace works
            // even before the first SetPoseBlend call (e.g. on frame 0 in seated mode).
            chestBlendRest = chestRest;
            leftEye=Bone("eye.L");rightEye=Bone("eye.R");
            BuildHitZones();
            // Build both seated and standing dictionaries in one pass so per-frame blending is cheap.
            CachePoses();
            CurrentPose = Pose.Seated;
            CharacterSurface.Apply(transform, amjadAppearance);
            CharacterGroom.Apply(this, amjadAppearance);
            CharacterWardrobe.Apply(this, amjadAppearance);
            motionLayer = CharacterMotionLayer.Attach(this);
        }
        static void FinalizeMesh(Mesh mesh,bool smoothSurface)
        {
            mesh.RecalculateNormals();
            if(smoothSurface) WeldCoincidentNormals(mesh,35f);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
        }
        internal static void WeldCoincidentNormals(Mesh mesh,float maxAngle)
        {
            Vector3[] vertices=mesh.vertices;
            Vector3[] normals=mesh.normals;
            var groups=new Dictionary<CoincidentPosition,List<int>>(vertices.Length);
            for(int i=0;i<vertices.Length;i++)
            {
                var position=new CoincidentPosition(vertices[i]);
                if(!groups.TryGetValue(position,out List<int> group))
                {
                    group=new List<int>();
                    groups.Add(position,group);
                }
                group.Add(i);
            }
            Vector3[] welded=(Vector3[])normals.Clone();
            float minimumDot=Mathf.Cos(maxAngle*Mathf.Deg2Rad);
            foreach(List<int> group in groups.Values)
            {
                if(group.Count<2) continue;
                for(int i=0;i<group.Count;i++)
                {
                    int index=group[i];
                    Vector3 normal=normals[index];
                    Vector3 sum=Vector3.zero;
                    for(int j=0;j<group.Count;j++)
                    {
                        Vector3 candidate=normals[group[j]];
                        if(Vector3.Dot(normal,candidate)>=minimumDot) sum+=candidate;
                    }
                    if(sum.sqrMagnitude>0.00000001f) welded[index]=sum.normalized;
                }
            }
            mesh.normals=welded;
        }
        struct CoincidentPosition : IEquatable<CoincidentPosition>
        {
            readonly float x,y,z;
            public CoincidentPosition(Vector3 point)
            {
                x=point.x;y=point.y;z=point.z;
            }
            public bool Equals(CoincidentPosition other) => x.Equals(other.x) && y.Equals(other.y) && z.Equals(other.z);
            public override bool Equals(object obj) => obj is CoincidentPosition other && Equals(other);
            public override int GetHashCode()
            {
                unchecked
                {
                    int hash=x.GetHashCode();
                    hash=(hash*397)^y.GetHashCode();
                    return (hash*397)^z.GetHashCode();
                }
            }
        }
        static string ReadString(BinaryReader r) => Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
        static Vector3 ReadVector(BinaryReader r) => new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        void Aim(string start,string end,Vector3 target)
        {
            Transform a=Bone(start),b=Bone(end);
            a.rotation=Quaternion.FromToRotation(b.position-a.position,transform.TransformPoint(target)-a.position)*a.rotation;
        }
        void PoseSeated()
        {
            Bone("root").localPosition = rootRest + Vector3.up * .44f;
            foreach(string side in new[]{"L","R"})
            {
                float sign=side=="L"?1f:-1f;
                Aim("upperleg01."+side,"lowerleg01."+side,new Vector3(sign*.17f,.51f,.40f));
                Aim("lowerleg01."+side,"foot."+side,new Vector3(sign*.18f,.07f,.44f));
                Bone("foot."+side).rotation=transform.rotation;
                Aim("upperarm01."+side,"lowerarm01."+side,new Vector3(sign*.27f,.80f,.09f));
                Aim("lowerarm01."+side,"wrist."+side,new Vector3(sign*.085f,.79f,.29f));
                Transform wrist=Bone("wrist."+side);
                Vector3 forward=wrist.TransformDirection(new Vector3(sign*.012f,-.015f,.029f));
                wrist.rotation=Quaternion.FromToRotation(forward,transform.forward)*wrist.rotation;
            }
        }
        // PoseStanding is the canonical "on his own two feet" pose: hips over ankles, knees
        // slightly bent for a man in handcuffs, arms hanging in front. The numbers are local-
        // space targets relative to the avatar pivot. Foot aim ends at y=0 so the toes rest on
        // the floor without needing to shift the avatar transform itself.
        void PoseStanding()
        {
            Root.localPosition = rootRest + Vector3.up * .82f;
            foreach(string side in new[]{"L","R"})
            {
                float sign=side=="L"?1f:-1f;
                // Thigh hangs straight down with a small forward bow so the knees don't lock.
                Aim("upperleg01."+side,"lowerleg01."+side,new Vector3(sign*.10f,.5f,.05f));
                Aim("lowerleg01."+side,"foot."+side,new Vector3(sign*.10f,0f,.07f));
                Bone("foot."+side).rotation=transform.rotation;
                if(Unrestrained)
                {
                    // Relaxed arms: upper arm hangs just behind the shoulder line, forearm
                    // slightly forward so the elbow keeps a natural soft bend.
                    Aim("upperarm01."+side,"lowerarm01."+side,new Vector3(sign*.215f,1.15f,-.025f));
                    Aim("lowerarm01."+side,"wrist."+side,new Vector3(sign*.235f,.905f,.045f));
                    continue;
                }
                // Arms hang forward of the body (restrained), wrists toward the front centreline.
                Aim("upperarm01."+side,"lowerarm01."+side,new Vector3(sign*.25f,1.17f,.10f));
                Aim("lowerarm01."+side,"wrist."+side,new Vector3(sign*.09f,1.03f,.28f));
                Transform wrist=Bone("wrist."+side);
                Vector3 forward=wrist.TransformDirection(new Vector3(sign*.012f,-.015f,.029f));
                wrist.rotation=Quaternion.FromToRotation(forward,transform.forward)*wrist.rotation;
            }
        }
        // Build both poses once into dictionaries so SetPoseBlend() is a cheap per-frame slerp
        // instead of an Aim() rebuild every frame. The captured values come straight from the
        // rigged bone transforms after PoseSeated() and PoseStanding() are applied in turn.
        Dictionary<string,Quaternion> seatedRot, standingRot;
        Dictionary<string,Vector3> seatedPos, standingPos;
        void CachePoses()
        {
            seatedRot = new Dictionary<string, Quaternion>();
            seatedPos = new Dictionary<string, Vector3>();
            foreach(var kv in bones) { seatedRot[kv.Key] = kv.Value.localRotation; seatedPos[kv.Key] = kv.Value.localPosition; }
            PoseStanding();
            standingRot = new Dictionary<string, Quaternion>();
            standingPos = new Dictionary<string, Vector3>();
            foreach(var kv in bones) { standingRot[kv.Key] = kv.Value.localRotation; standingPos[kv.Key] = kv.Value.localPosition; }
            // Apply the seated pose back so the scene still starts seated; SuspectController
            // will blend upward once it kicks in.
            SetPoseBlend(0f);
        }
        // 0 = full seated, 1 = full standing. The chest/head blendshapes for stress keep working
        // because they're written in LocalToBranch relative to chestRest, on top of whatever this
        // method set for the chest/spine bones.
        public void SetPoseBlend(float standing)
        {
            standing = Mathf.Clamp01(standing);
            PoseBlend = standing;
            CurrentPose = standing > 0.5f ? Pose.Standing : Pose.Seated;
            foreach(var kv in bones)
            {
                if(seatedRot.TryGetValue(kv.Key, out var sRot) && standingRot.TryGetValue(kv.Key, out var stRot))
                    kv.Value.localRotation = Quaternion.Slerp(sRot, stRot, standing);
                if(seatedPos.TryGetValue(kv.Key, out var sPos) && standingPos.TryGetValue(kv.Key, out var stPos))
                    kv.Value.localPosition = Vector3.Lerp(sPos, stPos, standing);
            }
            if(bones.TryGetValue("spine03", out var chestBone))
                chestBlendRest = chestBone.localRotation;
        }
        /// <summary>
        /// Rebuilds the standing pose with free arms (no restraints). Used for officers.
        /// </summary>
        public void SetUnrestrained()
        {
            Unrestrained = true;
            foreach(var kv in bones)
            {
                kv.Value.localRotation = boneRestRotation[kv.Key];
                kv.Value.localPosition = boneRestPosition[kv.Key];
            }
            PoseStanding();
            foreach(var kv in bones) { standingRot[kv.Key] = kv.Value.localRotation; standingPos[kv.Key] = kv.Value.localPosition; }
            SetPoseBlend(PoseBlend);
        }

        // Step length that matches the leg swing below; callers advance the phase by
        // distance * WalkPhasePerMetre so the feet do not slide over the floor.
        public const float StepLength = .54f;
        public const float WalkPhasePerMetre = Mathf.PI / StepLength;

        // AddWalkLayer applies a walk cycle on top of whatever pose-blend SetPoseBlend just
        // set. Rotations are applied about the avatar's own lateral axis, so a positive angle
        // always swings a limb backwards regardless of how the bone was aimed.
        //   thigh  : swings forward/back
        //   knee   : flexes during the swing phase only (never bends backwards)
        //   foot   : stays near level and lifts its toes while swinging
        //   pelvis : dips at heel strike, rises at mid-stance, sways over the stance leg
        //   arms   : swing opposite the legs when the character is not restrained
        public void AddWalkLayer(float phase, float weight)
        {
            weight = Mathf.Clamp01(weight);
            if(weight < 0.001f) return;
            Vector3 lateral = transform.right;
            foreach(string side in new[]{"L","R"})
            {
                float sideSign = side=="L"?1f:-1f;
                float p = phase + (side=="L"?0f:Mathf.PI);
                float s = Mathf.Sin(p), c = Mathf.Cos(p);
                float thighAngle = -18f * s * weight;                       // negative = forward
                float swing = Mathf.Max(0f, c);
                float kneeFlex = (52f * swing * swing + 5f) * weight;      // positive = shin back
                float footAngle = -(thighAngle + kneeFlex) * .85f - 10f * swing * weight;
                Transform thigh = Bone("upperleg01."+side), shin = Bone("lowerleg01."+side), foot = Bone("foot."+side);
                thigh.rotation = Quaternion.AngleAxis(thighAngle, lateral) * thigh.rotation;
                shin.rotation = Quaternion.AngleAxis(kneeFlex, lateral) * shin.rotation;
                foot.rotation = Quaternion.AngleAxis(footAngle, lateral) * foot.rotation;
                if(Unrestrained)
                {
                    Transform upper = Bone("upperarm01."+side), lower = Bone("lowerarm01."+side);
                    float armAngle = 15f * s * weight;                      // opposite to this leg
                    upper.rotation = Quaternion.AngleAxis(armAngle, lateral) * upper.rotation;
                    lower.rotation = Quaternion.AngleAxis(-(4f + 10f * Mathf.Max(0f, -s)) * weight, lateral) * lower.rotation;
                }
                if(side=="L")
                {
                    // Pelvis: lowest at heel strike (thigh at its extremes), highest mid-stance,
                    // shifted toward whichever leg is carrying the weight.
                    Root.localPosition += new Vector3(.012f * -c * sideSign * weight, -.032f * s * s * weight, 0f);
                    Root.localRotation = Quaternion.Euler(0f, 4f * s * weight, 0f) * Root.localRotation;
                }
            }
            // Shoulders counter-rotate against the hips so the head stays steady.
            Chest.localRotation = Chest.localRotation * Quaternion.Euler(0f, -6f * Mathf.Sin(phase) * weight, 0f);
        }

        /// <summary>Turns neck and head toward a world point, clamped to a comfortable range.</summary>
        public void LookToward(Vector3 worldPoint, float weight, float maxYaw = 55f, float maxPitch = 25f)
        {
            if(weight < .001f) return;
            Transform h = Head;
            Vector3 local = transform.InverseTransformDirection(worldPoint - h.position);
            float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -maxYaw, maxYaw);
            float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -maxPitch, maxPitch);
            Quaternion delta = Quaternion.AngleAxis(yaw * weight, transform.up) * Quaternion.AngleAxis(pitch * weight, transform.right);
            if(bones.TryGetValue("neck01", out Transform neck))
            {
                neck.rotation = Quaternion.Slerp(Quaternion.identity, delta, .4f) * neck.rotation;
                h.rotation = Quaternion.Slerp(Quaternion.identity, delta, .6f) * h.rotation;
            }
            else h.rotation = delta * h.rotation;
        }

        /// <summary>
        /// Splits the clothing mesh at a height into shirt and trousers sub-meshes so a
        /// uniform can be coloured without a dedicated texture.
        /// </summary>
        public void SplitClothing(float waistY, Material upper, Material lower)
        {
            SkinnedMeshRenderer clothing = skins.Find(renderer => renderer.name == "Clothing");
            if(clothing == null) return;
            Mesh mesh = clothing.sharedMesh;
            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            var top = new List<int>(triangles.Length);
            var bottom = new List<int>(triangles.Length);
            for(int i = 0; i < triangles.Length; i += 3)
            {
                float y = (vertices[triangles[i]].y + vertices[triangles[i+1]].y + vertices[triangles[i+2]].y) / 3f;
                List<int> target = y >= waistY ? top : bottom;
                target.Add(triangles[i]); target.Add(triangles[i+1]); target.Add(triangles[i+2]);
            }
            mesh.subMeshCount = 2;
            mesh.SetTriangles(top, 0);
            mesh.SetTriangles(bottom, 1);
            clothing.sharedMaterials = new[] { upper, lower };
        }

        public void SetMaterial(string part, Material material)
        {
            SkinnedMeshRenderer renderer = skins.Find(r => r.name == part);
            if(renderer != null) renderer.sharedMaterial = material;
        }

        public void SetHairColor(Color color)
        {
            SkinnedMeshRenderer renderer = skins.Find(r => r.name == "Hair");
            if(renderer == null) return;
            Material material = new Material(renderer.sharedMaterial) { name = renderer.sharedMaterial.name + "_Tinted" };
            RuntimeAssets.Own(material);
            material.SetColor("_BaseColor", color);
            renderer.sharedMaterial = material;
        }

        void BuildHitZones()
        {
            var skull=new GameObject("Head");skull.transform.SetParent(Head,false);skull.transform.localPosition=new Vector3(0f,.055f,.025f);
            var sphere=skull.AddComponent<SphereCollider>();sphere.radius=.115f;skull.AddComponent<DetaineeHitZone>();
            Capsule("Torso",Bone("spine05"),Bone("neck01").position,.145f);
            foreach(string side in new[]{"L","R"})
            {
                Capsule("UpperArm",Bone("upperarm01."+side),Bone("lowerarm01."+side).position,.055f);
                Capsule("Forearm",Bone("lowerarm01."+side),Bone("wrist."+side).position,.045f);
                Capsule("Thigh",Bone("upperleg01."+side),Bone("lowerleg01."+side).position,.09f);
                Capsule("Shin",Bone("lowerleg01."+side),Bone("foot."+side).position,.06f);
                Capsule("Foot",Bone("foot."+side),Bone("toe2-3."+side).position,.05f);
                var hand=Bone("wrist."+side).gameObject.AddComponent<SphereCollider>();hand.center=new Vector3(0f,0f,.035f);hand.radius=.05f;
                hand.gameObject.AddComponent<DetaineeHitZone>();
            }
        }
        static void Capsule(string name,Transform from,Vector3 end,float radius)
        {
            var zone=new GameObject(name);zone.transform.SetParent(from,false);Vector3 d=from.InverseTransformPoint(end);
            zone.transform.localPosition=d*.5f;zone.transform.localRotation=Quaternion.FromToRotation(Vector3.up,d);
            var collider=zone.AddComponent<CapsuleCollider>();collider.radius=radius;collider.height=d.magnitude+radius;
            zone.AddComponent<DetaineeHitZone>();
        }
        public void AnimateFace(float stress,float reassurance,float speech)
        {
            float time=Time.time;
            if(time>nextBlink) {blinkAt=time;nextBlink=time+UnityEngine.Random.Range(2.7f,5.8f);}
            float blink=Mathf.Clamp01(1f-Mathf.Abs((time-blinkAt-.075f)/.075f));
            foreach(var expression in expressions)
            {
                float value=0f;
                switch(expression.name)
                {
                    case "eye-left-closure": case "eye-right-closure": value=Mathf.Max(blink,stress*.23f); break;
                    case "eyebrows-left-inner-up": case "eyebrows-right-inner-up": value=stress*.6f;break;
                    case "eyebrows-left-down": case "eyebrows-right-down": value=(1f-reassurance)*.12f;break;
                    case "mouth-open": value=Mathf.Clamp01(speech)*.48f+stress*.035f;break;
                    case "mouth-depression":value=stress*.6f;break;
                    case "mouth-corner-puller":value=reassurance*.08f;break;
                }
                expression.skin.SetBlendShapeWeight(expression.index,value*100f);
            }
            chest.localRotation=chestBlendRest*Quaternion.Euler(Mathf.Sin(time*Mathf.Lerp(1.8f,3.8f,stress))*.65f,0f,0f);
            Quaternion glance=Quaternion.Euler(Mathf.Sin(time*.73f)*1.3f,Mathf.Sin(time*.41f)*2f,0f);
            leftEye.localRotation=glance;rightEye.localRotation=glance;
            if(motionLayer != null) motionLayer.Apply(stress, reassurance, speech);
        }
    }
    public sealed class DetaineeHitZone : MonoBehaviour { }
}
