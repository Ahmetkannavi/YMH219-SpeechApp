using NAudio.Wave;

namespace SpeechApp;

internal sealed class MainForm : Form
{
    private readonly ComboBox language = Choice("Dil", 126), voice = Choice("Okuma sesi", 142), mic = Choice("Mikrofon", 255);
    private readonly RichTextBox manuscript = Editor("Okunacak metin"), transcript = Editor("Tanıma sonucu");
    private readonly Label status = Ui.Label("Hazır  •  Dil ve ses seçin.", 11, true);
    private readonly Button stop;
    private readonly List<Control> locked = [];
    private CancellationTokenSource? operation;
    private bool closing;
    private bool Turkish => language.SelectedIndex == 0;

    private static ComboBox Choice(string name, int width) => new() { AccessibleName = name, DropDownStyle = ComboBoxStyle.DropDownList, Width = width, Margin = new Padding(0, 3, 12, 0) };
    private static RichTextBox Editor(string name) => new()
    {
        AccessibleName = name, Dock = DockStyle.Fill, Font = new Font("Georgia", 14), ForeColor = Ui.Ink,
        BorderStyle = BorderStyle.None, BackColor = Color.White, DetectUrls = false, Margin = new Padding(0, 0, 0, 6)
    };

    public MainForm()
    {
        Ui.Window(this, "Ses Atlası • Konuşma stüdyosu", new(932, 560), new(840, 450));
        var root = Ui.Rows(80, 34, 42, -100, 52);
        Controls.Add(root);
        root.Controls.Add(Ui.Header("Ses Atlası", "Türkçe ve İngilizce konuşma stüdyosu"), 0, 0);
        root.Controls.Add(Ui.Label("Dil                          Okuma sesi                  Mikrofon girişi", 10, true), 0, 1);
        root.Controls.Add(Ui.Bar(language, voice, mic), 0, 2);
        language.SelectedIndexChanged += (_, _) =>
        {
            voice.Items.Clear();
            voice.Items.AddRange(Turkish ? SpeechEngine.Turkish : SpeechEngine.English);
            voice.SelectedIndex = 0;
        };
        language.Items.AddRange(["Türkçe", "English"]);
        language.SelectedIndex = 0;
        try
        {
            for (int i = 0; i < WaveIn.DeviceCount; i++) mic.Items.Add(WaveIn.GetCapabilities(i).ProductName);
            if (mic.Items.Count > 0) mic.SelectedIndex = 0;
        }
        catch (Exception ex) { status.Text = "Mikrofon listelenemedi. " + ex.Message; }
        manuscript.Text = "Merhaba dünya. Bugün hava çok güzel.";
        var desks = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
        desks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        desks.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        root.Controls.Add(desks, 0, 3);
        var read = Ui.Button("Sesli oku", () => Speak(false), true);
        var save = Ui.Button("WAV kaydet…", () => Speak(true));
        var erase = Ui.Button("Temizle", manuscript.Clear);
        var listen = Ui.Button("Mikrofonu aç", Listen, true);
        var wav = Ui.Button("WAV aç…", OpenAudio);
        var clear = Ui.Button("Temizle", transcript.Clear);
        desks.Controls.Add(Desk("Metinden sese", manuscript, read, save, erase), 0, 0);
        transcript.ReadOnly = true;
        desks.Controls.Add(Desk("Sesten metne", transcript, listen, wav, clear), 1, 0);
        var footer = new TableLayoutPanel { ColumnCount = 2, Dock = DockStyle.Fill };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        stop = Ui.Button("Durdur", () => operation?.Cancel());
        stop.Enabled = false;
        footer.Controls.Add(status, 0, 0);
        footer.Controls.Add(stop, 1, 0);
        root.Controls.Add(footer, 0, 4);
        locked.AddRange([language, voice, mic, read, save, erase, listen, wav, clear]);
        FormClosing += (_, e) => { if (operation != null) { e.Cancel = true; closing = true; operation.Cancel(); } };
    }

    private static Control Desk(string title, RichTextBox editor, params Button[] buttons)
    {
        var desk = Ui.Rows(45, -100, 46);
        desk.BackColor = Ui.Soft;
        desk.Margin = new Padding(3);
        desk.Padding = new Padding(12, 0, 12, 4);
        desk.Controls.Add(Ui.Label(title, 15, true), 0, 0);
        desk.Controls.Add(editor, 0, 1);
        desk.Controls.Add(Ui.Bar(buttons), 0, 2);
        return desk;
    }

    private void Speak(bool save)
    {
        string text = manuscript.Text.Trim();
        if (text.Length == 0) { status.Text = "Okunacak metni sol alana yazın."; return; }
        string? destination = null;
        if (save)
        {
            using var dialog = new SaveFileDialog { Filter = "Dalga sesi (*.wav)|*.wav", FileName = "okuma.wav" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            destination = dialog.FileName;
        }
        Voice selected = (Voice)voice.SelectedItem!;
        _ = Run("Piper ses hazırlıyor…", async token =>
        {
            string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".wav");
            try
            {
                await SpeechEngine.Synthesize(text, selected, file, token);
                if (destination != null) { File.Copy(file, destination, true); return "WAV dosyası kaydedildi."; }
                status.Text = $"Sesli okuma  •  {selected.Name}";
                await SpeechEngine.Play(file, token);
                return "Okuma tamamlandı.";
            }
            finally { File.Delete(file); }
        });
    }

    private void OpenAudio()
    {
        using var dialog = new OpenFileDialog { Filter = "WAV sesi (*.wav)|*.wav" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        string path = dialog.FileName;
        bool tr = Turkish;
        _ = Run("WAV dosyası çözümleniyor…", async token =>
        {
            string words = await Task.Run(() => SpeechEngine.TranscribeFile(path, tr, token));
            Append(words);
            return words.Length == 0 ? "Dosyada konuşma tanınmadı." : "WAV çözümlemesi tamamlandı.";
        });
    }

    private void Listen()
    {
        int device = mic.SelectedIndex;
        if (device < 0) { status.Text = "Mikrofon bulunamadı. Bir giriş aygıtı bağlayıp uygulamayı açın."; return; }
        bool tr = Turkish;
        var words = new Progress<string>(Append);
        var feedback = new Progress<string>(s => status.Text = s);
        _ = Run("Mikrofon için model açılıyor…", async token =>
        {
            await Task.Run(() => SpeechEngine.Listen(tr, device, words, feedback, token));
            return "Mikrofon kapatıldı.";
        });
    }

    private void Append(string words)
    {
        if (!string.IsNullOrWhiteSpace(words)) transcript.AppendText(words + Environment.NewLine);
    }

    private async Task Run(string initial, Func<CancellationToken, Task<string>> work)
    {
        if (operation != null) return;
        using var source = new CancellationTokenSource();
        operation = source;
        foreach (var control in locked) control.Enabled = false;
        stop.Enabled = true;
        status.Text = initial;
        try { status.Text = await work(source.Token); }
        catch (Exception) when (source.IsCancellationRequested) { status.Text = "İşlem durduruldu."; }
        catch (Exception ex) { status.Text = "İşlem tamamlanamadı. " + ex.Message; }
        finally
        {
            operation = null;
            foreach (var control in locked) control.Enabled = true;
            stop.Enabled = false;
            if (closing) Close();
        }
    }
}
