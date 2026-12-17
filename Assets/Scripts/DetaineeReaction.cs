using UnityEngine;

namespace CuratorStudy
{
    public class DetaineeReaction : MonoBehaviour
    {
        public bool IsCrying => Time.time<cryUntil;
        public int ImpactCount { get; private set; }
        public float Stress { get; private set; }=.18f;
        public string MoodLabel => IsCrying?"مضطرب / يحتاج إلى وقت":Stress>.50f?"متوتر":reassurance>.35f?"يستعيد هدوءه":"حذر";
        float conversationStress,emotionUntil;
        float cryUntil,nextImpact,impactAt=-100f,reassurance,lastSpokenImpact=-100f;
        Transform head;
        Vector3 headRest;
        CharacterAvatar avatar;
        DetaineeRagdoll ragdoll;
        // Track the most recent impact's world-space point so we can lean the body toward/away
        // from the strike. Stored as a Vector3 in avatar-local space.
        Vector3 lastImpactLocal;
        // Recoil magnitude (0..1) decays exponentially each frame; used for chest/upper-body lean.
        float recoilStrength;
        readonly Transform[] tears=new Transform[2];
        AudioSource breath;
        public void Setup(CharacterAvatar character)
        {
            avatar=character;head=avatar.Head;headRest=head.localPosition;
            Material water=Build.Mat("Tears",new Color(.60f,.73f,.78f),0f,.75f);
            for(int i=0;i<2;i++)
            {
                tears[i]=Build.Sphere("Tear",head,new Vector3(i==0?-.030f:.030f,.018f,.103f),.0025f,water,false).transform;
                tears[i].localScale=new Vector3(.0025f,.009f,.002f);tears[i].gameObject.SetActive(false);
            }
            breath=gameObject.AddComponent<AudioSource>();breath.spatialBlend=1f;breath.minDistance=.6f;breath.maxDistance=4f;breath.volume=.1f;breath.dopplerLevel=0f;
            breath.clip=CreateBreath();breath.loop=true;
        }
        public bool ReceiveImpact(float speed,Vector3 point,ControllerInput hand)
        {
            if(speed<1.1f || Time.time<nextImpact || SessionMenu.IsOpen) return false;
            nextImpact=Time.time+.8f;impactAt=Time.time;cryUntil=Time.time+16f;ImpactCount++;
            Stress=1f;reassurance=0f;
            recoilStrength = Mathf.Min(1f, recoilStrength + 0.55f);
            lastImpactLocal = transform.InverseTransformPoint(point);
            if(TrainingLog.Instance!=null) TrainingLog.Instance.NoteUseOfForce();
            DetaineeMemory.Ensure().NoteUseOfForce();
            if(Time.time-lastSpokenImpact>3.5f)
            {
                InterviewDialogue.Instance.Speak(ImpactCount%2==1?"distress":"distress_again");lastSpokenImpact=Time.time;
            }
            if(!breath.isPlaying) breath.PlayDelayed(1.3f);
            // Haptic intensity scales with strike speed; controllers give a brief, sharp buzz.
            if(hand!=null) hand.Haptic(Mathf.Clamp01(speed/8f)*.55f,.08f);
            // Choose the impact sound by which collider zone was struck. Zones are named in
            // CharacterAvatar.BuildHitZones: Head, Torso, UpperArm, Forearm, Thigh, Shin, Foot.
            string clip = ResolveImpactClip(point);
            AudioManager.Instance.PlayAt(clip,point,.18f,3.5f);
            if(ragdoll==null) ragdoll=GetComponent<DetaineeRagdoll>();
            if(ragdoll!=null)
            {
                Vector3 direction=PlayerRig.Instance!=null?(point-PlayerRig.Instance.HeadPos):transform.forward;
                direction.y=0f;
                ragdoll.Push(direction.normalized*speed,point);
            }
            return true;
        }
        static string ResolveImpactClip(Vector3 worldPoint)
        {
            // Cheap ray probe from the impact point along the player-to-suspect direction to
            // find the nearest DetaineeHitZone. We use a small sphere overlap rather than
            // re-running the full sweep because the impact has already been validated.
            var hits = Physics.OverlapSphere(worldPoint, 0.18f);
            string best = "ImpactBody";
            float bestDot = -1f;
            for(int i=0;i<hits.Length;i++)
            {
                var h = hits[i];
                if(h==null || h.GetComponent<DetaineeHitZone>()==null) continue;
                // Prefer the zone the strike is most aligned with (head-on hits score higher).
                Vector3 dir = (worldPoint - h.bounds.center).normalized;
                Vector3 toPlayer = PlayerRig.Instance != null
                    ? (PlayerRig.Instance.HeadPos - worldPoint).normalized : Vector3.zero;
                float d = Vector3.Dot(dir, toPlayer);
                if(d > bestDot) { bestDot = d; best = h.gameObject.name; }
            }
            if(best.StartsWith("Head")) return "ImpactHead";
            if(best.StartsWith("Foot") || best.StartsWith("Shin") || best.StartsWith("Thigh")) return "ImpactLimb";
            if(best.StartsWith("UpperArm") || best.StartsWith("Forearm")) return "ImpactLimb";
            return "ImpactBody";
        }
        // Drop the visible "crying" state when the avatar transitions to standing - keeps the
        // realistic scenario from having him sobbing AND being marched to the car at the same time.
        public void ResetAfterTransition()
        {
            cryUntil = 0f;
            Stress = 0.35f;
            reassurance = 0.45f;
            lastImpactLocal = Vector3.zero;
            recoilStrength = 0f;
            if(breath!=null && breath.isPlaying) breath.Stop();
        }
        public void CalmDown() {cryUntil=Mathf.Min(cryUntil,Time.time+2.5f);reassurance=Mathf.Clamp01(reassurance+.4f);}
        public void OnDialogue(string id)
        {
            if(id=="welfare" || id=="water" || id=="break") reassurance=Mathf.Clamp01(reassurance+.15f);
            if(id=="evidence") Stress=Mathf.Max(Stress,.62f);
        }
        public static bool IsBodyCollider(Collider collider) => collider!=null && collider.GetComponent<DetaineeHitZone>()!=null;
        public void ApplyConversationEmotion(string emotion)
        {
            conversationStress=emotion=="distressed"?.82f:emotion=="anxious"?.60f:emotion=="calm"?.08f:.22f;
            emotionUntil=Time.time+18f;
            if(emotion=="calm") reassurance=Mathf.Clamp01(reassurance+.15f);
        }
        public void Animate(Quaternion neutralTarget)
        {
            if(avatar==null) return;
            if(ragdoll==null) ragdoll=GetComponent<DetaineeRagdoll>();
            if(ragdoll!=null && ragdoll.Active) return;
            float proximity=PlayerRig.Instance!=null?Vector3.Distance(head.position,PlayerRig.Instance.HeadPos):2f;
            float target=IsCrying?.9f:proximity<.55f?.65f:Mathf.Lerp(.22f,.06f,reassurance);
            if(!IsCrying && Time.time<emotionUntil) target=Mathf.Max(target,conversationStress);
            Stress=Mathf.MoveTowards(Stress,target,Time.deltaTime*.08f);
            // Decay the body recoil exponentially (it lasts about 0.6 s before fading out).
            float recoil=Mathf.Exp(-(Time.time-impactAt)*9f);
            recoilStrength = Mathf.MoveTowards(recoilStrength, 0f, Time.deltaTime * 1.8f);
            float tremble=Mathf.Sin(Time.time*16f)*(IsCrying?1f:0f);
            // Head still recoils backward from the strike, but now we ALSO tilt the whole
            // chest away from the impact point so the upper body flinches realistically.
            head.localPosition=Vector3.Lerp(head.localPosition,headRest+new Vector3(0f,-.008f*Stress,-.025f*recoil),Time.deltaTime*9f);
            float speaking=InterviewDialogue.Instance!=null && InterviewDialogue.Instance.IsSpeaking?InterviewDialogue.Instance.SpeechLevel:0f;
            // Compute a small chest lean direction in world space, then convert to a local rotation.
            // Without this, every strike looks identical regardless of which side it came from.
            Vector3 leanDir = lastImpactLocal;
            leanDir.y = 0f;
            if(leanDir.sqrMagnitude > 0.0001f && recoilStrength > 0.01f)
            {
                Vector3 worldLean = transform.TransformDirection(leanDir.normalized);
                // The lean pushes the chest away from the strike.
                Quaternion leanRot = Quaternion.FromToRotation(Vector3.forward, -worldLean) * Quaternion.AngleAxis(recoilStrength * 14f, Vector3.right);
                neutralTarget = Quaternion.Slerp(neutralTarget, neutralTarget * leanRot, recoilStrength);
            }
            head.localRotation=Quaternion.Slerp(head.localRotation,neutralTarget*Quaternion.Euler(8f*Stress-16f*recoil+Mathf.Sin(Time.time*2.3f)*speaking*1.3f,tremble*.75f,tremble*.5f),Time.deltaTime*8f);
            avatar.AnimateFace(Stress,reassurance,InterviewDialogue.Instance!=null?InterviewDialogue.Instance.SpeechLevel:0f);
            for(int i=0;i<2;i++)
            {
                tears[i].gameObject.SetActive(IsCrying);
                float travel=Mathf.Repeat(Time.time*.18f+i*.43f,1f);
                tears[i].localPosition=new Vector3(i==0?-.031f:.031f,.018f-travel*.042f,.104f-travel*.006f);
            }
            if(!IsCrying && breath.isPlaying) breath.Stop();
        }
        static AudioClip CreateBreath()
        {
            const int rate=22050;float[] data=new float[rate*4];var random=new System.Random(123);float filtered=0f;
            for(int i=0;i<data.Length;i++)
            {
                float t=i/(float)rate,phase=t%1.35f;
                float pulse=Mathf.Exp(-Mathf.Pow((phase-.30f)/.15f,2f))+.45f*Mathf.Exp(-Mathf.Pow((phase-.65f)/.11f,2f));
                filtered=Mathf.Lerp(filtered,(float)(random.NextDouble()*2-1),.18f);
                data[i]=filtered*pulse*Mathf.Clamp01(t*8f)*Mathf.Clamp01((4f-t)*8f);
            }
            var clip=AudioClip.Create("UnevenBreathing",data.Length,1,rate,false);clip.SetData(data,0);return RuntimeAssets.Own(clip);
        }
    }

    [DefaultExecutionOrder(150)]
    public class HandContact : MonoBehaviour
    {
        public ControllerInput Hand;
        Vector3 previous,previousRigPosition;
        Quaternion previousRigRotation;
        bool initialized;
        RayInteractor ray;
        readonly RaycastHit[] hits=new RaycastHit[32];
        readonly Collider[] overlaps=new Collider[32];
        void Start()
        {
            // The visible hand is HandVisual (VRHands.cs); this component only detects contact.
            ray=GetComponent<RayInteractor>();
        }
        void LateUpdate()
        {
            if(PlayerRig.Instance==null || Hand==null) return;
            Transform rig=PlayerRig.Instance.transform;
            Vector3 local=rig.InverseTransformPoint(transform.position+transform.forward*.07f);
            bool jump=initialized && ((rig.position-previousRigPosition).sqrMagnitude>.04f || Quaternion.Angle(rig.rotation,previousRigRotation)>10f);
            previousRigPosition=rig.position;previousRigRotation=rig.rotation;
            if(!initialized || jump || !Hand.PoseTracked) {previous=local;initialized=true;return;}
            Vector3 from=rig.TransformPoint(previous),to=rig.TransformPoint(local);previous=local;
            // A fast tracked open-hand contact is physical too; grip only changes the hand pose.
            if(ray.held!=null || SessionMenu.IsOpen) return;
            ProcessSweep(from,to,Time.unscaledDeltaTime);
        }
        public bool ProcessSweep(Vector3 from,Vector3 to,float deltaTime,float radius=.065f)
        {
            Vector3 delta=to-from;float speed=delta.magnitude/Mathf.Max(deltaTime,.001f);
            if(delta.magnitude>.5f || speed<1.1f || speed>18f) return false;
            int count=Physics.SphereCastNonAlloc(from,radius,delta.normalized,hits,delta.magnitude,~0,QueryTriggerInteraction.Ignore);
            DetaineeReaction target=null;float nearest=float.MaxValue;Vector3 point=to;
            for(int i=0;i<count;i++)
            {
                if(Ignore(hits[i].collider)) continue;
                if(hits[i].distance<nearest)
                {
                    nearest=hits[i].distance;point=hits[i].point;
                    target=DetaineeReaction.IsBodyCollider(hits[i].collider)?hits[i].collider.GetComponentInParent<DetaineeReaction>():null;
                }
            }
            // A sweep can begin within a hit zone after a tracking frame; handle that overlap too.
            int n=Physics.OverlapSphereNonAlloc(from,radius,overlaps,~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
            {
                if(Ignore(overlaps[i])) continue;
                if(!DetaineeReaction.IsBodyCollider(overlaps[i])) continue;
                target=overlaps[i].GetComponentInParent<DetaineeReaction>();point=overlaps[i].ClosestPoint(to);break;
            }
            return target!=null && target.ReceiveImpact(speed,point,Hand);
        }
        static bool Ignore(Collider collider)
        {
            var prop=collider.GetComponentInParent<Grabbable>();return prop!=null && prop.Holder!=null;
        }
    }
}
