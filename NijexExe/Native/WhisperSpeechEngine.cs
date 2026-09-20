using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Whisper.net;
using Whisper.net.Ggml;

namespace NijexExe.Native;

/// <summary>
/// Embedded OpenAI Whisper AI speech recognition running 100% locally on CPU.
/// Provides state-of-the-art accuracy, noise filtering, and technical jargon understanding with zero cloud latency.
/// </summary>
public class WhisperSpeechEngine : IDisposable
{
    private WhisperFactory? _whisper_factory;
    private WhisperProcessor? _processor;
    private readonly string _model_path;
    private bool _is_ready = false;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public bool IsReady => _is_ready;

    public WhisperSpeechEngine()
    {
        string app_data = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string model_dir = Path.Combine(app_data, "Nijex", "Models");
        Directory.CreateDirectory(model_dir);
        _model_path = Path.Combine(model_dir, "ggml-base.bin");

        _ = Task.Run(InitializeAsync);
    }

    public async Task InitializeAsync()
    {
        try
        {
            if (!File.Exists(_model_path) || new FileInfo(_model_path).Length < 10_000_000)
            {
                using var httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
                using var modelStream = await WhisperGgmlDownloader.Default.GetGgmlModelAsync(GgmlType.Base, QuantizationType.NoQuantization);
                using var fileWriter = File.OpenWrite(_model_path);
                await modelStream.CopyToAsync(fileWriter);
            }

            _whisper_factory = WhisperFactory.FromPath(_model_path);
            _processor = _whisper_factory.CreateBuilder()
                .WithLanguage("en")
                .WithPrompt("Software engineering interview technical terms: React, Redux, Next.js, Vue, Angular, TypeScript, JavaScript, C#, .NET, ASP.NET Core, Java, Spring Boot, Python, SQL, PostgreSQL, MongoDB, Redis, Docker, Kubernetes, GraphQL, REST API, LeetCode, Big-O, algorithms, data structures.")
                .Build();

            _is_ready = true;
            System.Diagnostics.Debug.WriteLine("[WhisperSpeechEngine] Local Whisper model initialized and ready!");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[WhisperSpeechEngine Init Warning] {ex.Message}");
            _is_ready = false;
        }
    }

    public async Task<string> TranscribeWavBytesAsync(byte[] wav_bytes, CancellationToken ct = default)
    {
        if (!_is_ready || _processor == null) return string.Empty;

        await _lock.WaitAsync(ct);
        try
        {
            using var ms = new MemoryStream(wav_bytes);
            var sb = new StringBuilder();

            await foreach (var segment in _processor.ProcessAsync(ms, ct))
            {
                if (!string.IsNullOrWhiteSpace(segment.Text))
                {
                    sb.Append(segment.Text).Append(' ');
                }
            }

            return sb.ToString().Trim();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[WhisperSpeechEngine Transcribe Error] {ex.Message}");
            return string.Empty;
        }
        finally
        {
            _lock.Release();
        }
    }

    public void Dispose()
    {
        _processor?.Dispose();
        _whisper_factory?.Dispose();
        _lock.Dispose();
    }
}
