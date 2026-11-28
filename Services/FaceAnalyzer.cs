using OpenCvSharp;

namespace YMH219_FaceRecognition.Services;

/// <summary>Bir karede bulunan yüz ve tanıma sonucu.</summary>
public sealed record DetectedFace(Rect Bounds, RecognitionResult Result);

/// <summary>
/// Algılama (FaceDetector) ve tanıma (FaceRecognizerService) adımlarını birleştirir.
/// </summary>
public sealed class FaceAnalyzer(FaceRecognizerService recognizer)
{
    public FaceDetector? Detector { get; set; }
    public FaceRecognizerService Recognizer { get; } = recognizer;

    public bool CanDetect => Detector is not null;

    public IReadOnlyList<DetectedFace> Analyze(Mat frame)
    {
        FaceDetector? detector = Detector;
        if (detector is null || frame.Empty())
            return [];

        var results = new List<DetectedFace>();
        foreach (Rect rect in detector.Detect(frame))
        {
            using Mat face = ImageUtils.PrepareFace(frame, rect);
            results.Add(new DetectedFace(rect, Recognizer.Recognize(face)));
        }

        // En büyük yüz önce gelsin (arayüzde "ana" sonuç olarak gösterilir).
        return results.OrderByDescending(f => f.Bounds.Width * f.Bounds.Height).ToList();
    }

    /// <summary>Karedeki en büyük yüzü eğitim formatında döndürür; yüz yoksa null.</summary>
    public Mat? ExtractLargestFace(Mat frame)
    {
        FaceDetector? detector = Detector;
        if (detector is null || frame.Empty())
            return null;

        Rect[] faces = detector.Detect(frame);
        if (faces.Length == 0)
            return null;

        Rect largest = faces.MaxBy(r => r.Width * r.Height);
        return ImageUtils.PrepareFace(frame, largest);
    }
}
