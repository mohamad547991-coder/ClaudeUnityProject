using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CuratorStudy
{
    public sealed class DetaineeChair : MonoBehaviour
    {
        public bool Occupied { get; private set; } = true;
        public Vector3 Seat => transform.position;
        public void Clear() { Occupied = false; }
        public void Occupy() { Occupied = true; }
    }

    public sealed class DetaineeRagdoll : MonoBehaviour
    {
        public enum Phase { Up, Falling, Down, GettingUp }

        class Part
        {
            public string Bone;
            public Part Parent;
            public float Mass;
            public Transform Transform;
            public Rigidbody Body;
            public Joint Joint;
            public readonly List<Collider> Colliders = new List<Collider>();
        }

        public Phase Current { get; private set; } = Phase.Up;
        public bool Active => Current != Phase.Up;
        public static float KnockdownSpeed = 3.4f;
        public float DownSeconds = 4f;
        public const float GetUpSeconds = 2.8f;
        public int Knockdowns { get; private set; }
        public float CuffSpan { get; private set; }
        public DetaineeChair Chair { get; private set; }
        readonly List<Part> parts = new List<Part>();
        readonly List<Collider> hitZones = new List<Collider>();
        CharacterAvatar avatar;
        DetaineeReaction reaction;
        SuspectController suspect;
        float phaseStart, nextThud;
        bool getUpRequested;
        Coroutine getUpRoutine;

        public Rigidbody Body(string bone)
        {
            Part part = Find(bone);
            return part != null ? part.Body : null;
        }

        public void Setup(CharacterAvatar character, DetaineeReaction react, SuspectController controller, DetaineeChair seat)
        {
            avatar = character;
            reaction = react;
            suspect = controller;
            Chair = seat;
            Build();
            CuffSpan = Vector3.Distance(avatar.Bone("wrist.L").position, avatar.Bone("wrist.R").position);
        }

        public bool Push(Vector3 velocity, Vector3 point)
        {
            if (Current != Phase.Up || velocity.magnitude < KnockdownSpeed) return false;
            KnockDown(velocity, point);
            return true;
        }

        public void KnockDown(Vector3 push, Vector3 point)
        {
            if (Current != Phase.Up) return;
            Current = Phase.Falling;
            phaseStart = Time.time;
            Knockdowns++;
            getUpRequested = false;
            if (suspect != null) suspect.enabled = false;
            if (Chair != null) Chair.Clear();
            Rest(false);
            Vector3 force = push.sqrMagnitude > 16f ? push.normalized * 4f : push;
            Part nearest = Nearest(point);
            foreach (Part part in parts)
            {
                part.Body.SetLinearVelocity(force * .45f + Vector3.down * .15f);
                part.Body.angularVelocity = Vector3.zero;
            }
            if (nearest != null) nearest.Body.AddForce(force, ForceMode.VelocityChange);
            reaction?.ApplyConversationEmotion("distressed");
            InterviewRecord.Note("سقوط الموقوف أثناء الاحتكاك الجسدي", "Detainee knocked down; medical review required.");
        }

        public void RequestGetUp()
        {
            getUpRequested = true;
            if (Current == Phase.Down) BeginGetUp();
        }

        void LateUpdate() { Tick(Time.deltaTime); }

        public void Tick(float dt)
        {
            if (Current == Phase.Falling && Time.time - phaseStart > .8f)
            {
                Current = Phase.Down;
                phaseStart = Time.time;
            }
            if (Current == Phase.Down && (getUpRequested || Time.time - phaseStart >= DownSeconds)) BeginGetUp();
        }

        void BeginGetUp()
        {
            if (getUpRoutine != null || Current == Phase.Up || Current == Phase.GettingUp) return;
            getUpRoutine = StartCoroutine(GetUp());
        }

        IEnumerator GetUp()
        {
            Current = Phase.GettingUp;
            InterviewDialogue.Instance?.SpeakGenerated("حسنًا... حسنًا، أنا أقوم. لا تدفعني مرة أخرى، أرجوك.", "distressed");
            Rest(true);
            if (suspect != null)
            {
                suspect.enabled = true;
                suspect.ResetToSeat();
            }
            if (Chair != null) Chair.Occupy();
            float elapsed = 0f;
            while (elapsed < GetUpSeconds)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            Current = Phase.Up;
            getUpRequested = false;
            getUpRoutine = null;
        }

        Vector3 FreeSpot(Vector3 point)
        {
            Vector3 candidate = new Vector3(point.x, 0f, point.z);
            if (!Physics.CheckSphere(candidate + Vector3.up * .4f, .35f)) return candidate;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * .25f;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * .75f;
                if (!Physics.CheckSphere(candidate + offset + Vector3.up * .4f, .35f)) return candidate + offset;
            }
            return point;
        }

        public void Abort()
        {
            if (getUpRoutine != null) StopCoroutine(getUpRoutine);
            getUpRoutine = null;
            Rest(true);
            if (suspect != null)
            {
                suspect.enabled = true;
                suspect.ResetToSeat();
            }
            Current = Phase.Up;
            getUpRequested = false;
        }

        void Build()
        {
            Add("root", null, 10f);
            Add("spine03", Find("root"), 9f);
            Add("head", Find("spine03"), 3.5f);
            foreach (string side in new[] { "L", "R" })
            {
                Add("upperarm01." + side, Find("spine03"), 1.8f);
                Add("lowerarm01." + side, Find("upperarm01." + side), 1.3f);
                Add("wrist." + side, Find("lowerarm01." + side), .8f);
                Add("upperleg01." + side, Find("root"), 4.5f);
                Add("lowerleg01." + side, Find("upperleg01." + side), 3f);
                Add("foot." + side, Find("lowerleg01." + side), 1f);
            }
            foreach (Collider collider in avatar.GetComponentsInChildren<Collider>())
            {
                Rigidbody attached = collider.GetComponentInParent<Rigidbody>();
                Part owner = parts.Find(part => part.Body == attached);
                if (owner == null) continue;
                owner.Colliders.Add(collider);
                hitZones.Add(collider);
            }
            IgnoreOverlaps();
            Rest(true);
        }

        Part Find(string bone) => parts.Find(part => part.Bone == bone);
        Part Add(string bone, Part parent, float mass)
        {
            Transform boneTransform = avatar.Bone(bone);
            Part part = new Part { Bone = bone, Parent = parent, Mass = mass, Transform = boneTransform };
            Rigidbody body = boneTransform.GetComponent<Rigidbody>();
            if (body == null) body = boneTransform.gameObject.AddComponent<Rigidbody>();
            body.mass = mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.maxAngularVelocity = 12f;
            part.Body = body;
            RagdollContact contact = boneTransform.GetComponent<RagdollContact>();
            if (contact == null) contact = boneTransform.gameObject.AddComponent<RagdollContact>();
            contact.Owner = this;
            if (parent != null)
            {
                ConfigurableJoint joint = boneTransform.gameObject.AddComponent<ConfigurableJoint>();
                joint.connectedBody = parent.Body;
                joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
                joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Limited;
                joint.lowAngularXLimit = new SoftJointLimit { limit = -35f };
                joint.highAngularXLimit = new SoftJointLimit { limit = 35f };
                joint.angularYLimit = new SoftJointLimit { limit = 45f };
                joint.angularZLimit = new SoftJointLimit { limit = 35f };
                joint.enableCollision = false;
                joint.projectionMode = JointProjectionMode.PositionAndRotation;
                part.Joint = joint;
            }
            parts.Add(part);
            return part;
        }

        Part Nearest(Vector3 point)
        {
            Part nearest = null;
            float distance = float.MaxValue;
            foreach (Part part in parts)
            {
                float current = (part.Transform.position - point).sqrMagnitude;
                if (current < distance) { distance = current; nearest = part; }
            }
            return nearest;
        }

        void IgnoreOverlaps()
        {
            for (int i = 0; i < hitZones.Count; i++)
                for (int j = i + 1; j < hitZones.Count; j++)
                    if (hitZones[i] != null && hitZones[j] != null) Physics.IgnoreCollision(hitZones[i], hitZones[j], true);
        }

        void Rest(bool still)
        {
            foreach (Part part in parts)
            {
                if (!still)
                {
                    part.Body.isKinematic = false;
                    part.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                }
                else
                {
                    part.Body.SetLinearVelocity(Vector3.zero);
                    part.Body.angularVelocity = Vector3.zero;
                    part.Body.isKinematic = true;
                    part.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                }
            }
        }

        internal void Contact(Collision collision, Rigidbody body)
        {
            if (!Active || Time.time < nextThud || collision.relativeVelocity.magnitude < .8f) return;
            nextThud = Time.time + .25f;
            AudioManager.Instance?.PlayAt("ImpactBody", collision.GetContact(0).point, .18f, 3f);
        }
    }

    public sealed class RagdollContact : MonoBehaviour
    {
        public DetaineeRagdoll Owner;
        Rigidbody body;
        void Awake() { body = GetComponent<Rigidbody>(); }
        void OnCollisionEnter(Collision collision) { if (Owner != null) Owner.Contact(collision, body); }
    }
}
