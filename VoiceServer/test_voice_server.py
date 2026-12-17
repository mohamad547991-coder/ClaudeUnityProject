"""Protocol, privacy and state tests. Fake providers only; no API key/network service needed."""
import base64
import contextlib
import http.client
import io
import json
import os
from pathlib import Path
import struct
import tempfile
import threading
import time
from types import SimpleNamespace
import unittest
from unittest.mock import patch
import wave

from voice_server import CHARACTER, MAX_BODY, OpenAIProvider, RequestError, VoiceApplication, VoiceHTTPServer, effective_context, load_token, parse_context, validate_wav


def wav_data(frames=8000, rate=16000, channels=1, width=2):
    target = io.BytesIO()
    with wave.open(target, "wb") as sink:
        sink.setnchannels(channels)
        sink.setsampwidth(width)
        sink.setframerate(rate)
        sink.writeframes(b"\0" * frames * channels * width)
    return target.getvalue()


class FakeProvider:
    def __init__(self):
        self.histories = []
        self.contexts = []
        self.speeches = []
        self.failure = None
        self.wait = None

    def transcribe(self, audio):
        validate_wav(audio)
        if self.wait:
            self.wait.wait(3)
        if self.failure:
            raise self.failure
        return "ما اسمك وكم عمرك؟"

    def respond(self, transcript, history, context):
        self.histories.append(history)
        self.contexts.append(context)
        return "اسمي أمجد يوسف. لن أتحدث عن الاتهامات قبل حضور المحامي.", "anxious"

    def speak(self, text, emotion):
        self.speeches.append((text, emotion))
        if self.failure:
            raise self.failure
        return wav_data()


def voice_body(session="session_123", **context):
    return {"sessionId": session, "audioWavBase64": base64.b64encode(wav_data()).decode(), "context": context}


class CharacterTests(unittest.TestCase):
    def test_developed_amjad_persona_preserves_legal_boundaries(self):
        self.assertIn("Amjad Yusuf", CHARACTER)
        self.assertIn("أمجد يوسف", CHARACTER)
        self.assertIn("Never confess", CHARACTER)
        self.assertIn("want a lawyer", CHARACTER)
        self.assertNotIn("Elias Corvin", CHARACTER)


class HTTPTests(unittest.TestCase):
    def setUp(self):
        self.provider = FakeProvider()
        self.application = VoiceApplication("test-token-never-a-service-key", self.provider, min_interval=0)
        self.server = VoiceHTTPServer(("127.0.0.1", 0), self.application)
        self.thread = threading.Thread(target=self.server.serve_forever, daemon=True)
        self.thread.start()

    def tearDown(self):
        self.server.shutdown()
        self.server.server_close()
        self.thread.join(timeout=2)

    def request(self, path="/v1/voice", body=None, token=True, method="POST", raw=None, extra_headers=None):
        connection = http.client.HTTPConnection("127.0.0.1", self.server.server_port, timeout=5)
        data = raw if raw is not None else json.dumps(body if body is not None else voice_body(), ensure_ascii=False).encode()
        headers = {"Content-Type": "application/json"}
        if token:
            headers["Authorization"] = "Bearer test-token-never-a-service-key"
        if extra_headers:
            headers.update(extra_headers)
        connection.request(method, path, body=None if method == "GET" else data, headers=headers)
        response = connection.getresponse()
        payload = response.read()
        result = json.loads(payload)
        connection.close()
        return response.status, result

    def test_health_exposes_only_configuration_and_protocol(self):
        status, result = self.request("/health", method="GET", token=False)
        self.assertEqual((status, result), (200, {"ready": True, "protocol": 1}))
        self.application.provider = None
        self.assertEqual(self.request("/health", method="GET")[1], {"ready": False, "protocol": 1})

    def test_voice_round_trip_arabic_and_audio(self):
        status, result = self.request(body=voice_body(stress=.82, isCrying=True))
        self.assertEqual(status, 200)
        self.assertEqual(set(result), {"transcript", "reply", "emotion", "audioWavBase64"})
        self.assertIn("أمجد", result["reply"])
        validate_wav(base64.b64decode(result["audioWavBase64"]))
        self.assertTrue(self.provider.contexts[0]["isCrying"])
        self.assertEqual(self.provider.contexts[0]["stress"], .82)

    def test_auth_required_for_all_mutating_routes(self):
        for path in ("/v1/voice", "/v1/speech", "/v1/reset"):
            with self.subTest(path=path):
                self.assertEqual(self.request(path, token=False), (401, {"error": "unauthorized"}))
                self.assertEqual(self.request(path, extra_headers={"Authorization": "Bearer wrong"})[0], 401)
        self.assertEqual(self.provider.speeches, [])

    def test_speech_does_not_add_history(self):
        status, result = self.request("/v1/speech", {"text": "أهلًا، أستطيع سماعك.", "emotion": "calm"})
        self.assertEqual(status, 200)
        self.assertEqual(set(result), {"audioWavBase64"})
        self.assertEqual(self.application.sessions, {})
        self.assertEqual(self.provider.speeches, [("أهلًا، أستطيع سماعك.", "calm")])

    def test_speech_validation(self):
        for body in ({"text": ""}, {"text": "a" * 1001}, {"text": "hi", "emotion": []}, {"text": "hi", "emotion": "fake"}):
            self.assertEqual(self.request("/v1/speech", body)[0], 400)

    def test_json_body_limits_all_routes(self):
        for path in ("/v1/voice", "/v1/speech", "/v1/reset"):
            self.assertEqual(self.request(path, raw=b" " * (MAX_BODY + 1))[0], 413)
            self.assertEqual(self.request(path, raw=b"{badjson")[0], 400)
            self.assertEqual(self.request(path, raw=b"[]")[0], 400)
        self.assertEqual(self.request(extra_headers={"Content-Type": "text/plain"})[0], 415)

    def test_missing_service_is_explicit(self):
        self.application.provider = None
        self.assertEqual(self.request()[0:2], (503, {"error": "service_not_configured"}))
        self.assertEqual(self.request("/v1/speech", {"text": "مرحبًا"})[0], 503)

    def test_invalid_audio_does_not_call_provider(self):
        for encoded in ("???", base64.b64encode(b"fake wav").decode(), base64.b64encode(wav_data(rate=48000)).decode()):
            body = voice_body()
            body["audioWavBase64"] = encoded
            self.assertEqual(self.request(body=body)[0], 400)
        self.assertEqual(self.provider.speeches, [])

    def test_context_rejects_nonfinite_stress_and_nonbooleans(self):
        for context in ({"stress": 1.5}, {"stress": "0.3"}, {"isCrying": "false"}, {"stress": True}, {"stress": float("nan")}):
            self.assertEqual(self.request(body=voice_body(**context))[0], 400)

    def test_state_and_bounded_history(self):
        for _ in range(8):
            self.assertEqual(self.request()[0], 200)
        self.assertEqual(len(self.application.sessions["session_123"].history), 12)
        self.assertEqual(len(self.provider.histories[0]), 0)
        self.assertEqual(len(self.provider.histories[1]), 2)
        self.assertEqual(len(self.provider.histories[-1]), 12)
        self.assertEqual(self.request("/v1/reset", {"sessionId": "session_123"}), (200, {"reset": True}))
        self.assertEqual(self.application.sessions, {})

    def test_upstream_errors_are_redacted_and_do_not_commit_turn(self):
        self.provider.failure = RuntimeError("SECRET_API_KEY raw recording personal transcript")
        self.assertEqual(self.request(), (502, {"error": "upstream_unavailable"}))
        self.assertEqual(self.application.sessions["session_123"].history, [])
        self.provider.failure = type("RateLimit", (Exception,), {"status_code": 429})("sensitive")
        self.assertEqual(self.request(), (429, {"error": "upstream_busy"}))

    def test_billing_errors_are_redacted_and_preserve_history_and_rate_limits(self):
        self.assertEqual(self.request()[0], 200)
        history = [dict(message) for message in self.application.sessions["session_123"].history]
        cases = [
            ("credit_balance_exhausted", 502, "service_billing_required"),
            ("insufficient_quota", 502, "service_billing_required"),
            ("organization_spend_limit_exceeded", 502, "service_billing_required"),
            ("project_spend_limit_exceeded", 502, "service_billing_required"),
            ("organization_usage_limit_exceeded", 502, "service_billing_required"),
            ("usage_limit_exceeded", 502, "service_billing_required"),
            ("rate_limit_exceeded", 429, "upstream_busy"),
            (None, 429, "upstream_busy"),
            (["credit_balance_exhausted"], 429, "upstream_busy"),
        ]
        output = io.StringIO()
        with contextlib.redirect_stdout(output), contextlib.redirect_stderr(output):
            for code, status, error in cases:
                with self.subTest(code=code):
                    self.provider.failure = type("RateLimitError", (Exception,), {"status_code": 429, "code": code})(
                        "PRIVATE_PROVIDER_RESPONSE raw recording personal transcript")
                    self.assertEqual(self.request(), (status, {"error": error}))
                    self.assertEqual(self.application.sessions["session_123"].history, history)
        self.assertEqual(output.getvalue(), "")
        self.assertEqual(len(self.provider.speeches), 1)

    def test_repeat_fast_turn_limited(self):
        self.application.min_interval = 5
        self.assertEqual(self.request()[0], 200)
        self.assertEqual(self.request(), (429, {"error": "turn_too_fast"}))

    def test_concurrent_same_session_rejected(self):
        session = self.application.acquire_session("session_123")
        try:
            self.assertEqual(self.request(), (429, {"error": "session_busy"}))
            self.assertEqual(self.request("/v1/reset", {"sessionId": "session_123"})[0], 429)
        finally:
            session.lock.release()

    def test_provider_concurrency_capacity(self):
        self.application.provider_slots.acquire()
        self.application.provider_slots.acquire()
        try:
            self.assertEqual(self.request(), (429, {"error": "service_busy"}))
            self.assertEqual(self.request("/v1/speech", {"text": "مرحبًا"})[0], 429)
        finally:
            self.application.provider_slots.release()
            self.application.provider_slots.release()

    def test_session_capacity_and_ttl(self):
        self.application.max_sessions = 1
        self.assertEqual(self.request()[0], 200)
        self.assertEqual(self.request(body=voice_body("another_session")), (429, {"error": "session_capacity"}))
        self.application.sessions["session_123"].last_seen = time.monotonic() - 2000
        self.assertEqual(self.request(body=voice_body("another_session"))[0], 200)


class ProtocolUnitTests(unittest.TestCase):
    def test_arabic_dialect_procedure_aliases_match_client(self):
        empty = parse_context({})
        for question in ("كيف حالك؟", "شلونك؟", "عامل إيه؟", "هل تتألم؟"):
            with self.subTest(question=question):
                self.assertTrue(effective_context(question, empty)["welfareChecked"])
        checked = parse_context({"welfareChecked": True})
        for question in ("شو صار؟", "ما الذي حصل؟", "احكي لي عن اللي صار"):
            with self.subTest(question=question):
                self.assertTrue(effective_context(question, checked)["accountRecorded"])
                self.assertFalse(effective_context(question, empty)["accountRecorded"])

    def test_physical_state_and_memory_reach_the_voice_provider(self):
        context = parse_context({"pushedDown": 2, "onFloor": True, "memory": "exchanges=3; trust=0.40"})
        self.assertEqual(context.get("pushedDown"), 2)
        self.assertTrue(context["onFloor"])
        self.assertEqual(context["memory"], "exchanges=3; trust=0.40")
        with self.assertRaises(RequestError):
            parse_context({"pushedDown": -1})
        with self.assertRaises(RequestError):
            parse_context({"memory": ""})

    def test_explicit_model_refusal_becomes_spoken_arabic_reply(self):
        response = SimpleNamespace(status="completed", output_text="", output=[SimpleNamespace(content=[SimpleNamespace(type="refusal", refusal="provider refusal")])])
        sdk = SimpleNamespace(responses=SimpleNamespace(create=lambda **_: response))
        provider = OpenAIProvider("unused", sdk)
        reply, emotion = provider.respond("request", [], parse_context({}))
        self.assertIn("لا أستطيع", reply)
        self.assertEqual(emotion, "neutral")

    def test_procedure_intents_are_gated_and_do_not_reopen_case(self):
        empty = parse_context({})
        self.assertTrue(effective_context("هَل أَنت بخير؟", empty)["welfareChecked"])
        self.assertFalse(effective_context("أين كنت؟", empty)["accountRecorded"])
        checked = parse_context({"welfareChecked": True})
        self.assertTrue(effective_context("وش صار؟", checked)["accountRecorded"])
        ready = parse_context({"welfareChecked": True, "accountRecorded": True, "evidenceReady": True})
        self.assertTrue(effective_context("انظر إلى هَذه الصُّورة", ready)["evidencePresented"])
        ready["evidenceReady"] = False
        self.assertFalse(effective_context("هذه الصورة", ready)["evidencePresented"])
        ended = parse_context({"caseEnded": True})
        self.assertEqual(effective_context("هل أنت بخير؟", ended), ended)
        self.assertEqual(empty, parse_context({}))

    def test_wav_contract_boundaries(self):
        for frames in (4000, 192000):
            validate_wav(wav_data(frames))
        for params in ({"frames": 3999}, {"frames": 192001}, {"rate": 8000}, {"channels": 2}, {"width": 1}):
            with self.assertRaises(RequestError):
                validate_wav(wav_data(**params))
        invalid = bytearray(wav_data())
        struct.pack_into("<I", invalid, 4, len(invalid) + 100)
        with self.assertRaises(RequestError):
            validate_wav(bytes(invalid))

    def test_tokens_are_random_persisted_and_not_api_keys(self):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / ".local" / "client-token.txt"
            first = load_token(path)
            self.assertEqual(first, load_token(path))
            self.assertGreaterEqual(len(first), 40)
            self.assertNotEqual(first, load_token(Path(folder) / "other" / "token.txt"))

    def test_official_sdk_call_shapes_and_privacy(self):
        calls = {}
        def transcribe(**kwargs):
            calls["stt"] = kwargs
            return SimpleNamespace(text="ما اسمك؟")
        def respond(**kwargs):
            calls["reply"] = kwargs
            return SimpleNamespace(status="completed", output_text=json.dumps({"reply": "أمجد يوسف.", "emotion": "neutral"}))
        def speak(**kwargs):
            calls["tts"] = kwargs
            return SimpleNamespace(read=lambda: wav_data())
        sdk = SimpleNamespace(audio=SimpleNamespace(transcriptions=SimpleNamespace(create=transcribe), speech=SimpleNamespace(create=speak)), responses=SimpleNamespace(create=respond))
        with patch.dict(os.environ, {}, clear=True):
            provider = OpenAIProvider("not-a-real-key", sdk)
        transcript = provider.transcribe(wav_data())
        reply, emotion = provider.respond(transcript, [], {"stress": .18})
        provider.speak(reply, emotion)
        self.assertEqual(calls["stt"]["model"], "gpt-transcribe")
        self.assertEqual(calls["stt"]["extra_body"]["languages"], ["ar"])
        self.assertNotIn("language", calls["stt"])
        self.assertFalse(calls["reply"]["store"])
        self.assertTrue(calls["reply"]["text"]["format"]["strict"])
        self.assertEqual(calls["tts"]["voice"], "cedar")
        self.assertEqual(calls["tts"]["response_format"], "wav")

    def test_installed_sdk_serializes_requests_without_network(self):
        try:
            import httpx
            from openai import OpenAI
        except ImportError:
            self.skipTest("Install requirements.txt to verify the SDK transport as well.")
        captured = []
        def handle(request):
            captured.append(request)
            if request.url.path == "/v1/audio/transcriptions":
                self.assertIn(b'name="languages[]"', request.content)
                self.assertIn(b"\r\n\r\nar\r\n", request.content)
                self.assertNotIn(b'name="language"', request.content)
                return httpx.Response(200, json={"text": "ما اسمك؟", "languages": [{"code": "ar"}]})
            if request.url.path == "/v1/responses":
                data = json.loads(request.content)
                self.assertFalse(data["store"])
                self.assertEqual(data["text"]["format"]["type"], "json_schema")
                return httpx.Response(200, json={"id": "resp_test", "object": "response", "created_at": 1,
                    "status": "completed", "model": "gpt-4.1-mini", "output": [{"id": "msg_test", "type": "message",
                    "role": "assistant", "status": "completed", "content": [{"type": "output_text", "annotations": [],
                    "text": json.dumps({"reply": "أمجد يوسف.", "emotion": "neutral"})}]}]})
            if request.url.path == "/v1/audio/speech":
                self.assertEqual(json.loads(request.content)["response_format"], "wav")
                return httpx.Response(200, headers={"Content-Type": "audio/wav"}, content=wav_data())
            self.fail("Unexpected SDK route")
        client = OpenAI(api_key="test-placeholder-no-live-key", max_retries=0, http_client=httpx.Client(transport=httpx.MockTransport(handle)))
        try:
            with patch.dict(os.environ, {}, clear=True):
                provider = OpenAIProvider("unused", client)
            transcript = provider.transcribe(wav_data())
            reply, emotion = provider.respond(transcript, [], parse_context({}))
            validate_wav(provider.speak(reply, emotion))
            self.assertEqual(len(captured), 3)
        finally:
            client.close()


if __name__ == "__main__":
    unittest.main(verbosity=2)
