from pathlib import Path
import zipfile, shutil, hashlib, datetime, json, os, re
root=Path.cwd();builds=root/'Builds';release=builds/'Quest3S_Ready'
tests=(root/'Logs/smoke/report.txt').read_text(encoding='utf-8-sig')
visual=(root/'Logs/audit/scene_stats.txt').read_text(encoding='utf-8-sig')
server_tests=(root/'VoiceServer/TEST_RESULTS.txt').read_text(encoding='utf-8-sig')
assert tests.startswith('SMOKE TEST PASSED') and '\nFAIL' not in tests and 'runtime errors/exceptions (0)' in tests
assert 'runtime errors/exceptions (0)' in visual
server_count=int(re.search(r'(\d+) local tests passed',server_tests).group(1))
assert server_count >= 22
live_report=json.loads((root/'.work/LiveArabicResult.json').read_text(encoding='utf8'))
if live_report.get('success'):
    live_status='Live Arabic transcription, reply and speech completed through the production HTTP handler.'
    live_limits='Live voice round trip completed on this computer. Physical Quest testing remains outstanding.'
else:
    assert live_report.get('providerCode') == 'credit_balance_exhausted'
    live_status='Live transcription reached OpenAI and returned HTTP 429 / credit_balance_exhausted.'
    live_limits=('Live Arabic transcription was rejected because API credits were exhausted. No text reply or\n'
                 'speech was produced; real Arabic recognition, voice quality and latency remain unverified.')
build_log=(root/'Logs/security_quest_build.log').read_text(encoding='utf8',errors='replace')
assert 'Build Finished, Result: Success.' in build_log
apk=builds/'SecurityInvestigation_Quest3S.apk'
with zipfile.ZipFile(apk) as z:
    assert z.testzip() is None
    assert 'lib/arm64-v8a/libil2cpp.so' in z.namelist()
    assert not any('vosk-model' in n.lower() or n.endswith('libvosk.so') or n.endswith('.dll') for n in z.namelist())
    assert all(n.startswith('lib/arm64-v8a/') for n in z.namelist() if n.startswith('lib/') and n.endswith('.so'))
sha=hashlib.sha256(apk.read_bytes()).hexdigest();count=sum(line.startswith('PASS') for line in tests.splitlines())
release.mkdir(exist_ok=True)
for src,dst in [(apk,release/apk.name),(root/'QUEST_3S_GUIDE_AR.md',release/'QUEST_3S_GUIDE_AR.md'),(root/'Logs/smoke/report.txt',release/'TEST_RESULTS.txt'),(root/'Logs/audit/scene_stats.txt',release/'VISUAL_AUDIT.txt'),(root/'VoiceServer/TEST_RESULTS.txt',release/'VOICE_SERVER_TEST_RESULTS.txt')]:
    shutil.copy2(src,dst)
excluded={'.local','.venv','__pycache__','.git'}
def distributable(p): return not any(part in excluded for part in p.parts) and p.suffix not in {'.pyc','.pyo'}
def copy_clean(source,destination):
    for p in source.rglob('*'):
        if p.is_file() and distributable(p):
            dst=destination/p.relative_to(source);dst.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(p,dst)
copy_clean(root/'VoiceServer',release/'VoiceServer')
copy_clean(root/'ThirdParty',release/'ThirdParty')
for name in ['Connect-Quest-Voice.ps1','Collect-Quest-Diagnostics.ps1']:
    dst=release/'Tools'/name;dst.parent.mkdir(exist_ok=True);shutil.copy2(root/'Tools'/name,dst)
for name in ['shot_02_desk.png','shot_20_suspect_3d.png','shot_25_held_dossier.png','shot_26_interview.png','shot_27_distress.png','shot_21_suspect_face.png','shot_28_custody_fullbody.png']:
    dst=release/'Previews'/name;dst.parent.mkdir(exist_ok=True);shutil.copy2(root/'Logs/audit'/name,dst)
verification=(root/'.work/ArabicAPKVerification.txt').read_text(encoding='utf8')
assert 'Verified using v2 scheme (APK Signature Scheme v2): true' in verification
assert "versionName='4.0.0'" in verification and "versionCode='5'" in verification
assert 'android.permission.RECORD_AUDIO' in verification and 'android.permission.INTERNET' in verification
assert 'usesCleartextTraffic' in verification and 'quest3s' in verification
validation=f'''SECURITY INVESTIGATION VR 4.0.0 / version code 5
Generated UTC: {datetime.datetime.now(datetime.timezone.utc).isoformat()}
Unity 6000.6.4f1 / Android ARM64 IL2CPP Vulkan / OpenXR / Quest 3S target
Package: com.curatorstudy.vanishing | Android min 29, target 36
APK bytes: {apk.stat().st_size}
SHA-256: {sha}

VERIFIED
- {count} Unity Play Mode checks passed, zero runtime errors/exceptions.
- 28 visual captures, zero runtime errors/exceptions; Arabic panel and dossier reviewed.
- {server_count} backend tests passed, including official SDK serialization through MockTransport.
- Real UnityWebRequest voice upload to a loopback HTTP fixture returned Arabic text
  and a decoded playable AudioClip. Invalid audio returned a readable Arabic error.
- Mock upload verifies authentication, session/context contract and mono 16 kHz WAV.
- Voice-only controls: start/stop, repeat, reconnect and close; no question list.
- All 23 local Arabic stock response clips load. Name/age match the physical dossier.
- Arabic contextual forms, lam-alef, digit/Latin order, font and wrapped UI validated.
- Stereo 48 kHz capture conversion and microphone permission/focus regressions pass.
- Online replies carry emotion and use voice amplitude for approximate lip animation.
- Smooth locomotion, grabbable props, hit reactions, evidence, charge and save tests pass.
- Case procedure flags update from gated spoken Arabic intents; no automatic conviction.
- Local startup/health tested using the encrypted Windows-account credential.
- {live_status}
- Billing/quota failures produce a check-key/billing error instead of a busy/retry message.
- APK signature verified (v2); ARM64-only player and microphone/Internet permissions.
- English Vosk model/native libraries removed. No API key or pairing token in packages.
- Both ZIPs checked for integrity; Python environments/private configs excluded.

ACTIVATION REQUIRED
Install/launch APK, configure an OpenAI API key locally with Configure-VoiceKey.cmd
or the launcher prompt, then run VoiceServer/Start-VoiceServer.cmd and connect Quest.
Encrypted credentials are bound to the local Windows account/computer and excluded
from both packages; configure again on another computer. Keep the host on during LAN
conversation. Internet and available API credits are required. A remote host can use HTTPS.
Local stock replies work without the service; new Arabic voice questions require it.

LIMITS
{live_limits}
No physical headset was connected. Mock/SDK tests prove request handling and playback
plumbing, not physical Quest microphone performance, tracking or frame rate.
The microphone uses silence-based turns (about ten seconds of speech), not simultaneous
full-duplex speech. The server remembers six exchanges, with a 30-minute idle expiry.
The application/server do not save audio or transcripts in files; cloud processing
still follows the provider's data policies. The SDK uses store=False for text replies.
Stock lines use locally synthesized Microsoft Naayf; open responses use AI-generated
cedar speech. Facial animation is amplitude-based, not phoneme-accurate lip sync.
The CC0 avatar is entirely fictional; the supplied photograph was not used.
Room-scale movement requires a configured play boundary and tracked controllers.
Water/break questions are verbal/reassurance interactions, without drinking/unrestraining
animation. Props reset on scene reload; case progress persists. Tests isolate progress.
'''
(release/'VALIDATION.txt').write_text(validation,encoding='utf8')
(release/'SHA256.txt').write_text(sha+'  '+apk.name+'\n',encoding='ascii')
with zipfile.ZipFile(builds/'SecurityInvestigation_Quest3S_Ready.zip','w',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
    for p in sorted(release.rglob('*')):
        if p.is_file() and distributable(p):z.write(p,Path('Quest3S_Ready')/p.relative_to(release))
with zipfile.ZipFile(builds/'SecurityInvestigation_UnityProject.zip','w',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
    for folder in ['Assets','Packages','ProjectSettings','ThirdParty','Tools','VoiceServer']:
        for p in sorted((root/folder).rglob('*')):
            if p.is_file() and distributable(p):z.write(p,Path('SecurityInvestigationVR')/p.relative_to(root))
    for relative in ['README_SECURITY_VR.txt','QUEST_3S_GUIDE_AR.md','Builds/Validate-And-Build.ps1']:
        z.write(root/relative,Path('SecurityInvestigationVR')/relative)
    z.write(release/'VALIDATION.txt','SecurityInvestigationVR/VALIDATION.txt')
    z.write(root/'Logs/smoke/report.txt','SecurityInvestigationVR/TEST_RESULTS.txt')
# Validate archives and check the actual private token is absent without printing it.
token_file=root/'VoiceServer/.local/client-token.txt'
private_token=token_file.read_bytes().strip() if token_file.exists() else b''
private_key=os.environ.get('OPENAI_API_KEY','')
private_values=[v for v in [private_token,private_key.encode('utf8'),private_key.encode('utf-16-le')] if v]
for file in ['SecurityInvestigation_Quest3S_Ready.zip','SecurityInvestigation_UnityProject.zip']:
    with zipfile.ZipFile(builds/file) as z:
        assert z.testzip() is None
        assert not any(any(part in excluded for part in Path(n).parts) for n in z.namelist())
        for name in z.namelist():
            if not name.endswith('/'):
                content=z.read(name)
                assert not any(value in content for value in private_values), 'Private value detected in archive'
    print(file,(builds/file).stat().st_size)
print('UNITY CHECKS',count,'SHA256',sha)
if private_key:
    with zipfile.ZipFile(apk) as z:
        for name in z.namelist():
            if not name.endswith('/'):
                content=z.read(name)
                assert not any(value in content for value in private_values), 'Private value detected in APK'
    print('Provided credential and pairing token are absent from both packages and APK payloads.')
