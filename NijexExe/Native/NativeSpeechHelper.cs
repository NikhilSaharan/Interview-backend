using System;
using System.Speech.Recognition;
using System.Threading.Tasks;

namespace NijexExe.Native;

/// <summary>
/// Provides zero-latency, local Windows speech-to-text dictation via Windows SAPI.
/// Runs entirely on the user's PC CPU without cloud network roundtrips.
/// </summary>
public class NativeSpeechHelper : IDisposable
{
    private SpeechRecognitionEngine? _recognizer;
    private readonly Action<string, bool> _on_transcript;
    private bool _is_listening = false;
    private bool _is_initialized = false;

    public bool IsAvailable => _recognizer != null;

    public NativeSpeechHelper(Action<string, bool> onTranscript)
    {
        _on_transcript = onTranscript;
        _Initialize();
    }

    private void _Initialize()
    {
        try
        {
            RecognizerInfo? target_recognizer = null;
            foreach (var ri in SpeechRecognitionEngine.InstalledRecognizers())
            {
                if (ri.Culture.TwoLetterISOLanguageName.Equals("en", StringComparison.OrdinalIgnoreCase))
                {
                    target_recognizer = ri;
                    break;
                }
            }

            _recognizer = target_recognizer != null
                ? new SpeechRecognitionEngine(target_recognizer)
                : new SpeechRecognitionEngine();

            var grammar = new DictationGrammar
            {
                Name = "Default Dictation",
                Enabled = true
            };
            _recognizer.LoadGrammar(grammar);

            _recognizer.SpeechHypothesized += (s, e) =>
            {
                if (e.Result != null && !string.IsNullOrWhiteSpace(e.Result.Text))
                {
                    _on_transcript(e.Result.Text, false);
                }
            };

            _recognizer.SpeechRecognized += (s, e) =>
            {
                if (e.Result != null && !string.IsNullOrWhiteSpace(e.Result.Text))
                {
                    _on_transcript(e.Result.Text, true);
                }
            };

            _recognizer.SetInputToDefaultAudioDevice();
            _is_initialized = true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[NativeSpeechHelper Init Notice] {ex.Message}");
            _recognizer = null;
            _is_initialized = false;
        }
    }

    public void Start()
    {
        if (_recognizer == null || _is_listening) return;
        try
        {
            _is_listening = true;
            _recognizer.RecognizeAsync(RecognizeMode.Multiple);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[NativeSpeechHelper Start Warning] {ex.Message}");
        }
    }

    public void Stop()
    {
        if (_recognizer == null || !_is_listening) return;
        try
        {
            _is_listening = false;
            _recognizer.RecognizeAsyncStop();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[NativeSpeechHelper Stop Warning] {ex.Message}");
        }
    }

    public void Dispose()
    {
        Stop();
        _recognizer?.Dispose();
        _recognizer = null;
    }
}
