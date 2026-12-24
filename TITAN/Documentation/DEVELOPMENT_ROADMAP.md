# Yol haritası

Sürümlerin sırası istekteki gibidir. Her sürüm için üç şey yazılıdır: ne yapılacak, ne zaman bitmiş sayılacak ve en çok ne ters gidebilir.
Günlük iş listesi ve bugünkü durum [TASKS.md](../TASKS.md) içindedir.

Genel kural: bir sürüm, önceki sürümün deneyleri hâlâ doğru sonuç veriyorsa biter. Tarih verilmedi, çünkü henüz bir hız ölçümü yok.

| Sürüm | Özü | Durum |
|---|---|---|
| [V0.1](#v01--robotics-workbench) | Tek eksenli motor deneyi | Deney düzeneği yazıldı; Unity'de denenmesi ve montaj işleri kaldı |
| [V0.2](#v02--modular-construction) | Parçaları birleştirmek | — |
| [V0.3](#v03--industrial-robot-arm) | Çok eksenli kol ve kavrayıcı | — |
| [V0.4](#v04--control-engineering) | Denetim ve hareket planlama | — |
| [V0.5](#v05--electronics) | Batarya ve elektrik bağlantıları | — |
| [V0.6](#v06--sensors) | Sensörler | — |
| [V0.7](#v07--programming) | Oyuncunun programı | — |
| [V0.8](#v08--mobile-robotics) | Tekerlekli ve paletli robotlar | — |
| [V0.9](#v09--engineering-laboratory) | Görevler ve gelişmiş analiz | — |
| [V1.0](#v10--complete-sandbox) | Yayımlanabilir oyun | — |

## V0.1 — Robotics Workbench

**Kapsam.** Tezgâh, laboratuvar, motorlu tek eksenli kol, panel, grafikler, STM32F429ZI emülasyonu, aynı deneyin telefon tarayıcısı için
sürümü. Ayrıca küçük bir montaj: tabanı, eklemi, kolu ve yükü bağlantı noktalarından birleştirmek, tasarımı kaydetmek ve yüklemek.

**Bitti sayılması için**

- 12.2625 N·m deneyi Unity'nin içinde de doğrulandı.
- Oyuncu düzeneği parçalardan kendisi kurup kaydedebiliyor ve geri yükleyebiliyor.
- Referans bilgisayarda 1080p'de en az 60 FPS ölçüldü.

**Riskler**

| Risk | Önlem |
|---|---|
| Unity'de ilk açılışta görülecek ayar veya görüntü hataları | Önce [ilk açılış listesi](TESTING.md#4-unityde-ilk-açılış), sonra yeni özellik |
| Montaj işinin V0.2'yi içine çekmesi | V0.1'de yalnızca bu dört parça ve sabit bir sıra |

## V0.2 — Modular Construction

**Kapsam.** Parça kütüphanesi, serbest yerleştirme, bağlantı noktasına ve ızgaraya oturma, geri al/yinele, çoğaltma, alt montaj, ölçüm, Build ve
Simulation kipleri. Temel yapı parçaları: profil, plaka, braket, mil, rulman.

**Bitti sayılması için**

- Rastgele kurulan tasarımlarda grafın kütlesi, ağırlık merkezi ve eylemsizliği, derlenen fizik gövdelerininkiyle aynı (otomatik test).
- 100 parçalık bir tasarım simülasyona 1 saniyeden kısa sürede geçiyor.
- Uymayan bağlantı reddediliyor ve nedeni yazıyor.

**Riskler**

| Risk | Önlem |
|---|---|
| Graf modeli yanlış seçilirse kayıt dosyaları ve sonraki bütün sürümler etkilenir | Önce birlikte onaylanacak tasarım ([öneri](ARCHITECTURE.md#6-parça-sistemi-için-öneri-v02)), sonra kod |
| Kullanımı zor bir editör | Her iş akışı küçük bir prototiple denenir |
| Fizik gövdelerinin çakışması yüzünden titreme | Aynı gövdeye birleştirilen parçalar birbirine çarpmaz; komşu uzuvlar için ayrı kural |

## V0.3 — Industrial Robot Arm

**Kapsam.** Çok eksenli kol, paralel kavrayıcı, kutu taşıma, ileri kinematik, temas ve sürtünme.

**Bitti sayılması için**

- İki eksenli kolun hareketi, formülle hesaplanan harekete V0.1'deki kadar yakın.
- Kavrayıcı, sürtünme katsayısından hesaplanan kuvvetin altında kutuyu düşürüyor, üstünde tutuyor.
- Uç noktanın konumu ileri kinematikle hesaplananla aynı.

**Riskler**

| Risk | Önlem |
|---|---|
| Dişli arkasındaki rotor eylemsizliği çok eksende yanlış hesaplanır ([neden](PHYSICS_MODEL.md#5-dişli-kutusu)) | İlk iş olarak iki eksenli formülle karşılaştırma testi |
| Paralel kavrayıcı kapalı zincirdir. Halkanın bir parçası ağacın dışında kalmak zorundadır, bu da enerji hatası getirir ([ölçüm](PHYSICS_MODEL.md#ölçüm)) | Kavrayıcıyı mekanik halka yerine iki bağlı kayar eklemle kurmayı da dene, ikisini Unity içinde ölç |
| Daha doğru sürtünme modelleri TGS çözücüsünü ister, ama ağacın dışında parçası olan mekanizma TGS'de kendiliğinden hızlanır | Kavrama önce varsayılan çözücü ve *patch* sürtünmesiyle denenir. Yetmezse halkasız kavrayıcı ve TGS birlikte ölçülür |
| Kavramada kayma ve titreme | Unity'nin sürtünme ve çözücü seçenekleri aynı deneyle ölçülür |
| Motor hesabının birden çok ekleme genişletilmesi | Önce Unity'siz çok eksenli model, sonra Unity |

## V0.4 — Control Engineering

**Kapsam.** Oyuncunun ayarladığı PID, adım yanıtı ve frekans yanıtı grafikleri, ters kinematik, hareket planlama, yükü bilen ileri besleme.

**Bitti sayılması için**

- Oyuncu kazançları değiştirince yükselme süresi ve aşma, formülün söylediği yönde ve oranda değişiyor.
- Ters kinematik ulaşılamayan noktayı söylüyor, tekil duruşta kol fırlamıyor.

**Riskler**

| Risk | Önlem |
|---|---|
| Oyuncunun PID'i ile bugünkü denetim yasasının iki ayrı dünya olması | İkisi de `IJointController`'ın arkasında; firmware'deki yasa "hazır ayar" olarak kalır |
| C ve C# kopyalarının ayrışması | Bugünkü eşitlik testi yeni yasa için de yazılır |

## V0.5 — Electronics

**Kapsam.** Batarya, güç kaynağı, kablo, sigorta, motor sürücüsü, gerilim düşümü, enerji ve çalışma süresi.

**Bitti sayılması için**

- Devredeki güçlerin toplamı her adımda sıfır (otomatik test).
- Batarya kapasitesinden hesaplanan çalışma süresi simülasyonla uyuşuyor.
- Yanlış bağlantı (ters kutup, sigortasız yük) anlaşılır bir sonuç doğuruyor.

**Riskler**

| Risk | Önlem |
|---|---|
| Genel bir devre çözücü yazmak projeden büyük bir iş | Yalnızca doğru akım, tek ağaç besleme hattı. Genel çözücü ancak ihtiyaç kanıtlanırsa |
| Elektrik ile mekaniğin aynı adımda çözülmesi kararsızlık getirebilir | Bugünkü örtük motor çözümü bataryanın iç direncini de içerecek şekilde genişletilir |

## V0.6 — Sensors

**Kapsam.** Mesafe, enkoder, IMU, temas, kuvvet, kamera. Gürültü, gecikme, çözünürlük ve menzil. Görüş alanını 3B gösterme.

**Bitti sayılması için**

- Her sensörün ölçümü gerçek değerle karşılaştırıldığında, hatanın dağılımı parçanın yazan özelliklerine uyuyor.
- Aynı başlangıç değeriyle gürültü aynı: deney tekrarlanabilir.

**Riskler**

| Risk | Önlem |
|---|---|
| Kamera ve LiDAR pahalı | Örnekleme hızı fizikten ayrı; maliyet profiler ile ölçülür |
| Gürültünün tekrarlanabilirliği bozması | Rastgele sayı üreteci tasarımın parçasıdır, zamandan beslenmez |

## V0.7 — Programming

**Kapsam.** Görsel bloklar, metin dili, hata ayıklama. İleri kip: emüle STM32'ye C.

**Bitti sayılması için**

- Sonsuz döngü, bellek şişirme, dosya ve ağ erişimi denemelerinden oluşan bir test takımı oyunu donduramıyor ve dışarı çıkamıyor.
- Aynı program blok ve metin olarak aynı sonucu veriyor.

**Riskler**

| Risk | Önlem |
|---|---|
| Güvenlik | C#'ı oyun içinde derleyip çalıştırmak yok ([neden](TECHNICAL_DESIGN_DOCUMENT.md#7-öneri-oyuncu-programlarının-güvenliği)) |
| Kendi dilini yazmanın bakım yükü | Önce blokların ihtiyaç duyduğu en küçük komut kümesi |

## V0.8 — Mobile Robotics

**Kapsam.** Tekerlek, yön değiştirme, palet, süspansiyon, zemin türleri, devrilme.

**Bitti sayılması için**

- Tırmanılabilen en dik eğim, sürtünme katsayısından hesaplananla uyuşuyor.
- Ağırlık merkezi yüksek olan robot, hesaplanan ivmede devriliyor.

**Riskler**

| Risk | Önlem |
|---|---|
| Unity'nin tekerlek bileşeni araba içindir, küçük robotlarda uygun olmayabilir | Önce gerçek temas ile ölçüm, sonra seçim |
| Palet pahalı ve kararsız | Zincir baklası yerine sürtünme modeli; sınırı açıkça yazılır |

## V0.9 — Engineering Laboratory

**Kapsam.** Kuvvet ve tork vektörleri, deney karşılaştırma, kayıt oynatma, görevler (engel parkuru, hassas konumlandırma, en az enerji), test
ortamları.

**Bitti sayılması için**

- Bir deney kaydı aynı tasarımla tekrar oynatıldığında aynı sonucu veriyor.
- Her görev, hedefi ölçülebilir bir sayıyla değerlendiriyor.

**Riskler**

| Risk | Önlem |
|---|---|
| Fizik motoru farklı bilgisayarlarda bit düzeyinde aynı sonucu garanti etmez | Oynatma komutları değil, durumları kaydeder; karşılaştırma toleransla yapılır |

## V1.0 — Complete Sandbox

**Kapsam.** Yeni özellik yok: kararlılık, performans, öğretici, erişilebilirlik, paketleme.

**Bitti sayılması için**

- Yeni bir oyuncu, yardım almadan bir robot kolu kurup programlayabiliyor (denenmiş).
- Referans bilgisayarda 100 parçalık robotla 1080p'de en az 60 FPS.
- Eski sürümlerin kayıt dosyaları açılıyor.

**Riskler**

| Risk | Önlem |
|---|---|
| Renode'un dağıtımı: boyutu ve lisans metinleri | Bugünkü gibi isteğe bağlı kalabilir; C# modeli her zaman çalışır |

## Sonrası

Araştırma konuları, sürüm sözü değildir. Yanlarında hangi sürüme dayandıkları yazılıdır.

| Konu | Dayandığı sürüm |
|---|---|
| Dört ayaklı ve insansı robot, dengeleme | V0.3 temas, V0.4 denetim, V0.6 IMU |
| Drone | V0.5 batarya, V0.6 IMU; ayrıca bir pervane modeli |
| Otonom gezinme | V0.6 sensörler, V0.8 hareket |
| ROS 2 bağlantısı | V0.6. Bugünkü köprü yaklaşımı (yerel bağlantı, kilit adım) örnek olabilir |
| URDF alma ve verme | V0.2 graf. URDF de ağaç yapılıdır, ArticulationBody kararıyla uyuşur |
| Yarışma, çok oyunculu, paylaşım, mod | V1.0. Dışarıdan gelen dosyalara güvenilmeyeceği için V0.7'nin güvenlik kuralları temel olur |
