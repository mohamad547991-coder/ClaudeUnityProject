using System.Collections;
using UnityEngine;

namespace CuratorStudy
{
    public sealed class InterviewDoor : MonoBehaviour
    {
        public bool LockedForEntrance = true;
        public bool IsOpen { get; private set; }
        bool moving;
        public void Toggle()
        { if (!LockedForEntrance && !moving) StartCoroutine(Move(!IsOpen)); }
        public IEnumerator Move(bool open)
        {
            moving = true;
            Quaternion from = transform.localRotation;
            Quaternion to = Quaternion.Euler(0,open ? 100f : 0f,0);
            for(float t=0;t<1f;t+=Time.deltaTime/1.1f)
            {
                transform.localRotation=Quaternion.Slerp(from,to,Mathf.SmoothStep(0,1,t));
                yield return null;
            }
            transform.localRotation=to;IsOpen=open;moving=false;
            if(!open) AudioManager.Instance?.PlayAt("Knock",transform.position,.35f,1f);
        }
    }
}
