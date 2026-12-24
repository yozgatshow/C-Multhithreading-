# Değişiklikler

Sürüm numaraları [yol haritasındaki](Documentation/DEVELOPMENT_ROADMAP.md) sürümlerdir. En yeni en üstte durur.

## 0.1.0 (yayımlanmadı)

### Eklendi

- Motorlu tek eksenli kol: DC motor, dişli, ısınma, sensör ve denetim modeli; 1 ms adım. Dört hazır deney.
- Unity düzeneği: ArticulationBody, kendi fizik sahnesi, laboratuvar, HDRP ışığı, yörünge kamerası.
- Panel: dokuz parametre, üç gruba ayrılmış ölçümler, açı ve tork grafikleri, hız ayarı, tek adım, CSV, Türkçe ve İngilizce.
- STM32F429ZI firmware'i (C) ve Renode içinde kilit adımlı emülasyonu. Renode yoksa aynı denetim yasasının C# hâli çalışır.
- Testler: Unity'siz .NET testleri, PhysX 4.1.1 ile çapraz doğrulama, firmware birim testleri, ST tanım dosyasıyla yazmaç denetimi. Unity Play
  Mode testleri yazıldı ama henüz koşturulmadı.
- Belgeler.

### Geliştirirken bulunan ve düzeltilen hatalar

Aynı tuzağa ikinci kez düşmemek için yazıldı.

| Hata | Neden | Çözüm |
|---|---|---|
| Dönen kolun açısı birden 720° atlıyordu | PhysX döner eklemin açısını ±1 tur içinde tutar | `ContinuousAngle` turları sayar |
| Motor vızıldıyordu | Denetimin bant genişliği (40 rad/s) hız tahmininin gecikmesine göre fazlaydı, faz payı 15° | 20 rad/s, faz payı 42° |
| Kolun hareketi her zaman 0°'den başlıyordu | Hareket profili ölçülen açıya eşitlenmiyordu | İlk etkin adımda eşitlenir |
| "Yükü taşıyamıyor" uyarısı salınımın her tepesinde yanıp sönüyordu | Uyarının histerezisi yoktu | Uyarı 0.25 s'de dolar, 1 s'de boşalır |
| Büyük dişli oranında yanlış "yükü taşıyamıyor" uyarısı ve 40°'ye varan aşma | Profil, kaynağın izin verdiğinden hızlı ilerliyordu | Profil hızı kaynak gerilimiyle sınırlanır |
| Renode kapanırken kilitleniyordu | Çıkış, emülatörün kendi iş parçacığından isteniyordu; emülatör de onun bitmesini bekliyordu | Çıkış ayrı bir iş parçacığından yapılır |
| Renode ağdaki herkese açık bir komut bağlantısı açıyordu | Ekransız kipin varsayılanı | Komut konsolu yalnızca onu başlatan sürece bağlı |
| Grafikte zaman etiketleri ilk çalıştırmaya kadar yerinde değildi | Etiketler yalnızca yeni ölçüm gelince yerleştiriliyordu, sahne ise duraklatılmış açılır | Etiketler ilk yerleşimde de konur |
| Bir tuş basılıyken ikinci tuşa basınca kısayol çalışmıyordu | Yalnızca "hiçbir tuş basılı değilken basıldı" durumu görülüyordu | Klavyedeki her değişiklikte denetlenir |
