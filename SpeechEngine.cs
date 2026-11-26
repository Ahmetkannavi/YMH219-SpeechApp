using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using NAudio.Wave;
using Vosk;

namespace SpeechApp;

internal sealed record Voice(string Name, string Model)
{
    public override string ToString() => Name;
}

internal static class SpeechEngine
{
    private static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YMH219", "SesAtlas");
    public static readonly Voice[] Turkish = [new("DFKI", "tr_TR-dfki-medium")];
    public static readonly Voice[] English = [new("Lessac", "en_US-lessac-medium"), new("Amy", "en_US-amy-low")];

    public static async Task Synthesize(string text, Voice voice, string output, CancellationToken token)
    {
        string exe = Path.Combine(Root, "piper", "piper.exe");
        string model = Path.Combine(Root, voice.Model + ".onnx");
        if (!File.Exists(exe) || !File.Exists(model)) throw new FileNotFoundException("Önce Sesleri-Kur.ps1 ile yerel sesleri kurun.");
        var info = new ProcessStartInfo(exe)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
            RedirectStandardError = true, StandardInputEncoding = new UTF8Encoding(false),
            WorkingDirectory = Path.GetDirectoryName(exe)!
        };
        foreach (string arg in new[] { "--model", model, "--output_file", output }) info.ArgumentList.Add(arg);
        using var process = Process.Start(info) ?? throw new IOException("Piper başlatılamadı.");
        using var registration = token.Register(() =>
        {
            try { if (!process.HasExited) process.Kill(true); } catch (InvalidOperationException) { }
        });
        var errors = process.StandardError.ReadToEndAsync();
        await process.StandardInput.WriteLineAsync(text.ReplaceLineEndings(" "));
        process.StandardInput.Close();
        await process.WaitForExitAsync();
        string detail = await errors;
        token.ThrowIfCancellationRequested();
        if (process.ExitCode != 0 || !File.Exists(output))
            throw new IOException("Piper ses üretemedi. " + detail.Trim());
    }

    public static async Task Play(string file, CancellationToken token)
    {
        using var reader = new WaveFileReader(file);
        using var player = new WaveOutEvent();
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        player.PlaybackStopped += (_, e) => { if (e.Exception != null) done.TrySetException(e.Exception); else done.TrySetResult(); };
        player.Init(reader);
        player.Play();
        using var registration = token.Register(player.Stop);
        await done.Task;
        token.ThrowIfCancellationRequested();
    }

    private static Model Load(bool turkish)
    {
        string path = Path.Combine(Root, turkish ? "vosk-model-small-tr-0.3" : "vosk-model-small-en-us-0.15");
        if (!Directory.Exists(path)) throw new DirectoryNotFoundException("Tanıma modeli eksik. Sesleri-Kur.ps1 dosyasını çalıştırın.");
        Vosk.Vosk.SetLogLevel(-1);
        return new Model(path);
    }

    private static string Words(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("text").GetString()?.Trim() ?? "";
    }

    public static string TranscribeFile(string file, bool turkish, CancellationToken token)
    {
        using var input = new AudioFileReader(file);
        using var resampled = new MediaFoundationResampler(input, new WaveFormat(16000, 16, 1));
        using var model = Load(turkish);
        using var recognizer = new VoskRecognizer(model, 16000);
        var parts = new List<string>();
        byte[] block = new byte[6400];
        int n;
        while ((n = resampled.Read(block, 0, block.Length)) > 0)
        {
            token.ThrowIfCancellationRequested();
            if (recognizer.AcceptWaveform(block, n)) parts.Add(Words(recognizer.Result()));
        }
        parts.Add(Words(recognizer.FinalResult()));
        return string.Join(" ", parts.Where(s => s.Length > 0));
    }

    public static async Task Listen(bool turkish, int device, IProgress<string> text, IProgress<string> state, CancellationToken stop)
    {
        using var model = Load(turkish);
        using var recognizer = new VoskRecognizer(model, 16000);
        using var mic = new WaveInEvent { DeviceNumber = device, WaveFormat = new WaveFormat(16000, 16, 1), BufferMilliseconds = 100 };
        var audio = Channel.CreateUnbounded<byte[]>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = true });
        mic.DataAvailable += (_, e) => audio.Writer.TryWrite(e.Buffer.AsSpan(0, e.BytesRecorded).ToArray());
        mic.RecordingStopped += (_, e) => audio.Writer.TryComplete(e.Exception);
        stop.ThrowIfCancellationRequested();
        mic.StartRecording();
        state.Report("Mikrofon açık  •  Konuşun, bitince Durdur’a basın.");
        using var registration = stop.Register(mic.StopRecording);
        await foreach (byte[] block in audio.Reader.ReadAllAsync())
            if (recognizer.AcceptWaveform(block, block.Length)) text.Report(Words(recognizer.Result()));
        text.Report(Words(recognizer.FinalResult()));
    }
}
