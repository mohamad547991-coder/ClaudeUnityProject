from pathlib import Path
p=Path('Assets/Scripts/SecurityScenario.cs');s=p.read_text()
start=s.index('            Material cloth =')
end=s.index('            var talk=man.AddComponent<Interactable>();',start)
s=s[:start]+'''            Material steel = Build.Mat("CustodySteel", new Color(0.48f,0.55f,0.59f),0.7f,0.55f);
            Material chair = Build.Mat("CustodyChair", new Color(0.1f,0.12f,0.13f),0.25f,0.3f);
            Build.Box("ChairSeat",t,new Vector3(0f,0.43f,0f),new Vector3(0.5f,0.07f,0.48f),chair);
            Build.Box("ChairBack",t,new Vector3(0f,0.79f,-0.22f),new Vector3(0.5f,0.65f,0.06f),chair);
            for(int x=-1;x<=1;x+=2) for(int z=-1;z<=1;z+=2)
                Limb("ChairLeg",t,new Vector3(x*0.21f,0.03f,z*0.18f),new Vector3(x*0.21f,0.43f,z*0.18f),0.025f,chair);
            var avatar=man.AddComponent<CharacterAvatar>();avatar.Build();
            head=avatar.Head;headRest=head.localRotation;
            Vector3 left=t.InverseTransformPoint(avatar.Bone("wrist.L").position);
            Vector3 right=t.InverseTransformPoint(avatar.Bone("wrist.R").position);
            Ring("Handcuff",avatar.Bone("wrist.L"),Vector3.zero,.036f,.006f,steel,Quaternion.identity);
            Ring("Handcuff",avatar.Bone("wrist.R"),Vector3.zero,.036f,.006f,steel,Quaternion.identity);
            for(int i=0;i<7;i++) Ring("CuffChainLink",t,Vector3.Lerp(left,right,(i+1f)/8f)-Vector3.up*Mathf.Sin((i+1f)/8f*Mathf.PI)*.025f,.015f,.0035f,steel,Quaternion.Euler(i%2*90f,0f,0f));
'''+s[end:]
s=s.replace('reaction.Setup(head,torso.transform)','reaction.Setup(avatar)')
s=s.replace('talk.ExtraActivate = r => dialogue.Open();','talk.ExtraActivate = r => dialogue.BeginConversation();')
s=s.replace('if (!CanAct) return;', 'if (!CanAct) { InterviewDialogue.Instance.Speak("case_closed"); return; }')
s=s.replace('Say("CONTROL: Check welfare first. Then invite an account without suggesting the answer.");','InterviewDialogue.Instance.Speak("welfare_first");')
s=s.replace('Say("CONTROL: Record the detainee\'s account before presenting evidence.");','InterviewDialogue.Instance.Speak("account_first");')
s=s.replace('Say("CONTROL: Recover the ledger, boathouse photograph and hidden will. Compare the account with independent evidence.");','InterviewDialogue.Instance.Speak("evidence_missing");')
p.write_text(s)
