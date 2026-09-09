# TraLive 0.2.1 doğrulama

9 Eylül 2026 düzeltmeleri: parçalı altyazı tamponu, OCR/çeviri eşzamanlılığı, eski sonuç eleme, kısa boşluk toleransı, OCR ölçekleme, kelime sınırında model girdisi bölme ve odak almadan z-order yenileme eklendi.

Sonuç: **37/37 birim testi**, **16/16 paketlenmiş uygulama kontrolü** geçti. 0.2.1 taşınabilir sürüm ve Inno Setup paketi derlendi.

Yeni doğrulamalar: büyüyen metin, örtüşen devam, ayrı replikler, rakam değişimi, geçici ve kalıcı kısalmalar, kısa/uzun boşluklar, sürekli yazıda bekleme sınırı; yavaş çeviri sırasında yakalamanın devam etmesi ve eski sonucun gösterilmemesi. Sentetik oyun arka planında küçük beyaz konturlu metin Balanced ve Quality modunda okundu. Overlay, başka bir topmost test penceresinin üzerine geri çıktı; keyboard focus değişmedi, click-through/no-activate stilleri korundu. Gerçek yerel modelle ekran → OCR → çeviri → overlay testi geçti.

GTA 5'in açık olduğu görüldü; kullanıcı önce Fullscreen kullandığını, ardından Windowed Borderless'a geçtiğini bildirdi. Yeni sürüm açıldı ve oyun profili ekranı incelendi. Kullanıcı Esc ile Computer Use kontrolünü durdurduğundan oyun üzerinde canlı görünürlük/altyazı doğrulaması tamamlanmadı; profil düğmesinin uygulandığı doğrulanmadı. Exclusive fullscreen'in düzeltildiği iddia edilmiyor. Kullanıcı belirli bir hatalı cümle hatırlamadığından bire bir kullanıcı örneğiyle karşılaştırma yapılamadı. Aşağıdaki bölüm önceki sürümün doğrulama kaydıdır.

Tarih: 8 Eylül 2026. Yerel Windows x64, .NET SDK 10.0.400.

- Release: **26/26** xUnit testi geçti. Metin normalizasyonu, önbellek, iptal/tekrar davranışı, ayar sınırları, dil kataloğu doğrudan/İngilizce üzerinden rota, sürüm seçimi ve güvensiz katalog girdileri.
- Uygulama tanılaması: **14/14** kontrol geçti. Gerçek English → Turkish 1.5 arşivinin geçici dizine kurulması, manifest, iptal edilmiş kurulumun mevcut paketi koruması, yeniden adlandırma, yerel CPU çevirisi, güvensiz yollar/zip traversal reddi ve paket silme.
- Windows OCR sentetik görüntüyü üç işleme modunda okudu. Gerçek ekran yakalama → Windows OCR → CTranslate2 → görünür overlay → durdurma zinciri geçti. `You need to get out of here.` için model çıktısı `Buradan çıkmak zorundasınız.` oldu. Model testindeki HTTP handler yalnızca yerel arşiv dosyasını sunar; çeviri çağrısı ağa gitmez.
- Eski sağlayıcı/DPAPI uyumluluk kontrolleri de sentetik anahtarlarla ve bellek içi HTTP stub'larıyla geçti; normal uygulama bulut sağlayıcılarını kullanmaz.
- Computer Use görsel kontrolü: İngilizce karşılama, 10 arayüz dili seçimi, Türkçeye geçiş, ana ekran, Diller ekranı ve açılır ayar bölümleri. İlk kontrolde ProgressBar'ın salt okunur özelliğine iki yönlü bağlanması nedeniyle görülen hata, OneWay binding ile düzeltildi ve akış yeniden kontrol edildi.
- Uygulamanın gerçek indirme düğmesiyle English → Turkish paketi indirildi ve hazır durumuna geçti. İndirme 124,7 MB; kurulmuş seçili model dosyaları 134,2 MB.
- Ayarlar ekranından yerel test: `Hello, welcome to TraLive.` → `Merhaba, TraLive'a hoş geldiniz.`

## Sınırlar

Tüm dil modelleri indirilip kalite açısından denenmedi. Katalogdaki destek ve rota doğrulaması, her dil çiftinin çeviri kalitesine garanti değildir. İngilizce kaynak OCR test edildi; diğer kaynak diller ilgili Windows OCR paketlerini gerektirir. Bu makinede varsayılan kısayol kombinasyonunda çakışma uyarısı gözlendi; uygulama durumu bildirir ve Ayarlar'dan değiştirmeye izin verir. Ekran düğmeleri bağımsız çalışır.

Tanılama komutu ve çıktı konumu README içinde açıklanmıştır. Gerçek kullanıcı verileri veya anahtarlar test/depoya dahil edilmedi.
