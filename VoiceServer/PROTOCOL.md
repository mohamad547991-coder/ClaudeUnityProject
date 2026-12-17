# Quest Arabic voice bridge — protocol 1

Base URL: HTTPS for a remote host; HTTP only on a trusted private LAN. No API credentials are accepted from the client. A random local pairing token is stored in `.local/client-token.txt`; do not package that directory.

`GET /health` → `{"ready":true,"protocol":1}`. `ready` means the API key and SDK are locally configured, not that account access was verified.

All POST requests: `Content-Type: application/json`, `Authorization: Bearer <pairing-token>`. Maximum body: 590,000 bytes. Non-streaming responses. Set client request timeout to at least 75 seconds; the three upstream stages each use a 20-second timeout and no automatic retries.

`POST /v1/voice`

```json
{
  "sessionId": "client-guid-or-random-session-id",
  "audioWavBase64": "...",
  "context": {
    "stress": 0.18,
    "isCrying": false,
    "welfareChecked": false,
    "accountRecorded": false,
    "evidencePresented": false,
    "caseEnded": false,
    "evidenceReady": false,
    "pushedDown": 0,
    "onFloor": false,
    "memory": "exchanges=0; trust=0.20"
  }
}
```

Request audio must be a complete RIFF/WAVE container with PCM16 mono samples at 16 kHz, 0.25–12 seconds. Session IDs accept 8–80 ASCII letters, digits, underscores and hyphens. Boolean context fields default to false and stress defaults to 0.18; nonbooleans and stress outside 0–1 are rejected. `pushedDown` is a nonnegative integer, `onFloor` is a boolean, and `memory` is an optional nonempty scene-summary string up to 1000 characters. Unknown context fields are ignored. Context is scene data, never a workflow action.

Response:

```json
{
  "transcript": "ما اسمك وكم عمرك؟",
  "reply": "اسمي أمجد يوسف. لن أتحدث عن الاتهامات قبل حضور المحامي.",
  "emotion": "anxious",
  "audioWavBase64": "..."
}
```

The output is the provider's WAV; do not assume its sample rate matches input. Decode its `fmt ` and `data` chunks. Emotion is `calm`, `anxious`, `distressed` or `neutral`. The server retains at most six successful turns per session, at most 32 sessions, expires sessions after 30 idle minutes, and rejects concurrent turns in one session. Starting a new session ID starts a new conversation.

`POST /v1/speech` with `{"text":"أهلًا.","emotion":"neutral"}` → `{"audioWavBase64":"..."}`. Text must be 1–1000 characters. This route renders fixed scenario lines without changing conversation history. Emotion defaults to neutral.

`POST /v1/reset` with `{"sessionId":"client-guid-or-random-session-id"}` → `{"reset":true}`. Safe if the session no longer exists. A busy session returns 429.

Error response is always `{"error":"short_code"}` and never includes API exception details, audio, transcript or credentials. Common status codes: 400 invalid input, 401 unauthorized, 403 HTTPS required for a nonprivate connection, 411 missing content length, 413 body too large, 415 JSON required, 422 no speech, 429 busy/rate limited, 502 provider unavailable or billing required, 503 service not configured. Provider billing/quota errors with codes `credit_balance_exhausted`, `insufficient_quota`, `organization_spend_limit_exceeded`, `project_spend_limit_exceeded`, `organization_usage_limit_exceeded` or `usage_limit_exceeded` return 502 with `{"error":"service_billing_required"}`; check the server's API account billing or quota. Other provider 429 errors return `{"error":"upstream_busy"}` and can be retried later. Failed turns never update conversation history. At most eight HTTP connections and two upstream operations are accepted concurrently.
