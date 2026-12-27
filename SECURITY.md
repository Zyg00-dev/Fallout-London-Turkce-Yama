# Güvenlik Politikası

## Güvenlik ve Gizlilik

Fallout: London Türkçe Yama, ücretsiz ve resmî olmayan bir topluluk projesidir.

Kurulum aracı:

- Tamamen çevrimdışı çalışır ve sıfır ağ çağrısı yapar.
- Telemetri veya kullanıcı takibi içermez.
- Orijinal oyun dosyalarını gömülü olarak taşımaz; yalnızca doğrulanmış yerel dosyalar üzerinde yerinde (in-place) yama uygular.
- Değişecek orijinal dosyaları `.FalloutLondon-TR` dizininde SHA-256 doğrulamasıyla yedekler ve kesinti durumunda otomatik kurtarma sağlar.
- Oyun kayıt dosyalarına ve `Documents\My Games\Fallout4` INI dosyalarına yazmaz (INI ön koşulunu yalnızca salt-okunur kontrol eder).
- Saf .NET Framework 4.x (x64) yönetilen uygulaması olarak derlenir; harici yerel DLL, geçici EXE çıkarma veya arka plan alt-işlem çalıştırma içermez.

## Dosya Güvenliği

Yayınlanan kurulum dosyalarının SHA-256 değerleri `SHA256SUMS.txt` dosyasında paylaşılır. Kurucu kaynak kodları [`src/`](./src) dizininde açıktır.

Kurulum aracı dijital olarak imzalanmamıştır. Antivirüs veya SmartScreen uyarılarıyla karşılaşırsanız dosya özetlerini `SHA256SUMS.txt` ile doğrulayın ve yalnızca resmî dağıtım adresinden indirin.

## Güvenlik Açığı Bildirimi

Bir güvenlik açığı veya şüpheli davranış tespit ettiyseniz, etkinleştirildiğinde GitHub’ın özel güvenlik açığı bildirim sistemini kullanınız:

https://github.com/Zyg00-dev/Fallout-London-Turkce-Yama/security

Genel teknik sorunlar ve çeviri geri bildirimleri için GitHub Issues bölümünü kullanabilirsiniz.

## Güvenilir Dağıtım Adresi

https://github.com/Zyg00-dev/Fallout-London-Turkce-Yama

Değiştirilmiş veya üçüncü taraflarca yeniden paketlenmiş kurulum dosyalarının güvenliği doğrulanmamaktadır.

---

© 2026 Zyg00 — Fallout: London Türkçe Yama
