FALLOUT: LONDON TÜRKÇE YAMA · EVRENSEL KURUCU
Zyg00 · Fallout: London Türkçe Yama · Windows x64

İnternet, Steam veya GOG istemcisi gerektirmeyen, yerinde (in-place) çalışan
Evrensel Kurucu. Orijinal oyun dosyalarını içermez; yalnızca Türkçe çeviri
verilerini, eklenen Türkçe font gliflerini ve güvenli kurulum motorunu taşır.

KURULUM VE GÜNCELLEME

1. İndirdiğiniz ZIP arşivinin tamamını (Fallout-London-Turkce-Yama-Kurulum.exe
   ve FolonTR.pak yan yana olacak şekilde) bir klasöre çıkarın.
2. Fallout 4 / Fallout: London oyununu kapatın.
3. Fallout-London-Turkce-Yama-Kurulum.exe dosyasını açın.
4. Otomatik bulunan Fallout 4\Data klasörünü kontrol edin. MO2/Vortex veya
   özel kurulum kullanıyorsanız Gözat ile LondonWorldSpace.esm dosyasını
   içeren klasörü seçin.
5. Sürümü doğrula düğmesine basın. Sonraki ile işlem seçimine geçin.
6. Türkçe yamayı kur veya güncelle seçeneğini seçip Kur'a basın.

INI ÖN KOŞULU (SALT OKUNUR KONTROL)

Fallout 4'ün gevşek (loose) Türkçe arayüz, font ve diyalog dosyalarını
yükleyebilmesi için aşağıdaki satırların etkin olması gerekir:

  Documents\My Games\Fallout4\Fallout4Custom.ini (veya MO2 profil INI'si):
  [Archive]
  bInvalidateOlderFiles=1
  sResourceDataDirsFinal=

Kurucu güvenlik nedeniyle kullanıcı INI dosyalarına ve oyun kayıtlarına
kesinlikle yazmaz; yalnızca salt-okunur kontrol yapıp eksikse ekranda
hatırlatma gösterir.

UYUMLULUK DÜZEYLERİ

YEŞİL · Tam uyum
LondonWorldSpace.esm, Fallout4 - Interface.ba2, LondonWorldSpace - Interface.ba2
ve 8 yama kaynağının tamamı doğrulanmış özetlerle eşleşir. Uyumlu önceki
kurulumlar da tanınır. Ek onay gerekmez.

SARI · Onay gerekli
LondonWorldSpace.esm ve 8 İngilizce yama kaynağının tamamı birebir doğrulanır;
ancak dış arşiv özeti farklı (ör. farklı mağaza/paket), Fallout4 - Interface.ba2
harici Fallout 4 Data klasöründen salt-okunur okunuyor (MO2 ayrık düzeni) veya
üçüncü taraf bir gevşek arayüz/metin dosyası mevcut. Sihirbaz farklı öğeleri
adlarıyla gösterir ve etkileşimli kurulumda açık onay kutusu gerektirir.
Sessiz kurulum sarı durumda onay veremez.

KIRMIZI · Uyumsuz
LondonWorldSpace.esm eksik, bozuk ya da desteklenmeyen sürümdeyse, eski bir
Türkçe yama için orijinal İngilizce yedek yoksa veya 8 yama kaynağından biri
doğrulanamıyorsa işlem durur. Kurulumu zorlayan bir seçenek yoktur.

YEDEKLEME, KESİNTİ KURTARMA VE KALDIRMA

Kurucu, değişecek özgün dosyaları hedef klasör altındaki .FalloutLondon-TR
dizininde SHA-256 doğrulamasıyla saklar. İşlem elektrik kesintisi veya dosya
kilidi nedeniyle kesilirse oyunu açmadan aynı kurucuyu aynı dizinde yeniden
çalıştırın; yarım kalan işlem otomatik kurtarılır.

Kaldırma için aynı EXE'de Türkçe Yamayı Kaldır seçeneğine basın:
- Önceden var olan dosyalar (LondonWorldSpace.esm vb.) yedeğinden birebir
  geri yüklenir.
- .ba2 arşivlerinden yeni üretilen gevşek dosyalar temizce silinir.
- Oyun kayıtlarına ve INI ayarlarına dokunulmaz.

DOĞRULAMA

PowerShell'de yayın klasöründen çalıştırabileceğiniz komutlar:

  Get-FileHash .\Fallout-London-Turkce-Yama-Kurulum.exe -Algorithm SHA256
  Get-FileHash .\FolonTR.pak -Algorithm SHA256

Çıkan özetleri SHA256SUMS.txt ile karşılaştırın. EXE dijital olarak imzasızdır.
Lisans ve üçüncü taraf bildirimleri LICENSE.txt ve THIRD_PARTY_NOTICES.txt
dosyalarındadır.
