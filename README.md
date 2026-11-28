# YMH219-FaceRecognition — OpenCV ile Yüz Algılama ve Tanıma

Nesne Tabanlı Programlama dersi **7. Ödev** kapsamında hazırlanmış bir Windows Forms uygulaması.
Kameradan veya dosyadan alınan görüntüde yüz bölgeleri **Haar cascade** ile tespit edilir,
öğrencinin oluşturduğu küçük yerel örnek küme ile eğitilen **LBPH** tanıyıcısı ile etiketlenir.

> ⚠ **Kapsam ve güvenlik sınırı:** Bu çalışma yalnızca ders kapsamında, yerel ve gönüllü
> örneklerle yapılmıştır. Kamuya açık alanlarda izinsiz kimlik takibi, gizli görüntü toplama
> veya gerçek kişileri uzaktan izlemeye yönelik kullanım amaçlanmamıştır. Yüz örnekleri
> (`Data/` klasörü) `.gitignore` ile depo dışında tutulur.

## Ekran Görüntüleri

| Kamera ile tanıma | Eğitim verisi ekleme |
|---|---|
| ![Ana ekran](docs/screenshots/ana-ekran.png) | ![Yüz ekleme](docs/screenshots/yuz-ekleme.png) |

> Ekran görüntülerinde gerçek kişi yerine programla çizilmiş **kurgusal karakterler** (Deniz ve Kaan)
> kullanılmıştır. Görseller `docs/ornek-gorseller/` klasöründedir; uygulamayı denemek için
> **Görüntü Seç** ile açılıp **Yüz Ekle** ile eğitim verisi olarak kullanılabilir.

## Özellikler

**Asgari gereksinimler**
- Kamera görüntüsü veya seçilen resim uygulama içinde (PictureBox) gösterilir.
- Algılanan yüzler dikdörtgen ile işaretlenir.
- En az iki etiket ile LBPH tanıma gösterimi (gönüllü örnekler veya kendi yüzünüzün farklı örnekleri).
- Tahmin edilen etiket ve güven skoru (ve LBPH mesafesi) arayüzde gösterilir.
- **Kamera Başlat/Durdur** ve **Görüntü Seç** işlevleri.
- Kamera açılamadığında veya model dosyası bulunamadığında kullanıcıya hata mesajı gösterilir.

**İsteğe bağlı geliştirmeler (hepsi eklendi)**
- Algılanan yüzleri ayrı klasöre kaydetme (`Data/Captures`, saniyede en fazla bir kayıt).
- Aynı karede birden fazla yüzü işaretleme ve listeleme.
- Basit eğitim/veri ekleme ekranı (tekli / 5'li seri çekim, etiket silme).

## Kullanılan Teknolojiler

| Teknoloji | Kullanım |
|---|---|
| C# / .NET 10, Windows Forms | Arayüz |
| [OpenCvSharp4](https://github.com/shimat/opencvsharp) (NuGet) | OpenCV sarmalayıcısı |
| OpenCvSharp4.runtime.win | Yerel OpenCV kütüphaneleri (face modülü dahil) |
| OpenCvSharp4.Extensions | `Mat` → `Bitmap` dönüşümü |
| Haar cascade (`haarcascade_frontalface_default.xml`) | Yüz algılama |
| LBPH Face Recognizer (`OpenCvSharp.Face`) | Yüz tanıma |

## Proje Yapısı

```
YMH219-FaceRecognition/
├── Program.cs
├── Forms/
│   ├── MainForm.cs            # Ana ekran: kamera/görüntü, sonuçlar, eğitim, seçenekler
│   └── AddFaceForm.cs         # Eğitim verisi ekleme ekranı
├── Services/
│   ├── CameraService.cs       # Arka planda kamera okuma (VideoCapture)
│   ├── FaceDetector.cs        # Haar cascade ile yüz algılama
│   ├── FaceRecognizerService.cs  # LBPH eğitimi ve tahmin, RecognitionResult
│   ├── FaceAnalyzer.cs        # Algılama + tanımayı birleştirir
│   ├── FaceDataStore.cs       # Data/Faces/<etiket>/*.png örnek kümesi
│   ├── OverlayRenderer.cs     # Dikdörtgen ve etiket çizimi (Türkçe karakter destekli)
│   └── ImageUtils.cs          # Unicode yol destekli okuma/yazma, yüz ön işleme
└── Models/
    └── haarcascade_frontalface_default.xml
```

## Çalıştırma Adımları

1. **Gereksinimler:** Windows 10/11, [.NET 10 SDK](https://dotnet.microsoft.com/download), (isteğe bağlı) Visual Studio 2022+.
2. Depoyu klonlayın:
   ```powershell
   git clone https://github.com/<kullanici-adi>/YMH219-FaceRecognition.git
   cd YMH219-FaceRecognition
   ```
3. `Models/haarcascade_frontalface_default.xml` dosyasının bulunduğundan emin olun.
   Yoksa [OpenCV deposundan](https://github.com/opencv/opencv/tree/4.x/data/haarcascades) indirip `Models/` klasörüne koyun.
4. Çalıştırın:
   ```powershell
   dotnet run
   ```
   veya Visual Studio'da `YMH219-FaceRecognition.csproj` dosyasını açıp **F5**.

## Kullanım

1. **Kamerayı Başlat** (veya **Görüntü Seç** ile `docs/ornek-gorseller/` içinden bir resim) — yüzler dikdörtgenle işaretlenir.
2. **Yüz Ekle** → etiket adı yazın (ör. `Ahmet`) → **Örnek Ekle** / **5 Örnek Ekle**.
   Farklı açı ve ışıkta her etiket için 10+ örnek önerilir. İkinci etiket için tekrarlayın.
3. Pencere kapanınca model otomatik eğitilir (ya da **Modeli Eğit**).
4. Tanınan yüzler yeşil, tanınmayanlar turuncu ("Bilinmeyen") gösterilir.
   **Bilinmeyen eşiği** kaydırıcısı ile hassasiyet ayarlanabilir.

### Güven skoru hakkında
LBPH bir *mesafe* değeri döndürür (küçük = daha benzer). Arayüzde gösterilen yüzde
`100 - mesafe` ile hesaplanan yaklaşık bir değerdir; mesafe eşiğin üstündeyse sonuç
"Bilinmeyen" kabul edilir.

## Hata Yönetimi

| Durum | Davranış |
|---|---|
| Kamera açılamıyor / bağlantı kesildi | Açıklayıcı hata mesajı, kamera durdurulur |
| Model (.xml) dosyası yok veya bozuk | Açılışta uyarı, durum çubuğunda "Model yüklenmedi", "Model Dosyası Seç" ile yükleme |
| Geçersiz resim dosyası | Hata mesajı |
| Eğitim verisi yok | Uyarı mesajı |
| Türkçe karakterli dosya yolları | `ImDecode/ImEncode` ile desteklenir |
