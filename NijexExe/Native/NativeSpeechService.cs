using System;
using System.Speech.Recognition;

namespace NijexExe.Native;

/// <summary>
/// Native Windows Speech Recognition Service using built-in Windows Speech Engine.
/// Provides real-time streaming speech-to-text with zero latency and live continuous hypotheses.
/// </summary>
public class NativeSpeechService : IDisposable
{
    private SpeechRecognitionEngine? _engine;
    private readonly Action<string, bool> _onResult;
    private readonly Action<string> _onError;
    private bool _isListening;
    private readonly object _lock = new();

    public NativeSpeechService(Action<string, bool> onResult, Action<string> onError)
    {
        _onResult = onResult;
        _onError = onError;
    }

    public void Start()
    {
        lock (_lock)
        {
            if (_isListening) return;

            try
            {
                if (_engine == null)
                {
                    _engine = new SpeechRecognitionEngine();
                    _engine.SetInputToDefaultAudioDevice();

                    var dictation = new DictationGrammar();
                    dictation.Name = "Dictation";
                    _engine.LoadGrammar(dictation);

                    _engine.SpeechRecognized += (s, e) =>
                    {
                        if (e.Result != null && !string.IsNullOrWhiteSpace(e.Result.Text))
                        {
                            _onResult(e.Result.Text, true);
                        }
                    };

                    _engine.SpeechHypothesized += (s, e) =>
                    {
                        if (e.Result != null && !string.IsNullOrWhiteSpace(e.Result.Text))
                        {
                            _onResult(e.Result.Text, false);
                        }
                    };

                    _engine.RecognizeCompleted += (s, e) =>
                    {
                        lock (_lock)
                        {
                            if (_isListening && _engine != null)
                            {
                                try
                                {
                                    _engine.RecognizeAsync(RecognizeMode.Multiple);
                                }
                                catch { }
                            }
                        }
                    };
                }

                _isListening = true;
                _engine.RecognizeAsync(RecognizeMode.Multiple);
            }
            catch (Exception ex)
            {
                _isListening = false;
                _onError(ex.Message);
            }
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            if (!_isListening) return;
            _isListening = false;

            try
            {
                _engine?.RecognizeAsyncCancel();
            }
            catch { }
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _isListening = false;
            if (_engine != null)
            {
                try
                {
                    _engine.RecognizeAsyncCancel();
                    _engine.Dispose();
                }
                catch { }
                _engine = null;
            }
        }
    }
}
