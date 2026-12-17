// ============================================================
// RayInteractor.cs
// The player's virtual finger: a laser from each controller that
// highlights whatever Interactable it touches, grabs Grabbables
// on trigger press, activates buttons/keypads, and hands held
// objects over to Grabbable.UpdateHold every frame.
//
// Place at: Assets/Scripts/RayInteractor.cs
// ============================================================
using UnityEngine;

namespace CuratorStudy
{
    public class RayInteractor : MonoBehaviour
    {
        public ControllerInput hand;
        public float maxDistance = 3.2f;

        [Header("Runtime state (read by Teleporter and props)")]
        public Grabbable held;

        Interactable hover;
        public Interactable Hover => hover;
        LineRenderer line;
        Transform dot;
        bool gripGrab;
        readonly Collider[] nearby = new Collider[24];

        void Start()
        {
            line = gameObject.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.startWidth = 0.0045f;
            line.endWidth = 0.0015f;
            line.material = Build.LineMat();
            line.startColor = new Color(0.55f, 0.75f, 1f, 0.9f);
            line.endColor = new Color(0.55f, 0.75f, 1f, 0.12f);
            line.enabled = false;

            dot = Build.Dot(transform);
            dot.gameObject.SetActive(false);
        }

        void Update()
        {
            if (held != null)
            {
                line.enabled = false;
                dot.gameObject.SetActive(false);
                held.UpdateHold(Time.deltaTime, this);
                if (gripGrab ? !hand.GripHeld : hand.TriggerUp) Release(true);
                return;
            }

            Vector3 origin = transform.position + transform.forward * 0.02f;
            Interactable hit = null;
            Vector3 hitPoint = origin + transform.forward * maxDistance;

            RaycastHit rh;
            if (Physics.Raycast(origin, transform.forward, out rh, maxDistance))
            {
                hit = rh.collider.GetComponentInParent<Interactable>();
                hitPoint = rh.point;
                if (!SessionMenu.Allows(hit)) hit = null;
            }

            // Physical pickup takes precedence over the distance ray when squeezing grip.
            if (hand.GripDown && !SessionMenu.IsOpen)
            {
                int count = Physics.OverlapSphereNonAlloc(transform.position + transform.forward * 0.04f, 0.15f, nearby);
                Grabbable closest = null; float best = float.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    Grabbable candidate = nearby[i].GetComponentInParent<Grabbable>();
                    if (candidate == null || candidate.Holder != null) continue;
                    float distance = (nearby[i].ClosestPoint(transform.position) - transform.position).sqrMagnitude;
                    if (distance < best) { closest = candidate; best = distance; }
                }
                if (closest != null) hit = closest;
            }

            if (hit != hover)
            {
                if (hover != null) hover.OnHoverExit(this);
                hover = hit;
                if (hover != null) hover.OnHoverEnter(this);
            }

            line.enabled = true;
            line.SetPosition(0, origin);
            line.SetPosition(1, hitPoint);
            dot.gameObject.SetActive(hit != null);
            dot.position = hitPoint;

            if ((hand.TriggerDown || hand.GripDown) && hover != null)
            {
                Grabbable g = hover as Grabbable;
                if (g != null && g.Holder == null)
                {
                    if (hover != null) { hover.SetHighlight(false); hover = null; }
                    gripGrab = hand.GripDown;
                    g.Grabbed(this);
                }
                else if (hand.TriggerDown) hover.OnActivated(this);
            }
        }

        public void Release(bool throwIt)
        {
            if (held == null) return;
            Grabbable g = held;
            held = null;
            g.Released(this, throwIt);
        }
    }
}
