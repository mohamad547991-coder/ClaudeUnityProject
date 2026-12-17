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
            if(TrainingLog.Instance!=null) TrainingLog.Instance.NoteUseOfForce();
            if(Time.time-lastSpokenImpact>3.5f)
            {
                InterviewDialogue.Instance.Speak(ImpactCount%2==1?"distress":"distress_again");lastSpokenImpact=Time.time;
            }
            if(!breath.isPlaying) breath.PlayDelayed(1.3f);
            if(hand!=null) hand.Haptic(.45f,.08f);
            AudioManager.Instance.PlayAt("Knock",point,.13f,3f);
            return true;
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
            float proximity=PlayerRig.Instance!=null?Vector3.Distance(head.position,PlayerRig.Instance.HeadPos):2f;
            float target=IsCrying?.9f:proximity<.55f?.65f:Mathf.Lerp(.22f,.06f,reassurance);
            if(!IsCrying && Time.time<emotionUntil) target=Mathf.Max(target,conversationStress);
            Stress=Mathf.MoveTowards(Stress,target,Time.deltaTime*.08f);
            float recoil=Mathf.Exp(-(Time.time-impactAt)*9f),tremble=Mathf.Sin(Time.time*16f)*(IsCrying?1f:0f);
            head.localPosition=Vector3.Lerp(head.localPosition,headRest+new Vector3(0f,-.008f*Stress,-.025f*recoil),Time.deltaTime*9f);
            float speaking=InterviewDialogue.Instance!=null && InterviewDialogue.Instance.IsSpeaking?InterviewDialogue.Instance.SpeechLevel:0f;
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
        Transform palm;
        readonly RaycastHit[] hits=new RaycastHit[32];
        readonly Collider[] overlaps=new Collider[32];
        void Start()
        {
            ray=GetComponent<RayInteractor>();
            var glove=Build.Mat("OfficerGlove",new Color(.13f,.17f,.19f),0f,.3f);
            palm=Build.Sphere("GlovedHand",transform,new Vector3(0f,-.014f,.045f),.055f,glove,false).transform;
            palm.localScale=new Vector3(.085f,.065f,.105f);
            for(int i=0;i<4;i++) Build.Sphere("Knuckle",palm,new Vector3(-.30f+i*.20f,.1f,.35f),.14f,glove,false);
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
            bool deliberate=Hand.GripHeld || ray.held!=null;
            if(palm!=null) palm.localScale=new Vector3(.085f,deliberate?.080f:.065f,deliberate?.080f:.11f);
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
