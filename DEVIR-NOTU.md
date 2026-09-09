# TraLive — yeniden başlama notu

**9 Eylül 2026 — kullanıcı isteğiyle duraklatıldı.** Yeni geliştirmeye kullanıcı yeniden başlatana kadar devam edilmeyecek. Depo silinmedi veya arşivlenmedi; özel kalması isteniyor.

## Neyi yapmaya çalışıyoruz?

TraLive, Windows'ta seçilen ekran alanını okuyup kullanıcının diline çeviren C#/.NET/WPF masaüstü uygulaması. Asıl kullanım örneği GTA 5 gibi oyunlardaki İngilizce altyazıları Türkçe takip etmek.

Kullanıcının kabul edilen ürün tercihleri:

- Sade, modern arayüz; gereksiz teknik alanlar veya API anahtarı soruları yok.
- İlk açılış İngilizce; kullanıcı arayüz dilini seçiyor. Şu anda 10 arayüz dili var.
- Kullanıcı kaynak/hedef dili seçip gerekli yerel modelleri indiriyor. Paketler silinebiliyor, yeniden adlandırılabiliyor ve yeniden indirilebiliyor.
- Diğer uygulamalar üzerinde küçük kontrol menüsü: çeviriyi başlat/durdur, alan seç, ana pencereyi aç, tamamen çık.
- Yazı görünümü, konum, zamanlama ve kısayollar ayarlanabilir.
- GitHub özel deposu: https://github.com/fikrethn/TraLive ; çalışma dalı `main`.

## Bırakıldığı nokta

Son uygulama sürümü **0.2.1**. Uygulama kodunun son commit'i `d216acb` — `Fix incremental subtitles and preserve game overlay visibility`. İlk kaynak aktarımı `df7c09b`. Bu devir notu bunlardan sonra ayrı bir dokümantasyon commit'iyle eklendi.

Kullanıcı gerçek kullanımda parçalı gelen yazıların düzgün çevrilmediğini, çok sayıda yazım/çeviri hatası olduğunu ve GTA 5 açıkken uygulamanın görünmediğini bildirdi. Bunun üzerine aşağıdaki düzeltmeler uygulandı, ancak **kullanıcıdan düzelmiş deneyim onayı alınmadı**. Kullanıcının son kararı projeyi şimdilik bırakmak oldu. Yeni oturumda “her şey çözüldü” varsayımıyla başlanmamalı.

### Uygulanmış düzeltmeler

- Ekran yakalama/OCR ve model çevirisi iki ayrı iş olarak çalışıyor. Yavaş çeviri yeni yazıların okunmasını durdurmuyor.
- `SubtitleBuffer`: büyüyen metni kısa süre bekletiyor; en az iki kelimelik örtüşen devamları birleştiriyor; ilgisiz replikleri birleştirmiyor. Eski sonuçlar güncel altyazının üzerine yazılmıyor.
- Kısa OCR boşlukları çeviri kutusunu hemen gizlemiyor. Kalıcı kısalmalar ayrı ele alınıyor.
- Küçük yazılar Balanced modunda 1,5x, Quality modunda 2x büyütülüyor. İnce harfleri silebilen kontrast kırpması kaldırıldı.
- Model girdisi artık her noktalama işaretinde ayrı cümlelere bölünmüyor; uzun girdiler kelime sınırında bölünüyor. Quality modunda beam size 5.
- `TopmostKeeper`, görünür çeviri ve mini pencerenin z-order sırasını 500 ms aralıkla, odağı almadan yeniliyor.
- Çeviri ekranında oyun açıklaması ve tek düğmeyle TraLive oyun profili var: 200 ms tarama, 400 ms metin bekleme, 1200 ms boşluk toleransı, Quality modu ve altyazıya göre konum. Bu düğme GTA ayarlarını değiştirmiyor.

### Doğrulanmış olanlar

- Release derlemesinde **37/37 birim testi** geçti.
- Paketlenmiş uygulamada **16/16 tanılama kontrolü** geçti: gerçek yerel model, Windows OCR, sentetik konturlu küçük altyazı, geçici model kurulum/silme ve ekran → OCR → model → overlay zinciri dahil.
- Sentetik başka bir topmost pencere karşısında overlay yeniden üste çıktı; odağı almadığı ve click-through stili kontrol edildi.
- 0.2.1 taşınabilir klasör ve kurulum EXE'si üretildi. Ayrıntı: [TEST-REPORT.md](TEST-REPORT.md).

### Açık kalanlar ve sınırlar

1. **Gerçek çeviri kalitesi hâlâ açık.** Aynı küçük English → Turkish 1.5 modeli kullanılıyor; yeni bir model eğitilmedi/değiştirilmedi. Akış düzeltmesi, modelin argo, özel isim ve bağlam hatalarını bütünüyle çözmez. Kullanıcı belirli bir hatalı cümleyi hatırlamadı; bire bir karşılaştırma yapılamadı.
2. **Gerçek GTA görünürlüğü doğrulanmadı.** Kullanıcı önce Fullscreen kullandığını, sonra Windowed Borderless'a geçtiğini bildirdi. Yeni TraLive açıldı ve oyun profili ekranı incelendi. Kullanıcı Esc ile Computer Use'u durdurdu; bundan sonra UI kontrolü yapılmadı. Profil düğmesinin uygulandığı veya canlı oyun altyazılarının düzgün gösterildiği doğrulanmadı.
3. Normal WPF pencereleri için **exclusive fullscreen desteği vaat edilmiyor**. Çerçevesiz/pencereli mod gerekiyor. Oyuna enjeksiyon/hook eklenmedi. GTA sürecinin çalışıyor olması veya sentetik topmost testinin geçmesi tek başına oyun üstünde görünürlük kanıtı değil.
4. Son görülen yakalama alanı genişti (1723 × 220); oyun HUD'ı/metin dışı görüntü OCR'a karışabilir. Yeniden başlarken gerçek altyazı varken alanı daraltarak karşılaştır.
5. Windows OCR kaynak dil paketleri ayrı gereksinim. Çeviri modelini indirmek Windows OCR paketini kurmuyor. İki aşamalı İngilizce ara çeviri daha yavaş; tüm dil çiftleri denenmedi.
6. GitHub Actions iş akışı eklendi; bu oturumlarda uzak CI sonucunun başarılı olduğu doğrulanmadı. Yerel testler ve push doğrulandı.

## Kod haritası

| Konu | Dosya |
|---|---|
| Paralel OCR/çeviri, güncel sonuç seçimi | `src/TraLive.Core/TranslationPipeline.cs` |
| Parçalı altyazı birleştirme ve bekleme | `src/TraLive.Core/SubtitleBuffer.cs` |
| OCR görüntü hazırlama | `src/TraLive/Infrastructure/WindowsOcrService.cs` |
| Yerel Python süreci ve iptal | `src/TraLive/Infrastructure/LocalTranslationService.cs` |
| CTranslate2/SentencePiece çeviri | `runtime/translate.py` |
| Model indirme, doğrulama, kurulum | `src/TraLive/Infrastructure/LanguageModelStore.cs` |
| Overlay ve konum | `src/TraLive/UI/OverlayWindow.cs` |
| Mini menü ve üstte kalma | `src/TraLive/UI/FloatingControls.cs`, `src/TraLive/Infrastructure/TopmostKeeper.cs` |
| Ekranlar ve oyun profili | `src/TraLive/UI/MainWindow.cs`, `MainViewModel.cs`, `SettingsView.cs` |
| Arayüz metinleri | `src/TraLive/Assets/locales.tsv` (ayırıcı `\|`, anahtar + 10 dil) |
| Birim / Windows entegrasyon kontrolleri | `tests/TraLive.Tests`, `src/TraLive/Diagnostics.cs` |

## Yeniden çalıştırma

Windows x64, .NET 10 SDK ve hazırlama aşaması için pip içeren Python gerekiyor. Son yerel SDK `.tools/dotnet/dotnet.exe` altında 10.0.400 idi. `global.json` ve build betiği sürüm seçimini yapıyor.

```powershell
./scripts/prepare-runtime.ps1
./scripts/build.ps1
# Inno Setup kuruluysa:
./scripts/build.ps1 -Installer
```

- Taşınabilir uygulama: `artifacts/TraLive-win-x64/TraLive.exe`; yanındaki `runtime` klasörü zorunlu.
- Kurulum: `artifacts/TraLive-Setup.exe`.
- Test: `dotnet test TraLive.slnx -c Release` (gerekirse yerel `.tools/dotnet/dotnet.exe` ile).
- Gerçek model tanılaması:

```powershell
./artifacts/TraLive-win-x64/TraLive.exe --self-test --model-archive C:/Models/translate-en_tr-1_5.argosmodel
```

Son makinede test arşivi `.tools/models/en-tr.argosmodel` konumundaydı. Yeni makinede mevcut olduğu varsayılmamalı. Tanılama sonucu çalıştırılabilir dosyanın yanındaki `self-test-results.json` dosyasına yazılıyor; fixture pencereleri açabilir, kullanıcı oyun oynarken buna dikkat et.

Git büyük dosyaları içermez: `.tools`, `artifacts`, `runtime/python`, indirilen modeller ve kullanıcı verileri dışlanır. Yalnızca repo klonlamak hazır EXE/model sağlamaz; hazırlama betikleriyle yeniden oluşturulur. Son ölçüm: ortak motor yaklaşık 151 MB, .NET dahil uygulama yaklaşık 198 MB, English → Turkish paketi 125 MB indirme / 134 MB kurulu. Inno Setup'ın yerel kullanılan sürümü 6.7.3 non-commercial modundaydı; ticari dağıtım için lisans değerlendirmesi gerekir.

Ayarlar ve dil paketleri `%LOCALAPPDATA%/TraLive` altında. Kullanıcının mevcut ayarlarını/modelini sıfırlamadan önce oku ve gerektiğinde yedekle. Anahtar, günlük, kişisel ayar veya yakalanan kullanıcı metnini otomatik olarak Git'e ekleme. Eski bulut sağlayıcı sınıfları yalnızca uyumluluk/test amacıyla hâlâ kodda; normal uygulama yerel motora bağlı.

## Kullanıcı yeniden başlatırsa ilk iş sırası

1. Bu notu ve test raporunu oku; `git status`, sürüm ve uzak depo durumunu kontrol et. Kullanıcının hâlâ aynı hedefi istediğini güncel mesajından belirle.
2. Önce gerçek örnek topla: ekrandaki İngilizce altyazı, OCR'ın okuduğu metin, Türkçe sonuç ve görünme süresi. Verileri kullanıcının izni olmadan paylaşma. OCR hatasıyla model hatasını ayır.
3. Bir tam cümle, harf harf büyüyen yazı, kayan iki satır, hızlı replik değişimi ve kısa boşluk için yeniden üretilebilir fixture oluştur. Mevcut testlerin gerçek şikâyeti temsil edip etmediğini değerlendir.
4. GTA Windowed Borderless'ta dar altyazı alanıyla mini menü, çeviri kutusu, Alt-Tab, odak ve durdurma davranışını kullanıcıyla doğrula. Exclusive fullscreen için destek varmış gibi davranma.
5. Tam ve doğru OCR metni hâlâ kötü çevriliyorsa alternatif yerel model/çalışma motorunu Türkçe kalite, gecikme, RAM/disk ve lisans açısından ölç. Sırf beam size artırmanın sorunu çözeceğini varsayma.
6. Sonuçları ölçerek gerekli düzeltmeyi yap; birim testleri, paketlenmiş uygulama kontrolü ve gerçek oyun kabul denemesinden sonra bu notu güncelle ve özel `main` dalına push et.

**Şu anda yeni özellik veya otomatik arka plan geliştirmesi planlanmış değil. Yeniden başlatma kararını kullanıcı verecek.**
