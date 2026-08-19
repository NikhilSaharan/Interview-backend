# DSA Mentor & Technical Interview Coach - Backend (.NET 10)

This is the backend API for the AI-Powered DSA Mentor and Technical Interview Coach application. It connects to Google Gemini Vision API to analyze screen captures of DSA coding problems and stream real-time solutions with line-by-line breakdowns and complexity analysis.

---

## 🚀 Tech Stack
- **Framework**: ASP.NET Core Web API (.NET 10)
- **AI/LLM**: Google Gemini Vision (`gemini-2.0-flash-lite` / `3.1 Flash Lite`)
- **Streaming**: Server-Sent Events (SSE) for low-latency token streaming
- **Architecture**: Controller-based Web API with memory session manager

---

## ⚙️ Configuration

### Setting your Google Gemini API Key

You can configure your Gemini API Key in either of two ways:

#### Option 1: `appsettings.Development.json`
```json
{
  "Gemini": {
    "ApiKey": "AIzaSy...",
    "Model": "gemini-2.0-flash-lite"
  }
}
```

#### Option 2: Environment Variable
```powershell
$env:GEMINI_API_KEY="AIzaSy..."
# Optional:
$env:GEMINI_MODEL="gemini-2.0-flash-lite"
```

---

## 🏃 Running the Backend

```bash
# In Interview-backend directory:
dotnet run --urls "http://localhost:5059"
```

The API will be available at `http://localhost:5059` and Swagger/OpenAPI docs at `http://localhost:5059/openapi/v1.json`.

---

## 📡 API Endpoints

- `GET /api/dsa/health` — Check backend and Gemini API key status.
- `POST /api/dsa/analyze-stream` — Real-time SSE streaming problem analysis from base64 screenshot.
- `POST /api/dsa/chat-followup-stream` — Real-time SSE streaming for multi-turn Q&A and dry-runs.
- `GET /api/dsa/sessions` — Retrieve all active problem sessions.
- `GET /api/dsa/sessions/{sessionId}` — Retrieve conversation history for a session.
- `DELETE /api/dsa/sessions/{sessionId}` — Remove a session from memory.
