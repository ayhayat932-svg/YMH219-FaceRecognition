using OpenCvSharp;
using CvSize = OpenCvSharp.Size;

namespace YMH219_FaceRecognition.Services;

/// <summary>
/// Görüntü yükleme/kaydetme ve yüz ön işleme yardımcıları.
/// Cv2.ImRead / ImWrite Türkçe karakter içeren yollarda çalışmadığı için
/// dosyalar byte dizisi üzerinden okunur ve yazılır.
/// </summary>
public static class ImageUtils
{
    /// <summary>Tanıma modelinin kullandığı sabit yüz boyutu.</summary>
    public const int FaceSize = 100;

    public static Mat LoadImage(string path, ImreadModes mode = ImreadModes.Color)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("Görüntü dosyası bulunamadı.", path);

        byte[] bytes = File.ReadAllBytes(path);
        Mat mat = Cv2.ImDecode(bytes, mode);
        if (mat.Empty())
        {
            mat.Dispose();
            throw new InvalidDataException("Dosya geçerli bir görüntü değil: " + Path.GetFileName(path));
        }
        return mat;
    }

    public static void SaveImage(string path, Mat image)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        Cv2.ImEncode(".png", image, out byte[] bytes);
        File.WriteAllBytes(path, bytes);
    }

    public static Mat ToGray(Mat src)
    {
        var gray = new Mat();
        if (src.Channels() == 1)
            src.CopyTo(gray);
        else if (src.Channels() == 4)
            Cv2.CvtColor(src, gray, ColorConversionCodes.BGRA2GRAY);
        else
            Cv2.CvtColor(src, gray, ColorConversionCodes.BGR2GRAY);
        return gray;
    }

    /// <summary>
    /// Yüz bölgesini keser, gri tona çevirir, histogram eşitler ve
    /// tanıma için sabit boyuta getirir.
    /// </summary>
    public static Mat PrepareFace(Mat frame, Rect faceRect)
    {
        Rect safe = faceRect.Intersect(new Rect(0, 0, frame.Width, frame.Height));
        using var roi = new Mat(frame, safe);
        using var gray = ToGray(roi);
        return NormalizeFace(gray);
    }

    /// <summary>Gri tonlu bir yüz görüntüsünü eğitim/tahmin formatına getirir.</summary>
    public static Mat NormalizeFace(Mat grayFace)
    {
        var resized = new Mat();
        Cv2.Resize(grayFace, resized, new CvSize(FaceSize, FaceSize));
        Cv2.EqualizeHist(resized, resized);
        return resized;
    }
}
