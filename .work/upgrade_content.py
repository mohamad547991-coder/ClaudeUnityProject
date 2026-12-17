from pathlib import Path
import json
p=Path('Assets/Scripts/SceneBootstrap.cs');s=p.read_text()
a=s.index('            // field radio (flavour)');b=s.index('\n\n',s.index('radioInt.ExtraActivate',a))
s=s[:a]+s[b:]
a=s.index('            GameObject musicBox =');b=s.index('            Material tBrass',a)
s=s[:a]+'''            GameObject seal=NewGO("EvidenceSeal_02");
            seal.transform.SetPositionAndRotation(new Vector3(1.35f,.485f,-1.45f),Quaternion.Euler(90f,0f,0f));
            Build.Box("PropertySeal",seal.transform,Vector3.zero,new Vector3(.22f,.16f,.009f),Build.Mat("SealPaper",new Color(.85f,.79f,.62f)));
            Canvas sealCanvas=UIFactory.WorldCanvas(seal.transform,new Vector3(0f,0f,-.007f),.20f,.145f,10,"SealLabel");
            UIFactory.Text(sealCanvas,"PROPERTY SEAL\\n02\\nMERIDIAN GALLERY",72,new Color(.08f,.13f,.14f),new Vector2(.04f,.05f),new Vector2(.96f,.95f),TextAnchor.MiddleCenter,true);
            var sealGrab=seal.AddComponent<Grabbable>();sealGrab.DisplayName="Property seal 02";
            sealGrab.EvId="musicbox"; // Retained save identifier from earlier releases.
            sealGrab.EvTrigger=EvidenceTrigger.OnGrab;sealGrab.Rb.mass=.05f;
            sealGrab.GrabText="PROPERTY SEAL: number 2. The final digit of the safe code.";
            sealGrab.RegisterRenderers(seal.GetComponentsInChildren<Renderer>());

'''+s[b:]
s=s.replace('side table + music box','side table + property seal')
s=s.replace('listen to the dance','read the property seal').replace('the desk, the dance','the desk, the property seal')
s=s.replace('"The Music Box"','"Property Seal 02"').replace('It plays for two dancers. Two.','A property seal from the gallery, stamped 02. Two.')
p.write_text(s)
p=Path('Assets/Scripts/MysteryProps.cs');s=p.read_text().replace('the violet ink, the dance','the violet ink, the property seal');p.write_text(s)
p=Path('Assets/Scripts/Accusation.cs');s=p.read_text().replace('Voss\'s business partner','Gallery accounts clerk');p.write_text(s)
for fn in ['Assets/Editor/VisualAudit.cs','Assets/Editor/SmokeTest.cs']:
 p=Path(fn);p.write_text(p.read_text().replace('08_music_box','08_property_seal'))
p=Path('Assets/Scripts/AudioRuntime.cs');s=p.read_text();s='\n'.join(l for l in s.splitlines() if 'Register("MusicBox"' not in l);p.write_text(s+'\n')
p=Path('Assets/Resources/Dialogue/lines.json');data=json.loads(p.read_text(encoding='utf-8-sig'))
new={
 'greeting':'Yes, I can hear you. I am Elias Corvin. What would you like to ask me?',
 'feelings':'I am nervous. I want to understand what is happening, and how long I will be here.',
 'feelings_distressed':'I am frightened and finding it hard to concentrate. Please let me catch my breath.',
 'water':'Yes, a little water would help. Thank you for asking.',
 'break':'Thank you. A short pause would help me collect my thoughts.',
 'voss':'I worked for Voss at the gallery. I handled the accounts and saw him most working days.',
 'detention':'You brought me here about the missing gallery owner and the receipts. I want to give my account.',
 'welfare_first':'Before we start, can you check these cuffs? Then I can tell you what I remember.',
 'account_first':'Let me give my account first. Then we can go through what you have found.',
 'evidence_missing':'What evidence are you referring to? Please bring the ledger, the photograph, and the will.',
 'case_closed':'You have already recorded the outcome of this case. I can still answer questions about myself.',
 'distress_again':'Please stop. I cannot think clearly when I am frightened. Let me breathe.',
}
data['lines'] += [{'id':k,'text':v} for k,v in new.items() if k not in {r['id'] for r in data['lines']}]
p.write_text(json.dumps(data,indent=2)+'\n')
p=Path('Tools/Bake-Dialogue.py');s=p.read_text().replace('1.09 if line["id"]=="distress" else 1.0','1.26 if line["id"].startswith("distress") else 1.12');p.write_text(s)
p=Path('Assets/Editor/QuestSetup.cs');s=p.read_text().replace('bundleVersion = "2.1.0"','bundleVersion = "3.0.0"').replace('bundleVersionCode = 3','bundleVersionCode = 4');p.write_text(s)
