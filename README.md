# TraLive 0.2.1

> **Durum: geliştirme duraklatıldı (9 Eylül 2026).** Yeniden başlarken önce [DEVIR-NOTU.md](DEVIR-NOTU.md) dosyasını oku. Testlerin geçmesi, gerçek oyun deneyiminin kullanıcı tarafından onaylandığı anlamına gelmiyor; çeviri kalitesi ve GTA 5 üzerinde canlı doğrulama hâlâ açık konular.

Windows için yerel ekran çevirisi. Seçilen alan Windows OCR ile okunur, bilgisayardaki CTranslate2 modeliyle çevrilir ve tıklamaları geçiren bir altyazı penceresinde gösterilir. API anahtarı, hesap veya ücretli servis gerekmez.

## Kullanım

1. `TraLive-Setup.exe` ile kur veya taşınabilir klasördeki `TraLive.exe` dosyasını aç. Taşınabilir sürümde `runtime` klasörünü uygulamanın yanında tut.
2. İlk açılış İngilizcedir. İngilizce, Türkçe, Almanca, Fransızca, İspanyolca, İtalyanca, Portekizce, Rusça, Arapça veya Japonca arayüz seç.
3. Kaynak ve hedef dili seçip **Dilleri indir** düğmesine bas. Model boyutu ağ bağlantısı izin verdiğinde indirmeden önce gösterilir. Doğrudan model bulunmayan desteklenen çiftlerde İngilizce üzerinden iki model indirilir. Modeller yönlüdür: İngilizce → Türkçe, Türkçe → İngilizce'den ayrı bir pakettir.
4. **Alan seç** ile bir monitörde dikdörtgen çiz. Enter onaylar, Esc iptal eder. **Çeviriyi başlat** düğmesine bas.
5. Küçük menüden başlat/durdur, alan seç, ana ekranı aç veya tamamen çık. Tutma yerinden sürükleyerek menüyü taşı. Varsayılan kısayollar: `Ctrl+Shift+L`, `Ctrl+Shift+R`.

**Diller** ekranı kurulu paketlerin boyutunu gösterir; adını değiştirme, yeniden indirme/güncelleme ve silme işlemlerini içerir. Katalog yenilemesi yeni paket sürümlerini kontrol eder. **Ayarlar** altında arayüz dili, altyazı yazı tipi, boyut, renk, opaklık, konum, tarama aralığı, işleme modu, önbellek ve kısayollar değiştirilebilir. Değişiklikleri Kaydet ile uygula. Çeviri çalışırken yapılandırma kilitlenir.

## Gereksinimler ve boyut

### GTA 5 ve hareketli altyazılar

Oyunun **Settings → Graphics → Screen Type** ayarını **Windowed Borderless** yap. Exclusive fullscreen, normal masaüstü pencerelerini gizleyebilir; TraLive bu modu oyun içine kod enjekte ederek aşmaz. Çeviri ekranındaki **Oyun oynarken → Oyun altyazısı ayarlarını uygula** seçeneği TraLive için 200 ms tarama, 400 ms metin bekleme, 1200 ms kısa boşluk toleransı ve kaliteli OCR/çeviri ayarını uygular. Oyunun ekran modunu değiştirmez. Alan seçiminde minimap, görev sayacı ve diğer HUD öğelerini dışarıda bırak.

OCR ve çeviri ayrı çalışır; çeviri sürerken yeni altyazılar okunmaya devam eder. Büyüyen yazılar kısa süre bekletilir, en az iki kelimelik örtüşen devamlar birleştirilir. İlgisiz replikler birleştirilmez. Eski bir yazının geç gelen sonucu yenisinin üstüne basılmaz. Metin bekleme ve boşluk toleransı Ayarlar → Performans altında değiştirilebilir. Birbirinden tamamen kopuk parçalar güvenilir biçimde ilişkilendirilemez; uygulama bu durumda eksik kelime uydurmaz.

Çeviri ve küçük menü pencerelerinin üstte kalma sırası, oyun odağı alınmadan yenilenir. Bu, çerçevesiz/pencereli uygulamalar içindir; exclusive fullscreen desteği anlamına gelmez. [Microsoft: fullscreen ve overlay davranışı](https://devblogs.microsoft.com/directx/demystifying-full-screen-optimizations/).

Küçük yazılar OCR öncesinde büyütülür; ince harf çizgilerini silebilen yüksek kontrast işlemi kaldırılmıştır. Kalite modunda daha geniş beam search kullanılır. Yerel model aynı kaldığı için bütün yazım, argo, özel isim veya anlam hatalarının giderildiği iddia edilmez.

- Windows 10 2004+ veya Windows 11, x64. Ayrı Python veya .NET kurulumu gerekmez; çalışma dosyaları dağıtıma dahildir.
- Kaynak dil için Windows OCR dil paketi gerekir. Eksikse uygulama Windows dil ayarlarına bağlantı gösterir. Çeviri modeli indirmek Windows OCR dil paketini kurmaz.
- Ortak yerel motor yaklaşık 151 MB; uygulamanın .NET dahil dosyaları yaklaşık 198 MB. İngilizce → Türkçe modeli yaklaşık 125 MB indirilir, kurulumda yaklaşık 134 MB tutar. Boyutlar sürüm ve dil çiftine göre değişir. Kurulum sırasında geçici arşiv/açma alanı da gerekir.
- Çeviri CPU üzerinde çalışır; GPU zorunlu değildir. İlk cümle model yüklenmesi nedeniyle daha yavaş olabilir. İki model kullanan çeviri yönlerinde gecikme artabilir. Model kalitesi özellikle uzun, bağlamsız veya OCR hatalı metinde değişir.
- Model/katalog indirmeleri internete ihtiyaç duyar. Kurulu modellerle çeviri yereldir. OCR metni veya ekran görüntüsü çeviri servisine gönderilmez. Boyut kontrolü yalnızca model sunucusuna HEAD isteğidir.
- Korumalı video, güvenli masaüstü ve bazı tam ekran uygulamalar yakalanamayabilir.

## Veriler

Ayarlar ve dil paketleri `%LOCALAPPDATA%/TraLive` altında tutulur. Geçmiş varsayılan kapalıdır; açıldığında Windows kullanıcısına bağlı DPAPI ile şifrelenir. Tanılama günlüğünde ekran metni, çeviri metni veya kimlik bilgisi tutulmaz. Modeli Diller ekranından silmek o paketin disk alanını geri verir. Kaldırıcı kişisel ayar ve modelleri korur.

## Geliştirme

.NET 10 SDK, Windows x64 ve çalışma dosyalarını hazırlamak için pip içeren Python gerekir.

```powershell
./scripts/prepare-runtime.ps1
./scripts/build.ps1
# Inno Setup 6.7+ mevcutsa:
./scripts/build.ps1 -Installer
```

Kaynak depoda büyük çalışma dosyaları ve modeller tutulmaz. Hazırlama betiği resmi Python dağıtımını ve PyPI paketlerini indirir. Installer, güncel Inno Setup lisans koşullarına tabidir; kullanılan yerel derleyici non-commercial modundadır. Ticari dağıtım öncesinde Inno Setup lisansını değerlendir.

```powershell
dotnet test TraLive.slnx -c Release
# Gerçek yerel modelle OCR → çeviri → overlay testi:
./artifacts/TraLive-win-x64/TraLive.exe --self-test --model-archive C:/Models/translate-en_tr-1_5.argosmodel
```

Tanılama geçici test dizini kullanır, kullanıcı modellerini silmez. Sonuç çalıştırılabilir dosyanın yanında `self-test-results.json` olarak yazılır. Arşiv parametresi olmadan test, eski servis uyumluluğunu ağsız HTTP stub'larıyla da denetler; uygulamanın normal akışı yalnızca yerel motora bağlıdır.

## Bağımlılıklar

Model kataloğu: [Argos Translate package index](https://github.com/argosopentech/argospm-index). Motor: [CTranslate2](https://github.com/OpenNMT/CTranslate2), [SentencePiece](https://github.com/google/sentencepiece); eski BPE paketleri için Sacremoses ve subword-nmt. Model README/LICENSE dosyaları paket içinde mevcutsa korunur. Üçüncü taraf lisansları motor dağıtımının `runtime/python/Lib/site-packages` dizinindeki dist-info kayıtlarında bulunur. Modellerin kullanım/dağıtım koşulları model sağlayıcısına aittir.

Özel GitHub deposundaki `main` dalı ortak kaynak olacaktır. Sonraki değişiklikler test edilip commit/push ile buraya aktarılır.
