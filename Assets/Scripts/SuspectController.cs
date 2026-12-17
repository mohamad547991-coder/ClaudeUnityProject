// ============================================================
// SuspectController.cs
// State machine + animation driver for the custody-training detainee.
// Lets the trainee lift him out of the chair and escort him on foot
// for a more realistic custody scenario.
//
// State machine:
//   Seated       -> initial pose, default chair position
//   StandingUp   -> blend from seated to standing beside the chair.
//                   A blocked exit keeps him seated; a follow request
//                   starts walking only after this transition completes.
//   Standing     -> standing still, slight idle sway.
//   Walking      -> driven by the player's right hand gripping the
//                   shoulder cuff: the avatar steps forward toward
//                   the hand and turns to face the hand's forward axis.
//
// Interaction:
//   - The trainee can press Trigger while pointing at the avatar to
//     order him to stand up (one-shot, with a brief grace period).
//   - Holding Grip near the avatar's right shoulder cuff locks an
//     escort grip: the avatar tracks the hand and walks.
//
// Place at: Assets/Scripts/SuspectController.cs
// ============================================================
using System.Collections;
using UnityEngine;

namespace CuratorStudy
{
    // DefaultExecutionOrder = 50 means LateUpdate runs before SecurityScenario (250) and
    // DetaineeReaction (default) so the pose-blend is applied first; the face-breath code
    // in DetaineeReaction then reads the blended chest rest rotation.
    [DefaultExecutionOrder(50)]
    public sealed class SuspectController : MonoBehaviour
    {
        public static SuspectController Instance { get; private set; }

        public enum State { Seated, StandingUp, Standing, Walking }
        public State Current { get; private set; } = State.Seated;
        public bool ScriptedEntrance { get; private set; }

        public void SetEntrancePose(float standing, float phase, float speed)
        {
            ScriptedEntrance = true;
            poseBlend = standing;
            walkPhase = phase;
            avatar.WalkSpeed = speed;
            Current = speed > 0f ? State.Walking : State.Standing;
        }

        public void CompleteEntrance()
        {
            ScriptedEntrance = false;
            ResetToSeat();
        }

        // Avatar reference (built by SecurityScenario.BuildDetainee).
        CharacterAvatar avatar;
        DetaineeReaction reaction;
        // Position the avatar was placed at by SecurityScenario; the seated pose keeps the
        // root on top of the chair, the standing pose keeps the feet on the floor.
        Vector3 anchorPosition;
        Vector3 standPosition;
        Quaternion anchorRotation;
        readonly Collider[] bodyOverlaps = new Collider[64];
        // Walk follow target (typically the right controller anchor when the trainee grips).
        Transform followTarget;
        // Smoothed blend value 0..1 between seated and standing.
        float poseBlend;
        // Walk-cycle phase in radians. Advances while in the Walking state.
        float walkPhase;
        // Cached so we can short-circuit when the trainee releases the grip.
        float lastFootstepAt = -10f;
        // Visual hint that the avatar is being escorted (no icon; we just speak once).
        bool escortAnnounced;
        bool walkWhenStanding;

        // Tunables kept here so the scenario script can adjust per-build if needed.
        public float StandUpDuration = 1.4f;
        public float StepSpeed = 0.95f;        // m/s when escorting
        public float MaxStepDistance = 1.7f;    // closest the avatar will stand to the hand
        public float MinStepDistance = 0.55f;   // closest before the avatar backs up
        public float TurnRate = 220f;           // deg/sec to rotate toward the hand forward

        public void Configure(CharacterAvatar character, DetaineeReaction react, Vector3 anchor, Quaternion rotation)
        {
            avatar = character;
            reaction = react;
            anchorPosition = anchor;
            standPosition = anchor + rotation * Vector3.left * .62f;
            anchorRotation = rotation;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }
        void Awake() { Instance = this; }

        // Called by the Interaction ray when the player presses Trigger on the detainee.
        public void OrderStandUp()
        {
            if (ScriptedEntrance) return;
            if (Current == State.Seated)
            {
                if (reaction != null) reaction.ApplyConversationEmotion("anxious");
                if (InterviewDialogue.Instance != null) InterviewDialogue.Instance.Speak("getup");
                StartCoroutine(BlendToStanding());
            }
            // Allow re-trigger if the player changes their mind while standing: snap back to standing
            // pose from a partially-blended state, but don't re-play the line.
            else if (Current == State.StandingUp && poseBlend < 0.99f)
            {
                StopAllCoroutines();
                StartCoroutine(BlendToStanding());
            }
        }

        IEnumerator BlendToStanding()
        {
            Current = State.StandingUp;
            float t = 0f;
            // Start from whatever blend we had; on a fresh scene this is 0 (seated).
            float start = poseBlend;
            float end = 1f;
            Vector3 destination = HasBodyClearance(standPosition) ? standPosition : anchorPosition + anchorRotation * Vector3.forward * .55f;
            if (!HasBodyClearance(destination))
            {
                poseBlend = 0f;
                Current = State.Seated;
                walkWhenStanding = false;
                followTarget = null;
                SubtitleManager.Instance?.SayImmediate("الممر غير خالٍ. أفسح مساحة بجانب الكرسي أولًا.", 3f);
                yield break;
            }
            while (t < StandUpDuration)
            {
                t += Time.deltaTime;
                float blend = Mathf.SmoothStep(0f, 1f, t / StandUpDuration);
                poseBlend = Mathf.Lerp(start, end, blend);
                MoveSafely(Vector3.Lerp(transform.position, destination, Mathf.Clamp01(Time.deltaTime * 4f)), true);
                yield return null;
            }
            poseBlend = 1f;
            Current = walkWhenStanding && followTarget != null ? State.Walking : State.Standing;
            walkWhenStanding = false;
            // Lower the head drop from "Use of Force" so the avatar doesn't immediately
            // cry now that he's standing in front of the player.
            if (reaction != null) reaction.ResetAfterTransition();
        }

        // Voice-command entry point: "follow me / امشِ معي". The avatar walks a metre behind
        // the player's headset, turning to mirror their facing. No controller grip required.
        public void FollowPlayer()
        {
            if (ScriptedEntrance || PlayerRig.Instance == null) return;
            followTarget = PlayerRig.Instance.transform;
            if (Current == State.Seated)
            {
                walkWhenStanding = true;
                OrderStandUp();
            }
            else if (Current == State.StandingUp) walkWhenStanding = true;
            else Current = State.Walking;
            if (!escortAnnounced)
            {
                escortAnnounced = true;
                if (InterviewDialogue.Instance != null) InterviewDialogue.Instance.Speak("escort");
            }
        }

        public void StopFollowing()
        {
            walkWhenStanding = false;
            followTarget = null;
            if (Current == State.Walking) Current = State.Standing;
        }

        // Called every frame from the Interaction system when the right hand is gripping
        // the avatar's shoulder cuff. The avatar walks toward and turns to face the hand.
        public void BeginEscort(Transform hand)
        {
            if (ScriptedEntrance) return;
            followTarget = hand;
            if (Current == State.Seated)
            {
                walkWhenStanding = true;
                OrderStandUp();
            }
            else if (Current == State.StandingUp) walkWhenStanding = true;
            else Current = State.Walking;
            if (!escortAnnounced)
            {
                escortAnnounced = true;
                if (InterviewDialogue.Instance != null) InterviewDialogue.Instance.Speak("escort");
            }
        }

        public void EndEscort()
        {
            walkWhenStanding = false;
            followTarget = null;
            if (Current == State.Walking) Current = State.Standing;
        }

        // LateUpdate runs after every other script that touches bones each frame. We blend
        // the skeleton here so DetaineeReaction.Animate (which calls AnimateFace) sees the
        // blended chest rest rotation when it adds the breathing wobble.
        void LateUpdate()
        {
            if (avatar == null) return;
            if (ScriptedEntrance)
            {
                avatar.SetPoseBlend(poseBlend);
                avatar.AddWalkLayer(walkPhase, avatar.WalkSpeed);
                return;
            }
            // Drive the walking cycle if we're being escorted and have a target hand.
            if (Current == State.Walking && followTarget != null)
            {
                UpdateWalking();
            }
            else
            {
                avatar.WalkPhase = Mathf.Lerp(avatar.WalkPhase, avatar.WalkPhase, 0.1f);
                avatar.WalkSpeed = Mathf.Lerp(avatar.WalkSpeed, 0f, Time.deltaTime * 6f);
            }
            // Apply the blended skeleton every frame; in seated mode this is a no-op (poseBlend=0).
            avatar.SetPoseBlend(poseBlend);
            avatar.AddWalkLayer(walkPhase, avatar.WalkSpeed);
            // Idle head sway only when standing or walking, never while seated so the seated
            // interrogation frame stays exactly the way it has always looked.
            if (Current != State.Seated && PlayerRig.Instance != null)
            {
                Vector3 toPlayer = PlayerRig.Instance.HeadPos - avatar.Head.position;
                Quaternion look = Quaternion.LookRotation(new Vector3(toPlayer.x, 0f, toPlayer.z));
                transform.rotation = Quaternion.RotateTowards(transform.rotation, look, TurnRate * Time.deltaTime);
            }
        }

        public bool HasBodyClearance(Vector3 point) { return HasBodyClearance(point, false); }
        bool HasBodyClearance(Vector3 point, bool exitingChair)
        {
            point.y = 0f;
            int count = Physics.OverlapCapsuleNonAlloc(point + Vector3.up * .30f, point + Vector3.up * 1.58f, .26f, bodyOverlaps, ~0, QueryTriggerInteraction.Ignore);
            if (count == bodyOverlaps.Length) return false;
            for (int i = 0; i < count; i++)
            {
                Collider hit = bodyOverlaps[i];
                if (hit == null || hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
                if (exitingChair && hit.GetComponentInParent<DetaineeChair>() != null) continue;
                if (hit.GetComponentInParent<Grabbable>() != null || hit.GetComponentInParent<WorldButton>() != null) continue;
                return false;
            }
            return true;
        }

        public void MoveSafely(Vector3 destination, bool exitingChair = false)
        {
            Vector3 delta = destination - transform.position;
            delta.y = 0f;
            delta = Vector3.ClampMagnitude(delta, .06f);
            if (delta.sqrMagnitude < .000001f) return;
            if (HasBodyClearance(transform.position + delta, exitingChair)) { transform.position += delta; return; }
            Vector3 sideways = new Vector3(delta.x, 0f, 0f);
            if (sideways.sqrMagnitude > .000001f && HasBodyClearance(transform.position + sideways, exitingChair)) transform.position += sideways;
            Vector3 forward = new Vector3(0f, 0f, delta.z);
            if (forward.sqrMagnitude > .000001f && HasBodyClearance(transform.position + forward, exitingChair)) transform.position += forward;
        }

        void UpdateWalking()
        {
            // For FollowPlayer() the avatar trails the player ~1m behind so it doesn't
            // phase through them; for BeginEscort(hand) it walks to the controller tip so
            // the cuff grip stays tight under the player's wrist.
            bool followingPlayer = PlayerRig.Instance != null && followTarget == PlayerRig.Instance.transform;
            Vector3 targetPoint = followTarget.position;
            if (followingPlayer)
            {
                Vector3 forward = PlayerRig.Instance.Cam.transform.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude > 0.01f) forward.Normalize();
                targetPoint = followTarget.position - forward * 1.0f;
            }
            Vector3 here = transform.position;
            Vector3 delta = targetPoint - here; delta.y = 0f;
            float distance = delta.magnitude;
            // Slow or stop if the target is too close.
            float speedScale = distance < MinStepDistance ? -0.4f : 1f;
            float targetSpeed = distance > MaxStepDistance ? StepSpeed : (distance < MinStepDistance ? StepSpeed * 0.45f : StepSpeed * 0.6f);
            // Walk toward the target.
            Vector3 dir = distance > 0.001f ? delta / distance : Vector3.zero;
            float stepLen = targetSpeed * Time.deltaTime;
            MoveSafely(transform.position + dir * stepLen * speedScale);
            // Turn to face the walking direction.
            if (distance > 0.001f)
            {
                Quaternion target = Quaternion.LookRotation(dir);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, target, TurnRate * Time.deltaTime);
            }
            avatar.WalkSpeed = Mathf.MoveTowards(avatar.WalkSpeed, targetSpeed, Time.deltaTime * 2.5f);
            avatar.WalkPhase += avatar.WalkSpeed * CharacterAvatar.WalkPhasePerMetre * Time.deltaTime;
            walkPhase = avatar.WalkPhase;
            // Footstep clicks, alternating in sync with the phase crossing.
            float modPhase = ((avatar.WalkPhase % (Mathf.PI * 2f)) + Mathf.PI * 2f) % (Mathf.PI * 2f);
            if (modPhase < Mathf.PI && avatar.WalkPhase - lastFootstepAt > 0.4f)
            {
                lastFootstepAt = avatar.WalkPhase;
                if (AudioManager.Instance != null)
                    AudioManager.Instance.PlayAt("Footstep", transform.position + Vector3.up * 0.05f, 0.18f, 1.6f);
            }
        }

        // Reset to the seated pose; called by the scenario on a "new case" event.
        public void ResetToSeat()
        {
            StopAllCoroutines();
            poseBlend = 0f;
            transform.position = anchorPosition;
            transform.rotation = anchorRotation;
            Current = State.Seated;
            avatar.SetPoseBlend(0f);
            escortAnnounced = false;
            walkWhenStanding = false;
            followTarget = null;
            walkPhase = 0f;
            avatar.WalkPhase = 0f;
            avatar.WalkSpeed = 0f;
        }
    }
}
