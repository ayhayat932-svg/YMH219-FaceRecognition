using OpenCvSharp;

namespace YMH219_FaceRecognition.Services;

/// <summary>
/// Yerel örnek kümeyi diskte tutar. Yapı:
///   Data/Faces/&lt;etiket&gt;/&lt;zaman&gt;.png
/// Her alt klasör bir kişi/etiket, içindeki her resim bir örnektir.
/// </summary>
public sealed class FaceDataStore
{
    private static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".bmp"];

    public string RootDirectory { get; }

    public FaceDataStore(string rootDirectory)
    {
        RootDirectory = rootDirectory;
        Directory.CreateDirectory(RootDirectory);
    }

    public IReadOnlyList<string> GetLabels() =>
        Directory.GetDirectories(RootDirectory)
            .Select(Path.GetFileName)
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n!)
            .OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    public int CountSamples(string label)
    {
        string dir = Path.Combine(RootDirectory, label);
        return Directory.Exists(dir) ? GetImageFiles(dir).Count() : 0;
    }

    public int TotalSamples => GetLabels().Sum(CountSamples);

    /// <summary>Hazırlanmış (gri, 100x100) yüz görüntüsünü etiket klasörüne kaydeder.</summary>
    public string AddSample(string label, Mat preparedFace)
    {
        string safeLabel = SanitizeLabel(label);
        if (safeLabel.Length == 0)
            throw new ArgumentException("Etiket adı boş olamaz.", nameof(label));

        string path = Path.Combine(RootDirectory, safeLabel, $"{DateTime.Now:yyyyMMdd_HHmmss_fff}.png");
        ImageUtils.SaveImage(path, preparedFace);
        return path;
    }

    public void DeleteLabel(string label)
    {
        string dir = Path.Combine(RootDirectory, label);
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    public IEnumerable<(string Label, string Path)> GetAllSamples()
    {
        foreach (string label in GetLabels())
            foreach (string file in GetImageFiles(Path.Combine(RootDirectory, label)))
                yield return (label, file);
    }

    public static string SanitizeLabel(string label)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        string cleaned = new(label.Trim().Where(c => !invalid.Contains(c)).ToArray());
        return cleaned.Trim('.', ' ');
    }

    private static IEnumerable<string> GetImageFiles(string dir) =>
        Directory.EnumerateFiles(dir)
            .Where(f => ImageExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()));
}
