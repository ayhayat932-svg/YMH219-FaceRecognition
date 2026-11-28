using OpenCvSharp;

namespace YMH219_FaceRecognition.Services;

/// <summary>
/// Kameradan arka plan iş parçacığında kare okur ve her kare için
/// <see cref="FrameCaptured"/> olayını tetikler.
/// </summary>
public sealed class CameraService : IDisposable
{
    private VideoCapture? _capture;
    private CancellationTokenSource? _cts;
    private Task? _loop;

    /// <summary>
    /// Arka plan iş parçacığında çağrılır. Verilen Mat bir sonraki karede yeniden
    /// kullanılır; saklanacaksa Clone() alınmalıdır.
    /// </summary>
    public event Action<Mat>? FrameCaptured;

    /// <summary>Kamera okuması beklenmedik şekilde durduğunda çağrılır.</summary>
    public event Action<string>? CameraFailed;

    public bool IsRunning => _loop is { IsCompleted: false };

    public void Start(int cameraIndex = 0)
    {
        if (IsRunning) return;
        Stop();

        var capture = new VideoCapture(cameraIndex, VideoCaptureAPIs.DSHOW);
        if (!capture.IsOpened())
        {
            capture.Dispose();
            throw new InvalidOperationException(
                $"Kamera ({cameraIndex}) açılamadı.\n\n" +
                "• Kameranın bağlı olduğundan emin olun.\n" +
                "• Başka bir uygulama kamerayı kullanıyor olabilir.\n" +
                "• Windows Ayarlar > Gizlilik > Kamera izinlerini kontrol edin.");
        }

        _capture = capture;
        _cts = new CancellationTokenSource();
        CancellationToken token = _cts.Token;
        _loop = Task.Run(() => ReadLoop(capture, token), token);
    }

    private void ReadLoop(VideoCapture capture, CancellationToken token)
    {
        using var frame = new Mat();
        int consecutiveFailures = 0;

        while (!token.IsCancellationRequested)
        {
            if (!capture.Read(frame) || frame.Empty())
            {
                if (++consecutiveFailures > 50)
                {
                    CameraFailed?.Invoke("Kameradan görüntü alınamıyor. Bağlantı kesilmiş olabilir.");
                    return;
                }
                Thread.Sleep(20);
                continue;
            }

            consecutiveFailures = 0;
            FrameCaptured?.Invoke(frame);
        }
    }

    public void Stop()
    {
        _cts?.Cancel();
        try { _loop?.Wait(TimeSpan.FromSeconds(2)); }
        catch (AggregateException) { /* iptal edildi */ }

        _capture?.Release();
        _capture?.Dispose();
        _cts?.Dispose();
        _capture = null;
        _cts = null;
        _loop = null;
    }

    public void Dispose() => Stop();
}
