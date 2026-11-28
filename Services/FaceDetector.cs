using OpenCvSharp;
using CvSize = OpenCvSharp.Size;

namespace YMH219_FaceRecognition.Services;

/// <summary>
/// Haar cascade sÄ±nÄ±flandÄ±rÄ±cÄ±sÄ± ile gÃ¶rÃ¼ntÃ¼deki yÃ¼z bÃ¶lgelerini bulur.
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
                "YÃ¼z algÄ±lama modeli bulunamadÄ±.\n\nBeklenen dosya:\n" + cascadePath, cascadePath);

        try
        {
            _cascade = new CascadeClassifier(cascadePath);
        }
        catch (Exception ex)
        {
            throw new InvalidDataException("Model dosyasÄ± okunamadÄ±: " + ex.Message, ex);
        }

        if (_cascade.Empty())
        {
            _cascade.Dispose();
            throw new InvalidDataException("Model dosyasÄ± geÃ§ersiz veya boÅŸ: " + Path.GetFileName(cascadePath));
        }

        ModelPath = cascadePath;
    }

    /// <summary>GÃ¶rÃ¼ntÃ¼deki tÃ¼m yÃ¼zleri bulur (birden fazla yÃ¼z desteklenir).</summary>
    public Rect[] Detect(Mat frame)
    {
        if (frame.Empty())
            return [];

        using var gray = ImageUtils.ToGray(frame);
        Cv2.EqualizeHist(gray, gray);

        // CascadeClassifier thread-safe deÄŸildir; kamera ve arayÃ¼z aynÄ± anda Ã§aÄŸÄ±rabilir.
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
