using System.Speech.Synthesis;

namespace NEXUS.WindowsForms;

internal sealed class NexusVoice : IDisposable
{
    private SpeechSynthesizer? speech;
    private bool unavailable;
    private bool spanish;

    public bool Speak(string text, out string result)
    {
        result = "";
        if (unavailable)
        {
            result = "Windows no tiene un sintetizador disponible. Puedes leer la guía en pantalla.";
            return false;
        }
        try
        {
            if (speech == null)
            {
                speech = new SpeechSynthesizer { Rate = -1, Volume = 88 };
                var voice = speech.GetInstalledVoices().FirstOrDefault(voice =>
                    voice.Enabled && voice.VoiceInfo.Culture.TwoLetterISOLanguageName == "es");
                if (voice != null) speech.SelectVoice(voice.VoiceInfo.Name);
                spanish = voice != null;
                speech.SetOutputToDefaultAudioDevice();
            }
            speech.SpeakAsyncCancelAll();
            speech.SpeakAsync(text);
            result = spanish ? "Narración en español." : "Se usa la voz predeterminada de Windows. Puedes añadir una voz en español en Configuración de Windows.";
            return true;
        }
        catch (Exception)
        {
            speech?.Dispose();
            speech = null;
            unavailable = true;
            result = "Windows no tiene un sintetizador disponible. Puedes leer la guía en pantalla.";
            return false;
        }
    }

    public void Stop() => speech?.SpeakAsyncCancelAll();
    public void Dispose() => speech?.Dispose();
}
