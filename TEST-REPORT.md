# TraLive 0.2 doğrulama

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
