using UnityEngine;
using UnityEngine.UI;

namespace CuratorStudy
{
    public static class DetaineeProfile
    {
        public const string Name = "Elias Corvin";
        public const string ArabicName = "إلياس كورفين";
        public const int Age = 42;
        public const string Occupation = "Gallery accounts clerk";
        public const string CaseId = "SS-042 / THE SEALED STUDY";
    }

    public class CaseDossier : Grabbable { }

    public static class InterviewProps
    {
        public static void Create()
        {
            Material leather = Build.Mat("DossierLeather", new Color(0.07f,0.13f,0.16f),0f,0.3f);
            Material paper = Build.Mat("FilePaper",new Color(0.92f,0.91f,0.85f),0f,0.1f);
            GameObject file = new GameObject("SuspectDossier_Grabbable");
            file.transform.SetPositionAndRotation(new Vector3(0.23f,0.807f,0.74f),Quaternion.Euler(90f,0f,-4f));
            Build.Box("Clipboard",file.transform,Vector3.zero,new Vector3(0.30f,0.40f,0.012f),leather);
            Build.Box("Paper",file.transform,new Vector3(0f,0f,-0.008f),new Vector3(0.28f,0.375f,0.003f),paper,false);
            Build.Box("Clip",file.transform,new Vector3(0f,0.192f,-0.013f),new Vector3(0.09f,0.018f,0.012f),Build.Mat("FileClip",Color.gray),false);
            Canvas canvas = UIFactory.WorldCanvas(file.transform,new Vector3(0f,0f,-0.011f),0.27f,0.36f,12,"DetaineeFileText");
            Color ink = new Color(0.04f,0.09f,0.13f);
            UIFactory.Text(canvas,"ملف الموقوف",57,ink,new Vector2(0.05f,0.88f),new Vector2(0.95f,0.98f),TextAnchor.MiddleRight,true);
            UIFactory.Text(canvas,DetaineeProfile.CaseId,26,ink,new Vector2(0.05f,0.81f),new Vector2(0.95f,0.88f),TextAnchor.MiddleLeft);
            UIFactory.Text(canvas,"الاسم: " + DetaineeProfile.ArabicName + "\nالعمر: " + DetaineeProfile.Age + " عامًا\nالمهنة: موظف حسابات المعرض\nالحالة: موقوف / الاتهام لم يُحسم",36,ink,new Vector2(0.05f,0.57f),new Vector2(0.95f,0.80f),TextAnchor.UpperRight,true);
            UIFactory.Text(canvas,"القضية\nاختفاء صاحب المعرض والاشتباه بتزوير إيصالات. يقول إن آخر لقاء كان في المعرض قبل منتصف الليل.\n\nالمقارنة\nسجل الحسابات / صورة بيت القوارب / الوصية.\n\nالمقابلة\nاطمئن عليه، واسمع روايته، ثم اعرض الأدلة.",31,ink,new Vector2(0.05f,0.10f),new Vector2(0.95f,0.56f),TextAnchor.UpperRight);
            UIFactory.Text(canvas,"ملف تدريب لشخصية خيالية / 01",25,ink,new Vector2(0.05f,0.01f),new Vector2(0.95f,0.08f),TextAnchor.MiddleCenter);
            CaseDossier grab = file.AddComponent<CaseDossier>();
            grab.DisplayName="ملف إلياس كورفين"; grab.holdDistance=0.22f; grab.Rb.mass=0.22f;
            grab.GrabText="إلياس كورفين، 42 عامًا، موظف حسابات المعرض. ارفع الصفحة لقراءتها واتركها بهدوء على الطاولة.";
            grab.RegisterRenderers(file.GetComponentsInChildren<Renderer>());

            CreateCup(new Vector3(-0.65f,0.8f,1.15f));
            GameObject recorder=new GameObject("PortableRecorder");recorder.transform.position=new Vector3(-0.55f,0.815f,0.76f);
            Build.Box("RecorderBody",recorder.transform,Vector3.zero,new Vector3(0.105f,0.045f,0.16f),leather);
            Build.Box("RecorderScreen",recorder.transform,new Vector3(0f,0.024f,0.025f),new Vector3(0.07f,0.003f,0.06f),Build.Mat("LCD",new Color(0.3f,0.65f,0.55f)),false);
            for(int i=0;i<4;i++) Build.Box("SpeakerSlot",recorder.transform,new Vector3(0f,0.024f,-0.027f-i*0.01f),new Vector3(0.07f,0.002f,0.003f),Build.Mat("Slot",Color.black),false);
            Setup(recorder,"Interview recorder",0.3f);
            GameObject cube=Build.Box("EvidenceSampleBlock",null,new Vector3(-0.07f,0.832f,1.18f),new Vector3(0.085f,0.095f,0.085f),Build.Mat("SampleBlock",new Color(0.52f,0.27f,0.12f)));
            Setup(cube,"Wooden sample block",0.16f);
            CreateTrainingProp();
        }
        static void CreateTrainingProp()
        {
            var prop=new GameObject("FoamTrainingProp");
            prop.transform.SetPositionAndRotation(new Vector3(.64f,.835f,1.02f),Quaternion.Euler(90f,0f,18f));
            Material foam=Build.Mat("TrainingFoam",new Color(.09f,.12f,.14f),0f,.15f);
            Material grip=Build.Mat("TrainingGrip",new Color(.25f,.31f,.33f),0f,.2f);
            Build.Cylinder("PaddedEnd",prop.transform,new Vector3(0f,.12f,0f),new Vector3(.065f,.21f,.065f),foam);
            Build.Cylinder("Grip",prop.transform,new Vector3(0f,-.15f,0f),new Vector3(.038f,.09f,.038f),grip);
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
            Material ceramic=Build.Mat("CupCeramic",new Color(0.65f,0.76f,0.78f),0f,0.4f);
            Build.Cylinder("CupBase",cup.transform,new Vector3(0f,0.006f,0f),new Vector3(0.085f,0.006f,0.085f),ceramic);
            // Hollow cup built from a ring of narrow sides, so its top remains visibly open.
            for(int i=0;i<16;i++)
            {
                float angle=i*Mathf.PI/8f;
                var side=Build.Box("CupWall",cup.transform,new Vector3(Mathf.Sin(angle)*0.04f,0.055f,Mathf.Cos(angle)*0.04f),new Vector3(0.017f,0.1f,0.008f),ceramic);
                side.transform.localRotation=Quaternion.Euler(0f,i*22.5f,0f);
            }
            Setup(cup,"Water cup",0.2f);
        }
    }

    [DefaultExecutionOrder(160)]
    public class PropContact : MonoBehaviour
    {
        float nextSound;
        Grabbable prop;
        RayInteractor previousHolder;
        readonly Vector3[] points=new Vector3[9],previous=new Vector3[9];
        Vector3 rigPosition;
        Quaternion rigRotation;
        float settleUntil;
        void Start()
        {
            prop=GetComponent<Grabbable>();
            Bounds bounds=new Bounds(Vector3.zero,Vector3.zero);
            foreach(Collider collider in GetComponentsInChildren<Collider>())
            {
                Bounds box=collider.bounds;
                for(int i=0;i<8;i++) bounds.Encapsulate(transform.InverseTransformPoint(box.center+Vector3.Scale(box.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
            }
            points[0]=bounds.center;
            for(int i=0;i<8;i++) points[i+1]=bounds.center+Vector3.Scale(bounds.extents*.85f,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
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
