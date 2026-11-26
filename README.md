# Ses Atlası · Speech-to-Text ve Text-to-Speech

Türkçe ve İngilizce metni yerel Piper sesleriyle okuyan, mikrofon veya WAV dosyasındaki konuşmayı yerel Vosk modelleriyle yazıya çeviren bir Windows masaüstü uygulaması.

**Ahmed Kannavi** · Öğrenci no. **240541603** · YMH219 Nesne Tabanlı Programlama

## Kullanılan teknolojiler

C#, .NET 10, Windows Forms, NAudio 2.2.1, Vosk 0.3.38 ve yerel Piper 2023.11.14-2. Tanıma modelleri vosk-model-small-tr-0.3 ve vosk-model-small-en-us-0.15.

## Kurulum ve çalıştırma

Windows 10/11 x64 üzerinde Git ve [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) kurulu olmalıdır. PowerShell'de aşağıdaki komutları sırayla çalıştırın.

```powershell
git clone https://github.com/Ahmetkannavi/YMH219-SpeechApp.git
cd YMH219-SpeechApp
powershell -NoProfile -ExecutionPolicy Bypass -File .\Sesleri-Kur.ps1
dotnet restore .\SpeechApp.csproj
dotnet run --project .\SpeechApp.csproj -c Release
```

Visual Studio'da **.NET masaüstü geliştirme** iş yükü ve .NET 10 desteğiyle `SpeechApp.csproj` dosyasını açıp **F5** tuşuna basabilirsiniz. İlk çalıştırmadan önce aynı kurulum betiğini bir kez çalıştırın. İndirme için internet bağlantısı gerekir.

## Sesli okuma ve konuşma tanıma

- **Dil** seçimi hem tanıma modelini hem de sunulan sesleri değiştirir. Türkçe için DFKI, İngilizce için Lessac ve Amy bulunur.
- Sol alana metin yazıp **Sesli oku** düğmesine basın. **Durdur** üretimi veya oynatmayı keser. **WAV kaydet…** ile üretilen sesi istediğiniz dosyaya alabilirsiniz.
- Sağdaki **Mikrofonu aç** seçilen giriş aygıtını dinler. Durum satırı mikrofonun açıldığını bildirdiğinde konuşun. **Durdur** son bölümün tanınmasını tamamlar. **WAV aç…** kayıtlı sesi aynı tanıma hattından geçirir.
- Her iki alanın kendi **Temizle** düğmesi vardır. Kayıt izni için Windows ayarlarında masaüstü uygulamalarının mikrofona erişimine izin verin.

## Yerel modeller ve kod

Kurulum betiği Piper'ın Windows x64 motorunu, üç ONNX sesi ve iki Vosk modelini `%LOCALAPPDATA%\YMH219\SesAtlas` klasörüne indirir. Sonraki çalıştırmalar çevrimdışı yapılabilir. Mikrofon örnekleri bellekte işlenir. Sesli okumanın geçici WAV dosyası işlem sonunda silinir.

`SpeechEngine` Piper sürecini, Vosk tanıyıcısını, NAudio oynatma ve mikrofon akışını yönetir. `MainForm` aynı anda bir işlem çalıştırır ve iptal isteğini ilgili kaynağa iletir. WAV, tanımadan önce 16 kHz mono PCM’e dönüştürülür.

Motor ve model bilgileri için [Piper dağıtımı](https://github.com/rhasspy/piper/releases/tag/2023.11.14-2), [ses dosyaları ve model kartları](https://huggingface.co/rhasspy/piper-voices/tree/5ec43b186ef915a195d3ddbcfd9916e76c503c3f) ve [Vosk model kataloğu](https://alphacephei.com/vosk/models) kullanılabilir.

## Testler ve sınırlamalar

| Deneme | Cihazdaki sonuç |
|---|---|
| Türkçe WAV | DFKI ile “Merhaba dünya. Bugün hava çok güzel.” okundu ve WAV olarak kaydedildi. Vosk çıktısı `merhaba dünya bugün hava çok güzel` oldu. |
| İngilizce WAV | Amy ile “Hello world. Today is a beautiful day.” okundu ve kaydedildi. Çıktı `hello world today is a beautiful day` oldu. |
| Fiziksel mikrofon | Gerçek giriş aygıtı açıldı, ses akışı başlatıldı ve Durdur ile kapatıldı. Canlı bir insanın okuduğu referans cümleyle doğruluk ölçümü yapılmadı. |

Küçük tanıma modellerinin sonuçları konuşmacıya, ortama ve mikrofona göre değişir. Noktalama ve büyük harfler otomatik eklenmez.

## Ekran görüntüleri

![Türkçe WAV tanıma sonucu](docs/ekranlar/01-turkce.png)

![İngilizce WAV tanıma sonucu](docs/ekranlar/02-ingilizce.png)

