using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace CuratorStudy
{
    public class InterviewDialogue : MonoBehaviour
    {
        public static InterviewDialogue Instance { get; private set; }
        public static event Action<string, AudioClip> DetaineeLine;
        public static event Action<string> TraineeQuestion;
        [Serializable] public class Line { public string id,text; }
        [Serializable] class Lines { public Line[] lines; }
        readonly Dictionary<string,string> replies=new Dictionary<string,string>();
        readonly Dictionary<string,AudioClip> clips=new Dictionary<string,AudioClip>();
        readonly float[] samples=new float[256];
        GameObject panel;Text status,replyText;AudioSource voice;DetaineeReaction reaction;
        OnlineInterviewClient online;AudioClip lastClip,ownedReply;
        string lastId="greeting";float nextGreeting,nextMeter;
        public string LastReply { get; private set; }
        public bool IsSpeaking => voice!=null && voice.isPlaying;
        public AudioSource VoiceSource => voice;
        public float SpeechLevel { get; private set; }
        public bool IsOpen => panel!=null && panel.activeSelf;
        public OfflineInterviewVoice MicrophoneInput { get; private set; }
        public bool LastAudioAvailable { get; private set; }
        void Awake()
        {
            Instance=this;reaction=GetComponent<DetaineeReaction>();
            var asset=Resources.Load<TextAsset>("Dialogue/lines");
            if(asset!=null) foreach(var line in JsonUtility.FromJson<Lines>(asset.text).lines) {replies[line.id]=line.text;clips[line.id]=Resources.Load<AudioClip>("Dialogue/"+line.id);}
            var emitter=new GameObject("DetaineeVoice");emitter.transform.SetParent(transform,false);emitter.transform.localPosition=Vector3.up*1.25f;
            voice=emitter.AddComponent<AudioSource>();voice.spatialBlend=.72f;voice.minDistance=1.2f;voice.maxDistance=12f;voice.rolloffMode=AudioRolloffMode.Linear;voice.dopplerLevel=0;voice.volume=.95f;voice.priority=24;
            emitter.AddComponent<AudioHighPassFilter>().cutoffFrequency=75f;
            online=gameObject.AddComponent<OnlineInterviewClient>();MicrophoneInput=gameObject.AddComponent<OfflineInterviewVoice>();
        }
        void OnDestroy() {if(Instance==this)Instance=null;if(panel!=null)Destroy(panel);if(ownedReply!=null)Destroy(ownedReply);}
        void Update()
        {
            if (SuspectController.Instance != null && SuspectController.Instance.ScriptedEntrance) return;
            if(SessionMenu.IsOpen) {if(IsOpen)Close();return;}
            if(PlayerRig.Instance!=null && PlayerRig.Instance.Left.SecondaryDown) {if(!IsOpen)Open();MicrophoneInput.ToggleListening();}
            if(Time.unscaledTime>=nextMeter)
            {
                nextMeter=Time.unscaledTime+.04f;float energy=0;
                if(IsSpeaking) {voice.GetOutputData(samples,0);foreach(float sample in samples)energy+=sample*sample;}
                float target=IsSpeaking?Mathf.Clamp01(Mathf.Sqrt(energy/samples.Length)*14f):0;
                SpeechLevel=Mathf.Lerp(SpeechLevel,target,target>SpeechLevel?.75f:.45f);
            }
            if(IsOpen)
            {
                int bars=Mathf.RoundToInt(MicrophoneInput.Level*12f);
                string meter=MicrophoneInput.IsListening?"\n["+new string('|',bars)+new string('.',12-bars)+"]":"";
                status.text=(IsSpeaking?"الموقوف يتحدث…":MicrophoneInput.Status)+meter;
                string caption=LastReply??"ابدأ المحادثة واسأل بصوتك. لا تحتاج إلى اختيار أسئلة.";
                if(caption.Length>330) {int end=caption.LastIndexOf(' ',330);caption=caption.Substring(0,end>240?end:330)+"…";}
                replyText.text=(reaction==null?"":reaction.MoodLabel+"\n")+caption;
            }
        }
        public void BeginConversation()
        {
            if (SuspectController.Instance != null && SuspectController.Instance.ScriptedEntrance) return;
            Open();MicrophoneInput.StartConversation();
            if(Time.time>=nextGreeting) {Speak("greeting");nextGreeting=Time.time+5f;}
        }
        public void Open()
        {
            if (GameManager.Instance != null && GameManager.Instance.InterrogationMode) return;
            if(panel==null)BuildPanel();if(PlayerRig.Instance==null)return;
            Transform cam=PlayerRig.Instance.Cam.transform;Vector3 position=cam.position+cam.forward*1.10f-cam.right*.56f-cam.up*.12f;
            panel.transform.SetPositionAndRotation(position,Quaternion.LookRotation(position-cam.position,Vector3.up));panel.SetActive(true);
        }
        public void Close() {if(panel!=null)panel.SetActive(false);MicrophoneInput.StopConversation();}
        public void Silence() {voice.Stop();SpeechLevel=0;}
        public void Repeat()
        {
            MicrophoneInput.CancelListening();online.CancelPending();
            if(lastClip!=null) {PlayReply(LastReply,lastClip);MicrophoneInput.NetworkComplete();} else Speak(lastId);
        }
        public string Speak(string id)
        {
            MicrophoneInput.CancelListening();online.CancelPending();
            if(!replies.ContainsKey(id))id="unknown";
            lastId=id;LastReply=replies[id];clips.TryGetValue(id,out AudioClip clip);
            if(reaction!=null)reaction.OnDialogue(id);
            // Immediate local acting must not block the next microphone turn on a cache request.
            PlayReply(LastReply,clip);
            return LastReply;
        }
        void PlayReply(string text,AudioClip clip)
        {
            LastReply=text;lastClip=clip;LastAudioAvailable=clip!=null;
            SubtitleManager.Instance?.SayImmediate("أمجد يوسف: "+text,Mathf.Clamp(clip==null?text.Length/12f+2:clip.length+1,4f,80f));
            voice.Stop();voice.clip=clip;if(clip!=null)voice.Play();
            DetaineeLine?.Invoke(text, clip);
        }
        public void SpeakGenerated(string text, string emotion = "calm")
        {
            reaction?.ApplyConversationEmotion(emotion);
            PlayReply(text, null);
        }
        public void ReplayLine(string text)
        {
            PlayReply(text, lastClip);
        }
        public void ReceiveOnlineReply(OnlineInterviewClient.Reply reply,AudioClip clip)
        {
            lastId="online";MicrophoneInput.ShowHeard(reply.transcript);
            string intent=ClassifyQuestion(reply.transcript);
            TraineeQuestion?.Invoke(intent);
            DetaineeMemory.Ensure().NoteExchange(intent, reply.transcript);
            if(intent=="evidence") DetaineeMemory.Instance.NoteEvidenceConfronted("case_file");
            SecurityScenario.Instance?.ApplyVoiceProcedure(intent);
            if(intent=="calm" || intent=="break") reaction?.CalmDown();
            if(ownedReply!=null)Destroy(ownedReply);ownedReply=clip;
            reaction?.ApplyConversationEmotion(reply.emotion);PlayReply(reply.reply,clip);MicrophoneInput.NetworkComplete();
        }
        public void ConnectionFailed(string error)
        {Speak("connection_lost");MicrophoneInput.NetworkFailed(error);}
        public void Ask(string id)
        {
            TraineeQuestion?.Invoke(id);
            DetaineeMemory.Ensure().NoteExchange(id, id);
            if(id=="evidence") DetaineeMemory.Instance.NoteEvidenceConfronted("case_file");
            var scenario=SecurityScenario.Instance;
            switch(id)
            {
                case "repeat":Repeat();return;
                case "welfare":scenario.CheckWelfare();return;
                case "account":scenario.RecordAccount();return;
                case "evidence":scenario.PresentEvidence();return;
                case "calm":reaction.CalmDown();DetaineeMemory.Instance.NoteReassured();break;
                case "feelings":id=reaction.IsCrying?"feelings_distressed":"feelings";break;
                case "water":InterviewRecord.Note(InterviewRecord.WaterGiven,"Water offered to the detainee.");break;
                case "break":reaction.CalmDown();DetaineeMemory.Instance.NoteReassured();InterviewRecord.Note("استراحة في المقابلة","Interview break recorded.");break;
            }
            Speak(id);
        }
        public static string ClassifyQuestion(string text)
        {
            string q=" "+Regex.Replace(Regex.Replace((text??"").ToLowerInvariant(),"[\\u064B-\\u065F\\u0670\\u0640]", ""),"[^\\p{L}\\p{N} ]"," ").Trim()+" ";
            q=q.Replace('أ','ا').Replace('إ','ا').Replace('آ','ا').Replace('ٱ','ا').Replace('ى','ي').Replace('ة','ه');
            if(q.Contains(" lawyer ") || q.Contains(" attorney ") || q.Contains("محامي") || q.Contains("محاميه"))return "lawyer";
            if(q.Contains(" threat ") || q.Contains(" kill ") || q.Contains(" hit you ") || q.Contains("ساضربك") || q.Contains("ساجبرك") || q.Contains("ساجعلك تندم") || q.Contains("ستندم") || q.Contains("سوف اوذيك") || q.Contains("اعترف والا"))return "threat";
            if(q.Contains(" tape ") || q.Contains(" recording ") || q.Contains("الشريط") || q.Contains("التسجيل"))return "tape";
            if(q.Contains(" will ") || q.Contains("الوصيه") || q.Contains("الميراث") || q.Contains("الارث"))return "will";
            if(q.Contains(" ledger ") || q.Contains("دفتر الحسابات") || q.Contains("سجل الحسابات") || q.Contains("سجل التزوير"))return "ledger";
            if(q.Contains(" repeat ") || q.Contains(" again ") || q.Contains(" اعد ") || q.Contains(" كرر ") || q.Contains("عيد كلامك"))return "repeat";
            if(q.Contains(" name ") || q.Contains("who are you") || q.Contains("اسمك") || q.Contains("من انت"))return "name";
            if(q.Contains(" age ") || q.Contains(" old ") || q.Contains("عمرك") || q.Contains("عمره"))return "age";
            if(q.Contains(" job ") || q.Contains(" occupation ") || q.Contains(" work ") || q.Contains("وظيفتك") || q.Contains("تعمل") || q.Contains("شغلك"))return "occupation";
            if(q.Contains(" hurt ") || q.Contains(" okay ") || q.Contains(" cuffs ") || q.Contains(" welfare ") || q.Contains("مصاب") || q.Contains("بخير") || q.Contains("الاصفاد") || q.Contains("سلامتك") || q.Contains("كيف حالك") || q.Contains("شلونك") || q.Contains("عامل ايه") || q.Contains("تالم"))return "welfare";
            if(q.Contains(" calm ") || q.Contains(" sorry ") || q.Contains("اهدا") || q.Contains("اسف"))return "calm";
            if(q.Contains(" evidence ") || q.Contains(" photograph ") || q.Contains(" photo ") || q.Contains("الادله") || q.Contains("هذه الصوره") || q.Contains("هذي الصوره") || q.Contains("هذا الدليل"))return "evidence";
            if(q.Contains(" happened ") || q.Contains("where were you") || q.Contains(" account ") || q.Contains("last night") || q.Contains("ماذا حدث") || q.Contains("وش صار") || q.Contains("شو صار") || q.Contains("اين كنت") || q.Contains("وين كنت") || q.Contains("روايتك") || q.Contains("ما الذي حصل") || q.Contains("احكي لي عن اللي صار"))return "account";
            if(q.Contains(" feel ") || q.Contains(" scared ") || q.Contains(" afraid ") || q.Contains("شعورك") || q.Contains("تشعر") || q.Contains("خائف"))return "feelings";
            if(q.Contains(" water ") || q.Contains(" thirsty ") || q.Contains("ماء") || q.Contains("عطشان"))return "water";
            if(q.Contains(" break ") || q.Contains(" rest ") || q.Contains("استراحه") || q.Contains("ترتاح"))return "break";
            if(q.Contains(" voss ") || q.Contains(" فوس "))return "voss";
            if(q.Contains("why are you here") || q.Contains("سبب توقيفك"))return "detention";
            // Realistic custody-flow commands: get the detainee on his feet, or have him follow.
            // Common Arabic imperatives plus the English equivalents so the online classifier
            // can pick them up regardless of the phrasing the trainee happens to use.
            if(q.Contains(" stand ") || q.Contains(" getup ") || q.Contains(" get up ") || q.Contains(" rise ") ||
               q.Contains(" قم ") || q.Contains(" قوم ") || q.Contains(" قف ") || q.Contains("بش") ||
               q.Contains("انهض") || q.Contains("انهضي"))
                return "getup";
            if(q.Contains(" follow ") || q.Contains(" walk ") || q.Contains(" come ") || q.Contains(" with me ") ||
               q.Contains(" امش ") || q.Contains(" امشي ") || q.Contains(" تعال ") || q.Contains(" اتبعني ") ||
               q.Contains(" هيا بنا") || q.Contains("سر معي") || q.Contains("تحرك"))
                return "follow";
            if(q.Contains(" hello ") || q.Contains("hear me") || q.Contains(" understand ") || q.Contains("مرحبا") || q.Contains("تسمعني") || q.Contains("السلام عليكم"))return "greeting";
            return "unknown";
        }
        public void SubmitTranscript(string text) {MicrophoneInput.ShowHeard(text);Ask(ClassifyQuestion(text));}
        void BuildPanel()
        {
            panel=new GameObject("ArabicVoiceConversation");Canvas c=UIFactory.WorldCanvas(panel.transform,Vector3.zero,.68f,.63f,70,"ArabicVoiceCanvas");
            UIFactory.Panel(c,new Color(.018f,.035f,.045f,1));
            UIFactory.Text(c,"أمجد يوسف / محادثة عربية",34,new Color(.42f,.87f,.86f),new Vector2(.05f,.90f),new Vector2(.95f,.99f),TextAnchor.MiddleRight,true);
            status=UIFactory.Text(c,"",33,Color.white,new Vector2(.05f,.68f),new Vector2(.95f,.90f),TextAnchor.UpperRight);
            replyText=UIFactory.Text(c,"",36,new Color(.8f,.88f,.89f),new Vector2(.05f,.28f),new Vector2(.95f,.67f),TextAnchor.UpperRight);
            UIFactory.Text(c,"الحوار مولّد آليًا للتدريب وليس أقوالًا حقيقية للمتهم",23,new Color(.55f,.65f,.67f),new Vector2(.05f,.21f),new Vector2(.95f,.28f),TextAnchor.MiddleRight);
            MakeButton(new Vector3(-.162f,-.219f,-.025f),"بدء / إيقاف  Y",()=>MicrophoneInput.ToggleListening());
            MakeButton(new Vector3(.162f,-.219f,-.025f),"إعادة الرد",Repeat);
            MakeButton(new Vector3(-.162f,-.282f,-.025f),"إعادة الاتصال",()=>MicrophoneInput.StartConversation());
            MakeButton(new Vector3(.162f,-.282f,-.025f),"إغلاق",Close);
        }
        void MakeButton(Vector3 position,string label,Action action)
        {var button=WorldButton.Create(panel.transform,position,.306f,.053f,label,action);button.CardCanvas.GetComponentInChildren<Text>().fontSize=64;}
    }
}
