# Çalışma kuralları

Bu dosya projede çalışan herkes içindir: insan veya yapay zekâ. Yeni bir oturuma şu sırayla başla:

1. [TASKS.md](TASKS.md): nerede kaldık, sırada ne var, hangi kararlar bekliyor.
2. Bu dosya: nasıl çalışıyoruz.
3. İşin dokunduğu belge ([bölüm 7](#7-hangi-bilgi-nerede)).

TITAN, Unity 6 ile yapılan bir robotik mühendisliği sandbox oyunudur. Unity projesi bu klasördür (`TITAN/`).

## 1. Proje sahibinin kuralları

- Proje sahibiyle **Türkçe** konuş. Kod, sınıf, değişken, yorum ve commit mesajları **İngilizce**dir.
- Önemli bir sistem yapınca sekiz soruyu Türkçe yanıtla: ne işe yarıyor, neden bu mimari, arkasındaki fizik, matematik, Unity nasıl simüle
  ediyor, nasıl test edilir, hangi parametrelerle denenir, nasıl genişler. Yeri: [TECHNICAL_DESIGN_DOCUMENT.md](Documentation/TECHNICAL_DESIGN_DOCUMENT.md).
- Küçük teknik kararları kendin ver. **Büyük tasarım kararlarını birlikte değerlendir** ve TASKS.md'ye soru olarak yaz.
- Yıkıcı işlemlerden önce onay al. Var olan dosyaları koru, proje dışındaki dosyalara dokunma.
- Hatalı bulduğun bir fikri nedenini söyleyerek belirt, daha iyi seçenek varsa göster.
- Gereksiz paket, soyutlama veya boş klasör ekleme.
- Çalıştırılmamış bir şeyi çalışıyor diye yazma. Çözülemeyen hatayı ve başarısız testi açıkça söyle.
- Her aşamada proje çalışır durumda kalsın.

## 2. Değişmezler

Bunlardan birini bozan değişiklik yanlıştır veya önce konuşulmalıdır. Gerekçeleri [ARCHITECTURE.md](Documentation/ARCHITECTURE.md) içindedir.

1. **Hesap yapan kod Unity'yi tanımaz.** `Core`, `Simulation`, `Emulation`, `Geometry` ve `Presentation` içinde `UnityEngine` yoktur.
2. **Fizik 1 ms'lik sabit adımla ilerler.** Kare hızı, saat veya rastgelelik sonucu değiştirmez. Aynı başlangıç aynı sonucu verir.
3. **İçeride yalnızca SI birimleri.** Derece ve benzerleri ekranda çevrilir. 1 Unity birimi 1 metredir.
4. **Görünüm simülasyonu değiştirmez.** Panel yalnızca `WorkbenchSession`'a istek gönderir ve gösterdiğini oradan okur.
5. **Denetleyici gerçeği görmez.** Yalnızca `JointSignals` alır.
6. **Denetim yasası C'de ve C#'ta aynıdır** ([bölüm 5](#5-sık-yapılan-işler)).
7. **Köprü bilgisayarın dışına açılmaz.** Yalnızca 127.0.0.1, tek kullanımlık parola, Renode her zaman `--console` ile. Renode'un öteki
   ekransız kipleri ağdaki herkese komut bağlantısı açar.
8. **Ekrandaki her metin iki dildedir** ve `Translations.cs` içindedir.
9. **Kayıplar motor modelindedir.** `ArticulationBody` sönümü ve eklem sürtünmesi sıfır kalır, yoksa aynı kayıp iki kez sayılır.

## 3. Kod

- C# 9, netstandard2.1. Var olan dosyaların biçimini sürdür: açık türler, `_alan`, dosya başına bir sınıf.
- Yorum *neden*i anlatır, *ne*yi değil. Sabitlerin birimi ve gerekçesi yanlarında yazar.
- Singleton ve sahnede nesne arama yok. Parçaları yalnızca `Workbench.Start` birbirine bağlar.
- Her adımda çalışan kodda bellek ayırma (bir test denetler).
- Statik parça tanımı ScriptableObject, değişen durum ayrı sınıf (V0.1'in 4. işiyle başlar).
- C firmware: `-Wall -Wextra -Werror -Wconversion`, dinamik bellek yok, kütüphane yok, `double` yok.

## 4. Komutlar

`TITAN` klasöründe. Gerekenler ve süreler [TESTING.md](Documentation/TESTING.md#2-nasıl-çalıştırılır) içinde.

```bash
dotnet test Dotnet/Titan.Tests                                   # hepsi
dotnet test Dotnet/Titan.Tests --filter "TestCategory!=Renode"   # hızlı
make -C Firmware test                                            # C testleri
make -C Firmware install                                         # firmware'i derle
make -C Firmware record-trace                                    # C–C# kaydı
```

`Titan.Runtime` ve Play Mode testleri yalnızca Unity'de derlenir. Unity yoksa bunların denenmediğini söyle.

## 5. Sık yapılan işler

**Denetim yasasını değiştirmek**

1. `Firmware/src/joint_controller.c` ve `Simulation/Control/JointControlLaw.cs` dosyalarında aynı değişikliği yap.
2. Yeni davranış kayıttaki senaryoda geçmiyorsa `test_firmware.c` içindeki `run_trace`'e ve `JointControllerParityTests.ApplyScript`'e aynı
   olayı ekle.
3. `make -C Firmware record-trace test install`, sonra `dotnet test Dotnet/Titan.Tests`.
4. [PHYSICS_MODEL.md, bölüm 7'yi](Documentation/PHYSICS_MODEL.md#7-denetim) güncelle.

**Panele parametre eklemek:** `ArmParameter` ve `ArmParameterInfo` → `ArmDesign` içinde kullan → `UiText` içine aynı adla ekle →
`Translations` → `WorkbenchInterface.AddParameters`.

**Panele ölçüm eklemek:** `UiText` ve `Translations` → `Workbench.uxml` satırı → `ReadoutPanel`.

**Köprü mesajını değiştirmek:** `Emulation/Bridge/BridgeProtocol.cs` ile `StreamingAssets/TitanEmulation/HostLink.cs` birlikte değişir, sürüm
numarası artar. Seri protokolde aynı kural `McuProtocol.cs` ile `host_protocol.h` için geçerlidir.

**`Assets` altına dosya eklemek:** Unity açıkken `.meta` dosyası kendiliğinden oluşur; onu da commit et. Unity açık değilse komşu bir `.meta`
dosyasını örnek al ve 32 haneli yeni, benzersiz bir GUID yaz. Var olan bir GUID'i asla değiştirme: sahne ve malzeme bağlantıları kopar.

**Sahne veya malzeme değiştirmek:** Oda ve düzenek kodla kurulur (`Geometry/Models`, `Laboratory.cs`). Malzemeler
`Assets/Titan/Materials` içindedir ve düzenleyicide değiştirilebilir.

## 6. Ne zaman bitti

1. Kod derleniyor, uyarı yok.
2. İlgili testler geçiyor; yeni davranışın veya düzeltilen hatanın testi var.
3. Unity'de konsol temiz, sahne beklendiği gibi. Görüntü değiştiyse ekran görüntüsüyle bakıldı. (Unity yoksa: denenmediği yazıldı.)
4. Belgeler güncel: TASKS.md, CHANGELOG.md ve değişen konunun belgesi. TESTING.md'deki sonuç tablosu gerçek son koşuyu gösteriyor.
5. Commit küçük ve tek konulu; mesajı nedeni anlatıyor.

## 7. Hangi bilgi nerede

Her bilgi tek bir belgede durur, diğerleri ona bağlantı verir.

| Bilgi | Belge |
|---|---|
| Durum, sıradaki iş, bekleyen karar | [TASKS.md](TASKS.md) |
| Kurulum, kontroller, hazır deneyler, lisanslar | [README.md](README.md) |
| Neden ve ne değil | [PROJECT_VISION.md](Documentation/PROJECT_VISION.md) |
| Oyuncu deneyimi, arayüz, görsel yön | [GAME_DESIGN_DOCUMENT.md](Documentation/GAME_DESIGN_DOCUMENT.md) |
| Sürüm kapsamı, bitme ölçütü, riskler | [DEVELOPMENT_ROADMAP.md](Documentation/DEVELOPMENT_ROADMAP.md) |
| Kodun bölünüşü, mimari kararlar, parça sistemi önerisi | [ARCHITECTURE.md](Documentation/ARCHITECTURE.md) |
| Her sistemin çalışması, performans | [TECHNICAL_DESIGN_DOCUMENT.md](Documentation/TECHNICAL_DESIGN_DOCUMENT.md) |
| Formüller, varsayımlar, doğrulama sayıları | [PHYSICS_MODEL.md](Documentation/PHYSICS_MODEL.md) |
| Test sonuçları, komutlar, ilk açılış listesi | [TESTING.md](Documentation/TESTING.md) |
| Değişiklikler ve düzeltilen hatalar | [CHANGELOG.md](CHANGELOG.md) |

Belge dili: kısa cümle, somut sayı, ondalık ayırıcı nokta. Yapılmamış şey "öneri" veya "planlanan" diye yazılır.
