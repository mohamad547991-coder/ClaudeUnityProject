using System;
using System.Collections;
using System.IO;
using System.Net;
using UnityEngine;
using UnityEngine.Networking;

namespace CuratorStudy
{
    public sealed class OnlineInterviewClient : MonoBehaviour
    {
        [Serializable] public class Configuration { public string endpoint,token; }
        [Serializable] public class Context { public float stress;public bool isCrying,welfareChecked,accountRecorded,evidencePresented,caseEnded,evidenceReady,onFloor;public int pushedDown;public string memory; }
        [Serializable] public class VoiceRequest { public string sessionId,audioWavBase64;public Context context; }
        [Serializable] public class SpeechRequest { public string text,emotion; }
        [Serializable] public class Reply { public string transcript,reply,emotion,audioWavBase64; }
        Configuration configuration;
        readonly string sessionId=Guid.NewGuid().ToString("N");
        UnityWebRequest pending;
        Coroutine routine;
        public bool Busy => routine!=null;
        public bool Configured => configuration!=null;
        public string LastError { get; private set; }="";
        public string ConfigPath => Path.Combine(Application.persistentDataPath,"voice-client.json");
        void Awake() {ReloadConfiguration();}
        void OnDestroy() {CancelPending();}
        public void ReloadConfiguration()
        {
            CancelPending();configuration=null;
#if UNITY_EDITOR
            if(UnityEditor.SessionState.GetBool("SecurityTrainingTest",false)) return;
#endif
            try {if(File.Exists(ConfigPath)) Configure(JsonUtility.FromJson<Configuration>(File.ReadAllText(ConfigPath)));}
            catch(Exception) {LastError="تعذر قراءة إعداد اتصال المحادثة. أعد تشغيل أداة إعداد الصوت.";}
        }
        public bool Configure(Configuration value)
        {
            if(value==null || !IsAllowedEndpoint(value.endpoint) || string.IsNullOrWhiteSpace(value.token) || value.token.Length<16 || value.token.Length>256 || value.token.Contains("\n") || value.token.Contains("\r"))
            {configuration=null;LastError="إعداد الاتصال غير صالح. استخدم أداة إعداد الصوت على الكمبيوتر.";return false;}
            configuration=new Configuration {endpoint=value.endpoint.TrimEnd('/'),token=value.token};LastError="";return true;
        }
        public static bool IsAllowedEndpoint(string value)
        {
            if(!Uri.TryCreate(value,UriKind.Absolute,out var uri) || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)) return false;
            if(uri.Scheme=="https") return true;
            if(uri.Scheme!="http" || !IPAddress.TryParse(uri.Host,out var address)) return false;
            if(IPAddress.IsLoopback(address)) return true;
            byte[] bytes=address.GetAddressBytes();return bytes.Length==4 && (bytes[0]==10 || bytes[0]==192 && bytes[1]==168 || bytes[0]==172 && bytes[1]>=16 && bytes[1]<=31);
        }
        public void CancelPending()
        {
            if(pending!=null) {pending.Abort();pending.Dispose();pending=null;}
            if(routine!=null) {StopCoroutine(routine);routine=null;}
        }
        public void SendVoice(byte[] pcm,Action<Reply,AudioClip> success,Action<string> failure)
        {
            var scenario=SecurityScenario.Instance;var reaction=GetComponent<DetaineeReaction>();
            var ragdoll=GetComponent<DetaineeRagdoll>();var memory=DetaineeMemory.Instance;
            var context=new Context {stress=reaction==null?.2f:reaction.Stress,isCrying=reaction!=null && reaction.IsCrying,welfareChecked=scenario!=null && scenario.WelfareChecked,accountRecorded=scenario!=null && scenario.AccountRecorded,evidencePresented=scenario!=null && scenario.EvidencePresented,caseEnded=GameManager.Instance!=null && GameManager.Instance.State==GameState.Ended,evidenceReady=EvidenceManager.Instance!=null && EvidenceManager.Instance.Has("ledger","photo","will"),pushedDown=ragdoll==null?0:ragdoll.Knockdowns,onFloor=ragdoll!=null && ragdoll.Active,memory=memory==null?"":memory.SummaryForPrompt()};
            var body=new VoiceRequest {sessionId=sessionId,audioWavBase64=Convert.ToBase64String(VoiceWave.Encode(pcm)),context=context};
            Begin("/v1/voice",JsonUtility.ToJson(body),success,failure);
        }
        public void SendSpeech(string text,string emotion,Action<AudioClip> success)
        {Begin("/v1/speech",JsonUtility.ToJson(new SpeechRequest{text=text,emotion=emotion}),(reply,clip)=>success(clip),error=>{});}
        void Begin(string path,string body,Action<Reply,AudioClip> success,Action<string> failure)
        {
            CancelPending();
            if(!Configured) {failure("شغّل أداة إعداد المحادثة على الكمبيوتر، ثم أعد فتح التجربة.");return;}
            routine=StartCoroutine(Post(path,body,success,failure));
        }
        IEnumerator Post(string path,string body,Action<Reply,AudioClip> success,Action<string> failure)
        {
            yield return null;
            pending=new UnityWebRequest(configuration.endpoint+path,"POST");
            pending.uploadHandler=new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(body));pending.downloadHandler=new DownloadHandlerBuffer();pending.timeout=80;
            pending.SetRequestHeader("Content-Type","application/json");pending.SetRequestHeader("Authorization","Bearer "+configuration.token);
            yield return pending.SendWebRequest();
            string error=null;Reply reply=null;AudioClip clip=null;
            if(pending.result!=UnityWebRequest.Result.Success)
            {
                long code=pending.responseCode;
                error=code==401?"انتهى إعداد الربط. أعد إرسال إعداد الصوت للنظارة.":code==429?"الخدمة مشغولة. انتظر قليلًا ثم أعد المحاولة.":code==422?"لم أسمع كلامًا واضحًا. تحدث بوضوح وأعد السؤال.":code==502?"تعذر توليد الرد من خدمة الصوت. راجع إعداد المفتاح والفوترة على الكمبيوتر.":code==503?"الخادم يعمل، لكن مفتاح خدمة المحادثة لم يُفعّل بعد.":"تعذر الاتصال. تأكد من تشغيل خادم الصوت واتصال الجهازين بالشبكة.";
            }
            else
            {
                try
                {
                    if(pending.downloadHandler.data.Length>12*1024*1024) throw new InvalidDataException();
                    reply=JsonUtility.FromJson<Reply>(pending.downloadHandler.text);
                    if(reply==null || string.IsNullOrEmpty(reply.audioWavBase64) || (path=="/v1/voice" && (string.IsNullOrWhiteSpace(reply.reply) || reply.reply.Length>2000 || reply.transcript==null))) throw new InvalidDataException();
                    clip=VoiceWave.Decode(Convert.FromBase64String(reply.audioWavBase64));
                }
                catch(Exception) {error="الرد الصوتي غير صالح. أعد السؤال بعد لحظة.";}
            }
            pending.Dispose();pending=null;routine=null;
            if(error!=null) {LastError=error;failure(error);} else {LastError="";success(reply,clip);}
        }
    }
}
