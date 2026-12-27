<div align="center">

<img src="./banner.png" alt="Fallout: London Türkçe Yama - Zyg00" width="100%">

# FALLOUT: LONDON TÜRKÇE YAMA

**Kıyamet sonrası Londra’yı artık Türkçe keşfet.**

![Language](https://img.shields.io/badge/Dil-Türkçe-C8102E?style=for-the-badge)
![Platform](https://img.shields.io/badge/Platform-Windows_x64-0078D4?style=for-the-badge)
![Price](https://img.shields.io/badge/Ücret-Ücretsiz-238636?style=for-the-badge)
![Offline](https://img.shields.io/badge/Kurulum-Çevrimdışı-1E352B?style=for-the-badge)
![Developer](https://img.shields.io/badge/Geliştirici-Zyg00-333333?style=for-the-badge)

**Ücretsiz ve resmî olmayan topluluk çevirisi**

</div>

---

## 📖 Proje Hakkında

Fallout: London Türkçe Yama, Team FOLON tarafından geliştirilen Fallout: London modunu Türkçe deneyimlemek isteyen oyuncular için hazırlanmış ücretsiz bir topluluk projesidir.

Kurucu hiçbir orijinal oyun dosyasını gömülü olarak taşımaz; yalnızca Türkçe çeviri verilerini ve eklenen Türkçe font gliflerini kullanıcının kendi kurulumu üzerine yerinde (in-place) uygular.

## 🗺️ Kapsam

| İçerik | Durum |
| :--- | :---: |
| Ana hikâye, görevler ve diyaloglar (`LondonWorldSpace.esm`) | ✅ Destekleniyor |
| Ortak Fallout 4 / Londra arayüz ve diyalog dizeleri (`Strings`) | ✅ Destekleniyor |
| Menü ve perk arayüzü (`Translate_en.txt`, `PRKF_en.txt`) | ✅ Destekleniyor |
| Türkçe karakter destekli yazı tipleri (`Ç Ğ İ ı Ö Ş Ü`) | ✅ Destekleniyor |
| Steam, GOG ve MO2 / Vortex uyumlu çevrimdışı kurucu | ✅ Mevcut |

Bazı satırlarda İngilizce ifadeler veya çeviri pürüzleri bulunabilir. Gördüğünüz hataları [Issues](https://github.com/Zyg00-dev/Fallout-London-Turkce-Yama/issues) üzerinden ekran görüntüsüyle bildirebilirsiniz.

## ⬇️ İndirme ve Kurulum

1. [Releases](https://github.com/Zyg00-dev/Fallout-London-Turkce-Yama/releases) sayfasından **`Fallout-London-Turkce-Yama-Kurulum.zip`** dosyasını indirin.
2. ZIP arşivinin tamamını (EXE ve `FolonTR.pak` yan yana olacak şekilde) bir klasöre çıkarın.
3. Fallout 4 / Fallout: London oyununu kapatın.
4. `Fallout-London-Turkce-Yama-Kurulum.exe` dosyasını açın.
5. Otomatik bulunan `Fallout 4\Data` klasörünü onaylayın (MO2 veya Vortex kullanıyorsanız **Gözat** ile `LondonWorldSpace.esm` içeren mod klasörünü seçin) ve **Sürümü doğrula**’ya basın.
6. **Türkçe yamayı kur veya güncelle** seçeneğini seçip **Kur**’a basın.

> **INI Ön Koşulu (Salt Okunur Kontrol):** Gevşek yama dosyalarının oyunda görünmesi için `Documents\My Games\Fallout4\Fallout4Custom.ini` (veya MO2 profil INI) dosyasında `[Archive]` altında `bInvalidateOlderFiles=1` ve `sResourceDataDirsFinal=` ayarları etkin olmalıdır. Kurucu güvenlik nedeniyle INI dosyalarına ve oyun kayıtlarına dokunmaz; eksikse ekranda hatırlatma gösterir.

## 🗑️ Kaldırma ve Yedekleme

Kurucu, değişecek orijinal dosyaları hedef klasör altındaki `.FalloutLondon-TR` dizininde SHA-256 doğrulamasıyla yedekler.

Yamayı kaldırmak için oyun kapalıyken aynı `Fallout-London-Turkce-Yama-Kurulum.exe` dosyasını açıp **Türkçe yamayı kaldır** seçeneğini kullanın. Orijinal dosyalar yedeğinden geri yüklenir, `.ba2` arşivlerinden üretilen gevşek dosyalar temizce silinir ve oyun kayıtlarınıza dokunulmaz.

## 🛡️ Uyumluluk Düzeyleri

- **YEŞİL · Tam uyum:** `LondonWorldSpace.esm`, `Interface` `.ba2` arşivleri ve 8 yama kaynağının tamamı doğrulanır; ek onay gerekmez.
- **SARI · Onay gerekli:** 8 İngilizce yama kaynağı birebir doğrulanır; ancak farklı mağaza `.ba2` özeti, harici Fallout 4 `Data` dizininden salt-okunur okuma (ayrık MO2 düzeni) veya üçüncü taraf gevşek bir arayüz dosyası vardır. Etkileşimli kurulumda açık onay ister.
- **KIRMIZI · Uyumsuz:** Desteklenmeyen veya bozuk oyun dosyasında kurulum durur; zorlama seçeneği yoktur.

## 🔐 Dosya Doğrulama ve Açık Kaynak

Kurucu dijital olarak imzasızdır; Windows SmartScreen ilk açılışta *"Ek bilgi → Yine de çalıştır"* onayı isteyebilir. Kurucunun kaynak kodları şeffaflık amacıyla [`src/`](./src) klasöründe açık olarak paylaşılmaktadır.

İndirdiğiniz dosyaların SHA-256 değerlerini PowerShell’de doğrulayabilirsiniz:

```powershell
Get-FileHash .\Fallout-London-Turkce-Yama-Kurulum.zip -Algorithm SHA256
Get-FileHash .\Fallout-London-Turkce-Yama-Kurulum.exe -Algorithm SHA256
Get-FileHash .\FolonTR.pak -Algorithm SHA256
```

Beklenen özetler [`SHA256SUMS.txt`](./SHA256SUMS.txt) dosyasındadır.

---

<div align="center">

© 2026 **Zyg00** — Fallout: London Türkçe Yama  
*Fallout 4, Bethesda Softworks’e; Fallout: London, Team FOLON’a aittir. Resmî bir ürün değildir.*

</div>
