// ============================================================
// Interactable.cs
// The interaction backbone:
//   Interactable  - anything the laser can point at (hover
//                   highlight, activation text, evidence hookup)
//   Grabbable     - physics objects you pick up, rotate with the
//                   stick, inspect and throw (with real release
//                   velocity tracked from a position history)
//   WorldButton   - physical 3D button used by the ending panel
//
// Place at: Assets/Scripts/Interactable.cs
// ============================================================
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CuratorStudy
{
    public enum EvidenceTrigger { None, OnGrab, OnActivate }

    /// <summary>Base class for everything the controller ray can touch.</summary>
    public class Interactable : MonoBehaviour
    {
        [Header("Identity")]
        public string DisplayName = "";

        [Header("Shown when activated (trigger press)")]
        public string ActivateText = "";
        public float TextDuration = 4.5f;

        [Header("Shown the first time the object is grabbed (Grabbable only)")]
        public string GrabText = "";
        public float GrabTextDuration = 7.5f;

        [Header("Evidence (auto-filled by the bootstrap)")]
        public string EvId = "";
        public string EvTitle = "";
        public string EvDesc = "";
        public EvidenceTrigger EvTrigger = EvidenceTrigger.None;

        [Header("Activation fires once?")]
        public bool OneShot = true;

        [NonSerialized] public Action<RayInteractor> ExtraActivate;

        protected bool activated;
        readonly List<Renderer> renderersList = new List<Renderer>();
        readonly Dictionary<Renderer, Color> baseTint = new Dictionary<Renderer, Color>();
        // Created lazily on first use. A static initializer here would run inside the constructor
        // of the first Interactable, where Unity forbids creating native objects such as
        // MaterialPropertyBlock (UnityException: "CreateImpl is not allowed to be called from a
        // MonoBehaviour constructor") - which broke every Interactable in the scene.
        static MaterialPropertyBlock block;
        static int colorId;       // "_Color"      (Standard)
        static int baseColorId;   // "_BaseColor"  (URP Lit)

        static MaterialPropertyBlock Block
        {
            get
            {
                if (block == null)
                {
                    block = new MaterialPropertyBlock();
                    colorId = Shader.PropertyToID("_Color");
                    baseColorId = Shader.PropertyToID("_BaseColor");
                }
                return block;
            }
        }

        public void RegisterRenderers(params Renderer[] rs)
        {
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] == null) continue;
                renderersList.Add(rs[i]);
                baseTint[rs[i]] = rs[i].sharedMaterial.color;
            }
        }

        public virtual void OnHoverEnter(RayInteractor r)
        {
            SetHighlight(true);
            r.hand.Haptic(0.2f, 0.02f);
        }

        public virtual void OnHoverExit(RayInteractor r)
        {
            SetHighlight(false);
        }

        public virtual void OnActivated(RayInteractor r)
        {
            if (OneShot && activated) return;
            activated = true;

            if (ActivateText.Length > 0) SubtitleManager.Instance.Say(ActivateText, TextDuration);
            if (EvTrigger == EvidenceTrigger.OnActivate) TryDiscover();

            if (ExtraActivate != null) ExtraActivate(r);
        }

        protected void TryDiscover()
        {
            if (EvId.Length == 0) return;
            EvidenceManager.Instance.Discover(EvId);
        }

        public void SetHighlight(bool on)
        {
            for (int i = 0; i < renderersList.Count; i++)
            {
                Renderer rend = renderersList[i];
                if (rend == null) continue;
                if (on)
                {
                    MaterialPropertyBlock mpb = Block;
                    mpb.Clear();
                    Color c = baseTint.ContainsKey(rend) ? baseTint[rend] : Color.white;
                    Color lit = Color.Lerp(c, new Color(1f, 0.92f, 0.55f), 0.5f);
                    mpb.SetColor(colorId, lit);
                    mpb.SetColor(baseColorId, lit);
                    rend.SetPropertyBlock(mpb);
                }
                else
                {
                    rend.SetPropertyBlock(null);
                }
            }
        }
    }

    /// <summary>A physics object that can be picked up, rotated, inspected, thrown.</summary>
    public class Grabbable : Interactable
    {
        public float holdDistance = 0.10f;
        public Vector3 HoldEuler = Vector3.zero;

        public Rigidbody Rb { get; private set; }
        public RayInteractor Holder { get; private set; }
        public bool FirstGrabDone { get; private set; }

        Vector3 safePosition;
        Quaternion safeRotation;
        void Start() { safePosition = transform.position; safeRotation = transform.rotation; }
        void FixedUpdate()
        {
            if (Holder != null) return;
            Vector3 p = transform.position;
            if (p.y > -0.4f && Mathf.Abs(p.x) < 2.7f && Mathf.Abs(p.z) < 2.2f) return;
            transform.SetPositionAndRotation(safePosition, safeRotation);
            if (Rb != null && !Rb.isKinematic) { Rb.SetLinearVelocity(Vector3.zero); Rb.angularVelocity = Vector3.zero; }
        }
        float holdTime;
        Quaternion holdRotation;
        readonly Queue<Vector3> posHistory = new Queue<Vector3>();
        readonly Queue<float> timeHistory = new Queue<float>();

        protected virtual void Awake()
        {
            Rb = GetComponent<Rigidbody>();
            if (Rb == null) Rb = gameObject.AddComponent<Rigidbody>();
            Rb.interpolation = RigidbodyInterpolation.Interpolate;
            Rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            if(GetComponent<PropContact>()==null) gameObject.AddComponent<PropContact>();
        }

        public virtual void Grabbed(RayInteractor by)
        {
            if (Holder != null) return; // already held
            Holder = by;
            by.held = this;

            if (!Rb.isKinematic) { Rb.SetLinearVelocity(Vector3.zero); Rb.angularVelocity = Vector3.zero; }
            Rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            Rb.isKinematic = true;
            holdTime = 0f;
            holdRotation = Quaternion.Euler(HoldEuler);
            posHistory.Clear();
            timeHistory.Clear();

            by.hand.Haptic(0.5f, 0.06f);
            AudioManager.Instance.Play("Click", 0.35f);

            if (!FirstGrabDone)
            {
                FirstGrabDone = true;
                if (GrabText.Length > 0) SubtitleManager.Instance.Say(GrabText, GrabTextDuration);
                if (EvTrigger == EvidenceTrigger.OnGrab) TryDiscover();
            }
        }

        public virtual void Released(RayInteractor by, bool throwIt)
        {
            if (Holder != by) return;
            Holder = null;
            Rb.isKinematic = false;
            Rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            if (throwIt)
            {
                Vector3 v = ComputeThrowVelocity();
                if (v.magnitude > 1.2f)
                {
                    Rb.SetLinearVelocity(v);
                    Rb.angularVelocity = UnityEngine.Random.insideUnitSphere * v.magnitude * 0.4f;
                }
            }
            by.hand.Haptic(0.3f, 0.04f);
        }

        Vector3 ComputeThrowVelocity()
        {
            if (posHistory.Count < 2) return Vector3.zero;
            Vector3 first = Vector3.zero, last = Vector3.zero;
            float firstT = 0f, lastT = 0f;
            int n = 0;
            foreach (Vector3 p in posHistory) { if (n == 0) first = p; last = p; n++; }
            n = 0;
            foreach (float tt in timeHistory) { if (n == 0) firstT = tt; lastT = tt; n++; }
            float dt = lastT - firstT;
            if (dt < 0.02f) return Vector3.zero;
            return Vector3.ClampMagnitude((last - first) / dt, 6f);
        }

        public virtual void UpdateHold(float dt, RayInteractor by)
        {
            Transform anchor = by.transform;
            Vector2 stick = by.hand.Stick;

            Vector3 target = anchor.position + anchor.forward * holdDistance;
            transform.position = Vector3.Lerp(transform.position, target, 1f - Mathf.Exp(-18f * dt));

            // The object keeps following the wrist after the initial pickup.
            holdTime += dt;
            if (by.hand.node == UnityEngine.XR.XRNode.RightHand && stick.magnitude > 0.18f)
            {
                holdRotation = Quaternion.Euler(-stick.y * 100f * dt, stick.x * 100f * dt, 0f) * holdRotation;
            }
            transform.rotation = Quaternion.Slerp(transform.rotation, anchor.rotation * holdRotation, 1f - Mathf.Exp(-18f * dt));

            posHistory.Enqueue(transform.position);
            timeHistory.Enqueue(Time.time);
            while (posHistory.Count > 6)
            {
                posHistory.Dequeue();
                timeHistory.Dequeue();
            }
        }

        public override void OnActivated(RayInteractor r)
        {
            // pressing the trigger on a free Grabbable grabs it (RayInteractor),
            // so plain activation is only meaningful for subclasses that override it.
        }
    }

    /// <summary>Physical button with a press animation, used on the ending panel.</summary>
    public class WorldButton : Interactable
    {
        public Action OnPress;
        public Canvas CardCanvas;   // the button's own label canvas, so subclasses can add text to it
        Vector3 baseLocal;

        public static WorldButton Create(Transform parent, Vector3 localPos, float width, float height, string label, Action onPress)
        {
            GameObject go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false); go.transform.localPosition = localPos;
            Build.Box("Surface", go.transform, Vector3.zero, new Vector3(width, height, 0.035f),
                Build.Mat("Btn", new Color(0.08f, 0.16f, 0.22f), 0f, 0.25f));
            WorldButton b = go.AddComponent<WorldButton>();
            b.baseLocal = localPos;
            b.OnPress = onPress;
            b.OneShot = false;

            // label on the face pointing back toward the parent's -Z
            Canvas c = UIFactory.WorldCanvas(go.transform, new Vector3(0f, 0f, -0.03f), width, height, 20, "Label");
            UIFactory.Text(c, label, 34, Color.white, Vector2.zero, Vector2.one, TextAnchor.MiddleCenter, true);
            b.CardCanvas = c;
            b.RegisterRenderers(go.GetComponentInChildren<Renderer>());
            return b;
        }

        /// <summary>
        /// Creates a suspect card: the same physical button, but the
        /// AccusationBoard owns the press and adds the name / role /
        /// evidence marker to <see cref="CardCanvas"/>.
        /// </summary>
        public static SuspectCard CreateCard(Transform parent, Vector3 localPos, float width, float height,
                                             Suspect suspect, AccusationBoard owner, Texture2D portrait = null)
        {
            GameObject go = new GameObject("Card");
            go.transform.SetParent(parent, false); go.transform.localPosition = localPos;
            Build.Box("Surface", go.transform, Vector3.zero, new Vector3(width, height, 0.035f),
                Build.Mat("BtnCard", new Color(0.08f, 0.13f, 0.19f), 0f, 0.25f));
            SuspectCard card = go.AddComponent<SuspectCard>();
            card.baseLocal = localPos;
            card.OneShot = false;
            card.Owner = owner;
            card.Suspect = suspect;

            // A mugshot on the left (when one is supplied) pins the face to the name:
            // the portrait floats just in front of the label canvas, and the text shifts
            // right so no line runs underneath it.
            float textInset = 0.03f;
            if (portrait != null)
            {
                textInset = 0.17f;
                Build.Box("CardPhoto", go.transform, new Vector3(-0.45f, 0f, -0.040f),
                    new Vector3(0.075f, 0.100f, 0.004f),
                    Build.MatGlowTex("CardPhoto", portrait, new Color(0.9f, 0.92f, 1f), 0.28f), false);
            }

            Canvas c = UIFactory.WorldCanvas(go.transform, new Vector3(0f, 0f, -0.03f), width, height, 21, "CardLabel");
            card.CardCanvas = c;
            UIFactory.Text(c, suspect.Name, 30, Color.white,
                new Vector2(textInset, 0.65f), new Vector2(0.97f, 0.98f), TextAnchor.MiddleLeft, true);
            UIFactory.Text(c, suspect.Role + "  -  " + suspect.Charge, 18, new Color(0.66f, 0.70f, 0.78f),
                new Vector2(textInset, 0.31f), new Vector2(0.97f, 0.63f), TextAnchor.MiddleLeft);
            if (portrait != null)
            {
                UIFactory.Text(c, "IN CUSTODY", 12, new Color(1f, 0.72f, 0.38f),
                    new Vector2(textInset, 0.42f), new Vector2(0.60f, 0.50f), TextAnchor.MiddleLeft, true);
            }

            card.RegisterRenderers(go.GetComponentInChildren<Renderer>());
            return card;
        }

        public override void OnActivated(RayInteractor r)
        {
            AudioManager.Instance.Play("Beep", 0.5f);
            if (r != null) r.hand.Haptic(0.6f, 0.05f);
            StartCoroutine(PressAnim());
            if (OnPress != null) OnPress();
        }

        IEnumerator PressAnim()
        {
            float t = 0f;
            while (t < 0.16f)
            {
                t += Time.deltaTime;
                float z = -Mathf.Sin(t / 0.16f * Mathf.PI) * 0.012f;
                transform.localPosition = baseLocal + new Vector3(0f, 0f, z);
                yield return null;
            }
            transform.localPosition = baseLocal;
        }
    }
}
