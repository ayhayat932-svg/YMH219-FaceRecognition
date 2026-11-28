using OpenCvSharp;
using CvSize = OpenCvSharp.Size;

namespace YMH219_FaceRecognition.Services;

/// <summary>
/// Haar cascade sınıflandırıcısı ile görüntüdeki yüz bölgelerini bulur.
/// </summary>
public sealed class FaceDetector : IDisposable
{
    public const string DefaultModelFileName = "haarcascade_frontalface_default.xml";

    private readonly CascadeClassifier _cascade;
    private readonly object _sync = new();

    public string ModelPath { get; }

    public FaceDetector(string cascadePath)
    {
        if (!File.Exists(cascadePath))
            throw new FileNotFoundException(
                "Yüz algılama modeli bulunamadı.\n\nBeklenen dosya:\n" + cascadePath, cascadePath);

        try
        {
            _cascade = new CascadeClassifier(cascadePath);
        }
        catch (Exception ex)
        {
            throw new InvalidDataException("Model dosyası okunamadı: " + ex.Message, ex);
        }

        if (_cascade.Empty())
        {
            _cascade.Dispose();
            throw new InvalidDataException("Model dosyası geçersiz veya boş: " + Path.GetFileName(cascadePath));
        }

        ModelPath = cascadePath;
    }

    /// <summary>Görüntüdeki tüm yüzleri bulur (birden fazla yüz desteklenir).</summary>
    public Rect[] Detect(Mat frame)
    {
        if (frame.Empty())
            return [];

        using var gray = ImageUtils.ToGray(frame);
        Cv2.EqualizeHist(gray, gray);

        // CascadeClassifier thread-safe değildir; kamera ve arayüz aynı anda çağırabilir.
        lock (_sync)
        {
            return _cascade.DetectMultiScale(
                gray,
                scaleFactor: 1.1,
                minNeighbors: 5,
                flags: HaarDetectionTypes.ScaleImage,
                minSize: new CvSize(60, 60));
        }
    }

    public void Dispose() => _cascade.Dispose();
}
