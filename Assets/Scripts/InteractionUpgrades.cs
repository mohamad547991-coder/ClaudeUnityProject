using UnityEngine;
using UnityEngine.UI;

namespace CuratorStudy
{
    public sealed class ShoulderEscort : MonoBehaviour
    {
        public ControllerInput hand;
        const float Reach = .45f;
        bool wasEscorting;

        void LateUpdate()
        {
            if (hand == null || SuspectController.Instance == null) return;
            CharacterAvatar avatar = SuspectController.Instance.GetComponent<CharacterAvatar>();
            if (avatar == null) return;
            Transform left = avatar.Bone("upperarm01.L");
            Transform right = avatar.Bone("upperarm01.R");
            Vector3 shoulder = Vector3.Distance(transform.position, left.position) < Vector3.Distance(transform.position, right.position) ? left.position : right.position;
            bool escorting = hand.GripHeld && !SessionMenu.IsOpen && Vector3.Distance(transform.position, shoulder) <= Reach;
            if (escorting) SuspectController.Instance.BeginEscort(transform);
            if (wasEscorting && !escorting) SuspectController.Instance.EndEscort();
            wasEscorting = escorting;
        }

        void OnDisable()
        {
            if (wasEscorting && SuspectController.Instance != null) SuspectController.Instance.EndEscort();
            wasEscorting = false;
        }
    }

    public sealed class HandMenu : MonoBehaviour
    {
        GameObject panel;
        ControllerInput hand;
        float nextToggle, palmSeen;
        bool wasFacing, onHand;

        void Start()
        {
            hand = GetComponent<ControllerInput>();
            panel = new GameObject("LeftWristMenu");
            panel.transform.SetParent(transform, false);
            panel.transform.localPosition = new Vector3(0f, .04f, .12f);
            panel.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
            Canvas canvas = UIFactory.WorldCanvas(panel.transform, Vector3.zero, .30f, .34f, 60, "WristMenuCanvas");
            UIFactory.Panel(canvas, new Color(.018f, .04f, .055f, .97f));
            UIFactory.Text(canvas, "القائمة", 30, new Color(.4f, .85f, .9f), new Vector2(.05f, .88f), new Vector2(.95f, .98f), TextAnchor.MiddleCenter, true);
            WorldButton.Create(panel.transform, new Vector3(0f, .085f, -.025f), .26f, .055f, "المحادثة", () => InterviewDialogue.Instance?.BeginConversation());
            WorldButton.Create(panel.transform, new Vector3(0f, .015f, -.025f), .26f, .055f, "انتقال", TeleportForward);
            WorldButton.Create(panel.transform, new Vector3(-.067f, -.055f, -.025f), .12f, .055f, "يسار", () => PlayerRig.Instance?.SnapTurn(-30f));
            WorldButton.Create(panel.transform, new Vector3(.067f, -.055f, -.025f), .12f, .055f, "يمين", () => PlayerRig.Instance?.SnapTurn(30f));
            WorldButton.Create(panel.transform, new Vector3(-.067f, -.125f, -.025f), .12f, .055f, "القائمة", () => FindAnyObjectByType<SessionMenu>()?.ToggleMenu());
            WorldButton.Create(panel.transform, new Vector3(.067f, -.125f, -.025f), .12f, .055f, "إغلاق", () => panel.SetActive(false));
            panel.SetActive(false);
        }

        void Update()
        {
            if (panel == null || hand == null || PlayerRig.Instance == null) return;
            AttachToHand(hand.IsHandTracking);
            Vector3 origin = onHand ? panel.transform.parent.position : transform.position;
            Vector3 toHead = PlayerRig.Instance.HeadPos - origin;
            // Tracked hands: the palm itself must face the eyes. Controllers keep the old wrist test.
            Vector3 palm = hand.IsHandTracking ? hand.PalmNormal : transform.up;
            float facing = Vector3.Dot(palm, toHead.normalized);
            bool palmFacing = hand.PoseTracked && toHead.magnitude < .8f && facing > (wasFacing ? .55f : .78f);

            if (hand.IsHandTracking)
            {
                // Like the headset's own palm menu: shown while the palm faces you, with a short
                // grace period so the other hand can reach it without it flickering away.
                if (palmFacing) palmSeen = Time.unscaledTime;
                bool show = !SessionMenu.IsOpen && Time.unscaledTime - palmSeen < .6f;
                if (panel.activeSelf != show) panel.SetActive(show);
            }
            else
            {
                // Toggle once per gesture (it used to flip every 0.65 s while the wrist stayed turned).
                bool chord = hand.GripHeld && hand.FaceHeld;
                if (((palmFacing && !wasFacing) || (chord && hand.FaceDown)) && Time.unscaledTime >= nextToggle)
                {
                    panel.SetActive(!panel.activeSelf);
                    nextToggle = Time.unscaledTime + .4f;
                }
                if (SessionMenu.IsOpen && panel.activeSelf) panel.SetActive(false);
            }
            wasFacing = palmFacing;
        }

        // With bare hands the controller anchor follows the pointing ray, so the menu moves onto the
        // hand model instead: just above the palm, facing the eyes when the palm does.
        void AttachToHand(bool tracked)
        {
            if (tracked == onHand) return;
            HandVisual visual = HandVisual.For(hand);
            if (tracked && visual == null) return;
            onHand = tracked;
            if (onHand)
            {
                panel.transform.SetParent(visual.Root, false);
                panel.transform.localPosition = new Vector3(.062f, .0f, .055f);
                panel.transform.localRotation = Quaternion.LookRotation(Vector3.left, Vector3.forward);
            }
            else
            {
                panel.transform.SetParent(transform, false);
                panel.transform.localPosition = new Vector3(0f, .04f, .12f);
                panel.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
            }
        }

        void TeleportForward()
        {
            if (PlayerRig.Instance == null) return;
            Vector3 forward = PlayerRig.Instance.Cam.transform.forward;
            forward.y = 0f;
            Vector3 destination = PlayerRig.Instance.HeadPos + forward.normalized * 1.6f;
            destination.y = 0f;
            if (Teleporter.WalkArea.Contains(new Vector2(destination.x, destination.z)) && Teleporter.CanStandAt(destination)) PlayerRig.Instance.TeleportTo(destination);
            panel.SetActive(false);
        }
    }
}
