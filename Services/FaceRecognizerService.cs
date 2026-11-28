using OpenCvSharp;
using OpenCvSharp.Face;

namespace YMH219_FaceRecognition.Services;

/// <summary>Tek bir yüz için tanıma sonucu.</summary>
public sealed record RecognitionResult(string Label, double Distance, bool IsKnown, bool IsTrained)
{
    public static RecognitionResult NotTrained { get; } = new("Model eğitilmedi", double.NaN, false, false);

    /// <summary>
    /// LBPH "mesafe" döndürür (küçük = daha benzer). Kullanıcıya göstermek için
    /// kabaca 0-100 arası bir güven skoruna çevrilir.
    /// </summary>
    public double Score => double.IsNaN(Distance) ? 0 : Math.Clamp(100.0 - Distance, 0, 100);

    public string DisplayText => IsTrained
        ? $"{Label}  (%{Score:0})"
        : Label;
}

/// <summary>Eğitim sonucu özeti.</summary>
public sealed record TrainingSummary(int LabelCount, int SampleCount, int SkippedFiles);

/// <summary>
/// LBPH (Local Binary Patterns Histograms) yüz tanıyıcısını yerel örnek küme ile eğitir
/// ve tahmin yapar.
/// </summary>
public sealed class FaceRecognizerService : IDisposable
{
    private readonly object _sync = new();
    private LBPHFaceRecognizer? _model;
    private Dictionary<int, string> _labelNames = new();

    /// <summary>Bu mesafenin üstündeki tahminler "Bilinmeyen" kabul edilir.</summary>
    public double UnknownThreshold { get; set; } = 85;

    public bool IsTrained
    {
        get { lock (_sync) return _model is not null; }
    }

    public IReadOnlyCollection<string> TrainedLabels
    {
        get { lock (_sync) return _labelNames.Values.ToList(); }
    }

    public TrainingSummary Train(FaceDataStore store)
    {
        var samples = store.GetAllSamples().ToList();
        if (samples.Count == 0)
            throw new InvalidOperationException(
                "Eğitim için örnek bulunamadı. Önce \"Yüz Ekle\" ile en az bir etikete örnek ekleyin.");

        var labelIds = samples.Select(s => s.Label).Distinct()
            .Select((name, index) => (name, index))
            .ToDictionary(x => x.name, x => x.index);

        var images = new List<Mat>();
        var ids = new List<int>();
        int skipped = 0;

        try
        {
            foreach (var (label, path) in samples)
            {
                try
                {
                    using Mat gray = ImageUtils.LoadImage(path, ImreadModes.Grayscale);
                    images.Add(ImageUtils.NormalizeFace(gray));
                    ids.Add(labelIds[label]);
                }
                catch (Exception)
                {
                    skipped++; // bozuk dosya eğitimi durdurmasın
                }
            }

            if (images.Count == 0)
                throw new InvalidOperationException("Örnek dosyalarının hiçbiri okunamadı.");

            var model = LBPHFaceRecognizer.Create(radius: 1, neighbors: 8, gridX: 8, gridY: 8);
            model.Train(images, ids);

            lock (_sync)
            {
                _model?.Dispose();
                _model = model;
                _labelNames = labelIds.ToDictionary(kv => kv.Value, kv => kv.Key);
            }

            return new TrainingSummary(ids.Distinct().Count(), images.Count, skipped);
        }
        finally
        {
            foreach (Mat m in images) m.Dispose();
        }
    }

    /// <param name="preparedFace">ImageUtils.PrepareFace ile hazırlanmış yüz.</param>
    public RecognitionResult Recognize(Mat preparedFace)
    {
        lock (_sync)
        {
            if (_model is null)
                return RecognitionResult.NotTrained;

            _model.Predict(preparedFace, out int id, out double distance);

            bool known = id >= 0 && distance <= UnknownThreshold && _labelNames.ContainsKey(id);
            string name = known ? _labelNames[id] : "Bilinmeyen";
            return new RecognitionResult(name, distance, known, true);
        }
    }

    public void Reset()
    {
        lock (_sync)
        {
            _model?.Dispose();
            _model = null;
            _labelNames = new();
        }
    }

    public void Dispose() => Reset();
}
