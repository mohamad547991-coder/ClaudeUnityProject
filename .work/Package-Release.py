from pathlib import Path
import zipfile, shutil, hashlib, datetime, json
root=Path.cwd();builds=root/'Builds';release=builds/'Quest3S_Ready'
tests=(root/'Logs/smoke/report.txt').read_text()
assert 'runtime errors/exceptions (0)' in (root/'Logs/audit/scene_stats.txt').read_text()
assert tests.startswith('SMOKE TEST PASSED') and '\nFAIL' not in tests
assert 'runtime errors/exceptions (0)' in tests
build_log=(root/'Logs/security_quest_build.log').read_text(encoding='utf8',errors='replace')
assert 'Build Finished, Result: Success.' in build_log
apk=builds/'SecurityInvestigation_Quest3S.apk'
with zipfile.ZipFile(apk) as z:
 assert z.testzip() is None
 assert 'lib/arm64-v8a/libvosk.so' in z.namelist()
 assert 'assets/vosk-model-small-en-us-0.15.zip' in z.namelist()
 assert 'lib/arm64-v8a/libil2cpp.so' in z.namelist()
 assert not any(n.endswith('.dll') for n in z.namelist())
 assert all(n.startswith('lib/arm64-v8a/') for n in z.namelist() if n.startswith('lib/') and n.endswith('.so'))
sha=hashlib.sha256(apk.read_bytes()).hexdigest();count=sum(line.startswith('PASS') for line in tests.splitlines())
release.mkdir(exist_ok=True)
shutil.copy2(apk,release/apk.name)
shutil.copy2(root/'QUEST_3S_GUIDE_AR.md',release/'QUEST_3S_GUIDE_AR.md')
shutil.copy2(root/'Logs/smoke/report.txt',release/'TEST_RESULTS.txt')
shutil.copy2(root/'Logs/audit/scene_stats.txt',release/'VISUAL_AUDIT.txt')
shutil.copytree(root/'ThirdParty',release/'ThirdParty',dirs_exist_ok=True)
for name in ['shot_02_desk.png','shot_20_suspect_3d.png','shot_25_held_dossier.png','shot_26_interview.png','shot_27_distress.png','shot_21_suspect_face.png','shot_28_custody_fullbody.png']:
 dst=release/'Previews'/name;dst.parent.mkdir(exist_ok=True);shutil.copy2(root/'Logs/audit'/name,dst)
validation=f'''SECURITY INVESTIGATION VR 3.0.0 / version code 4
Generated UTC: {datetime.datetime.now(datetime.timezone.utc).isoformat()}
Unity 6000.6.4f1 / Android ARM64 IL2CPP Vulkan / OpenXR / Quest 3S target
Package: com.curatorstudy.vanishing | Android min 29, target 36
APK bytes: {apk.stat().st_size}
SHA-256: {sha}

VERIFIED
- {count} Play Mode checks passed, zero runtime errors/exceptions.
- 28 visual captures, zero runtime errors/exceptions; preview images reviewed.
- Smooth locomotion stops at the desk and reaches its north side through the aisle.
- Grabbable dossier follows the wrist and releases to a dynamic rigidbody.
- Name/age responses agree with the dossier; English audio clips load.
- Fifteen dialogue controls are reachable by a physical ray.
- Hand sweep intersects the body, activates crying, and records one force violation.
- Tracked open-hand contact and held-prop tip contact pass regression tests.
- Gentle contact, repeated contact during cooldown, and chair colliders are excluded.
- Permission overlays preserve the pending request; capture cancels on focus loss.
- 48-kHz stereo audio converts to 16-kHz mono with correct duration and level.
- Personal questions still respond after the case outcome.
- Generic skinned CC0 adult: 34,808 triangles, 163 bones, eight mesh parts, facial targets.
- Music box replaced by property seal 02; the save identifier remains compatible.
- Eleven independent 16-kHz spoken fixtures decoded with the native Windows Vosk library:
  name, age, welfare, account, occupation, calming, feelings, water, break, greeting, repeat.
- Existing keypad/evidence/custody/charge/persistence/restart regressions pass.
- Android build succeeded. APK signature verification passed (v2, one signer).
- APK contains ARM64 libvosk.so, libil2cpp.so and the bundled English model.
- Android RECORD_AUDIO permission is present. Windows DLLs are excluded from the APK.
- Android Vosk native load segments are aligned to 16 KB; dependencies are Android system libraries.
- Both ZIP archives checked for integrity.

LIMITS
No physical Quest 3S hardware test was performed. Headset microphone permission,
accent/noise recognition, actual controller tracking, ergonomics, frame rate and latency
still need on-device verification. The PC speech tests validate recorded fixtures, not
live audio from the headset. Android native library was packaged and structurally checked,
not executed on hardware here. Voice input supports scripted English investigation questions,
not unrestricted conversation. Replies and breath effects are synthetic. The fictional avatar uses CC0 MakeHuman assets;
no user photograph was used. Facial/mouth animation is approximate, not phoneme lip sync.
This is a game model, not a photorealistic reconstruction. Water/break questions are verbal
responses; drinking and unrestraining are not animated. Scene preview captures omit the
head-following objective and subtitle overlay for visibility. Tracked controllers are required.
Physical walking uses the headset's room-scale tracking and its configured play boundary.
Moved props reset to their starting layout when reloading a scene. Case progress persists.
The tests isolate progress under Curator_Test_ and do not clear real case progress.
'''
(release/'VALIDATION.txt').write_text(validation,encoding='utf8')
(release/'SHA256.txt').write_text(sha+'  '+apk.name+'\n',encoding='ascii')
with zipfile.ZipFile(builds/'SecurityInvestigation_Quest3S_Ready.zip','w',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
 for p in sorted(release.rglob('*')):
  if p.is_file():z.write(p,Path('Quest3S_Ready')/p.relative_to(release))
with zipfile.ZipFile(builds/'SecurityInvestigation_UnityProject.zip','w',zipfile.ZIP_DEFLATED,compresslevel=6) as z:
 for folder in ['Assets','Packages','ProjectSettings','ThirdParty','Tools']:
  for p in sorted((root/folder).rglob('*')):
   if p.is_file() and '__pycache__' not in p.parts and p.suffix!='.pyc':z.write(p,Path('SecurityInvestigationVR')/p.relative_to(root))
 for relative in ['README_SECURITY_VR.txt','QUEST_3S_GUIDE_AR.md','Builds/Validate-And-Build.ps1']:
  z.write(root/relative,Path('SecurityInvestigationVR')/relative)
 z.write(release/'VALIDATION.txt','SecurityInvestigationVR/VALIDATION.txt')
for file in ['SecurityInvestigation_Quest3S_Ready.zip','SecurityInvestigation_UnityProject.zip']:
 with zipfile.ZipFile(builds/file) as z:assert z.testzip() is None
 print(file,(builds/file).stat().st_size)
print('CHECKS',count,'SHA256',sha)
