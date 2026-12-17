from pathlib import Path
p=Path('README_SECURITY_VR.txt')
s=p.read_text(encoding='utf-8')
s=s.replace('Quest setup and APK build: Assets/Editor/QuestSetup.cs.','''Quest setup and APK build: Assets/Editor/QuestSetup.cs.
Version 2.1 additions:
- RoomLocomotion.cs: head-relative left-stick walking, furniture collision and sliding.
- InterviewProps.cs: grabbable custody file, cup, recorder and sample block.
- InterviewDialogue.cs: supported English questions, captions and baked synthetic replies.
- OfflineInterviewVoice.cs: local Vosk transcription with a microphone permission request.
- DetaineeReaction.cs: hand/object contact, non-graphic recoil, tears and synthetic sob effect.
- Force is recorded as a V4 violation; it never unlocks evidence or a confession.

Quest: Y starts/stops voice capture; wait for LISTENING. The first use extracts the bundled English model.
Audio is processed on the device and is not saved. Supported scenario questions are listed in the Arabic guide.
Press the detainee with the ray to access the question buttons. Dialogue is scripted, not a general chatbot.
The character remains a procedural, stylized model; mouth movement is approximate rather than phoneme lip sync.
Only tracked controllers are implemented; bare-hand optical tracking is not implemented.
Model extraction adds roughly 68 MB to app data; voice decoding also uses additional working memory.
All speech models, native libraries and generated dialogue clips needed by the APK are included in Assets.

ThirdParty/NOTICES.txt records the sources and licenses. Reply voices are synthetic.
Tools/README.txt documents optional audio regeneration; rebuilding the application does not require it.''')
s=s.replace('WASD: move;', 'V: microphone; WASD: move;')
p.write_text(s,encoding='utf-8')
Path('Tools/README.txt').write_text('''Optional asset-generation utilities (not required to build the APK)

All runtime voice assets are already checked into Assets. Unity restores the Packages dependencies normally.
Voice input uses Vosk; dialogue replies are pre-generated locally with Piper, so no API key is needed.

To regenerate the voice assets on Windows with Python 3.11:
1. python Tools/Fetch-VoiceAssets.py
2. python -m pip install --target .work/VoiceSetup/python piper-tts==1.3.0
3. python Tools/Prepare-VoiceAssets.py
4. python Tools/Bake-Dialogue.py

Run these commands from the project root. Do not use Unity's Temp folder for the download cache;
Unity may clean that folder on startup. .work is a disposable generation cache excluded from delivery.
Fetch-VoiceAssets.py pins Android Vosk 0.3.75, Windows Vosk 0.3.45, the English small 0.15 model,
and the Piper en_US-libritts_r-medium voice. See ThirdParty for source URLs, attribution and licensing.
The baked reply text is in Assets/Resources/Dialogue/lines.json.
The six independent Windows-voice test WAV fixtures are editor-only files under Assets/Editor/VoiceFixtures.
''',encoding='utf-8')
print('Source handoff notes updated')
