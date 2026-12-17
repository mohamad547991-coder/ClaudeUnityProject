// ============================================================
// PlayerRig.cs
// The XR rig: camera, two controller anchors, per-hand input
// polling with edge detection, haptics, and a keyboard/mouse
// DesktopRig used for testing in the Unity Editor.
//
// Works with any OpenXR loader (Meta Quest 3S included).
//
// Quest 3S changes:
//  - HeadTracker drives the camera from the headset pose. Without a
//    TrackedPoseDriver the camera transform stays at the rig origin, so
//    everything that reads Cam.transform (teleport, snap turn, journal,
//    subtitles) was wrong on a real headset.
//  - Controllers use the OpenXR AIM pose (pointerPosition/Rotation) when
//    available, so the laser comes out of the controller's tip. It falls
//    back to the grip pose otherwise.
//  - A lazy-follow HUD parent (see UIFramework.cs) replaces head-locked UI.
//  - Teleport re-centres the HEAD on the target, not the play-space origin.
//  - Desktop test rig: camera now has eye height and the rig switches
//    itself off as soon as a headset becomes active.
//
// Place at: Assets/Scripts/PlayerRig.cs
// ============================================================
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using UnityEngine.XR;
// UnityEngine.InputSystem and UnityEngine.XR both define InputDevice and CommonUsages;
// we mean the XR ones.
using InputDevice = UnityEngine.XR.InputDevice;
using CommonUsages = UnityEngine.XR.CommonUsages;

namespace CuratorStudy
{
    public class PlayerRig : MonoBehaviour
    {
        public const float DesktopEyeHeight = 1.65f;

        public static PlayerRig Instance { get; private set; }

        public Camera Cam;
        public Transform LeftAnchor, RightAnchor;
        public Transform Hud;   // lazy-follow parent for comfortable (not head-locked) UI
        public ControllerInput Left, Right;

        static readonly List<XRDisplaySubsystem> displayCache = new List<XRDisplaySubsystem>();

        void Awake()
        {
            Instance = this;

            GameObject camGo = new GameObject("XRCamera");
            camGo.transform.SetParent(transform, false);
            camGo.transform.localPosition = Vector3.zero;
            camGo.tag = "MainCamera";                     // XR loaders drive the MainCamera
            Cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<HeadTracker>();
            Cam.nearClipPlane = 0.04f;
            Cam.farClipPlane = 30f;                       // the room is 5 m wide; less to cull
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = new Color(0.12f, 0.12f, 0.12f);
            // (stereoTargetEye is not set: URP logs "only with the built-in renderer"; XR targets both eyes by default)
            Cam.allowHDR = !Application.isMobilePlatform && !IsXRRunning();
            Cam.allowMSAA = true;                         // MSAA level comes from the URP asset
            UniversalAdditionalCameraData cameraData = Cam.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.None;

            LeftAnchor = MakeAnchor("LeftController", new Vector3(-0.22f, 1.3f, 0.30f));
            RightAnchor = MakeAnchor("RightController", new Vector3(0.22f, 1.3f, 0.30f));

            Left = LeftAnchor.gameObject.AddComponent<ControllerInput>();
            Left.node = XRNode.LeftHand;
            Right = RightAnchor.gameObject.AddComponent<ControllerInput>();
            Right.node = XRNode.RightHand;

            LeftAnchor.gameObject.AddComponent<RayInteractor>().hand = Left;
            RightAnchor.gameObject.AddComponent<RayInteractor>().hand = Right;
            RightAnchor.gameObject.AddComponent<Teleporter>();
            gameObject.AddComponent<RoomLocomotion>();
            LeftAnchor.gameObject.AddComponent<HandContact>().Hand = Left;
            RightAnchor.gameObject.AddComponent<HandContact>().Hand = Right;
            LeftAnchor.gameObject.AddComponent<HandMenu>();
            RightAnchor.gameObject.AddComponent<ShoulderEscort>().hand = Right;

            // Articulated hands follow the controllers or, without controllers, the tracked hands.
            HandVisual.Create(this, Left, true);
            HandVisual.Create(this, Right, false);

            GameObject hud = new GameObject("HUD");
            hud.transform.SetParent(transform, false);
            Hud = hud.transform;
            hud.AddComponent<LazyFollow>();

            StartCoroutine(FloorSetup());

            if (!IsXRRunning()) gameObject.AddComponent<DesktopRig>(); // editor testing
        }

        Transform MakeAnchor(string name, Vector3 defaultPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = defaultPos;
            return go.transform;
        }

        // ---------------- XR helpers ----------------

        public static void GetSubsystemsCompat<T>(List<T> list) where T : ISubsystem
        {
#if UNITY_2022_1_OR_NEWER
            SubsystemManager.GetSubsystems(list);
#else
            SubsystemManager.GetInstances(list);
#endif
        }

        /// <summary>True when an XR display (headset) is actually running.</summary>
        public static bool IsXRRunning()
        {
            displayCache.Clear();
            GetSubsystemsCompat(displayCache);
            for (int i = 0; i < displayCache.Count; i++)
                if (displayCache[i].running) return true;
            return false;
        }

        // XR subsystems can start a moment after Awake, so retry for ~3 s.
        // If the runtime still hands us a head-local origin (camera near the
        // floor), lift the rig so the virtual floor matches the real one.
        IEnumerator FloorSetup()
        {
            List<XRInputSubsystem> subs = new List<XRInputSubsystem>();
            for (int attempt = 0; attempt < 6; attempt++)
            {
                subs.Clear();
                GetSubsystemsCompat(subs);
                for (int i = 0; i < subs.Count; i++)
                    subs[i].TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
                yield return new WaitForSeconds(0.5f);
            }

            if (IsXRRunning() && Cam.transform.position.y < 0.4f)
                transform.position += Vector3.up * (1.6f - Cam.transform.position.y);
        }

        public Vector3 HeadPos => Cam != null ? Cam.transform.position : Vector3.up * 1.7f;

        /// <summary>Moves the rig so the player's HEAD ends up above worldPos (floor height kept).</summary>
        public void TeleportTo(Vector3 worldPos)
        {
            Vector3 head = HeadPos;
            transform.position += new Vector3(worldPos.x - head.x, 0f, worldPos.z - head.z);
        }

        public void SnapTurn(float degrees)
        {
            Vector3 camP = Cam.transform.position;
            Vector3 pivot = new Vector3(camP.x, transform.position.y, camP.z);
            transform.RotateAround(pivot, Vector3.up, degrees);
        }
    }

    /// <summary>
    /// Copies the headset pose onto the camera (what a TrackedPoseDriver does),
    /// using only UnityEngine.XR. Runs in Update and just before rendering for
    /// the lowest latency. Does nothing when no headset is present.
    /// </summary>
    public class HeadTracker : MonoBehaviour
    {
        InputDevice head;
        float nextRefresh;

        void OnEnable() { Application.onBeforeRender += Apply; }
        void OnDisable() { Application.onBeforeRender -= Apply; }
        void Update() { Apply(); }

        void Apply()
        {
            if (!head.isValid)
            {
                if (Time.unscaledTime < nextRefresh) return;
                nextRefresh = Time.unscaledTime + 1f;
                head = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
                if (!head.isValid) return;
            }

            Vector3 pos;
            Quaternion rot;
            if (head.TryGetFeatureValue(CommonUsages.centerEyePosition, out pos) ||
                head.TryGetFeatureValue(CommonUsages.devicePosition, out pos))
                transform.localPosition = pos;
            if (head.TryGetFeatureValue(CommonUsages.centerEyeRotation, out rot) ||
                head.TryGetFeatureValue(CommonUsages.deviceRotation, out rot))
                transform.localRotation = rot;
        }
    }

    /// <summary>
    /// Per-hand controller state. Reads the trigger, grip, thumbstick, stick
    /// click and A/X buttons straight from the XR device, computes "just
    /// pressed" edges, and can fire haptic impulses. The anchor follows the
    /// OpenXR aim pose (laser origin) when the Input System exposes it.
    /// Tracked hands (OpenXR XR_EXT_hand_interaction) drive the same state
    /// without controllers: pinch = trigger, fist = grip, aim pose = laser.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class ControllerInput : MonoBehaviour
    {
        public XRNode node = XRNode.RightHand;
        InputDevice device;
        float nextRefresh;

        public bool TriggerDown, TriggerHeld, TriggerUp;
        public bool GripDown, GripHeld;
        public bool SecondaryDown;
        public bool PoseTracked { get; private set; }
        public bool StickClickDown;
        public bool FaceDown, FaceHeld;
        public Vector2 Stick = Vector2.zero;

        /// <summary>Analog trigger (controller) or pinch strength (hand), 0..1.</summary>
        public float TriggerValue { get; private set; }
        /// <summary>Analog grip (controller) or fist strength (hand), 0..1.</summary>
        public float GripValue { get; private set; }
        /// <summary>True while a tracked bare hand, not a controller, drives this side.</summary>
        public bool IsHandTracking { get; private set; }
        /// <summary>OpenXR grip pose in rig space; the hand models are drawn around it.</summary>
        public bool GripPoseValid { get; private set; }
        public Vector3 GripLocalPosition { get; private set; }
        public Quaternion GripLocalRotation { get; private set; } = Quaternion.identity;

        /// <summary>World direction the palm faces (grip +X on the left hand, -X on the right).</summary>
        public Vector3 PalmNormal
        {
            get
            {
                Vector3 local = node == XRNode.LeftHand ? Vector3.right : Vector3.left;
                Quaternion rotation = GripPoseValid ? GripLocalRotation : transform.localRotation;
                Transform rig = transform.parent;
                return rig != null ? rig.rotation * (rotation * local) : rotation * local;
            }
        }

        bool pTrig, pGrip, pClick, pFace, pSecondary;

#if ENABLE_INPUT_SYSTEM
        InputAction aimPos, aimRot, triggerAction, gripAction, primaryAction, secondaryAction, stickAction, clickAction, trackedAction;
        InputAction[] actions;
        bool HasActions => trackedAction!=null && trackedAction.controls.Count>0;

        // Created in Start (not OnEnable) because 'node' is assigned right after AddComponent.
        void Start()
        {
            string hand = node == XRNode.LeftHand ? "LeftHand" : "RightHand";
            aimPos = new InputAction("aimPos", InputActionType.Value, "<XRController>{" + hand + "}/pointerPosition");
            aimRot = new InputAction("aimRot", InputActionType.Value, "<XRController>{" + hand + "}/pointerRotation");
            string path="<XRController>{"+hand+"}/";
            triggerAction=new InputAction("trigger",InputActionType.Value,path+"trigger");
            triggerAction.AddBinding(path+"triggerPressed");
            triggerAction.AddBinding(path+"pinchValue");            // tracked hand
            gripAction=new InputAction("grip",InputActionType.Value,path+"grip");
            gripAction.AddBinding(path+"gripPressed");
            gripAction.AddBinding(path+"graspValue");               // tracked hand
            primaryAction=new InputAction("primary",InputActionType.Button,path+"primaryButton");
            secondaryAction=new InputAction("secondary",InputActionType.Button,path+"secondaryButton");
            stickAction=new InputAction("stick",InputActionType.Value,path+"thumbstick");
            stickAction.AddBinding(path+"primary2DAxis");
            clickAction=new InputAction("stickClick",InputActionType.Button,path+"thumbstickClicked");
            trackedAction=new InputAction("tracked",InputActionType.Button,path+"isTracked");
            actions=new[]{aimPos,aimRot,triggerAction,gripAction,primaryAction,secondaryAction,stickAction,clickAction,trackedAction};
            foreach(var action in actions) action.Enable();
        }

        void OnDestroy()
        {
            if(actions!=null) foreach(var action in actions) action.Dispose();
        }

        bool TryReadAim(out Vector3 pos, out Quaternion rot)
        {
            pos = Vector3.zero;
            rot = Quaternion.identity;
            if (aimPos == null || aimRot == null) return false;
            if (aimPos.controls.Count == 0 || aimRot.controls.Count == 0) return false;
            pos = aimPos.ReadValue<Vector3>();
            rot = aimRot.ReadValue<Quaternion>();
            return rot.x*rot.x+rot.y*rot.y+rot.z*rot.z+rot.w*rot.w>.5f;
        }

        // With both controller and hand profiles enabled, one action can be bound to two
        // devices; reading the tracked one directly avoids mixing a stale pose into the other.
        UnityEngine.InputSystem.InputDevice ActiveDevice()
        {
            if (trackedAction == null) return null;
            foreach (var control in trackedAction.controls)
                if (control is UnityEngine.InputSystem.Controls.ButtonControl button && button.isPressed) return control.device;
            return null;
        }

        static float Axis(UnityEngine.InputSystem.InputDevice device, string name)
        {
            var control = device.TryGetChildControl<UnityEngine.InputSystem.Controls.AxisControl>(name);
            return control != null ? control.ReadValue() : 0f;
        }

        static bool ReadPose(UnityEngine.InputSystem.InputDevice device, string positionName, string rotationName, out Vector3 pos, out Quaternion rot)
        {
            pos = Vector3.zero;
            rot = Quaternion.identity;
            var position = device.TryGetChildControl<UnityEngine.InputSystem.Controls.Vector3Control>(positionName);
            var rotation = device.TryGetChildControl<UnityEngine.InputSystem.Controls.QuaternionControl>(rotationName);
            if (position == null || rotation == null) return false;
            pos = position.ReadValue();
            rot = rotation.ReadValue();
            return rot.x*rot.x+rot.y*rot.y+rot.z*rot.z+rot.w*rot.w>.5f;
        }
#endif

        public void Haptic(float amplitude, float duration = 0.06f)
        {
            if (!device.isValid) return;
            HapticCapabilities caps;
            if (!device.TryGetHapticCapabilities(out caps) || !caps.supportsImpulse) return;
            try { device.SendHapticImpulse(0, Mathf.Clamp01(amplitude), duration); }
            catch { }
        }

        void Update()
        {
            if (!device.isValid && Time.unscaledTime >= nextRefresh)
            {
                device = InputDevices.GetDeviceAtXRNode(node);
                nextRefresh = Time.unscaledTime + 1f;
            }

            bool trig = false, grip = false, click = false, face = false, secondary = false;
            Vector2 stick = Vector2.zero;

            PoseTracked=false;
            GripPoseValid=false;
            IsHandTracking=false;
            float triggerValue=0f, gripValue=0f;
            bool xrAvailable=device.isValid;
#if ENABLE_INPUT_SYSTEM
            xrAvailable|=HasActions;
#endif
            if (xrAvailable)
            {
                device.TryGetFeatureValue(CommonUsages.triggerButton, out trig);
                device.TryGetFeatureValue(CommonUsages.gripButton, out grip);
                device.TryGetFeatureValue(CommonUsages.primary2DAxis, out stick);
                device.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out click);
                bool primary = false;
                device.TryGetFeatureValue(CommonUsages.primaryButton, out primary);
                device.TryGetFeatureValue(CommonUsages.secondaryButton, out secondary);
                face = primary;
                PoseTracked=device.TryGetFeatureValue(CommonUsages.isTracked,out bool tracked) && tracked;
                device.TryGetFeatureValue(CommonUsages.trigger, out triggerValue);
                device.TryGetFeatureValue(CommonUsages.grip, out gripValue);
                Vector3 pos = Vector3.zero;
                Quaternion rot = Quaternion.identity;
                bool posed = false;
#if ENABLE_INPUT_SYSTEM
                UnityEngine.InputSystem.InputDevice active = HasActions ? ActiveDevice() : null;
                if(HasActions)
                {
                    PoseTracked|=trackedAction.IsPressed();
                    triggerValue=Mathf.Max(triggerValue,triggerAction.ReadValue<float>());
                    gripValue=Mathf.Max(gripValue,gripAction.ReadValue<float>());
                    face|=primaryAction.IsPressed();secondary|=secondaryAction.IsPressed();click|=clickAction.IsPressed();
                    Vector2 actionStick=stickAction.ReadValue<Vector2>();if(actionStick.sqrMagnitude>stick.sqrMagnitude) stick=actionStick;
                }
                if(active!=null)
                {
                    IsHandTracking=active.layout.IndexOf("Hand",System.StringComparison.OrdinalIgnoreCase)>=0;
                    if(IsHandTracking)
                    {
                        // Pinch strength selects, fist strength grabs.
                        triggerValue=Mathf.Max(Axis(active,"pinchValue"),Axis(active,"pointerActivateValue"));
                        gripValue=Axis(active,"graspValue");
                    }
                    else
                    {
                        triggerValue=Mathf.Max(triggerValue,Axis(active,"trigger"));
                        gripValue=Mathf.Max(gripValue,Axis(active,"grip"));
                    }
                    posed=ReadPose(active,"pointerPosition","pointerRotation",out pos,out rot);
                    if(ReadPose(active,"devicePosition","deviceRotation",out Vector3 gripPos,out Quaternion gripRot))
                    {
                        GripPoseValid=true; GripLocalPosition=gripPos; GripLocalRotation=gripRot;
                    }
                }
                if(!posed) posed = TryReadAim(out pos, out rot);
#endif
                // Hands need a firmer pinch than a trigger before it counts, so a relaxed
                // hand does not click things by accident; both release with hysteresis.
                if(IsHandTracking)
                {
                    trig|=triggerValue>(pTrig?.55f:.82f);
                    grip|=gripValue>(pGrip?.45f:.75f);
                }
                else
                {
                    trig|=triggerValue>(pTrig?.35f:.55f);
                    grip|=gripValue>(pGrip?.35f:.55f);
                }
                if (!posed)
                {
                    posed = device.TryGetFeatureValue(CommonUsages.devicePosition, out pos) &
                            device.TryGetFeatureValue(CommonUsages.deviceRotation, out rot);
                }
                if (!GripPoseValid && device.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 legacyGripPos) &&
                    device.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion legacyGripRot) &&
                    legacyGripRot.x*legacyGripRot.x+legacyGripRot.y*legacyGripRot.y+legacyGripRot.z*legacyGripRot.z+legacyGripRot.w*legacyGripRot.w>.5f)
                {
                    GripPoseValid = true; GripLocalPosition = legacyGripPos; GripLocalRotation = legacyGripRot;
                }
                if (posed && PoseTracked)
                {
                    transform.localPosition = pos;
                    transform.localRotation = rot;
                }
            }
            else if (DesktopRig.Enabled)
            {
                PoseTracked=true;
                DesktopRig.Read(node, out trig, out grip, out stick, out click, out face);
                secondary = node == XRNode.LeftHand && DesktopRig.VoiceHeld;
                triggerValue = trig ? 1f : 0f;
                gripValue = grip ? 1f : 0f;
            }

            TriggerValue = Mathf.Clamp01(triggerValue);
            GripValue = Mathf.Clamp01(gripValue);

            TriggerHeld = trig;
            TriggerDown = trig && !pTrig;
            TriggerUp = !trig && pTrig;
            GripHeld = grip;
            GripDown = grip && !pGrip;
            StickClickDown = click && !pClick;
            FaceHeld = face;
            FaceDown = face && !pFace;
            SecondaryDown = secondary && !pSecondary;
            Stick = stick;

            pTrig = trig; pGrip = grip; pClick = click; pFace = face; pSecondary = secondary;
        }
    }

    /// <summary>
    /// Keyboard + mouse stand-in used only when no XR device is active.
    /// Hold the RIGHT mouse button to look, WASD to walk,
    /// F / G = right / left trigger, H = A button, T = teleport forward,
    /// Q / E = snap turn, J = journal.
    /// </summary>
    [DefaultExecutionOrder(-150)]
    public class DesktopRig : MonoBehaviour
    {
        public static bool Enabled { get { return inst != null; } }
        static DesktopRig inst;

        static bool rTrig, lTrig, rFace, lClick, rClick;
        static Vector2 rStick, lStick;
        public static bool VoiceHeld { get; private set; }

        float yaw, pitch;

        void Awake()
        {
            inst = this;
            PlayerRig.Instance.Cam.transform.localPosition = new Vector3(0f, PlayerRig.DesktopEyeHeight, 0f);
        }

        void OnDestroy() { if (inst == this) inst = null; }

        void Update()
        {
            PlayerRig rig = PlayerRig.Instance;

            // a headset woke up after startup: hand control back to it
            if (PlayerRig.IsXRRunning())
            {
                Destroy(this);
                return;
            }

            Transform cam = rig.Cam.transform;

            if (MouseHeld())
            {
                Vector2 d = MouseDelta();
                yaw += d.x * 0.14f;
                pitch = Mathf.Clamp(pitch - d.y * 0.14f, -80f, 80f);
            }
            cam.localRotation = Quaternion.Euler(pitch, yaw, 0f);

            Vector2 mv = new Vector2(
                (Held(KeyCode.A) ? -1f : 0f) + (Held(KeyCode.D) ? 1f : 0f),
                (Held(KeyCode.S) ? -1f : 0f) + (Held(KeyCode.W) ? 1f : 0f));
            if (mv.sqrMagnitude > 0.001f && !SessionMenu.IsOpen)
            {
                Quaternion flat = Quaternion.Euler(0f, cam.eulerAngles.y, 0f);
                RoomLocomotion.Move(rig, flat * Vector3.ClampMagnitude(new Vector3(mv.x, 0f, mv.y), 1f) * 1.6f * Time.deltaTime);
            }

            if (!SessionMenu.IsOpen && Pressed(KeyCode.Q)) rig.SnapTurn(-30f);
            if (!SessionMenu.IsOpen && Pressed(KeyCode.E)) rig.SnapTurn(30f);

            if (!SessionMenu.IsOpen && Pressed(KeyCode.T))
                StartCoroutine(TeleportForward(rig, cam));

            rTrig = Held(KeyCode.F);
            lTrig = Held(KeyCode.G);
            rFace = Held(KeyCode.H);
            lClick = Held(KeyCode.J);
            rClick = Held(KeyCode.M);
            VoiceHeld = Held(KeyCode.V);
            rStick = Vector2.zero;
            lStick = Vector2.zero;

            // keep controller anchors in front of the camera
            Quaternion rot = cam.rotation;
            rig.LeftAnchor.position = cam.position + rot * new Vector3(-0.22f, -0.12f, 0.30f);
            rig.RightAnchor.position = cam.position + rot * new Vector3(0.22f, -0.12f, 0.30f);
            rig.LeftAnchor.rotation = rot;
            rig.RightAnchor.rotation = rot;
        }

        IEnumerator TeleportForward(PlayerRig rig, Transform cam)
        {
            ScreenFader.Instance.Fade(1f, 0.15f);
            yield return new WaitForSeconds(0.17f);
            Vector3 fwd = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            Vector3 target = rig.HeadPos + fwd * 1.6f;
            if (Teleporter.CanStandAt(target)) rig.TeleportTo(target);
            ScreenFader.Instance.Fade(0f, 0.2f);
        }

        public static void Read(XRNode node, out bool trig, out bool grip, out Vector2 stick, out bool click, out bool face)
        {
            if (node == XRNode.LeftHand)
            {
                trig = lTrig; grip = false; stick = lStick; click = lClick; face = false;
            }
            else
            {
                trig = rTrig; grip = false; stick = rStick; click = rClick; face = rFace;
            }
        }

        // ---------- dual input paths (old Input Manager / new Input System) ----------

        static bool MouseHeld()
        {
#if ENABLE_INPUT_SYSTEM
            Mouse m = Mouse.current;
            return m != null && m.rightButton.isPressed;
#else
            return Input.GetMouseButton(1);
#endif
        }

        static Vector2 MouseDelta()
        {
#if ENABLE_INPUT_SYSTEM
            Mouse m = Mouse.current;
            return m != null ? m.delta.ReadValue() : Vector2.zero;
#else
            return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
#endif
        }

        static bool Held(KeyCode k)
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            Key key;
            if (kb == null || !Map.TryGetValue(k, out key)) return false;
            return kb[key].isPressed;
#else
            return Input.GetKey(k);
#endif
        }

        static bool Pressed(KeyCode k)
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            Key key;
            if (kb == null || !Map.TryGetValue(k, out key)) return false;
            return kb[key].wasPressedThisFrame;
#else
            return Input.GetKeyDown(k);
#endif
        }

#if ENABLE_INPUT_SYSTEM
        static readonly Dictionary<KeyCode, Key> Map = new Dictionary<KeyCode, Key>
        {
            { KeyCode.W, Key.W }, { KeyCode.A, Key.A }, { KeyCode.S, Key.S }, { KeyCode.D, Key.D },
            { KeyCode.Q, Key.Q }, { KeyCode.E, Key.E }, { KeyCode.T, Key.T }, { KeyCode.F, Key.F },
            { KeyCode.G, Key.G }, { KeyCode.H, Key.H }, { KeyCode.J, Key.J }, { KeyCode.M, Key.M },
            { KeyCode.V, Key.V },
        };
#endif
    }
}
