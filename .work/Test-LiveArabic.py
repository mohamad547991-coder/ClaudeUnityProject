"""One live Arabic question through the production HTTP handler and official SDK.
Never print provider exceptions, keys or pairing tokens.
"""
from pathlib import Path
import base64, contextlib, http.client, io, json, os, re, secrets, sys, threading, time, wave

root = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(root / 'VoiceServer'))
from voice_server import OpenAIProvider, VoiceApplication, VoiceHTTPServer

report = {'success': False, 'test': 'live Arabic HTTP voice round trip', 'physicalQuestTest': False}

class DiagnosticProvider(OpenAIProvider):
    def _run(self, stage, method, *args):
        report['stage'] = stage
        try:
            return method(*args)
        except Exception as error:
            report['errorClass'] = type(error).__name__
            report['statusCode'] = getattr(error, 'status_code', None)
            code = getattr(error, 'code', None)
            report['providerCode'] = code if isinstance(code, str) and re.fullmatch(r'[A-Za-z0-9_-]{1,80}', code) else None
            raise
    def transcribe(self, audio):
        return self._run('transcription', super().transcribe, audio)
    def respond(self, transcript, history, context):
        return self._run('reply', super().respond, transcript, history, context)
    def speak(self, text, emotion):
        return self._run('speech', super().speak, text, emotion)

try:
    provider = DiagnosticProvider(os.environ['OPENAI_API_KEY'])
    app = VoiceApplication(secrets.token_hex(32), provider)
    server = VoiceHTTPServer(('127.0.0.1', 0), app)
    thread = threading.Thread(target=server.serve_forever, daemon=True)
    thread.start()
    try:
        question = (root / 'VoiceServer/.local/live-question.wav').read_bytes()
        body = {'sessionId': 'live_arabic_' + secrets.token_hex(8), 'context': {},
                'audioWavBase64': base64.b64encode(question).decode('ascii')}
        started = time.monotonic()
        connection = http.client.HTTPConnection('127.0.0.1', server.server_port, timeout=80)
        try:
            connection.request('POST', '/v1/voice', json.dumps(body),
                               {'Content-Type': 'application/json', 'Authorization': 'Bearer ' + app.token})
            response = connection.getresponse()
            payload = json.loads(response.read())
            report['httpStatus'] = response.status
            report['elapsedSeconds'] = round(time.monotonic() - started, 2)
            if response.status == 200:
                audio = base64.b64decode(payload['audioWavBase64'], validate=True)
                with wave.open(io.BytesIO(audio)) as wav:
                    report['replyAudioSeconds'] = round(wav.getnframes() / wav.getframerate(), 2)
                    report['replyAudioSampleRate'] = wav.getframerate()
                (root / 'VoiceServer/.local/live-reply.wav').write_bytes(audio)
                report.update(success=True, transcript=payload['transcript'], reply=payload['reply'], emotion=payload['emotion'])
            else:
                report['localError'] = payload.get('error')
        finally:
            connection.close()
    finally:
        server.shutdown()
        server.server_close()
        thread.join(timeout=2)
        provider.client.close()
except Exception as error:
    report.setdefault('errorClass', type(error).__name__)
finally:
    output = json.dumps(report, ensure_ascii=False, indent=2)
    (root / '.work/LiveArabicResult.json').write_text(output, encoding='utf-8')
    print(output)
sys.exit(0 if report['success'] else 1)
