using UnityEngine;

namespace CuratorStudy
{
    public sealed class CharacterMotionLayer : MonoBehaviour
    {
        const int Hands = 2;
        const int FingerJointsPerHand = 15;
        const int FingerJointCount = Hands * FingerJointsPerHand;
        const float MaxFingerAngle = 3f;
        const float MaxShoulderAngle = 1f;

        readonly Transform[] fingerJoints = new Transform[FingerJointCount];
        readonly float[] fingerAngles = new float[FingerJointCount];
        readonly Transform[] shoulders = new Transform[Hands];
        readonly float[] shoulderAngles = new float[Hands];

        CharacterAvatar avatar;
        SuspectController suspect;
        DetaineeRagdoll ragdoll;
        bool initialized;
        bool dependenciesCached;
        bool suspended;

        public static CharacterMotionLayer Attach(CharacterAvatar avatar)
        {
            if (avatar == null) return null;
            CharacterMotionLayer layer = avatar.GetComponent<CharacterMotionLayer>();
            if (layer == null) layer = avatar.gameObject.AddComponent<CharacterMotionLayer>();
            if (!layer.initialized || layer.avatar != avatar) layer.Initialize(avatar);
            return layer;
        }

        public void Apply(float stress, float reassurance, float speech)
        {
            if (!initialized || avatar == null) return;
            if (!dependenciesCached)
            {
                suspect = avatar.GetComponent<SuspectController>();
                ragdoll = avatar.GetComponent<DetaineeRagdoll>();
                dependenciesCached = true;
            }
            if (ragdoll != null && ragdoll.Active)
            {
                if (!suspended)
                {
                    ClearAngles();
                    suspended = true;
                }
                return;
            }
            suspended = false;

            stress = Mathf.Clamp01(stress);
            reassurance = Mathf.Clamp01(reassurance);
            speech = Mathf.Clamp01(speech);
            float time = Time.time;
            float fingerBlend = 1f - Mathf.Exp(-Mathf.Max(0f, Time.deltaTime) * 4f);

            for (int i = 0; i < FingerJointCount; i++)
            {
                Transform jointTransform = fingerJoints[i];
                if (jointTransform == null) continue;

                int hand = i / FingerJointsPerHand;
                int localJoint = i % FingerJointsPerHand;
                int digit = localJoint / 3;
                int segment = localJoint % 3;
                float phase = digit * 1.17f + segment * .61f + hand * 1.93f;
                float wave = Mathf.Sin(time * .55f + phase) * .24f +
                    Mathf.Sin(time * .19f + phase * .7f) * .12f;
                float speechMotion = Mathf.Sin(time * 3.1f + phase) * speech * .08f;
                float curl = 1.2f + stress * .55f - reassurance * .4f + wave + speechMotion;
                float digitScale = digit == 0 ? .65f : 1f;
                float jointScale = segment == 0 ? 1f : segment == 1 ? .72f : .48f;
                float asymmetry = hand == 0 ? 1f : .9f;
                float target = Mathf.Clamp(curl * digitScale * jointScale * asymmetry,
                    -MaxFingerAngle, MaxFingerAngle);
                fingerAngles[i] = Mathf.Lerp(fingerAngles[i], target, fingerBlend);
                jointTransform.localRotation = jointTransform.localRotation *
                    Quaternion.AngleAxis(fingerAngles[i], Vector3.right);
            }

            bool custodyMotion = suspect != null &&
                (suspect.ScriptedEntrance || suspect.Current == SuspectController.State.StandingUp ||
                suspect.Current == SuspectController.State.Walking);
            if (custodyMotion || avatar.IsWalking)
            {
                for (int i = 0; i < Hands; i++) shoulderAngles[i] = 0f;
                return;
            }

            float shoulderBlend = 1f - Mathf.Exp(-Mathf.Max(0f, Time.deltaTime) * 3f);
            for (int i = 0; i < Hands; i++)
            {
                Transform shoulder = shoulders[i];
                if (shoulder == null) continue;
                float side = i == 0 ? 1f : -1f;
                float target = (Mathf.Sin(time * .43f + i * 1.7f) * .32f +
                    Mathf.Sin(time * .17f + i * .9f) * .14f +
                    stress * .12f - reassurance * .16f) * side;
                target = Mathf.Clamp(target, -MaxShoulderAngle, MaxShoulderAngle);
                shoulderAngles[i] = Mathf.Lerp(shoulderAngles[i], target, shoulderBlend);
                shoulder.localRotation = shoulder.localRotation *
                    Quaternion.AngleAxis(shoulderAngles[i], Vector3.forward);
            }
        }

        void Initialize(CharacterAvatar character)
        {
            avatar = character;
            Transform[] bones = avatar.GetComponentsInChildren<Transform>(true);
            for (int hand = 0; hand < Hands; hand++)
            {
                string side = hand == 0 ? "L" : "R";
                shoulders[hand] = FindBone(bones, "shoulder01." + side);
                shoulderAngles[hand] = 0f;
                for (int digit = 1; digit <= 5; digit++)
                {
                    for (int segment = 1; segment <= 3; segment++)
                    {
                        int index = hand * FingerJointsPerHand + (digit - 1) * 3 + segment - 1;
                        fingerJoints[index] = FindBone(bones,
                            "finger" + digit + "-" + segment + "." + side);
                        fingerAngles[index] = 0f;
                    }
                }
            }
            suspect = null;
            ragdoll = null;
            dependenciesCached = false;
            suspended = false;
            initialized = true;
        }

        void ClearAngles()
        {
            for (int i = 0; i < FingerJointCount; i++) fingerAngles[i] = 0f;
            for (int i = 0; i < Hands; i++) shoulderAngles[i] = 0f;
        }

        static Transform FindBone(Transform[] bones, string boneName)
        {
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null && bones[i].name == boneName) return bones[i];
            return null;
        }
    }
}
