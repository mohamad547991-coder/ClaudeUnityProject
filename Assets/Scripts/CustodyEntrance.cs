using System.Collections;
using UnityEngine;

namespace CuratorStudy
{
    [DefaultExecutionOrder(300)]
    public sealed class CustodyEntrance : MonoBehaviour
    {
        InterviewDoor door;
        SuspectController suspect;
        CharacterAvatar detainee, officer;
        bool holdingShoulder;
        float phase;
        // The officer's gait is driven by how far he actually travels each frame, so his
        // feet stay planted whether he is leading, side-stepping at the chair or leaving.
        float officerPhase, officerWeight;
        Vector3 lastOfficerPosition;
        public bool Finished { get; private set; }
        public string Stage { get; private set; } = "Waiting";
        public float ShoulderGripError { get; private set; }

        public void Configure(InterviewDoor entry, SuspectController person)
        {
            door=entry;suspect=person;detainee=person.GetComponent<CharacterAvatar>();
            suspect.transform.SetPositionAndRotation(new Vector3(-1.72f,0,-4.15f),Quaternion.identity);
            suspect.SetEntrancePose(1,0,0);
            var actor=new GameObject("EscortingPoliceOfficer");
            officer=actor.AddComponent<CharacterAvatar>();officer.Build();
            officer.SetUnrestrained();officer.SetPoseBlend(1);
            foreach(var collider in actor.GetComponentsInChildren<Collider>()) collider.enabled=false;
            DressOfficer();
            UpdateEscortPosition();
            lastOfficerPosition=officer.transform.position;
        }

        void DressOfficer()
        {
            Material shirt=Build.Mat("PoliceShirt",new Color(.10f,.15f,.25f),0f,.28f);
            Material trousers=Build.Mat("PoliceTrousers",new Color(.04f,.05f,.075f),0f,.25f);
            Material boots=Build.Mat("PoliceBoots",new Color(.018f,.018f,.02f),.05f,.6f);
            Material leather=Build.Mat("PoliceBelt",new Color(.02f,.02f,.022f),.05f,.55f);
            Material silver=Build.Mat("PoliceSilver",new Color(.72f,.73f,.70f),.15f,.7f);
            Material capNavy=Build.Mat("PoliceCapNavy",new Color(.05f,.07f,.12f),0f,.3f);
            Material capBand=Build.Mat("PoliceCapBand",new Color(.015f,.015f,.02f),0f,.35f);
            Material visor=Build.Mat("PoliceCapVisor",new Color(.01f,.01f,.012f),.1f,.85f);
            // Mesh space: the waist sits at y~0.12 (hips at the origin, head top at 0.94).
            officer.SplitClothing(.12f,shirt,trousers);
            officer.SetMaterial("Shoes",boots);
            officer.SetHairColor(new Color(.045f,.04f,.035f));

            // Duty belt with buckle, carried by the lowest spine bone.
            Transform hips=officer.Bone("spine05");
            Band("PoliceDutyBelt",hips,new Vector3(0f,.004f,.017f),.188f,.150f,.046f,leather);
            Build.RoundedBox("PoliceBeltBuckle",hips,new Vector3(0f,.004f,.17f),new Vector3(.055f,.038f,.012f),silver,.004f,false);
            Build.RoundedBox("PoliceRadioPouch",hips,new Vector3(-.205f,-.005f,.04f),new Vector3(.035f,.09f,.06f),leather,.01f,false);
            Build.RoundedBox("PoliceCuffCase",hips,new Vector3(.12f,-.002f,-.125f),new Vector3(.07f,.05f,.035f),leather,.01f,false);

            // Peaked cap: band, slightly flared crown, glossy visor, silver badge.
            Transform head=officer.Head;
            Build.Cylinder("PoliceCapBand",head,new Vector3(0f,.135f,.015f),new Vector3(.192f,.028f,.218f),capBand,false);
            var crown=Build.Cylinder("PoliceCap",head,new Vector3(0f,.172f,.022f),new Vector3(.228f,.019f,.252f),capNavy,false);
            crown.transform.localRotation=Quaternion.Euler(-5f,0f,0f);
            var peak=Build.Cylinder("PoliceCapPeak",head,new Vector3(0f,.114f,.105f),new Vector3(.172f,.0045f,.13f),visor,false);
            peak.transform.localRotation=Quaternion.Euler(22f,0f,0f);
            var capBadge=Build.Cylinder("PoliceCapBadge",head,new Vector3(0f,.152f,.126f),new Vector3(.034f,.004f,.04f),silver,false);
            capBadge.transform.localRotation=Quaternion.Euler(90f,0f,0f);

            // Chest badge and shoulder epaulettes.
            Transform chest=officer.Bone("spine01");
            Build.RoundedBox("PoliceChestBadge",chest,new Vector3(.075f,-.012f,.214f),new Vector3(.045f,.055f,.008f),silver,.006f,false);
            foreach(string side in new[]{"L","R"})
            {
                float sign=side=="L"?1f:-1f;
                Transform shoulder=officer.Bone("shoulder01."+side);
                // Follow the slope of the shoulder: the outer end sits lower than the collar end.
                var epaulette=Build.RoundedBox("PoliceEpaulette",shoulder,new Vector3(sign*.02f,.036f,.0f),new Vector3(.11f,.012f,.055f),capNavy,.005f,false);
                epaulette.transform.localRotation=Quaternion.Euler(0f,0f,-15f*sign);
            }
            Build.ShadowBlob("OfficerShadow",officer.transform,Vector3.zero,new Vector2(.75f,.6f),.45f);
        }

        IEnumerator Start()
        {
            yield return new WaitForSeconds(.8f);
            Stage="Opening";
            yield return door.Move(true);
            holdingShoulder=true;Stage="Escorting";
            yield return WalkSuspect(new Vector3(-1.72f,0,-2.25f));
            yield return WalkSuspect(new Vector3(-1.72f,0,1.23f));
            yield return WalkSuspect(new Vector3(.65f,0,1.23f));
            Stage="Seating";
            Quaternion initial=suspect.transform.rotation;
            for(float t=0;t<1;t+=Time.deltaTime)
            {
                suspect.transform.rotation=Quaternion.Slerp(initial,Quaternion.Euler(0,180,0),Mathf.SmoothStep(0,1,t));
                suspect.SetEntrancePose(1,phase,0);UpdateEscortPosition();yield return null;
            }
            suspect.transform.rotation=Quaternion.Euler(0,180,0);
            Vector3 start=suspect.transform.position;
            for(float t=0;t<1;t+=Time.deltaTime/1.6f)
            {
                float blend=Mathf.SmoothStep(0,1,t);
                suspect.transform.position=Vector3.Lerp(start,InterrogationRoom.Seat,blend);
                suspect.SetEntrancePose(1-blend,phase,0);UpdateEscortPosition();yield return null;
            }
            suspect.CompleteEntrance();holdingShoulder=false;
            AudioManager.Instance?.PlayAt("CuffChain",suspect.transform.position,.2f,1f);
            yield return new WaitForSeconds(.6f);
            Stage="Exiting";
            // Clear the seats along the same open aisle used for entry.
            yield return WalkOfficer(new Vector3(.03f,0,1.23f));
            yield return WalkOfficer(new Vector3(-1.72f,0,1.23f));
            yield return WalkOfficer(new Vector3(-1.72f,0,-4.1f));
            Stage="Closing";
            yield return TurnOfficer(Quaternion.identity);
            yield return door.Move(false);
            door.LockedForEntrance=false;
            officer.gameObject.SetActive(false);
            Finished=true;Stage="Finished";
        }

        IEnumerator WalkSuspect(Vector3 destination)
        {
            float speed=0f;
            while(Vector3.Distance(suspect.transform.position,destination)>.015f)
            {
                Vector3 direction=destination-suspect.transform.position;
                float remaining=direction.magnitude;
                // Ease in and out of each leg of the route instead of starting at full pace.
                speed=Mathf.MoveTowards(speed,Mathf.Min(.70f,remaining*1.6f+.12f),Time.deltaTime*1.4f);
                suspect.transform.rotation=Quaternion.RotateTowards(suspect.transform.rotation,Quaternion.LookRotation(direction),150*Time.deltaTime);
                Vector3 before=suspect.transform.position;
                suspect.MoveSafely(suspect.transform.position+direction.normalized*(speed*Time.deltaTime));
                phase+=Vector3.Distance(before,suspect.transform.position)*CharacterAvatar.WalkPhasePerMetre;
                suspect.SetEntrancePose(1,phase,Mathf.Clamp01(speed/.5f));
                UpdateEscortPosition();Footsteps();yield return null;
            }
            suspect.transform.position=destination;
            suspect.SetEntrancePose(1,phase,0);
        }
        IEnumerator WalkOfficer(Vector3 destination)
        {
            float speed=0f;
            while(Vector3.Distance(officer.transform.position,destination)>.015f)
            {
                Vector3 direction=destination-officer.transform.position;direction.y=0;
                Quaternion facing=Quaternion.LookRotation(direction);
                // Turn mostly on the spot before striding off in a new direction.
                float misalignment=Quaternion.Angle(officer.transform.rotation,facing);
                officer.transform.rotation=Quaternion.RotateTowards(officer.transform.rotation,facing,200*Time.deltaTime);
                float target=misalignment>50f?.15f:Mathf.Min(.95f,direction.magnitude*1.8f+.15f);
                speed=Mathf.MoveTowards(speed,target,Time.deltaTime*1.6f);
                officer.transform.position=Vector3.MoveTowards(officer.transform.position,destination,speed*Time.deltaTime);
                Footsteps();yield return null;
            }
            officer.transform.position=destination;
        }
        IEnumerator TurnOfficer(Quaternion facing)
        {
            Quaternion from=officer.transform.rotation;
            float duration=Mathf.Max(.25f,Quaternion.Angle(from,facing)/180f*.9f);
            for(float t=0;t<1;t+=Time.deltaTime/duration)
            {
                officer.transform.rotation=Quaternion.Slerp(from,facing,Mathf.SmoothStep(0,1,t));
                yield return null;
            }
            officer.transform.rotation=facing;
        }
        float nextStep;
        void Footsteps()
        {
            if(Time.time<nextStep)return;
            nextStep=Time.time+.55f;
            AudioManager.Instance?.PlayAt("Footstep",officer.transform.position,.20f,1.8f);
        }
        void UpdateEscortPosition()
        {
            officer.transform.position=suspect.transform.position+new Vector3(-.50f,0,.06f);
            officer.transform.rotation=suspect.transform.rotation;
        }
        void LateUpdate()
        {
            if(officer==null || !officer.gameObject.activeSelf)return;
            // Gait from real travel: phase follows distance, weight follows speed.
            Vector3 position=officer.transform.position;
            Vector3 travelled=position-lastOfficerPosition;travelled.y=0;
            lastOfficerPosition=position;
            float dt=Mathf.Max(Time.deltaTime,.0001f);
            float speed=travelled.magnitude/dt;
            // Turning in place still needs small steps; count yaw as a little travel.
            officerPhase+=travelled.magnitude*CharacterAvatar.WalkPhasePerMetre;
            officerWeight=Mathf.MoveTowards(officerWeight,Mathf.Clamp01(speed/.45f),dt*4f);
            officer.SetPoseBlend(1);
            officer.AnimateFace(.05f,.6f,0f);
            officer.AddWalkLayer(officerPhase,officerWeight);
            if(detainee!=null && (holdingShoulder || Stage=="Seating" || Stage=="Exiting"))
                officer.LookToward(detainee.Head.position,holdingShoulder?.75f:.35f);
            if(!holdingShoulder)return;
            // Solve the officer's arm after both animated skeletons have updated.
            // Use the near shoulder and near arm as the pair turns in the aisle.
            // Keeping a fixed left/right pair makes the hand reach across both bodies.
            string arm="L";Vector3 target=Vector3.zero;float nearest=float.MaxValue;
            foreach(string handSide in new[]{"L","R"})
                foreach(string shoulderSide in new[]{"L","R"})
                {
                    Vector3 shoulder=detainee.Bone("upperarm01."+shoulderSide).position+Vector3.down*.025f;
                    float distance=Vector3.Distance(officer.Bone("upperarm01."+handSide).position,shoulder);
                    if(distance<nearest){nearest=distance;arm=handSide;target=shoulder;}
                }
            Reach(officer.Bone("upperarm01."+arm),officer.Bone("lowerarm01."+arm),officer.Bone("wrist."+arm),target);
            ShoulderGripError=Vector3.Distance(officer.Bone("wrist."+arm).position,target);
        }
        static void Reach(Transform upper,Transform elbow,Transform wrist,Vector3 target)
        {
            float a=Vector3.Distance(upper.position,elbow.position), b=Vector3.Distance(elbow.position,wrist.position);
            Vector3 delta=target-upper.position;
            float length=Mathf.Clamp(delta.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);
            Vector3 forward=delta.normalized;
            Vector3 bend=Vector3.ProjectOnPlane(Vector3.down,forward).normalized;
            float along=(a*a-b*b+length*length)/(2*length);
            Vector3 elbowTarget=upper.position+forward*along+bend*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            upper.rotation=Quaternion.FromToRotation(elbow.position-upper.position,elbowTarget-upper.position)*upper.rotation;
            elbow.rotation=Quaternion.FromToRotation(wrist.position-elbow.position,target-elbow.position)*elbow.rotation;
        }

        // Elliptical band (open top and bottom) used for the duty belt.
        static GameObject Band(string name,Transform parent,Vector3 center,float rx,float rz,float height,Material mat)
        {
            const int segments=28;
            var vertices=new Vector3[segments*2];var normals=new Vector3[segments*2];var uv=new Vector2[segments*2];
            var triangles=new int[segments*6];
            for(int i=0;i<segments;i++)
            {
                float a=i*Mathf.PI*2f/segments;
                Vector3 rim=new Vector3(Mathf.Cos(a)*rx,0f,Mathf.Sin(a)*rz);
                Vector3 n=new Vector3(Mathf.Cos(a)/rx,0f,Mathf.Sin(a)/rz).normalized;
                vertices[i*2]=rim+Vector3.down*height*.5f;vertices[i*2+1]=rim+Vector3.up*height*.5f;
                normals[i*2]=n;normals[i*2+1]=n;
                uv[i*2]=new Vector2(i/(float)segments,0);uv[i*2+1]=new Vector2(i/(float)segments,1);
                int j=(i+1)%segments,k=i*6;
                // Wound so the outside faces are front faces.
                triangles[k]=i*2;triangles[k+1]=i*2+1;triangles[k+2]=j*2;
                triangles[k+3]=j*2;triangles[k+4]=i*2+1;triangles[k+5]=j*2+1;
            }
            Mesh mesh=RuntimeAssets.Own(new Mesh{name=name+"Mesh",vertices=vertices,normals=normals,uv=uv,triangles=triangles});
            mesh.RecalculateBounds();
            var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localPosition=center;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=mat;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }
}
