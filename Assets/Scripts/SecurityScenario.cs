using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace CuratorStudy
{
    // Fictional custody interview. Progress is part of the saved case.
    [DefaultExecutionOrder(250)]
    public class SecurityScenario : MonoBehaviour
    {
        public static SecurityScenario Instance { get; private set; }
        int steps;
        Text status;
        Transform head;
        Quaternion headRest;
        DetaineeReaction reaction;
        CharacterAvatar avatar;
        DetaineeRagdoll ragdoll;
        bool concluded;
        public bool WelfareChecked => (steps & 1) != 0;
        public bool AccountRecorded => (steps & 2) != 0;
        public bool EvidencePresented => (steps & 4) != 0;
        public bool ReadyForCharge => WelfareChecked && AccountRecorded && EvidencePresented;
        // The evidence put to the detainee is his case file on the interview table: it has to
        // be picked up and read first. (The old study clues - ledger, photo, will - can no longer
        // be found in this scene, which left the interview impossible to complete.)
        bool EvidenceReady
        {
            get
            {
                if (EvidenceManager.Instance != null && EvidenceManager.Instance.Has("ledger", "photo", "will")) return true;
                CaseDossier file = FindAnyObjectByType<CaseDossier>();
                return file != null && file.FirstGrabDone;
            }
        }
        public bool Concluded => concluded;
        public string Summary => "Welfare " + (WelfareChecked ? "CHECKED" : "PENDING") +
            " | Statement " + (AccountRecorded ? "RECORDED" : "PENDING") +
            " | Evidence " + (EvidencePresented ? "PRESENTED" : "PENDING");

        void Awake()
        {
            Instance = this;
            DetaineeMemory.Ensure();
            steps = PlayerPrefs.GetInt(EvidenceManager.PPrefix + "custody_steps", 0);
        }
        void OnDestroy() { if (Instance == this) Instance = null; }
        public static void Create(Vector3 position, bool interrogation = false)
        {
            GameObject root = new GameObject("CustodyScenario");
            SecurityScenario scenario = root.AddComponent<SecurityScenario>();
            scenario.BuildDetainee(position, interrogation);
            if (!interrogation) scenario.BuildPanel();
        }
        void LateUpdate()
        {
            if (ragdoll != null && ragdoll.Active) return;
            if (head == null || PlayerRig.Instance == null) return;
            Vector3 local = head.parent.InverseTransformPoint(PlayerRig.Instance.HeadPos) - head.localPosition;
            float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -22f, 22f);
            Quaternion target = headRest * Quaternion.Euler(Mathf.Sin(Time.time * 0.8f) * 1.2f, yaw, 0f);
            if(reaction!=null) reaction.Animate(target);
            else head.localRotation = Quaternion.Slerp(head.localRotation, target, Time.deltaTime * 2f);
        }
        bool CanAct => GameManager.Instance == null || GameManager.Instance.State != GameState.Ended;
        public void CheckWelfare()
        {
            if (!CanAct) { InterviewDialogue.Instance.Speak("case_closed"); return; }
            if (!WelfareChecked) Complete(1, "Welfare and restraint comfort checked; detainee able to communicate.");
            InterviewDialogue.Instance.Speak(reaction!=null && reaction.ImpactCount>0 ? "welfare_hurt" : "welfare");
        }
        public void RecordAccount()
        {
            if (!CanAct) { InterviewDialogue.Instance.Speak("case_closed"); return; }
            if (!WelfareChecked) { InterviewDialogue.Instance.Speak("welfare_first"); return; }
            if (!AccountRecorded) Complete(2, "Account recorded: Amjad declines to discuss the published accusations and requests legal counsel.");
            InterviewDialogue.Instance.Speak("account");
        }
        public void PresentEvidence()
        {
            if (!CanAct) { InterviewDialogue.Instance.Speak("case_closed"); return; }
            if (!AccountRecorded) { InterviewDialogue.Instance.Speak("account_first"); return; }
            if (!EvidenceReady)
            { InterviewDialogue.Instance.Speak("evidence_missing"); return; }
            if (!EvidencePresented) Complete(4, "Evidence presented: Amjad declines to comment and reserves discussion for investigators and the court.");
            InterviewDialogue.Instance.Speak("evidence");
        }
        void Complete(int bit, string entry)
        {
            steps |= bit;
            PlayerPrefs.SetInt(EvidenceManager.PPrefix + "custody_steps", steps);
            PlayerPrefs.Save();
            if (TrainingLog.Instance != null) TrainingLog.Instance.NoteProcedure(entry);
            Refresh();
            if (GameManager.Instance != null) GameManager.Instance.RefreshObjective();
            if (GameManager.Instance != null && GameManager.Instance.Board != null) GameManager.Instance.Board.RefreshMarkers();
            if (ReadyForCharge && !concluded) StartCoroutine(ConcludeInterview());
        }
        IEnumerator ConcludeInterview()
        {
            yield return new WaitForSeconds(1.2f);
            if (concluded) yield break;
            concluded = true;
            const string line = "شكرًا. أعتقد أننا غطّينا كل ما تحتاجه المقابلة. سجّل أنني لن أتحدث عن الاتهامات، وأنا مستعد للخطوة التالية.";
            InterviewRecord.Note("اكتملت المقابلة — إجراءات الاحتجاز الثلاثة مسجلة", "Custody interview procedure completed.");
            InterviewDialogue.Instance?.SpeakGenerated(line, "calm");
            Refresh();
        }
        public void ApplyVoiceProcedure(string intent)
        {
            if(!CanAct) return;
            if(intent=="welfare" && !WelfareChecked) Complete(1,"Voice interview: welfare and restraint comfort checked.");
            else if(intent=="account" && WelfareChecked && !AccountRecorded) Complete(2,"Voice interview: account obtained from the custody-training detainee.");
            else if(intent=="evidence" && AccountRecorded && !EvidencePresented && EvidenceReady) Complete(4,"Voice interview: collected evidence presented.");
            // Realistic-flow intents: get the detainee on his feet and have him walk so the
            // scenario can move from interrogation to physical custody handling.
            else if(intent=="getup") { if(ragdoll!=null && ragdoll.Active) ragdoll.RequestGetUp(); else SuspectController.Instance?.OrderStandUp(); }
            else if(intent=="follow") SuspectController.Instance?.FollowPlayer();
        }
        void Say(string line) { SubtitleManager.Instance.SayImmediate(line, 11f); }
        void Refresh()
        {
            if (status != null) status.text =
                "01  الاطمئنان عليه: " + (WelfareChecked ? "تم" : "بانتظار التحقق") + "\n" +
                "02  أقواله: " + (AccountRecorded ? "تم تسجيلها" : "بانتظار التسجيل") + "\n" +
                "03  الأدلة: " + (EvidencePresented ? "تم عرضها" : "بانتظار العرض");
        }
        void BuildPanel()
        {
            GameObject panel = new GameObject("CustodyPanel");
            panel.transform.position = new Vector3(2.39f, 1.32f, -0.91f);
            UIFactory.Face(panel.transform, Vector3.left);
            Build.Box("PanelBacking", panel.transform, Vector3.zero, new Vector3(0.9f, 0.96f, 0.025f),
                Build.Mat("SecurityPanel", new Color(0.025f, 0.055f, 0.075f), 0f, 0.25f), false);
            Canvas c = UIFactory.WorldCanvas(panel.transform, new Vector3(0f, 0f, -0.018f), 0.86f, 0.92f, 25, "CustodyInformation");
            UIFactory.Text(c, "سجل المقابلة", 35, new Color(0.35f, 0.85f, 0.94f), new Vector2(0.05f,0.87f), new Vector2(0.95f,0.98f), TextAnchor.MiddleLeft, true);
            UIFactory.Text(c, "أمجد يوسف | موقوف ولم يصدر حكم\nاضغط Y لبدء الحديث بالعربية، ثم اسأل بصوتك.", 23, Color.white,
                new Vector2(0.05f,0.70f), new Vector2(0.95f,0.86f), TextAnchor.UpperLeft);
            status = UIFactory.Text(c, "", 25, new Color(0.85f,0.9f,0.95f), new Vector2(0.05f,0.46f), new Vector2(0.95f,0.69f), TextAnchor.UpperLeft);
            UIFactory.Text(c,"تُحدّث الخطوات تلقائيًا خلال الحوار الصوتي.\n\nاطمئن عليه، واسأله عن الإجراءات، وسجّل رفضه الحديث عن الاتهامات، ثم اعرض عليه الملف.\n\nلا حاجة إلى لائحة أسئلة.",29,Color.white,new Vector2(.05f,.08f),new Vector2(.95f,.44f),TextAnchor.UpperRight);
            Refresh();
        }
        void BuildDetainee(Vector3 position, bool interrogation)
        {
            GameObject man = new GameObject("Detainee_AmjadYusuf");
            man.transform.position = position;
            man.transform.rotation = Quaternion.Euler(0f, interrogation ? 180f : -28f, 0f);
            Transform t = man.transform;
            Material steel = Build.Mat("CustodySteel", new Color(0.48f,0.55f,0.59f),0.7f,0.55f);
            Build.FabricMaps(out Texture2D chairAlbedo, out Texture2D chairNormal, new Color(.13f,.16f,.18f));
            Material chair = Build.MatTexScale("CustodyChair", chairAlbedo, Vector2.one, .3f);
            Build.SetBump(chair, chairNormal, .6f);
            Transform chairRoot = new GameObject("DetaineeChair").transform;
            chairRoot.SetPositionAndRotation(position, man.transform.rotation);
            Build.RoundedBox("ChairSeat",chairRoot,new Vector3(0f,.45f,0f),new Vector3(.52f,.09f,.50f),chair,.035f);
            var back = Build.RoundedBox("ChairBack",chairRoot,new Vector3(0f,.81f,-.23f),new Vector3(.52f,.55f,.085f),chair,.035f);
            back.transform.localRotation = Quaternion.Euler(-7f,0f,0f);
            Build.RoundedBox("ChairSeatFrame",chairRoot,new Vector3(0f,.395f,0f),new Vector3(.47f,.045f,.44f),steel,.012f,false);
            for(int x=-1;x<=1;x+=2)
            {
                Build.Tube("BackSupport",chairRoot,new Vector3(x*.205f,.38f,-.20f),new Vector3(x*.205f,.91f,-.26f),.014f,steel);
                for(int z=-1;z<=1;z+=2)
                {
                    Build.Tube("ChairLeg",chairRoot,new Vector3(x*.215f,.035f,z*.19f),new Vector3(x*.185f,.41f,z*.16f),.018f,steel);
                    Build.Sphere("ChairFoot",chairRoot,new Vector3(x*.215f,.025f,z*.19f),.025f,Build.Mat("ChairGlide",new Color(.025f,.03f,.032f)),false);
                }
            }

            avatar=man.AddComponent<CharacterAvatar>();avatar.Build(true);
            head=avatar.Head;headRest=head.localRotation;
            Vector3 left=t.InverseTransformPoint(avatar.Bone("wrist.L").position);
            Vector3 right=t.InverseTransformPoint(avatar.Bone("wrist.R").position);
            Ring("Handcuff",avatar.Bone("wrist.L"),Vector3.zero,.036f,.006f,steel,Quaternion.identity);
            Ring("Handcuff",avatar.Bone("wrist.R"),Vector3.zero,.036f,.006f,steel,Quaternion.identity);
            Transform[] links = new Transform[7];
            for(int i=0;i<7;i++) links[i] = Ring("CuffChainLink",t,Vector3.Lerp(left,right,(i+1f)/8f),.015f,.0035f,steel,Quaternion.Euler(i%2*90f,0f,0f));
            man.AddComponent<RestraintChain>().Configure(avatar.Bone("wrist.L"), avatar.Bone("wrist.R"), links);
            var talk=man.AddComponent<Interactable>(); talk.DisplayName="أمجد يوسف / تحدث معه"; talk.OneShot=false;
            reaction=man.AddComponent<DetaineeReaction>();reaction.Setup(avatar);
            var dialogue=man.AddComponent<InterviewDialogue>();
            talk.ExtraActivate = r => dialogue.BeginConversation();
            // Wire the SuspectController so the state machine knows about the avatar and the
            // chair. The "stand up" / "follow me" commands are voice-activated through the
            // existing Arabic classifier (see InterviewDialogue.ClassifyQuestion) so the
            // trainee can drive the realistic flow hands-free.
            var controller = man.AddComponent<SuspectController>();
            controller.Configure(avatar, reaction, position, man.transform.rotation);
            var seat = chairRoot.gameObject.AddComponent<DetaineeChair>();
            ragdoll = man.AddComponent<DetaineeRagdoll>();
            ragdoll.Setup(avatar, reaction, controller, seat);
            if (interrogation) return;
            // A low-cost pool of light makes the face and restraints readable on the headset.
            var lamp=new GameObject("CustodyLamp");lamp.transform.position=position+new Vector3(-0.3f,1.8f,0.8f);
            Light l=lamp.AddComponent<Light>();l.type=LightType.Point;l.range=2.1f;l.intensity=1.0f;l.color=new Color(0.75f,0.86f,1f);l.shadows=LightShadows.None;
            // A second fill light catches the avatar from the trainee's side so the standing
            // pose isn't a silhouette against the dark window.
            var fill=new GameObject("CustodyFill");fill.transform.position=position+new Vector3(0.9f,1.4f,0.5f);
            Light f=fill.AddComponent<Light>();f.type=LightType.Point;f.range=2.4f;f.intensity=0.55f;f.color=new Color(1f,0.94f,0.84f);f.shadows=LightShadows.None;
        }
        static Transform Ring(string name,Transform parent,Vector3 center,float radius,float tube,Material mat,Quaternion rotation)
        {
            const int n=16, sides=6;
            var vertices=new Vector3[n*sides]; var triangles=new int[n*sides*6];
            for(int i=0;i<n;i++) for(int j=0;j<sides;j++)
            {
                float a=i*Mathf.PI*2f/n,b=j*Mathf.PI*2f/sides;
                vertices[i*sides+j]=new Vector3((radius+tube*Mathf.Cos(b))*Mathf.Cos(a),(radius+tube*Mathf.Cos(b))*Mathf.Sin(a),tube*Mathf.Sin(b));
                int k=(i*sides+j)*6,u=i*sides+j,v=((i+1)%n)*sides+j,w=((i+1)%n)*sides+(j+1)%sides,q=i*sides+(j+1)%sides;
                triangles[k]=u;triangles[k+1]=v;triangles[k+2]=w;triangles[k+3]=u;triangles[k+4]=w;triangles[k+5]=q;
            }
            Mesh mesh=new Mesh { name=name, vertices=vertices, triangles=triangles };mesh.RecalculateNormals();mesh.RecalculateBounds();RuntimeAssets.Own(mesh);
            var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localPosition=center;go.transform.localRotation=rotation;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=mat;
            return go.transform;
        }
    }
}
