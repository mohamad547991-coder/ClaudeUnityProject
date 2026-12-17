using System.Collections.Generic;
using System.IO;
using CuratorStudy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CuratorStudyEditor
{
    public static class InterrogationAudit
    {
        const string Key="InterrogationAudit";
        const string Output="Logs/interrogation";
        static readonly List<string> results=new List<string>();
        static readonly HashSet<string> stages=new HashSet<string>();
        static float maxGrip;
        static bool finishing;
        static Vector3 chairPosition;
        static bool chairRecorded;
        static int finalStage;
        static float finalStageAt;
        [MenuItem("Curator Study/6. Run Interview And Clearance Audit")]
        public static void Run()
        {
            Directory.CreateDirectory(Output);
            results.Clear(); stages.Clear(); maxGrip=0f; chairRecorded=false; finishing=false; finalStage=0;
            SessionState.SetBool(Key,true);
            SessionState.SetBool("SecurityTrainingTest",true);
            SessionState.SetFloat(Key+"Time",(float)EditorApplication.timeSinceStartup);
            Arm();
            EditorSceneManager.OpenScene("Assets/Scenes/CuratorStudy.unity");
            EditorApplication.EnterPlaymode();
        }
        [InitializeOnLoadMethod] static void Resume() {if(SessionState.GetBool(Key,false))Arm();}
        static void Arm()
        {
            EditorApplication.update-=Tick;EditorApplication.update+=Tick;
            Application.logMessageReceived-=Log;Application.logMessageReceived+=Log;
        }
        static void Log(string message,string stack,LogType type)
        {if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)results.Add("FAIL "+message+"\n"+stack);}
        static void Check(bool condition,string message) {results.Add((condition?"PASS ":"FAIL ")+message);}
        static void Tick()
        {
            if(finishing)return;
            if(EditorApplication.timeSinceStartup-SessionState.GetFloat(Key+"Time",0)>180)
            {Check(false,"Timed out");Finish();return;}
            if(!EditorApplication.isPlaying)return;
            var entrance=Object.FindAnyObjectByType<CustodyEntrance>();
            if(entrance==null)return;
            if(!chairRecorded)
            {
                chairPosition=GameObject.Find("DetaineeChair").transform.position;chairRecorded=true;
                Check(GameObject.Find("CustodyPanel")==null && GameObject.Find("ObjectiveHud")==null && GameObject.Find("Bookshelf")==null,"Old panels and furnishings absent");
                int seats=0;foreach(var item in Object.FindObjectsByType<Transform>())if(item.name=="ChairSeat")seats++;
                Check(seats==3,"Exactly three chairs: "+seats);
                Check(GameObject.Find("SurveillanceCamera01")!=null && GameObject.Find("SurveillanceCamera02")!=null,"Two surveillance cameras");
                Check(GameObject.Find("InterviewAmjadPhoto")==null && GameObject.Find("AmjadFaceReference")==null,"No portrait or flat face layer is attached to the wall or avatar");
                var cell=Object.FindAnyObjectByType<CellPrisoner>();
                Check(cell!=null && Vector3.Distance(cell.transform.position,new Vector3(5.8f,0f,-17.2f))<.01f && Vector3.Dot(cell.transform.forward,Vector3.forward)>.99f,"Holding detainee sits on the bench facing the bars, clear of the rear wall");
                Check(RoomLocomotion.CanOccupy(new Vector3(4,0,.5f)),"Observation gallery is accessible");
                Check(!RoomLocomotion.CanOccupy(new Vector3(3.05f,0,.5f)),"Glass blocks passage");
            }
            if(entrance.Stage=="Escorting" || entrance.Stage=="Seating")maxGrip=Mathf.Max(maxGrip,entrance.ShoulderGripError);
            if(entrance.Stage=="Escorting" && SuspectController.Instance.transform.position.z>-.6f && stages.Add("MidEscort"))
                Capture("escort_contact",new Vector3(.5f,1.7f,-2.5f),SuspectController.Instance.transform.position+Vector3.up*1.1f);
            if(stages.Add(entrance.Stage) && entrance.Stage!="Waiting")
                Capture("stage_"+entrance.Stage,new Vector3(1.9f,1.7f,-2.45f),new Vector3(-.7f,1f,.3f));
            if(!entrance.Finished)return;
            if(finalStage==1)
            {
                if(Time.time<finalStageAt)return;
                var standing=SuspectController.Instance;
                Check(standing.Current==SuspectController.State.Walking,"Follow starts walking only after the standing transition completes");
                Check(standing.transform.position.x>1.0f && standing.transform.position.z<2.75f && standing.HasBodyClearance(standing.transform.position),"Standing follow pose is upright and collision-free at "+standing.transform.position.ToString("F2"));
                Capture("stand_follow",new Vector3(.1f,1.55f,-.2f),standing.transform.position+Vector3.up*1.0f);
                Finish();return;
            }
            if(finalStage!=0)return;
            Check(stages.Contains("Escorting") && stages.Contains("Seating") && stages.Contains("Exiting") && stages.Contains("Closing"),"Complete entrance sequence");
            Check(Vector3.Distance(chairPosition,GameObject.Find("DetaineeChair").transform.position)<.001f,"Chair stayed fixed during escort");
            Check(SuspectController.Instance.Current==SuspectController.State.Seated && Vector3.Distance(SuspectController.Instance.transform.position,InterrogationRoom.Seat)<.01f,"Detainee seated at table");
            Check(!Object.FindAnyObjectByType<InterviewDoor>().IsOpen,"Door closed after officer exit");
            Check(GameObject.Find("EscortingPoliceOfficer")==null,"Officer left scene");
            Check(maxGrip<.03f,"Shoulder grip maximum separation: "+maxGrip.ToString("F3")+" m");
            var suspect=SuspectController.Instance;
            Check(suspect.HasBodyClearance(new Vector3(1.27f,0f,1.75f)),"Side standing position clears the chair, table and north wall");
            suspect.transform.position=new Vector3(.65f,0f,2.45f);
            for(int i=0;i<30;i++) suspect.MoveSafely(new Vector3(.65f,0f,4f));
            Check(suspect.transform.position.z<2.75f,"Collision-safe movement stops at the north wall, z="+suspect.transform.position.z.ToString("F3"));
            suspect.ResetToSeat();
            Capture("room",new Vector3(-2.6f,1.8f,-2.65f),new Vector3(.3f,1.2f,.8f));
            Capture("detainee",new Vector3(.65f,1.55f,-.9f),new Vector3(.65f,.92f,1.6f));
            Capture("detainee_face",new Vector3(.65f,1.32f,.55f),new Vector3(.65f,1.22f,1.72f));
            Capture("glass_inside",new Vector3(.6f,1.6f,.5f),new Vector3(3.05f,1.65f,.5f));
            Capture("glass_outside",new Vector3(4.7f,1.6f,.5f),new Vector3(.2f,1.0f,.5f));
            suspect.ResetToSeat();
            suspect.FollowPlayer();
            Check(suspect.Current==SuspectController.State.StandingUp,"Follow command waits for standing instead of walking from the chair");
            finalStage=1;finalStageAt=Time.time+1.65f;
        }
        static void Capture(string name,Vector3 from,Vector3 to)
        {
            var hidden=new List<GameObject>();
            // Controller proxies belong to the headset view, not the room photograph.
            foreach(var renderer in PlayerRig.Instance.GetComponentsInChildren<Renderer>())
                if(renderer.gameObject.activeSelf){hidden.Add(renderer.gameObject);renderer.gameObject.SetActive(false);}
            var go=new GameObject("AuditCamera");var camera=go.AddComponent<Camera>();
            camera.enabled=false;camera.fieldOfView=65;camera.nearClipPlane=.05f;
            go.transform.SetPositionAndRotation(from,Quaternion.LookRotation(to-from));
            var rt=new RenderTexture(1280,720,24);camera.targetTexture=rt;
            var previous=RenderTexture.active;
            camera.Render();RenderTexture.active=rt;
            var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();
            File.WriteAllBytes(Output+"/"+name+".png",image.EncodeToPNG());
            RenderTexture.active=previous;camera.targetTexture=null;
            Object.DestroyImmediate(image);rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(go);
            foreach(var item in hidden)item.SetActive(true);
        }
        static void Finish()
        {
            finishing=true;
            TrainingLog.Instance?.PrepareRestart();
            File.WriteAllLines(Output+"/report.txt",results);
            SessionState.SetBool(Key,false);SessionState.SetBool("SecurityTrainingTest",false);
            EditorApplication.update-=Tick;
            if(Application.isBatchMode) EditorApplication.Exit(results.Exists(s=>s.StartsWith("FAIL"))?1:0);
            else EditorApplication.isPlaying=false;
        }
    }
}
