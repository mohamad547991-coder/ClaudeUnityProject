from pathlib import Path
p=Path('QUEST_3S_GUIDE_AR.md')
s=p.read_text(encoding='utf-8')
s=s.replace('الشخصية ثلاثية الأبعاد ذات أسلوب مبسّط، والحوار نصّي باللغة الإنجليزية.','الشخصية ثلاثية الأبعاد ذات أسلوب مبسّط، مع صوت اصطناعي إنجليزي وحركة فم ونظرات وردود فعل وبكاء.\nالضرب الافتراضي يسجَّل كمخالفة في تقرير التدريب، ولا يفتح أدلة إضافية.')
s=s.replace('اضغط عصا اليد اليمنى لقائمة الجلسة، واليسرى لسجل الأدلة.\nالأزرار الزنادية للتفاعل والحمل، وA/X لتشغيل المصباح أثناء حمله.','''## الحركة والإمساك

- العصا اليسرى: المشي في اتجاه النظر، مع التصادم بالأثاث والانزلاق بمحاذاته.
- العصا اليمنى: الانتقال للأمام والالتفاف المتدرج؛ أثناء حمل شيء باليمين تديره.
- Grip الجانبي: التقاط غرض قريب أو إمساك الغرض المشار إليه. أبقه مضغوطًا للحمل.
- Trigger: اختيار الأزرار والتقاط الأغراض بالشعاع. أفلته ببطء لوضع الغرض، أو أثناء الحركة لرميه.
- الأغراض تتبع دوران اليد. يمكن المشي بالعصا اليسرى مع حمل أغراض في اليدين.
- A/X: المصباح. ضغط العصا اليسرى: سجل الأدلة. ضغط اليمنى: قائمة الجلسة.
- قائمة الجلسة تتضمن تعطيل المشي المستمر عند تفضيل الانتقال فقط.
- المشي الحقيقي يتبع حركة الرأس داخل مساحة اللعب المحددة في Quest. أبق حدود الأمان مفعلة.
- أغلق قبضتك بضغط Grip ثم حرّك اليد نحو جسم الشخصية لتفعيل تفاعل الضرب الافتراضي. اللمسات البطيئة لا تُحسب ضربة.
- ملف المتهم والكوب والمسجل والقطعة الخشبية موجودة على المكتب وقابلة للحمل والوضع.

## الحوار بالميكروفون

اضغط Y في اليد اليسرى، واسمح بالميكروفون عند أول استعمال. انتظر ظهور LISTENING،\nثم اسأل بالإنجليزية واضغط Y ثانية لإنهاء السؤال؛ يتوقف التسجيل تلقائيًا بعد ثماني ثوانٍ.\nأول تشغيل يجهز نموذج اللغة محليًا، وقد يستغرق عدة ثوانٍ. لا يُرفع الصوت إلى أي خدمة\nولا تُحفظ تسجيلاته. يتعرف النظام على أسئلة السيناريو التالية؛ ليس محادثة عامة مفتوحة:

- What is your name?
- How old are you?
- What is your job?
- Are you hurt?
- What happened?
- Explain this photograph.
- Calm down.

وجّه الشعاع إلى المتهم واضغط Trigger لفتح أزرار الأسئلة الاحتياطية. تتوفر أزرار\nالاسم والعمر والعمل والحالة والإفادة والأدلة والتهدئة، مع MIC / STOP.\nيقول إن اسمه Elias Corvin وعمره 42؛ ملف الطاولة يعرض المعلومات نفسها.\nعلى الكمبيوتر: WASD للحركة، زر الفأرة الأيمن للنظر، F/G للحمل، V للميكروفون، J للسجل وM للقائمة.''')
p.write_text(s,encoding='utf-8')
p=Path('Builds/Quest3S_Ready/README_QUEST3S_AR.txt');s=p.read_text(encoding='utf-8')
s=s.replace('التدريب غير عنيف، والنصوص مكتوبة وليست حوارًا صوتيًا مسجّلًا.','الحوار بصوت اصطناعي إنجليزي ومعه نصوص. رد فعل الضرب يتضمن ارتدادًا ودموعًا وحركات بكاء وتأثيرًا صوتيًا اصطناعيًا؛ تسجَّل الواقعة في التقرير.')
s=s.replace('- حرّك العصا أفقيًا للالتفاف المتدرج؛ أثناء حمل الأشياء تدير العصا الشيء.','- العصا اليسرى للمشي المستمر. العصا اليمنى للالتفاف؛ أثناء الحمل باليمين تدير الغرض.\n- Grip الجانبي للإمساك من قرب؛ حرّك يدك وأفلت الغرض بهدوء لوضعه.\n- Y لبدء السؤال بالميكروفون ثم Y ثانية لإنهائه. اسمح بالميكروفون عند أول استعمال.\n- انتظر LISTENING، ثم اسأل: What is your name? أو How old are you?\n- للتفاصيل وبقية الأسئلة، راجع QUEST_3S_GUIDE_AR.md المرفق.\n- لا يحتاج الحوار إلى الإنترنت. التعرف محدود بأسئلة التحقيق الإنجليزية، مع أزرار بديلة.\n- ملف المتهم على المكتب قابل للحمل والقراءة، مع كوب ومسجل وقطعة خشبية قابلة للوضع.\n- ضغط Grip وإجراء حركة سريعة نحو الجسم يفعّل رد فعل الضرب الافتراضي.\n- حافظ على حدود مساحة اللعب في Quest؛ يمكن تعطيل المشي المستمر من قائمة الجلسة.')
p.write_text(s,encoding='utf-8')
p=Path('Tools/Bake-Dialogue.py');s=p.read_text(encoding='utf-8-sig').replace('Temp/VoiceSetup','.work/VoiceSetup');p.write_text(s,encoding='utf-8')
p=Path('Tools/Fetch-VoiceAssets.py');s=p.read_text(encoding='utf-8-sig').replace('Temp/VoiceSetup','.work/VoiceSetup').replace('en_US-lessac-medium','en_US-libritts_r-medium').replace('/lessac/','/libritts_r/');p.write_text(s,encoding='utf-8')
p=Path('Tools/Prepare-VoiceAssets.py');s=p.read_text(encoding='utf-8-sig').replace('Temp/VoiceSetup','.work/VoiceSetup').replace('Piper-Lessac-Model-Card','Piper-LibriTTS-R-Model-Card');p.write_text(s,encoding='utf-8')
Path('ThirdParty/NOTICES.txt').write_text('''Offline speech recognition: Vosk API, Alpha Cephei, Apache License 2.0.
Android binary 0.3.75 (ARM64); Windows development binary 0.3.45 (x64).
https://github.com/alphacep/vosk-api
https://repo.maven.apache.org/maven2/com/alphacephei/vosk-android/0.3.75/
English model vosk-model-small-en-us-0.15, Apache 2.0.
https://alphacephei.com/vosk/models
See Vosk-Apache-2.0.txt; includes the upstream bundled notices.

English reply clips are synthetic speech generated locally with Piper 1.3.0.
Voice: en_US-libritts_r-medium, speaker index 0 (3922).
https://huggingface.co/rhasspy/piper-voices/tree/main/en/en_US/libritts_r/medium
Dataset: LibriTTS-R, CC BY 4.0. See accompanying model card.
Yuma Koizumi et al., LibriTTS-R: A Restored Multi-Speaker Text-to-Speech Corpus (2023).
https://www.openslr.org/141/
https://creativecommons.org/licenses/by/4.0/
The clips speak original fictional dialogue in Assets/Resources/Dialogue/lines.json.
No claim is made that the synthetic voice belongs to the fictional character or a real suspect.
Piper and its TTS model are build-time tools, not included in the Quest application.
The sob/breath effect and visual assets are procedurally generated by this project.

Six editor-only recognition fixtures were synthesized using the locally installed
Microsoft Zira Desktop voice; they are not included in the Android player.
''',encoding='utf-8')
print('Guides, reproducible tools and third-party notices updated.')
