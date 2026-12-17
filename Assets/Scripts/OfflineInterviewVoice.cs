using System;
using System.Collections;
using UnityEngine;

namespace CuratorStudy
{
    // Kept under the original component name so existing scene references remain compatible.
    // Arabic transcription happens on the voice server; no English recognizer is started.
    public sealed class OfflineInterviewVoice : MonoBehaviour
    {
        public enum VoiceState { Preparing, Ready, Permission, Listening, Processing, Error }
        public VoiceState State { get; private set; }=VoiceState.Ready;
        public string Status { get; private set; }="اضغط Y لبدء المحادثة العربية";
        public float Level { get; private set; }
        public bool IsListening => State==VoiceState.Listening;
        public bool IsReady => GetComponent<OnlineInterviewClient>().Configured;
        public bool PermissionPending => State==VoiceState.Permission;
        public bool ConversationActive { get; private set; }
        public string LastHeard { get; private set; }="";
        Coroutine routine;
        AudioClip recording;
        string deviceName;
        bool stopRequested,cancelRequested;
        float nextListen;
        void Update()
        {
            var dialogue=GetComponent<InterviewDialogue>();var online=GetComponent<OnlineInterviewClient>();
            if(ConversationActive && routine==null && !online.Busy && !dialogue.IsSpeaking && !SessionMenu.IsOpen && Time.unscaledTime>=nextListen)
            {
                cancelRequested=false;stopRequested=false;routine=StartCoroutine(Listen());
            }
        }
        public void ShowHeard(string text) {LastHeard=text??"";SetStatus(VoiceState.Ready,"تم سماع سؤالك");}
        public void ToggleListening()
        {
            if(ConversationActive) {StopConversation();return;}
            StartConversation();
        }
        public void StartConversation()
        {
            if(SessionMenu.IsOpen) return;
            CancelListening();
            var online=GetComponent<OnlineInterviewClient>();online.ReloadConfiguration();
            if(!online.Configured) {SetStatus(VoiceState.Error,string.IsNullOrEmpty(online.LastError)?"شغّل إعداد المحادثة على الكمبيوتر، ثم أعد فتح التطبيق.":online.LastError);return;}
            ConversationActive=true;cancelRequested=false;nextListen=Time.unscaledTime+.25f;
            SetStatus(VoiceState.Ready,"المحادثة مفعّلة / تحدث بعد انتهاء الرد");
        }
        public void StopConversation()
        {
            ConversationActive=false;CancelListening();GetComponent<OnlineInterviewClient>().CancelPending();
            GetComponent<InterviewDialogue>().Silence();
            SetStatus(VoiceState.Ready,"المحادثة متوقفة / اضغط Y للبدء");
        }
        public void CancelListening()
        {
            cancelRequested=true;stopRequested=true;EndCapture();
            if(routine!=null) {StopCoroutine(routine);routine=null;}
            nextListen=Time.unscaledTime+.4f;
        }
        // The permission overlay must be allowed to complete its own request.
        public void HandleFocusChange(bool focused)
        {if(!focused && !PermissionPending) {ConversationActive=false;CancelListening();GetComponent<OnlineInterviewClient>().CancelPending();GetComponent<InterviewDialogue>().Silence();SetStatus(VoiceState.Ready,"توقفت المحادثة مؤقتًا / اضغط Y لاستئنافها");}}
        void OnApplicationPause(bool paused) {HandleFocusChange(!paused);}
        void OnApplicationFocus(bool focused) {HandleFocusChange(focused);}
        void OnDestroy() {EndCapture();}
        void SetStatus(VoiceState state,string message) {State=state;Status=message;}
        public void NetworkComplete() {SetStatus(VoiceState.Ready,"تحدث بعد انتهاء الرد");nextListen=Time.unscaledTime+.4f;}
        public void NetworkFailed(string error)
        {ConversationActive=false;SetStatus(VoiceState.Error,error+"\nاضغط Y لإعادة المحاولة.");}
        IEnumerator Listen()
        {
            yield return null;
#if UNITY_ANDROID && !UNITY_EDITOR
            if(!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
            {
                bool answered=false,granted=false;
                var callbacks=new UnityEngine.Android.PermissionCallbacks();
                callbacks.PermissionGranted+=p=>{answered=true;granted=true;};callbacks.PermissionDenied+=p=>answered=true;callbacks.PermissionRequestDismissed+=p=>answered=true;
                SetStatus(VoiceState.Permission,"اسمح بالميكروفون في نافذة النظارة");
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone,callbacks);
                float deadline=Time.realtimeSinceStartup+60f;
                while(!answered && Time.realtimeSinceStartup<deadline && !cancelRequested) yield return null;
                if(!granted) {Finish("الميكروفون غير مسموح. فعّله من أذونات التطبيق.",true);yield break;}
                yield return new WaitForSecondsRealtime(.4f);
            }
#endif
            if(cancelRequested || !ConversationActive) {Finish("توقفت المحادثة");yield break;}
            if(!TryStartCapture(out string error)) {Finish(error,true);yield break;}
            SetStatus(VoiceState.Listening,"أستمع إليك / اسأل بالعربية، ثم توقف قليلًا");
            PlayerRig.Instance?.Left.Haptic(.12f,.03f);
            float started=Time.realtimeSinceStartup,lastSpeech=started,lastMeter=0f,noise=.002f,speechStarted=started;
            int firstFrame=0;
            bool speechDetected=false;float[] meter=new float[1024*recording.channels];
            while(!stopRequested && !cancelRequested && !SessionMenu.IsOpen && Time.realtimeSinceStartup-(speechDetected?speechStarted:started)<10.5f)
            {
                float now=Time.realtimeSinceStartup;
                if(now-lastMeter>.05f)
                {
                    lastMeter=now;
                    if(!TryPosition(out int position)) {Finish("انقطع الميكروفون. أعد تشغيل المحادثة.",true);yield break;}
                    if(position==0 && now-started>2.5f) {Finish("الميكروفون لا يرسل صوتًا. راجع أذونات النظارة.",true);yield break;}
                    if(position>=1024 && recording.GetData(meter,position-1024))
                    {
                        float energy=0;foreach(float sample in meter) energy+=sample*sample;
                        float rms=Mathf.Sqrt(energy/meter.Length);Level=Mathf.Clamp01(rms*18f);
                        if(rms<.008f) noise=Mathf.Lerp(noise,rms,.06f);
                        if(rms>Mathf.Max(.006f,noise*2.8f))
                        {
                            if(!speechDetected) {speechStarted=now;firstFrame=Mathf.Max(0,position-1024-(int)(recording.frequency*.3f));}
                            speechDetected=true;lastSpeech=now;
                        }
                    }
                    if(speechDetected && now-lastSpeech>1.1f && now-started>1.4f) break;
                }
                yield return null;
            }
            if(cancelRequested || SessionMenu.IsOpen) {Finish("توقفت المحادثة");yield break;}
            if(!speechDetected) {Finish("أستمع إليك / تحدث بوضوح");yield break;}
            if(!TryPosition(out int count) || count-firstFrame<recording.frequency/4 || !TryReadCapture(firstFrame,count-firstFrame,out byte[] pcm)) {Finish("تعذرت قراءة الصوت. أعد المحاولة.",true);yield break;}
            EndCapture();routine=null;SetStatus(VoiceState.Processing,"أفكر في سؤالك وأجهّز الرد الصوتي…");
            GetComponent<OnlineInterviewClient>().SendVoice(pcm,GetComponent<InterviewDialogue>().ReceiveOnlineReply,GetComponent<InterviewDialogue>().ConnectionFailed);
        }
        bool TryStartCapture(out string error)
        {
            error="تعذر تشغيل الميكروفون. راجع أذونات التطبيق.";
            try
            {
                if(Microphone.devices.Length==0) {error="لم يتم العثور على ميكروفون.";return false;}
                deviceName=Microphone.devices[0];Microphone.GetDeviceCaps(deviceName,out int minimum,out int maximum);
                int rate=48000;if(maximum>0) rate=Mathf.Clamp(rate,Mathf.Max(16000,minimum),Mathf.Max(16000,maximum));
                recording=Microphone.Start(deviceName,false,24,rate);return recording!=null;
            }
            catch(Exception) {return false;}
        }
        bool TryPosition(out int position) {position=0;try {position=Microphone.GetPosition(deviceName);return Microphone.IsRecording(deviceName) && position>=0;}catch(Exception) {return false;}}
        bool TryReadCapture(int firstFrame,int count,out byte[] pcm)
        {
            pcm=null;try {var buffer=new float[count*recording.channels];if(!recording.GetData(buffer,firstFrame))return false;pcm=ToMono16K(buffer,recording.frequency,recording.channels);return true;}catch(Exception) {return false;}
        }
        public static byte[] ToMono16K(float[] samples,int rate,int channels)
        {
            if(samples==null || rate<=0 || channels<=0) throw new ArgumentOutOfRangeException();
            int frames=samples.Length/channels,count=(int)((long)frames*16000/rate);byte[] output=new byte[count*2];
            for(int i=0;i<count;i++)
            {
                int begin=Math.Min(frames-1,(int)((long)i*rate/16000)),end=Math.Min(frames,Math.Max(begin+1,(int)((long)(i+1)*rate/16000)));
                float sum=0;for(int f=begin;f<end;f++)for(int c=0;c<channels;c++)sum+=samples[f*channels+c];
                short value=(short)Mathf.Clamp(sum/((end-begin)*channels)*32767f,-32768f,32767f);output[i*2]=(byte)value;output[i*2+1]=(byte)(value>>8);
            }
            return output;
        }
        void EndCapture() {if(recording!=null){try{Microphone.End(deviceName);}catch(Exception){}Destroy(recording);recording=null;}Level=0;}
        void Finish(string message,bool error=false)
        {EndCapture();routine=null;stopRequested=false;cancelRequested=false;nextListen=Time.unscaledTime+.5f;if(error)ConversationActive=false;SetStatus(error?VoiceState.Error:VoiceState.Ready,message);}
    }
}
