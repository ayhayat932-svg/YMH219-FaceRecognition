using OpenCvSharp;
using OpenCvSharp.Extensions;
using YMH219_FaceRecognition.Services;

namespace YMH219_FaceRecognition.Forms;

/// <summary>
/// Eğitim verisi ekleme ekranı: etiket seçilir/yazılır ve o anki görüntüdeki
/// en büyük yüz örnek olarak kaydedilir.
/// </summary>
public sealed class AddFaceForm : Form
{
    private readonly FaceDataStore _store;
    private readonly Func<Mat?> _faceProvider;

    private readonly ComboBox _cmbLabel = new() { DropDownStyle = ComboBoxStyle.DropDown, Width = 220 };
    private readonly PictureBox _picPreview = new()
    {
        Size = new System.Drawing.Size(150, 150),
        SizeMode = PictureBoxSizeMode.Zoom,
        BorderStyle = BorderStyle.FixedSingle,
        BackColor = Color.Black
    };
    private readonly ListBox _lstLabels = new() { Width = 220, Height = 150 };
    private readonly Button _btnCapture = new() { Text = "Örnek Ekle", Width = 220, Height = 32 };
    private readonly Button _btnBurst = new() { Text = "5 Örnek Ekle (seri çekim)", Width = 220, Height = 32 };
    private readonly Button _btnDelete = new() { Text = "Seçili Etiketi Sil", Width = 220, Height = 28 };
    private readonly Button _btnClose = new() { Text = "Kapat", Width = 220, Height = 32, DialogResult = DialogResult.OK };
    private readonly Label _lblStatus = new() { AutoSize = false, Width = 390, Height = 36, ForeColor = Color.DimGray };

    /// <summary>Bu pencerede eklenen toplam örnek sayısı.</summary>
    public int SamplesAdded { get; private set; }

    public AddFaceForm(FaceDataStore store, Func<Mat?> faceProvider)
    {
        _store = store;
        _faceProvider = faceProvider;

        Text = "Eğitim Verisi Ekle";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);
        Font = new Font("Segoe UI", 9.5f);
        AcceptButton = _btnCapture;
        CancelButton = _btnClose;

        var info = new Label
        {
            AutoSize = true,
            MaximumSize = new System.Drawing.Size(390, 0),
            Text = "Etiket adını yazın (ör. \"Ahmet\") veya listeden seçin, ardından kameraya bakarak " +
                   "farklı açılardan örnek ekleyin. Her etiket için 10+ örnek önerilir.\n" +
                   "Yalnızca rızası olan kişilerin yüzlerini ekleyin."
        };

        var left = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
        left.Controls.Add(new Label { Text = "Son eklenen örnek:", AutoSize = true });
        left.Controls.Add(_picPreview);

        var right = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
        right.Controls.Add(new Label { Text = "Etiket:", AutoSize = true });
        right.Controls.Add(_cmbLabel);
        right.Controls.Add(_btnCapture);
        right.Controls.Add(_btnBurst);
        right.Controls.Add(new Label { Text = "Kayıtlı etiketler (örnek sayısı):", AutoSize = true });
        right.Controls.Add(_lstLabels);
        right.Controls.Add(_btnDelete);
        right.Controls.Add(_btnClose);

        var columns = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false };
        columns.Controls.Add(left);
        columns.Controls.Add(right);

        var root = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Fill };
        root.Controls.Add(info);
        root.Controls.Add(columns);
        root.Controls.Add(_lblStatus);
        Controls.Add(root);

        _btnCapture.Click += (_, _) => CaptureSamples(1);
        _btnBurst.Click += async (_, _) => await CaptureBurstAsync(5);
        _btnDelete.Click += (_, _) => DeleteSelectedLabel();
        _lstLabels.SelectedIndexChanged += (_, _) =>
        {
            if (_lstLabels.SelectedItem is LabelItem item)
                _cmbLabel.Text = item.Name;
        };

        RefreshLabels();
    }

    private string? GetLabelOrWarn()
    {
        string label = FaceDataStore.SanitizeLabel(_cmbLabel.Text);
        if (label.Length > 0)
            return label;

        MessageBox.Show(this, "Lütfen bir etiket adı girin.", "Etiket gerekli",
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
        _cmbLabel.Focus();
        return null;
    }

    /// <returns>Örnek eklendiyse true.</returns>
    private bool CaptureSamples(int count, bool quiet = false)
    {
        string? label = GetLabelOrWarn();
        if (label is null) return false;

        using Mat? face = _faceProvider();
        if (face is null)
        {
            if (!quiet)
                MessageBox.Show(this, "Görüntüde yüz bulunamadı. Kameraya yüzünüzü net bir şekilde gösterin.",
                    "Yüz yok", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _lblStatus.Text = "Yüz bulunamadı.";
            return false;
        }

        try
        {
            for (int i = 0; i < count; i++)
                _store.AddSample(label, face);

            SamplesAdded += count;
            ShowPreview(face);
            _lblStatus.Text = $"\"{label}\" etiketine örnek eklendi. Toplam: {_store.CountSamples(label)}";
            RefreshLabels(label);
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Örnek kaydedilemedi:\n" + ex.Message, "Hata",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    private async Task CaptureBurstAsync(int count)
    {
        if (GetLabelOrWarn() is null) return;

        _btnCapture.Enabled = _btnBurst.Enabled = false;
        int added = 0;
        try
        {
            for (int i = 0; i < count; i++)
            {
                if (CaptureSamples(1, quiet: true)) added++;
                await Task.Delay(400); // her örnek farklı bir kare olsun
            }
        }
        finally
        {
            _btnCapture.Enabled = _btnBurst.Enabled = true;
        }

        _lblStatus.Text = $"Seri çekim tamamlandı: {added}/{count} örnek eklendi.";
    }

    private void DeleteSelectedLabel()
    {
        if (_lstLabels.SelectedItem is not LabelItem item) return;

        var answer = MessageBox.Show(this,
            $"\"{item.Name}\" etiketi ve {item.Count} örneği silinsin mi?",
            "Etiketi sil", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes) return;

        try
        {
            _store.DeleteLabel(item.Name);
            SamplesAdded++; // modelin yeniden eğitilmesi için değişiklik say
            RefreshLabels();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Silinemedi:\n" + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ShowPreview(Mat face)
    {
        Image? old = _picPreview.Image;
        _picPreview.Image = face.ToBitmap();
        old?.Dispose();
    }

    private void RefreshLabels(string? select = null)
    {
        _lstLabels.Items.Clear();
        _cmbLabel.Items.Clear();
        foreach (string name in _store.GetLabels())
        {
            var item = new LabelItem(name, _store.CountSamples(name));
            _lstLabels.Items.Add(item);
            _cmbLabel.Items.Add(name);
            if (name == select) _lstLabels.SelectedItem = item;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _picPreview.Image?.Dispose();
        base.Dispose(disposing);
    }

    private sealed record LabelItem(string Name, int Count)
    {
        public override string ToString() => $"{Name}  ({Count})";
    }
}
