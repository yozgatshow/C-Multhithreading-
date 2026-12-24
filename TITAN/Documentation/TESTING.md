# Test

## 1. Son durum

24 Aralık 2026, sürüm 0.1.0 (yayımlanmadı).

| Test | Nerede koştu | Sonuç |
|---|---|---|
| Hesap, denetim, model ve metin testleri (259) | .NET 8 ve Unity 6000.3'ün kendi C# çalışma ortamı (Mono) | Hepsi geçti |
| Renode içinde çalışan firmware (8) | Aynı iki ortam, Renode 1.16.1, Linux | Hepsi geçti |
| Fizik deneyleri (13) | Unity dışında, PhysX 4.1.1 | Hepsi geçti |
| Firmware birim testleri (331 denetim) | Bilgisayarda, bellek hatası denetimiyle | Hepsi geçti |
| Yazmaç adresleri (133 yazmaç) | ST'nin SVD dosyasıyla karşılaştırma | Fark yok |
| Bütün C# derlemeleri | Unity 6000.3.31f1 ve HDRP 17.3 kütüphanelerine karşı derleme | 0 hata, 0 uyarı |
| Telefon sürümü (25) | Chromium 159, telefon boyutunda ve dokunmayla | Hepsi geçti |
| Telefon sürümünün sayıları, dört deneyin ilk 5 saniyesi | .NET 8 ile tarayıcı yan yana, 2000 örnek | En büyük fark 1.1 × 10⁻¹⁴° ve 1.8 × 10⁻¹⁵ N·m |
| Telefon sürümü, elle | Safari'nin motoru (WebKitGTK 2.52.6, Linux) | Dört deney, sürükleme ve iki dil sorunsuz |
| Unity Play Mode testleri (17) | — | **Koşturulamadı** |
| Sahnenin görüntüsü | — | **Görülmedi** |
| FPS ve profiler ölçümü | — | **Yapılmadı** |
| Gerçek NUCLEO-F429ZI kartı | — | **Denenmedi** |
| Gerçek iPhone | — | **Denenmedi** |

Koşturulamayanların nedeni: projenin geliştirildiği ortamda Unity lisansı, ekran kartı, NUCLEO kartı ve iPhone yoktu. Unity düzenleyicisi bu
projeyi henüz hiç açmadı. İlk açılışta yapılacaklar Unity için [bölüm 4'te](#4-unityde-ilk-açılış), iPhone için
[bölüm 5'te](#5-iphoneda-ilk-deneme).

## 2. Nasıl çalıştırılır

Komutlar `TITAN` klasöründe çalışır.

| Ne | Komut | Gereken | Süre |
|---|---|---|---|
| C# testleri | `dotnet test Dotnet/Titan.Tests` | .NET 8 SDK | 20 s |
| Yalnız hızlı olanlar | `dotnet test Dotnet/Titan.Tests --filter "TestCategory!=Renode"` | .NET 8 SDK | 5 s |
| Firmware birim testleri | `make -C Firmware test` | `make`, GCC veya Clang (Linux, macOS, WSL) | 5 s |
| Yazmaç denetimi | `python3 Firmware/tests/check_registers.py STM32F429x.svd` | Python 3, C derleyicisi, SVD dosyası | 1 s |
| PhysX deneyleri | [Validation/PhysX/README.md](../Validation/PhysX/README.md) | 64 bit Linux | 3 s |
| Telefon sürümü | `dotnet publish Dotnet/Titan.Web -c Release`, sonra `node --test Dotnet/Titan.Web/phone.test.cjs` | .NET 8 SDK, Node 20, Playwright | 1 dk |
| Unity Edit Mode | Window → General → Test Runner → EditMode → Run All | Unity 6000.3.31f1 | — |
| Unity Play Mode | Window → General → Test Runner → PlayMode → Run All | Unity 6000.3.31f1 | — |

Renode testleri, Renode kurulu değilse atlanır. Kurulum: [README.md](../README.md#stm32f429zi-emülasyonu). Playwright bir kez
`Dotnet/Titan.Web` içinde kurulur: `npm install --no-save playwright`, sonra `npx playwright install chromium`.

Edit Mode testleri ile `dotnet test` **aynı dosyaları** çalıştırır. Günlük işte `dotnet test` yeter; Unity'yi açmak gerekmez.

## 3. Hangi test neyi kanıtlar

| Grup | Kanıtladığı | Kanıtlamadığı |
|---|---|---|
| `SingleAxisArmTests`, `ArmDesignTests` | Tork, eylemsizlik ve ağırlık merkezi formülleri elle yapılan hesapla aynı | — |
| `RigidArmPlantTests` | C# kol modeli; periyot, enerji ve adım hatası ders kitabındaki gibi | Unity'nin fiziği |
| `GearedMotorTests` | Ohm yasası, geri-EMK, dişli kaybı, ısınma. Elektrik gücü = ısı + mekanik güç | Gerçek bir motorun davranışı |
| `StaticHoldExperimentTests` | 10 N·m tutamaz, 20 N·m 12.2625 N·m ile tutar | Unity'nin fiziği |
| `JointControlTests` | Kol hedefe varır, koruma çalışır, panelin uç değerlerinde yanlış uyarı çıkmaz | Firmware'in kendisi |
| `JointControllerParityTests` | C# denetim yasası, C yasasının 2600 adımlık kaydını tekrar üretir | Kayıtta geçmeyen durumlar |
| `EmulatedJointControllerTests` | Derlenmiş firmware Renode'da açılır, kolu tutar, C# modeliyle 0.17° içinde aynı hareketi yapar | Gerçek kartta çalışması |
| `LockStepServerTests`, `SerialLinkTests` | Köprü, parolayı bilmeyen bağlantıyı reddeder; bozuk seri çerçeve yakalanır | — |
| `MeshTests`, `ModelTests` | Modeller kapalı, doğru yönlü; kol dönerken tezgâha, standa ve zemine değmez | Güzel görünmeleri |
| `Presentation/*` | Her metnin iki dili var, sayı ve eksen biçimi, kamera matematiği | Panelin görünüşü |
| `ArticulationRigTests` (Play Mode) | Aynı fizik deneyleri Unity'nin `ArticulationBody` bileşeniyle | — |
| `PhysXPlantTests` | Aynı deneyler Unity dışında PhysX 4.1.1 ile | Unity'deki kurulumun doğruluğu |
| `WorkbenchSceneTests` (Play Mode) | Gerçek sahne açılır, deneyler panelden doğru sonuç gösterir, konsolda hata yok | Performans |
| `phone.test.cjs` | Telefon sayfasında dört deney doğru sonuç verir; dokunma ve sürükleme işler; on ekran boyutunda kesik yazı yok; açılamayan sayfa nedenini yazar; konsolda hata yok | Gerçek iPhone'daki hız ve görüntü, Safari'ye özgü hatalar |

`ArticulationRigTests` ve `PhysXPlantTests` aynı dosyadan (`JointPlantTests.cs`) gelir. Biri geçip diğeri kalırsa sorun fizikte değil,
kurulumdadır.

## 4. Unity'de ilk açılış

Bu liste ilk açılışta bir kez, sırayla yapılır. Sonuçlar [bölüm 1'deki](#1-son-durum) tabloya işlenir.

**Açma ve derleme**

- [ ] Unity Hub'da `TITAN` klasörü eklendi, Unity 6000.3.31f1 ile açıldı.
- [ ] Konsolda hata yok. HDRP kendi ayar dosyalarını yükseltmek isterse kabul et.
- [ ] `Packages/packages-lock.json` oluştu ve Git'e eklendi.

**Testler**

- [ ] EditMode: hepsi geçti (Renode yoksa 8 test atlanır).
- [ ] PlayMode: 17 test geçti.

**Görüntü** (`Assets/Titan/Scenes/Workbench.unity`, Play)

- [ ] Oda aydınlık ama patlamış değil; tavan panelleri dışında saf beyaz alan yok.
- [ ] Alüminyum ve çelik metal gibi görünüyor. Siyahsa yansıma haritası oluşmamıştır.
- [ ] Gölgeler yumuşak, tezgâhtaki parçalar havada durmuyor.
- [ ] Yazılar, cıvatalar ve kart yakından bakınca okunuyor.
- [ ] Panel 1920×1080'de taşmıyor; Türkçe ve İngilizce metinler kesilmiyor.

**Davranış**

- [ ] Dört hazır deney [README.md](../README.md#dört-hazır-deney) içindeki sonucu veriyor.
- [ ] Kol uzunluğu değişince modelin boyu da değişiyor, deney baştan başlıyor.
- [ ] Space, nokta, R, 1–4 ve F tuşları çalışıyor. Bir sayı kutusuna yazarken çalışmıyor.
- [ ] CSV dosyası alttaki çubukta yazan yerde ve açılıyor.
- [ ] STM32F429ZI düğmesi: Renode varsa birkaç saniye sonra firmware adı yazıyor, yoksa README'ye yönlendiriyor.

**Performans**

- [ ] 1920×1080 Game penceresinde kare hızı ve Window → Analysis → Profiler ölçümü alındı: ana iş parçacığı, `Workbench.Update`, GPU.
- [ ] Donanımla birlikte [TECHNICAL_DESIGN_DOCUMENT.md, bölüm 6](TECHNICAL_DESIGN_DOCUMENT.md#6-performans) içine yazıldı.

## 5. iPhone'da ilk deneme

Telefon sürümü bir iPhone'da ilk açıldığında bir kez yapılır. Telefonun modeli ve iOS sürümü sonuçla birlikte yazılır.

- [ ] Sayfa açıldı ve laboratuvar göründü. Kaç saniye sürdü?
- [ ] Dört hazır deney [README.md](../README.md#dört-hazır-deney) içindeki sonucu veriyor.
- [ ] Tek parmak döndürüyor, iki parmak yakınlaştırıp kaydırıyor. Bu sırada sayfanın kendisi kaymıyor ve büyümüyor.
- [ ] Ayar çubukları parmağı izliyor; paneli kaydırırken değer değişmiyor.
- [ ] Yatay tutunca hiçbir düğme çentiğin veya kenarın altında kalmıyor.
- [ ] Beş dakika çalışınca görüntü akıcı, telefon rahatsız edecek kadar ısınmıyor.
- [ ] Başka bir uygulamaya geçip dönünce deney kaldığı yerden sürüyor, görüntü yerinde.

## 6. Test yazarken

- Beklenen değer testin denediği koddan değil, elle hesaptan veya başka bir yöntemden gelir. Kodun kendi çıktısını beklenen değer yapmak
  hatayı da doğru sayar.
- Tolerans rastgele seçilmez; nedeni yanında yazar (sensör çözünürlüğü, adım hatası).
- Bir hata düzeltilmeden önce onu gösteren test yazılır. Test önce başarısız olmalı.
- Rastgelelik yok. Aynı test her seferinde aynı sonucu verir.
- Sonucu bilgisayarın hızına bağlı ölçümler `[Explicit]` ile işaretlenir ve yalnızca elle koşturulur.
