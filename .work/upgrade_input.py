from pathlib import Path
p=Path('Assets/Scripts/PlayerRig.cs');s=p.read_text()
s=s.replace('    public class ControllerInput : MonoBehaviour','    [DefaultExecutionOrder(-100)]\n    public class ControllerInput : MonoBehaviour')
s=s.replace('    public class DesktopRig : MonoBehaviour','    [DefaultExecutionOrder(-150)]\n    public class DesktopRig : MonoBehaviour')
s=s.replace('        public bool SecondaryDown;','        public bool SecondaryDown;\n        public bool PoseTracked { get; private set; }')
s=s.replace('        InputAction aimPos, aimRot;','''        InputAction aimPos, aimRot, triggerAction, gripAction, primaryAction, secondaryAction, stickAction, clickAction, trackedAction;
        InputAction[] actions;
        bool HasActions => trackedAction!=null && trackedAction.controls.Count>0;''')
s=s.replace('            aimPos.Enable();\n            aimRot.Enable();','''            string path="<XRController>{"+hand+"}/";
            triggerAction=new InputAction("trigger",InputActionType.Value,path+"trigger");
            triggerAction.AddBinding(path+"triggerPressed");
            gripAction=new InputAction("grip",InputActionType.Value,path+"grip");
            gripAction.AddBinding(path+"gripPressed");
            primaryAction=new InputAction("primary",InputActionType.Button,path+"primaryButton");
            secondaryAction=new InputAction("secondary",InputActionType.Button,path+"secondaryButton");
            stickAction=new InputAction("stick",InputActionType.Value,path+"thumbstick");
            stickAction.AddBinding(path+"primary2DAxis");
            clickAction=new InputAction("stickClick",InputActionType.Button,path+"thumbstickClicked");
            trackedAction=new InputAction("tracked",InputActionType.Button,path+"isTracked");
            actions=new[]{aimPos,aimRot,triggerAction,gripAction,primaryAction,secondaryAction,stickAction,clickAction,trackedAction};
            foreach(var action in actions) action.Enable();''')
s=s.replace('            if (aimPos != null) aimPos.Dispose();\n            if (aimRot != null) aimRot.Dispose();','            if(actions!=null) foreach(var action in actions) action.Dispose();')
s=s.replace('            return true;\n        }\n#endif','            return rot.x*rot.x+rot.y*rot.y+rot.z*rot.z+rot.w*rot.w>.5f;\n        }\n#endif',1)
s=s.replace('            if (device.isValid)\n            {\n                device.TryGetFeatureValue(CommonUsages.triggerButton, out trig);','''            PoseTracked=false;
            bool xrAvailable=device.isValid;
#if ENABLE_INPUT_SYSTEM
            xrAvailable|=HasActions;
#endif
            if (xrAvailable)
            {
                device.TryGetFeatureValue(CommonUsages.triggerButton, out trig);''')
s=s.replace('                face = primary;','''                face = primary;
                PoseTracked=device.TryGetFeatureValue(CommonUsages.isTracked,out bool tracked) && tracked;
#if ENABLE_INPUT_SYSTEM
                if(HasActions)
                {
                    PoseTracked|=trackedAction.IsPressed();
                    trig|=triggerAction.ReadValue<float>()>(pTrig?.35f:.55f);
                    grip|=gripAction.ReadValue<float>()>(pGrip?.35f:.55f);
                    face|=primaryAction.IsPressed();secondary|=secondaryAction.IsPressed();click|=clickAction.IsPressed();
                    Vector2 actionStick=stickAction.ReadValue<Vector2>();if(actionStick.sqrMagnitude>stick.sqrMagnitude) stick=actionStick;
                }
#endif''')
s=s.replace('                if (posed)\n                {','                if (posed && PoseTracked)\n                {')
s=s.replace('                DesktopRig.Read(node, out trig, out grip, out stick, out click, out face);','                PoseTracked=true;\n                DesktopRig.Read(node, out trig, out grip, out stick, out click, out face);')
p.write_text(s)
