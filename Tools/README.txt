أدوات الإصدار 4.0

Connect-Quest-Voice.ps1: يربط النظارة بخادم الصوت دون نقل مفتاح OpenAI.
يدعم -Port و-TokenFile و-Endpoint و-AdbPath و-Serial و-Usb.
المسار الافتراضي لرمز الربط VoiceServer/.local/client-token.txt.
الحوار المفتوح يحتاج الخادم والإنترنت؛ -Usb يبقي الاتصال عبر الكابل.

Collect-Quest-Diagnostics.ps1: يجمع سجل التطبيق العامل ومعلومات نسخته فقط.
Bake-ArabicDialogue.ps1: يولّد العبارات المحلية باستعمال Microsoft Naayf المثبت
على Windows. الأصوات النهائية مضمنة، فلا تحتاج إعادة توليدها للبناء.
Fetch-Character.py / Bake-Character.py / CharacterSources.json: مصادر الشخصية
الخيالية وأداة تجهيز نموذج MakeHuman. الأصول النهائية مضمنة في Resources.

ملاحظات: لا تحفظ مفتاح API في Assets أو مشروع Unity. مجلد .local خاص بالجهاز
ولا يُنقل. راجع ThirdParty لتراخيص الأصول وQUEST_3S_GUIDE_AR.md للتشغيل.
