using UnityEngine;
using UnityEngine.UI;

namespace CuratorStudy
{
    public class SessionMenu : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        GameObject panel;
        Text message;
        bool confirmRestart;
        void Start()
        {
            IsOpen = false;
            panel = new GameObject("SessionPanel");
            Canvas c = UIFactory.WorldCanvas(panel.transform, Vector3.zero, 0.92f, 0.95f, 100, "SessionCanvas");
            UIFactory.Panel(c, new Color(0.02f,0.04f,0.06f,0.97f));
            UIFactory.Text(c, "INVESTIGATION / SESSION", 38, new Color(0.35f,0.85f,0.94f),new Vector2(0.04f,0.85f),new Vector2(0.96f,0.98f),TextAnchor.MiddleCenter,true);
            message = UIFactory.Text(c, "", 25, Color.white,new Vector2(0.06f,0.47f),new Vector2(0.94f,0.83f),TextAnchor.UpperLeft);
            WorldButton.Create(panel.transform,new Vector3(0f,-0.09f,-0.03f),0.78f,0.095f,"RETURN TO INVESTIGATION",Close);
            WorldButton.Create(panel.transform,new Vector3(0f,-0.21f,-0.03f),0.78f,0.095f,"SAVE TRAINING REPORT",Save);
            WorldButton.Create(panel.transform,new Vector3(0f,-0.33f,-0.03f),0.78f,0.095f,"RESTART CASE",Restart);
            WorldButton.Create(panel.transform,new Vector3(0f,-0.44f,-0.03f),0.78f,0.075f,"TOGGLE SMOOTH WALK",()=>{
                var movement=PlayerRig.Instance.GetComponent<RoomLocomotion>();movement.SmoothEnabled=!movement.SmoothEnabled;
                message.text="Smooth walking: "+(movement.SmoothEnabled?"ON":"OFF")+"\nRight-stick teleport remains available.";
            });
            panel.SetActive(false);
        }
        void OnDestroy() { IsOpen=false; if(panel!=null) Destroy(panel); }
        void Update()
        {
            if(PlayerRig.Instance.Right.StickClickDown) { if(IsOpen) Close(); else Open(); }
        }
        public void ToggleMenu() { if (IsOpen) Close(); else Open(); }
        void Open()
        {
            IsOpen=true;confirmRestart=false;
            if(InterviewDialogue.Instance!=null) InterviewDialogue.Instance.Close();
            PlayerRig rig=PlayerRig.Instance;
            rig.LeftAnchor.GetComponent<RayInteractor>().Release(false);
            rig.RightAnchor.GetComponent<RayInteractor>().Release(false);
            Vector3 forward=Vector3.ProjectOnPlane(rig.Cam.transform.forward,Vector3.up).normalized;
            if(forward.sqrMagnitude<0.1f) forward=rig.transform.forward;
            panel.transform.position=rig.HeadPos+forward*1.2f;
            panel.transform.rotation=Quaternion.LookRotation(forward);
            message.text="العصا اليسرى: المشي / اليمنى: الانتقال والدوران\nGrip: حمل الأشياء القريبة / Trigger: اختيار\nY: بدء وإيقاف المحادثة العربية\nA/X: المصباح\nضغط العصا اليسرى: السجل / اليمنى: القائمة\nعلى الكمبيوتر: WASD للحركة، V للصوت، J للسجل، M للقائمة.";
            panel.SetActive(true);
        }
        void Close() { IsOpen=false; panel.SetActive(false); }
        void Save()
        {
            TrainingLog.Instance.Persist();
            string path=TrainingLog.Instance.SaveReport();
            message.text=path!=null ? "REPORT SAVED\n"+System.IO.Path.GetFileName(path) : "No new report was written. If a save failed, check the player log.\nYour session progress remains saved locally.";
        }
        void Restart()
        {
            if(!confirmRestart) { confirmRestart=true; message.text="RESTART THIS CASE?\nPress RESTART CASE again to clear case progress and begin a new training session. The current report will be saved."; return; }
            IsOpen=false; GameManager.Instance.RestartCase();
        }
        public static bool Allows(Interactable item)
        {
            if(!IsOpen) return true;
            return item!=null && item.transform.root.name=="SessionPanel";
        }
    }
}
