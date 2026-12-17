SECURITY INVESTIGATION VR 4.9 — SOURCE PROJECT
Unity 6000.6.10f1 / Quest 3S / Android ARM64 / IL2CPP / Vulkan / OpenXR.

This source has been aligned with SecurityInvestigation_Quest3S_4.9.0_procedure.apk.
The playable scene includes the interview room and a police-station extension:
reception, investigation offices, briefing room, staff room, evidence storage,
holding room, observation and wayfinding. Interview recording, a portable
statement recorder, a written interview log, detainee memory, shoulder escort,
a wrist menu and physical knockdown/get-up behavior are connected at runtime.

The detainee is Amjad Yusuf (أمجد يوسف). Public accusations are presented as
unproven reports with no verdict. AI-generated dialogue is training role-play,
never real testimony. The Arabic dialogue covers welfare, procedure, recording,
water, breaks, legal counsel and refusals to discuss accusations or evidence.

Arabic voice questions -> online Arabic replies, six-turn conversation history,
emotion-aware AI-generated voice, four conversation controls, no question list.
Packaged Arabic clips support immediate reactions and connection-failure
announcements. New Arabic questions require the configured online service.

First install/launch the APK, then open VoiceServer/Start-VoiceServer.cmd with the
headset connected for setup. Enter OPENAI_API_KEY locally with masked input.
The key stays on the computer; only a server pairing token goes to the headset.
Keep the computer running and both devices on the same private network.
API billing and Internet access are required. Remote servers must use HTTPS.
See QUEST_3S_GUIDE_AR.md and VoiceServer/README_AR.md for exact setup.

Open Assets/Scenes/CuratorStudy.unity. The compatible CC0 UV base mesh uses the
supplied Amjad reference baked into the head UV texture and matching clothing. The full reference
remains in the physical dossier. Arabic UI joins letters and preserves Latin/numeric runs. Lip animation follows voice amplitude,
not exact phonemes. Props, locomotion, body reaction and case persistence remain.

Build: Curator Study > 3. Build Quest APK or Builds/Validate-And-Build.ps1.
Tests use isolated preferences and a loopback voice fixture, never a live API.
VoiceServer tests verify HTTP, persona rules and official SDK serialization with
mock providers. ThirdParty contains licenses and asset provenance. Arabic voices
are synthetic. Start-VoiceServer.cmd recreates Python dependencies on a new PC.
