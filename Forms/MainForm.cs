using System.Diagnostics;
using OpenCvSharp;
using OpenCvSharp.Extensions;
using YMH219_FaceRecognition.Services;

namespace YMH219_FaceRecognition.Forms;

public sealed class MainForm : Form
{
    private const int PanelWidth = 290;

    // --- Servisler ---
    private readonly CameraService _camera = new();
    private readonly FaceRecognizerService _recognizer = new();
    private readonly FaceAnalyzer _analyzer;
    private readonly FaceDataStore _store;
    private readonly string _capturesDir;

    // --- Durum ---
    private readonly object _frameLock = new();
    private Mat? _lastFrame;          // son kamera karesi veya seçilen resim
    private bool _isStaticImage;
    private int _uiBusy;              // 1 iken yeni kare arayüze gönderilmez (kare atlama)
    private volatile bool _saveFaces;
    private DateTime _lastSave = DateTime.MinValue;

    // --- Arayüz ---
    private readonly PictureBox _picture = new()
    {
        Dock = DockStyle.Fill,
        SizeMode = PictureBoxSizeMode.Zoom,
        BackColor = Color.FromArgb(24, 24, 24)
    };
    private readonly Button _btnCamera = MakeButton("▶  Kamerayı Başlat");
    private readonly Button _btnSelectImage = MakeButton("🖼  Görüntü Seç...");
    private readonly NumericUpDown _numCamera = new() { Minimum = 0, Maximum = 9, Width = 60 };
    private readonly Label _lblResult = new()
    {
        AutoSize = false, Width = PanelWidth - 30, Height = 34,
        Font = new Font("Segoe UI", 14f, FontStyle.Bold), Text = "—"
    };
    private readonly Label _lblConfidence = new() { AutoSize = false, Width = PanelWidth - 30, Height = 22, Text = "Güven: —" };
    private readonly ListBox _lstFaces = new() { Width = PanelWidth - 30, Height = 80 };
    private readonly Label _lblFaceCount = new() { AutoSize = true, Text = "Algılanan yüzler: 0" };
    private readonly Button _btnAddFace = MakeButton("➕  Yüz Ekle (Eğitim Verisi)...");
    private readonly Button _btnTrain = MakeButton("⚙  Modeli Eğit");
    private readonly Label _lblData = new() { AutoSize = false, Width = PanelWidth - 30, Height = 40 };
    private readonly TrackBar _trkThreshold = new()
    {
        Minimum = 20, Maximum = 150, Value = 85, TickFrequency = 10, Width = PanelWidth - 30
    };
    private readonly Label _lblThreshold = new() { AutoSize = true };
    private readonly CheckBox _chkSaveFaces = new() { Text = "Algılanan yüzleri klasöre kaydet", AutoSize = true };
    private readonly Button _btnOpenCaptures = MakeButton("📁  Kayıt Klasörünü Aç");
    private readonly Button _btnLoadModel = MakeButton("📄  Model Dosyası Seç (.xml)...");
    private readonly ToolStripStatusLabel _status = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ToolStripStatusLabel _modelStatus = new();

    public MainForm()
    {
        string baseDir = AppContext.BaseDirectory;
        _store = new FaceDataStore(Path.Combine(baseDir, "Data", "Faces"));
        _capturesDir = Path.Combine(baseDir, "Data", "Captures");
        _analyzer = new FaceAnalyzer(_recognizer);

        BuildLayout();
        WireEvents();
    }

    // =====================================================================
    //  Arayüz kurulumu
    // =====================================================================

    private static Button MakeButton(string text) =>
        new() { Text = text, Width = PanelWidth - 30, Height = 34, TextAlign = ContentAlignment.MiddleLeft };

    private static GroupBox MakeGroup(string title, params Control[] controls)
    {
        var flow = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill
        };
        flow.Controls.AddRange(controls);

        var group = new GroupBox
        {
            Text = title,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MinimumSize = new System.Drawing.Size(PanelWidth - 10, 0),
            Padding = new Padding(6),
            Margin = new Padding(0, 0, 0, 8)
        };
        group.Controls.Add(flow);
        return group;
    }

    private void BuildLayout()
    {
        Text = "YMH219 - OpenCV ile Yüz Algılama ve Tanıma";
        Font = new Font("Segoe UI", 9.5f);
        ClientSize = new System.Drawing.Size(1180, 770);
        MinimumSize = new System.Drawing.Size(900, 600);
        StartPosition = FormStartPosition.CenterScreen;

        var cameraRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        cameraRow.Controls.Add(new Label { Text = "Kamera no:", AutoSize = true, Margin = new Padding(3, 6, 3, 0) });
        cameraRow.Controls.Add(_numCamera);

        var privacy = new Label
        {
            AutoSize = false,
            Width = PanelWidth - 10,
            Height = 64,
            ForeColor = Color.DarkGoldenrod,
            Text = "⚠ Bu uygulama yalnızca ders kapsamında, yerel ve gönüllü örneklerle " +
                   "kullanılmalıdır. İzinsiz kimlik takibi veya gizli görüntü toplama yapılmamalıdır."
        };

        var side = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(8)
        };
        side.Controls.Add(MakeGroup("Görüntü Kaynağı", _btnCamera, cameraRow, _btnSelectImage));
        side.Controls.Add(MakeGroup("Tanıma Sonucu", _lblResult, _lblConfidence,
            _lblFaceCount, _lstFaces));
        side.Controls.Add(MakeGroup("Eğitim", _btnAddFace, _btnTrain, _lblData, _lblThreshold, _trkThreshold));
        side.Controls.Add(MakeGroup("Seçenekler", _chkSaveFaces, _btnOpenCaptures, _btnLoadModel));
        side.Controls.Add(privacy);

        var sidePanel = new Panel { Dock = DockStyle.Right, Width = PanelWidth + 20 };
        sidePanel.Controls.Add(side);

        var statusStrip = new StatusStrip();
        statusStrip.Items.Add(_status);
        statusStrip.Items.Add(_modelStatus);

        // Dock sırası: son eklenen önce yerleşir.
        Controls.Add(_picture);
        Controls.Add(sidePanel);
        Controls.Add(statusStrip);

        UpdateThresholdLabel();
    }

    private void WireEvents()
    {
        Load += (_, _) => OnFormLoaded();
        FormClosing += (_, _) => _camera.Stop();

        _camera.FrameCaptured += OnFrameCaptured;
        _camera.CameraFailed += message => SafeInvoke(() =>
        {
            StopCamera();
            ShowError(message, "Kamera hatası");
        });

        _btnCamera.Click += (_, _) => ToggleCamera();
        _btnSelectImage.Click += (_, _) => SelectImage();
        _btnAddFace.Click += (_, _) => OpenAddFaceDialog();
        _btnTrain.Click += (_, _) => TrainModel(showSummary: true);
        _btnLoadModel.Click += (_, _) => SelectModelFile();
        _btnOpenCaptures.Click += (_, _) => OpenCapturesFolder();
        _chkSaveFaces.CheckedChanged += (_, _) =>
        {
            _saveFaces = _chkSaveFaces.Checked;
            if (_saveFaces && _isStaticImage) ProcessStaticImage();
        };
        _trkThreshold.ValueChanged += (_, _) =>
        {
            _recognizer.UnknownThreshold = _trkThreshold.Value;
            UpdateThresholdLabel();
            if (_isStaticImage) ProcessStaticImage();
        };
    }

    private void OnFormLoaded()
    {
        string defaultModel = Path.Combine(AppContext.BaseDirectory, "Models", FaceDetector.DefaultModelFileName);
        LoadDetector(defaultModel, showErrors: true);

        // Önceden kaydedilmiş örnek varsa modeli sessizce eğit.
        if (_store.TotalSamples > 0)
            TrainModel(showSummary: false);

        UpdateDataLabel();
        SetStatus("Hazır. Kamerayı başlatın veya bir görüntü seçin.");
    }

    // =====================================================================
    //  Model (Haar cascade) yükleme
    // =====================================================================

    private bool LoadDetector(string path, bool showErrors)
    {
        try
        {
            var detector = new FaceDetector(path);
            FaceDetector? old = _analyzer.Detector;
            _analyzer.Detector = detector;
            old?.Dispose();

            _modelStatus.Text = "Model: " + Path.GetFileName(path);
            _modelStatus.ForeColor = Color.DarkGreen;
            return true;
        }
        catch (Exception ex) when (ex is FileNotFoundException or InvalidDataException)
        {
            if (_analyzer.Detector is null)
            {
                _modelStatus.Text = "Model yüklenmedi";
                _modelStatus.ForeColor = Color.Firebrick;
            }

            if (showErrors)
                ShowError(ex.Message +
                          "\n\nYüz algılama yapılamaz. \"Model Dosyası Seç\" ile " +
                          FaceDetector.DefaultModelFileName + " dosyasını gösterebilirsiniz.",
                    "Model dosyası bulunamadı");
            return false;
        }
    }

    private void SelectModelFile()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Haar cascade model dosyasını seçin",
            Filter = "OpenCV Haar cascade (*.xml)|*.xml",
            FileName = FaceDetector.DefaultModelFileName
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        // Kamera iş parçacığı eski modeli kullanırken değiştirmemek için önce durdur.
        bool wasRunning = _camera.IsRunning;
        if (wasRunning) StopCamera();

        if (LoadDetector(dialog.FileName, showErrors: true))
        {
            SetStatus("Model yüklendi: " + dialog.FileName);
            if (_isStaticImage) ProcessStaticImage();
        }

        if (wasRunning) ToggleCamera();
    }

    // =====================================================================
    //  Kamera
    // =====================================================================

    private void ToggleCamera()
    {
        if (_camera.IsRunning)
        {
            StopCamera();
            SetStatus("Kamera durduruldu.");
            return;
        }

        if (!_analyzer.CanDetect)
            SetStatus("Uyarı: Model yüklü değil, yalnızca görüntü gösterilecek.");

        try
        {
            Cursor = Cursors.WaitCursor;
            _camera.Start((int)_numCamera.Value);
            _isStaticImage = false;
            _btnCamera.Text = "⏹  Kamerayı Durdur";
            _numCamera.Enabled = false;
            if (_analyzer.CanDetect) SetStatus("Kamera çalışıyor.");
        }
        catch (InvalidOperationException ex)
        {
            ShowError(ex.Message, "Kamera açılamadı");
            SetStatus("Kamera açılamadı.");
        }
        finally
        {
            Cursor = Cursors.Default;
        }
    }

    private void StopCamera()
    {
        _camera.Stop();
        _btnCamera.Text = "▶  Kamerayı Başlat";
        _numCamera.Enabled = true;
    }

    /// <summary>Kamera iş parçacığında her kare için çalışır.</summary>
    private void OnFrameCaptured(Mat frame)
    {
        lock (_frameLock)
        {
            _lastFrame?.Dispose();
            _lastFrame = frame.Clone();
        }

        // Arayüz önceki kareyi henüz çizmediyse bu kareyi atla.
        if (Interlocked.Exchange(ref _uiBusy, 1) == 1)
            return;

        Bitmap? bitmap = null;
        try
        {
            IReadOnlyList<DetectedFace> faces = _analyzer.Analyze(frame);
            if (_saveFaces) SaveDetectedFaces(frame, faces, throttle: true);

            bitmap = frame.ToBitmap();
            OverlayRenderer.Draw(bitmap, faces);

            Bitmap toShow = bitmap;
            bitmap = null;
            BeginInvoke(() =>
            {
                try { ShowResults(toShow, faces); }
                finally { Interlocked.Exchange(ref _uiBusy, 0); }
            });
        }
        catch (Exception)
        {
            // Form kapanırken BeginInvoke hata verebilir; kareyi bırak.
            bitmap?.Dispose();
            Interlocked.Exchange(ref _uiBusy, 0);
        }
    }

    // =====================================================================
    //  Görüntü dosyası
    // =====================================================================

    private void SelectImage()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Bir görüntü seçin",
            Filter = "Resim dosyaları (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp|Tüm dosyalar (*.*)|*.*"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        if (_camera.IsRunning) StopCamera();

        try
        {
            Mat image = ImageUtils.LoadImage(dialog.FileName);
            lock (_frameLock)
            {
                _lastFrame?.Dispose();
                _lastFrame = image;
            }
            _isStaticImage = true;
            ProcessStaticImage();
            SetStatus("Görüntü yüklendi: " + Path.GetFileName(dialog.FileName));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            ShowError(ex.Message, "Görüntü açılamadı");
        }
    }

    private void ProcessStaticImage()
    {
        using Mat? frame = CloneLastFrame();
        if (frame is null) return;

        if (!_analyzer.CanDetect)
            SetStatus("Model yüklü değil; yüz algılanamıyor.");

        IReadOnlyList<DetectedFace> faces = _analyzer.Analyze(frame);
        if (_saveFaces) SaveDetectedFaces(frame, faces, throttle: false);

        Bitmap bitmap = frame.ToBitmap();
        OverlayRenderer.Draw(bitmap, faces);
        ShowResults(bitmap, faces);
    }

    // =====================================================================
    //  Sonuçların gösterimi
    // =====================================================================

    private void ShowResults(Bitmap bitmap, IReadOnlyList<DetectedFace> faces)
    {
        Image? old = _picture.Image;
        _picture.Image = bitmap;
        old?.Dispose();

        _lstFaces.BeginUpdate();
        _lstFaces.Items.Clear();
        for (int i = 0; i < faces.Count; i++)
            _lstFaces.Items.Add($"{i + 1}. {faces[i].Result.DisplayText}");
        _lstFaces.EndUpdate();
        _lblFaceCount.Text = $"Algılanan yüzler: {faces.Count}";

        if (faces.Count == 0)
        {
            _lblResult.Text = _analyzer.CanDetect ? "Yüz algılanmadı" : "Model yok";
            _lblResult.ForeColor = Color.Gray;
            _lblConfidence.Text = "Güven: —";
            return;
        }

        RecognitionResult main = faces[0].Result;
        _lblResult.Text = main.Label;
        _lblResult.ForeColor = !main.IsTrained ? Color.SteelBlue
                             : main.IsKnown ? Color.ForestGreen
                             : Color.OrangeRed;
        _lblConfidence.Text = main.IsTrained
            ? $"Güven: %{main.Score:0}   (LBPH mesafe: {main.Distance:0.0})"
            : "Güven: — (önce modeli eğitin)";
    }

    // =====================================================================
    //  Eğitim
    // =====================================================================

    private Mat? CloneLastFrame()
    {
        lock (_frameLock)
            return _lastFrame?.Clone();
    }

    /// <summary>Eğitim ekranı için o anki karedeki en büyük yüzü döndürür.</summary>
    private Mat? GetCurrentFace()
    {
        using Mat? frame = CloneLastFrame();
        return frame is null ? null : _analyzer.ExtractLargestFace(frame);
    }

    private void OpenAddFaceDialog()
    {
        if (!_analyzer.CanDetect)
        {
            ShowError("Yüz algılama modeli yüklü olmadığı için örnek eklenemez.", "Model yok");
            return;
        }
        if (CloneLastFrame() is not { } probe)
        {
            MessageBox.Show(this, "Önce kamerayı başlatın veya bir görüntü seçin.", "Görüntü yok",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        probe.Dispose();

        using var dialog = new AddFaceForm(_store, GetCurrentFace);
        dialog.ShowDialog(this);

        UpdateDataLabel();
        if (dialog.SamplesAdded > 0)
        {
            if (_store.TotalSamples > 0)
                TrainModel(showSummary: false);
            else
                _recognizer.Reset();
        }
    }

    private void TrainModel(bool showSummary)
    {
        try
        {
            Cursor = Cursors.WaitCursor;
            TrainingSummary summary = _recognizer.Train(_store);

            string text = $"Model eğitildi: {summary.LabelCount} etiket, {summary.SampleCount} örnek.";
            if (summary.SkippedFiles > 0) text += $" ({summary.SkippedFiles} dosya okunamadı)";
            SetStatus(text);

            if (showSummary)
            {
                string message = text;
                if (summary.LabelCount < 2)
                    message += "\n\nNot: Tanıma gösterimi için en az iki farklı etiket önerilir " +
                               "(ör. iki gönüllü veya kendi yüzünüzün farklı örnekleri).";
                MessageBox.Show(this, message, "Eğitim tamamlandı", MessageBoxButtons.OK,
                    summary.LabelCount < 2 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
            }

            if (_isStaticImage) ProcessStaticImage();
        }
        catch (InvalidOperationException ex)
        {
            if (showSummary)
                MessageBox.Show(this, ex.Message, "Eğitim yapılamadı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            SetStatus("Eğitim yapılamadı.");
        }
        catch (OpenCVException ex)
        {
            ShowError("OpenCV eğitim hatası: " + ex.Message, "Eğitim hatası");
        }
        finally
        {
            Cursor = Cursors.Default;
            UpdateDataLabel();
        }
    }

    // =====================================================================
    //  Yüzleri klasöre kaydetme (isteğe bağlı geliştirme)
    // =====================================================================

    private void SaveDetectedFaces(Mat frame, IReadOnlyList<DetectedFace> faces, bool throttle)
    {
        if (faces.Count == 0) return;
        if (throttle && (DateTime.Now - _lastSave).TotalSeconds < 1) return;
        _lastSave = DateTime.Now;

        try
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            for (int i = 0; i < faces.Count; i++)
            {
                Rect r = faces[i].Bounds.Intersect(new Rect(0, 0, frame.Width, frame.Height));
                using var crop = new Mat(frame, r);
                string label = FaceDataStore.SanitizeLabel(faces[i].Result.Label).Replace(' ', '_');
                ImageUtils.SaveImage(Path.Combine(_capturesDir, $"{stamp}_{i + 1}_{label}.png"), crop);
            }
        }
        catch (Exception ex)
        {
            SafeInvoke(() => SetStatus("Yüz kaydedilemedi: " + ex.Message));
        }
    }

    private void OpenCapturesFolder()
    {
        Directory.CreateDirectory(_capturesDir);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_capturesDir}\"") { UseShellExecute = true });
    }

    // =====================================================================
    //  Yardımcılar
    // =====================================================================

    private void UpdateThresholdLabel() =>
        _lblThreshold.Text = $"Bilinmeyen eşiği (LBPH mesafe): {_trkThreshold.Value}";

    private void UpdateDataLabel()
    {
        int labels = _store.GetLabels().Count;
        int samples = _store.TotalSamples;
        _lblData.Text = $"Veri: {labels} etiket, {samples} örnek\n" +
                        (_recognizer.IsTrained ? "Model durumu: eğitildi ✔" : "Model durumu: eğitilmedi");
    }

    private void SetStatus(string text) => _status.Text = text;

    private void ShowError(string message, string title) =>
        MessageBox.Show(this, message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);

    private void SafeInvoke(Action action)
    {
        if (IsDisposed || !IsHandleCreated) return;
        try { BeginInvoke(action); }
        catch (InvalidOperationException) { /* form kapanıyor */ }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _camera.Dispose();
            _recognizer.Dispose();
            _analyzer.Detector?.Dispose();
            lock (_frameLock) _lastFrame?.Dispose();
            _picture.Image?.Dispose();
        }
        base.Dispose(disposing);
    }
}
