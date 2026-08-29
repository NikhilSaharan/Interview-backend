# Nijex AI — Technical Interview Coach & Real-Time Copilot Backend (.NET 10)

This is the backend Web API for Nijex AI. It connects to Google Gemini Vision AI to analyze technical interview questions, coding screenshots, and system architecture questions, streaming real-time solutions via Server-Sent Events (SSE).

---

## 🚀 Tech Stack
- **Framework**: ASP.NET Core Web API (.NET 10)
- **AI Integration**: Google Gemini Vision (`gemini-3.1-flash-lite`)
- **Streaming Protocol**: Server-Sent Events (SSE)
- **Architecture**: Enterprise Vertical Slice with FluentValidation, Mapster, and Serilog

---

## ⚙️ Configuration (`Infra/Configuration/`)

Configure your secrets in `Infra/Configuration/appsettings.Development.json` or via environment variables:

```json
{
  "admin": {
    "master_pin": "3666",
    "salt_key": "NIJEX_STEALTH_CORE_SECURE_SALT_991823_v1"
  },
  "gemini": {
    "api_key": "AIzaSy...",
    "GEMINI_MODEL": "gemini-3.1-flash-lite"
  },
  "client": {
    "backend_url": "https://interview-backend-lr88.onrender.com/admin/devices",
    "frontend_url": "https://interview-frontend-swart.vercel.app/popup.html"
  }
}
```

---

## 📡 API Endpoints

### Nijex AI Chat (`/nijex/chat`)
- `POST /nijex/chat/analyze-stream` — Multimodal vision analysis streaming solution.
- `POST /nijex/chat/followup-stream` — Multi-turn conversational interview follow-ups.
- `GET /nijex/chat/sessions` — Retrieve active interview sessions.
- `GET /nijex/chat/sessions/{session_id}` — Session details.
- `DELETE /nijex/chat/sessions/{session_id}` — Delete session.

### Admin Device Manager (`/admin/devices`)
- `POST /admin/devices/register` — Register or heartbeat client device.
- `GET /admin/devices/check?deviceId={id}` — Verify machine authorization status.
- `GET /admin/devices/list?pin={pin}` — List connected candidate laptops (Admin only).
- `POST /admin/devices/toggle-access` — Remotely block or unblock machine access.
