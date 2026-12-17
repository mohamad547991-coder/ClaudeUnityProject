// ============================================================
// Teleporter.cs
// Comfort locomotion: hold the RIGHT thumbstick forward to draw
// a parabolic arc, release to teleport (with a black comfort
// fade); flick either stick left/right for 30-degree snap turns.
// While a hand is holding an object its stick rotates the object
// instead, so locomotion automatically steps aside.
//
// Place at: Assets/Scripts/Teleporter.cs
// ============================================================
using System.Collections;
using UnityEngine;

namespace CuratorStudy
{
    public class Teleporter : MonoBehaviour
    {
        const float MaxRange = 6f;
        const int Segments = 28;

        /// <summary>
        /// Floor area (world X/Z) where teleporting is allowed. The study interior is
        /// x -2.5..2.5, z -2..2, so this keeps the player 0.3 m clear of the walls.
        /// Without it the arc could land outside the room and the player would fall into the void.
        /// </summary>
        public static Rect WalkArea = Rect.MinMaxRect(-2.2f, -1.7f, 2.2f, 1.7f);

        ControllerInput hand;
        RayInteractor myRay;
        RayInteractor leftRay;
        LineRenderer arc;

        bool aiming;
        Vector3 destination;
        bool valid;
        float snapCooldown;
        float pinchHold;   // bare-hand teleport: seconds the pinch has been held on open floor
        readonly Vector3[] points = new Vector3[Segments + 1];

        void Start()
        {
            hand = GetComponent<ControllerInput>();
            myRay = GetComponent<RayInteractor>();
            leftRay = PlayerRig.Instance.LeftAnchor.GetComponent<RayInteractor>();

            // A GameObject can hold only ONE LineRenderer and RayInteractor already put one on this
            // controller. AddComponent returned null here, so the teleport arc threw every frame.
            GameObject arcGo = new GameObject("TeleportArc");
            arcGo.transform.SetParent(transform, false);
            arc = arcGo.AddComponent<LineRenderer>();
            arc.positionCount = Segments + 1;
            arc.startWidth = 0.014f;
            arc.endWidth = 0.003f;
            arc.material = Build.LineMat();
            arc.enabled = false;
        }

        void Update()
        {
            if (SessionMenu.IsOpen) { aiming = false; arc.enabled = false; return; }
            HandleSnapTurn();

            // Bare hands have no thumbstick: pinch and hold while pointing at open floor
            // (nothing interactive under the ray) to aim, release the pinch to go.
            if (hand.IsHandTracking && hand.TriggerHeld && myRay.held == null && (aiming || myRay.Hover == null))
                pinchHold += Time.deltaTime;
            else if (!hand.TriggerHeld) pinchHold = 0f;
            bool handAim = hand.IsHandTracking && pinchHold > 0.45f;
            bool wantAim = myRay.held == null && (hand.Stick.y > 0.72f || handAim);

            if (wantAim && !aiming)
            {
                aiming = true;
                arc.enabled = true;
            }

            if (aiming)
            {
                bool release = hand.IsHandTracking ? !hand.TriggerHeld : (!wantAim && hand.Stick.y < 0.5f);
                if (release)
                {
                    aiming = false;
                    arc.enabled = false;
                    if (valid) StartCoroutine(Teleport(destination));
                }
                else SampleArc();
            }
        }

        void HandleSnapTurn()
        {
            if (snapCooldown > 0f)
            {
                snapCooldown -= Time.deltaTime;
                return;
            }

            PlayerRig rig = PlayerRig.Instance;
            bool rightBusy = myRay.held != null;
            bool leftBusy = leftRay != null && leftRay.held != null;

            float x = 0f;
            if (!rightBusy && Mathf.Abs(rig.Right.Stick.x) > 0.8f) x = Mathf.Sign(rig.Right.Stick.x);

            if (x != 0f)
            {
                rig.SnapTurn(x * 30f);
                snapCooldown = 0.38f;
                AudioManager.Instance.Play("Click", 0.25f);
            }
        }

        void SampleArc()
        {
            Vector3 p0 = transform.position;
            Vector3 v0 = transform.forward * 5.5f + Vector3.up * 2.2f;
            points[0] = p0;

            Vector3 last = p0;
            destination = p0;
            valid = false;

            for (int i = 1; i <= Segments; i++)
            {
                float t = i / (float)Segments * 1.25f;
                Vector3 p = p0 + v0 * t + 0.5f * Physics.gravity * t * t;

                if (p.y <= 0f)
                {
                    float f = last.y / Mathf.Max(0.0001f, last.y - p.y); // interpolate to y = 0
                    Vector3 landing = Vector3.Lerp(last, p, f);
                    landing.y = 0.01f;
                    for (int j = i; j <= Segments; j++) points[j] = landing;
                    destination = landing;
                    valid = true;
                    break;
                }

                points[i] = p;
                last = p;
            }

            if (valid)
            {
                Vector3 flat = destination - p0;
                flat.y = 0f;
                valid = flat.magnitude <= MaxRange;                 // range limit
                if (valid) valid = WalkArea.Contains(               // stay inside the study
                    new Vector2(destination.x, destination.z));
                if (valid) valid = CanStandAt(destination);
            }

            arc.SetPositions(points);
            Color c = valid ? new Color(0.35f, 1f, 0.45f) : new Color(1f, 0.3f, 0.3f);
            arc.startColor = c;
            arc.endColor = new Color(c.r, c.g, c.b, 0.25f);
        }

        public static bool CanStandAt(Vector3 pos)
        {
            return RoomLocomotion.CanOccupy(pos);
        }

        IEnumerator Teleport(Vector3 pos)
        {
            ScreenFader.Instance.Fade(1f, 0.16f);
            yield return new WaitForSeconds(0.18f);
            PlayerRig.Instance.TeleportTo(pos);
            ScreenFader.Instance.Fade(0f, 0.28f);
        }
    }
}
