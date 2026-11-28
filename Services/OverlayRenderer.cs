using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace YMH219_FaceRecognition.Services;

/// <summary>
/// Yüz dikdörtgenlerini ve etiketleri Bitmap üzerine çizer.
/// Cv2.PutText Türkçe karakterleri (ğ, ş, ı...) çizemediği için GDI+ kullanılır.
/// </summary>
public static class OverlayRenderer
{
    private static readonly Color KnownColor = Color.LimeGreen;
    private static readonly Color UnknownColor = Color.OrangeRed;
    private static readonly Color UntrainedColor = Color.DeepSkyBlue;

    public static void Draw(Bitmap bitmap, IReadOnlyList<DetectedFace> faces)
    {
        if (faces.Count == 0) return;

        using Graphics g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;

        float scale = Math.Max(1f, bitmap.Width / 640f);
        using var font = new Font("Segoe UI", 11f * scale, FontStyle.Bold, GraphicsUnit.Pixel);

        foreach (DetectedFace face in faces)
        {
            Color color = !face.Result.IsTrained ? UntrainedColor
                        : face.Result.IsKnown ? KnownColor
                        : UnknownColor;

            var rect = new Rectangle(face.Bounds.X, face.Bounds.Y, face.Bounds.Width, face.Bounds.Height);
            using (var pen = new Pen(color, 2.5f * scale))
                g.DrawRectangle(pen, rect);

            string text = face.Result.DisplayText;
            SizeF size = g.MeasureString(text, font);
            float labelY = rect.Y - size.Height - 2;
            if (labelY < 0) labelY = rect.Bottom + 2;

            var labelRect = new RectangleF(rect.X, labelY, size.Width + 6, size.Height + 2);
            using (var bg = new SolidBrush(Color.FromArgb(200, color)))
                g.FillRectangle(bg, labelRect);
            g.DrawString(text, font, Brushes.Black, labelRect.X + 3, labelRect.Y + 1);
        }
    }
}
