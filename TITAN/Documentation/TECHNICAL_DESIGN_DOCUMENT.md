# Teknik tasarım

Bu belge V0.1'deki dört sistemin nasıl çalıştığını anlatır. Her bölüm aynı sekiz soruyu yanıtlar. Formüller ve ölçüm sonuçları
[PHYSICS_MODEL.md](PHYSICS_MODEL.md) içinde, kodun bölünüşü [ARCHITECTURE.md](ARCHITECTURE.md) içindedir; burada tekrarlanmaz.

1. [Motorlu eklem deneyi](#1-motorlu-eklem-deneyi)
2. [STM32F429ZI emülasyonu ve köprü](#2-stm32f429zi-emülasyonu-ve-köprü)
3. [Laboratuvar ve kamera](#3-laboratuvar-ve-kamera)
4. [Panel, grafikler ve kayıt](#4-panel-grafikler-ve-kayıt)
5. [Performans](#5-performans)
6. [Öneri: oyuncu programlarının güvenliği](#6-öneri-oyuncu-programlarının-güvenliği)
7. [Öneri: tasarım dosyası](#7-öneri-tasarım-dosyası)

## 1. Motorlu eklem deneyi

**Ne işe yarıyor?** Tezgâha bağlı bir taban, motorlu bir eklem, bir kol ve ucunda bir yük. Motorun yükü taşıyıp taşıyamadığını ve
bunun bedelini gösterir: akım, ısı, gecikme. Dört hazır deney ve beklenen sonuçları [README.md](../README.md#dört-hazır-deney) içindedir.

**Neden bu mimari?** Zincirin her halkası ayrı bir sınıftır ve yalnızca bir öncekinin çıktısını görür:

| Halka | Sınıf | Bildiği tek şey |
|---|---|---|
| Sensör | `JointSignals`, `MagneticEncoder`, `AnalogFrontEnd` | Gerçek değer; çıktısı volt ve kodlayıcı sayımı |
| Denetleyici | `IJointController` | Sensör çıktısı ve hedef |
| Sürücü, motor, dişli | `GearedMotor` | PWM oranı, eklem hızı |
| Mekanik | `IJointPlant` | Eklem torku |
| Kayıt | `TelemetryRecorder` | Adımın sonucu |

Denetleyicinin gerçek açıyı bilmesi mümkün değildir. Hataları da bu yüzden gerçek makinedekine benzer. Her halka tek başına test
edilebilir ve değiştirilebilir.

**Arkasındaki fizik nedir?** Ağırlık kolu aşağı döndürür. Motor akımla orantılı bir torkla karşı koyar. Akım sargıyı ısıtır; dönen motor
kaynağa karşı gerilim üretir ve bu hızı sınırlar. Dişli torku artırırken hızı aynı oranda düşürür. Ayrıntı: PHYSICS_MODEL.md, bölüm
[2](PHYSICS_MODEL.md#2-kolun-mekaniği), [4](PHYSICS_MODEL.md#4-motor), [5](PHYSICS_MODEL.md#5-dişli-kutusu) ve
[6](PHYSICS_MODEL.md#6-isı-ve-sensörler).

**Hangi matematik kullanılıyor?** Üç yöntem var:

- Hareket denklemi 1 ms'lik adımlarla yarı örtük Euler yöntemiyle ilerletilir.
- Motor ve sürtünme, adımın sonundaki hıza göre çözülen doğrusal bir denklemdir. Bu, büyük adımda bile patlamayı önler.
- Denetleyicinin kazançları, istenen bant genişliğinden kutup yerleştirmeyle hesaplanır ([bölüm 7](PHYSICS_MODEL.md#7-denetim)).

**Unity bunu nasıl simüle ediyor?** `ArticulationJointPlant` şu ağacı kurar: sabit taban → döner eklem → kol → sabit eklem → yük. Kütle,
ağırlık merkezi ve eylemsizlik tasarımdan verilir; çarpıştırıcı yoktur. Unity'nin varsayılan sönümü ve eklem sürtünmesi sıfırlanır, çünkü
bütün kayıplar motor ve dişli modelindedir. Her adımda motor torku `AddTorque` ile uygulanır ve deneye ait fizik sahnesi
`PhysicsScene.Simulate` ile 1 ms ilerletilir.

Ekrandaki kol bu gövdelere bağlı değildir. `RigView` her karede açıyı okur ve modeli o açıya çevirir.

**Kodu nasıl test edebilirim?** Unity olmadan `dotnet test Dotnet/Titan.Tests`, Unity'de Test Runner. Hangi testin neyi kanıtladığı
[TESTING.md](TESTING.md) içindedir.

**Hangi parametrelerle deney yapabilirim?** Soldaki paneldeki dokuz değerle. Denemeye değer olanlar:

| Değişiklik | Ne göreceksin | Neden |
|---|---|---|
| 20 N·m, kol uzunluğu 0.81 m, sonra 0.82 m | İlki zorlanarak tutar, ikincisi tutamaz | Gereken tork 19.87 ve 20.11 N·m |
| 20 N·m, yük 3.5 kg, sonra 3.6 kg | İlki tutar, ikincisi tutamaz | Gereken tork 19.62 ve 20.11 N·m |
| 10 N·m, başlangıç ve hedef 60° | Zayıf motor bu kez tutar | cos 60° gereken torku yarıya indirir |
| 10 N·m, eklem sönümü 2 N·m·s/rad | Salınım söner, kol −35.4°'de durur | Motor torku ile ağırlığın dengelendiği açı |
| 5 N·m, dişli 100:1, hedef 45° | Kol 45°'ye 0.7 saniye yerine 2 saniyede çıkar | Tork 451 N·m'ye çıkar, boştaki hız 688'den 28°/s'ye iner |

Başlangıç, hedef ve tahrik dışındaki değerler referans deneydeki gibidir. Hedef açı ve hız çalışırken değişebilir; diğerleri deneyi baştan
başlatır.

**Gelecekte nasıl genişletebiliriz?** Çok eksenli kolda her eklem kendi motorunu ve denetleyicisini alır. `IJointPlant` tek açı yerine
bir açı dizisi verir. İki yer yeniden düşünülmeli: motor denklemi tek bir eylemsizlik yerine kolun kütle matrisini görmeli ve dişlinin
arkasındaki rotor eylemsizliği doğru yere yazılmalı ([bölüm 5](PHYSICS_MODEL.md#5-dişli-kutusu)).

## 2. STM32F429ZI emülasyonu ve köprü

**Ne işe yarıyor?** Eklem denetleyicisini gerçek bir mikrodenetleyici programı olarak çalıştırır. Firmware, NUCLEO-F429ZI kartı için C ile
yazılmış ve ARM makine koduna derlenmiştir. [Renode](https://github.com/renode/renode) bu kodu komut komut çalıştırır. Unity'deki kol ona
sensör sinyallerini verir, motoru da onun ürettiği PWM sürer.

> İstekte geçen "STM32F29ZI" adında bir parça yok. En yakın parça STM32F429ZI olduğu için onunla geliştirildi.

**Neden bu mimari?** Unity ve emülatör **kilit adımda** ilerler: her 1 ms'de biri diğerini bekler. Renode yavaşlarsa simülasyon da yavaşlar
ama motor hiçbir zaman denetimsiz kalmaz ve sonuç bilgisayarın hızına bağlı olmaz. Oyunu duraklatınca işlemci iki komut arasında durur.

```mermaid
sequenceDiagram
    participant U as Unity
    participant B as Renode: kart
    participant F as Firmware
    U->>B: açı, hız, üç analog gerilim, seri hat baytları
    Note over B,F: 1 ms sanal zaman
    B->>F: zamanlayıcı kesmesi
    F->>B: açıyı SPI'dan oku, ADC'yi başlat
    B->>F: ADC kesmesi
    F->>F: denetim yasası
    F->>B: PWM oranı, köprü izni, LED'ler
    B->>U: ortalama PWM, köprü izni, LED'ler, seri hat baytları
    U->>U: motor ve mekanik 1 ms ilerler
```

Renode'u Unity arka planda başlatır; bu birkaç saniye sürer ve o sırada kolu C# modeli sürer. Bağlantı kapanınca Renode kendisi çıkar.
Emülasyonda bir hata olursa C# modeli devralır, ekran nedenini yazar.

İki ayrı iletişim vardır, karıştırılmamalı:

| | Köprü (Unity ↔ Renode) | Seri protokol (bilgisayar ↔ firmware) |
|---|---|---|
| Taşıdığı | Elektrik: gerilimler, açı, PWM | Komutlar ve telemetri |
| Gerçek kartta | Yok; yerine kablolar gelir | Aynı, USB üzerinden 115200 baud |
| Tanımı | `BridgeProtocol.cs`, `HostLink.cs` | `McuProtocol.cs`, `host_protocol.h` |

**Güvenlik.** Köprü yalnızca bilgisayarın kendi içinden (127.0.0.1) erişilebilir ve her açılışta üretilen tek kullanımlık bir parola ister.
Renode ağda hiçbir bağlantı noktası açmaz; komut konsoluna yalnızca onu başlatan oyun ulaşabilir.

**Arkasındaki fizik nedir?** Kartın gördüğü şey gerilimlerdir: akım bir şönt yükselteçten, sıcaklık bir sensörden, kaynak bir bölücüden
gelir. Açı, SPI üzerinden manyetik bir kodlayıcıdan okunur. Motor, 20 kHz'lik PWM'in ortalamasını hisseder; bu yüzden tek tek darbeler
simüle edilmez.

**Hangi matematik kullanılıyor?** Denetim yasası C# modeliyle aynıdır ve 32 bit kayan noktayla hesaplanır. Seri çerçeveler
CRC-16/CCITT-FALSE ile korunur. Seri hat gerçek hızında işler: 1 ms'de 11.5 bayt. Bir telemetri çerçevesi 43 bayttır, bu yüzden panelin
gördüğü tahminler en çok 14 ms eskidir.

**Unity bunu nasıl simüle ediyor?** Unity çipi simüle etmez. `EmulatedJointController`, C# modeliyle aynı arayüzü uygular;
`JointSimulation` ikisini ayırt edemez. Tezgâhtaki kart modelinin LED'leri firmware'in sürdüğü pinlerden gelir: yeşil köprü açık, mavi
hedefte, kırmızı zorlanma veya arıza.

**Kodu nasıl test edebilirim?**

| Komut (`TITAN` klasöründe) | Denetlediği |
|---|---|
| `make -C Firmware test` | Denetim yasası, protokol ve kodlayıcı okuması; bilgisayarda, bellek hatası denetimiyle |
| `dotnet test Dotnet/Titan.Tests` | Köprü, seri hat, C ve C# yasalarının eşitliği. `TITAN_RENODE` ayarlıysa firmware'in kendisi |
| `python3 Firmware/tests/check_registers.py <STM32F429x.svd>` | Yazmaç adresleri, ST'nin resmi tanımına karşı |

**Hangi parametrelerle deney yapabilirim?** `JointControllerConfig.DefaultBandwidth` değerini 20'den 40'a çıkar: motor vızıldamaya
başlar. Bu değer karta seri hattan gönderildiği için firmware'i yeniden derlemek gerekmez. Denetim yasasını değiştirmek istersen
`Firmware/src/joint_controller.c` ile `JointControlLaw.cs` birlikte değişmeli; yolu [AGENTS.md](../AGENTS.md) anlatır.

**Sınırları neler?**

- **Gerçek kartta denenmedi.** Pinler, saat ayarı ve yazmaç adresleri ST belgelerine göre yazıldı; adresler ayrıca resmi tanım
  dosyasıyla karşılaştırıldı.
- Renode saat çevrimi düzeyinde doğru değildir. Komutların ortalama hızı taklit edilir. Bu yüzden "denetim döngüsü kaç mikrosaniye sürüyor"
  sorusunun cevabı ancak gerçek kartta ölçülür.
- Elektriksel gürültü, ADC'nin örnekleme hatası ve bağlantı kopması yoktur.
- Renode, saati açılmamış veya pini ayarlanmamış çevre birimlerini de çalıştırır. Böyle bir hata yalnızca gerçek kartta ortaya çıkardı.
  Kart modeli motoru açmadan önce bu ayarları kendisi denetler ve yanlışsa durur.

**Gelecekte nasıl genişletebiliriz?** Seri protokol gerçek kartta da aynı kaldığı için üçüncü bir `IJointController`, USB'ye takılı bir
NUCLEO ile konuşabilir. Oyuncuların kendi C programlarını emüle karta yüklemesi de aynı yapıyla mümkün
([bölüm 6](#6-öneri-oyuncu-programlarının-güvenliği)).

## 3. Laboratuvar ve kamera

**Ne işe yarıyor?** Deneyi okunaklı ve inandırıcı bir ortamda gösterir: tezgâh, alüminyum profiller, matkap tablası, kontrol kartı, aydınlık
bir oda.

**Neden bu mimari?** Modeller `Titan.Geometry` içinde kodla üretilir. Kolun ekrandaki boyu ile fiziğin kullandığı boy aynı sayıdır;
parametre değişince ikisi birlikte değişir. Üretici Unity'yi tanımaz, bu yüzden her modelin kapalı, doğru yönlü ve doğru ölçülü olduğu
otomatik test edilir.

**Arkasındaki fizik nedir?** Işıklar gerçek birimlerle ayarlıdır: tavanda her biri 9000 lümen ve 6000 K olan dört panel, tezgâhta yaklaşık
600 lüks, yani hassas iş yapılan bir atölye kadar. Malzemelerin yansıtması gerçek yüzeylere yakın seçildi, ölçülmedi.

**Hangi matematik kullanılıyor?** Kamera bir noktanın etrafında döner ve hedefine üstel olarak yaklaşır; hareket hissi kare hızından
bağımsızdır. Odanın duvarlarına çarpınca durur.

**Unity bunu nasıl simüle ediyor?** HDRP ile: dikdörtgen alan ışıkları, sabit pozlama, ekran uzayında yansıma ve gölgeleme, oda için bir
kez çekilen yansıma haritası ve zamansal kenar yumuşatma. Duvarlardan seken ışık hesaplanmaz, odaya dengeli bir ortam ışığı verilerek
taklit edilir. Hareket bulanıklığı bilerek kapalıdır: ölçüm yapılan bir kol net görünmelidir.

**Kodu nasıl test edebilirim?** Model ve kamera matematiği `dotnet test Dotnet/Titan.Tests` ile. Görüntü **Unity'de henüz hiç görülmedi**;
[TESTING.md](TESTING.md#4-unityde-ilk-açılış) içindeki listeyle gözle denetlenmeli.

**Hangi parametrelerle deney yapabilirim?** `Laboratory.cs` başındaki dört sayı: ışık akısı, renk sıcaklığı, pozlama ve sekme ışığı.

**Gelecekte nasıl genişletebiliriz?** Birinci şahıs, izometrik ve kesit görünümü birer kamera kipi olarak eklenir. Parça sayısı artınca
uzak parçalar için sade modeller ve aynı parçaların toplu çizimi gerekir.

## 4. Panel, grafikler ve kayıt

**Ne işe yarıyor?** Deneyi ayarlar, sonuçları gösterir ve CSV olarak kaydeder. Sayılar geldikleri yere göre üç gruba ayrılır:

| Grup | Kaynağı |
|---|---|
| Simülasyon | Fizik motoru ve motor modeli |
| Hesaplanan | Fizik motorundan bağımsız formül |
| Denetleyici tahmini | Yalnızca sensörlerden, mikrodenetleyicinin gördüğü |

İlk iki grup uyuşmuyorsa simülasyonda hata vardır. İlk ve üçüncü grup arasındaki küçük fark ise normaldir; sensörler kusursuz değildir.

**Neden bu mimari?** Panel yalnızca istek gönderir ve sonucu simülasyondan geri okur. Sınır dışı bir değer yazarsan `ArmDesign` onu en
yakın geçerli değere çeker ve panel o değeri gösterir. Bütün metinler `Translations.cs` içindedir; bir metnin Türkçesi veya İngilizcesi
eksikse test başarısız olur.

**Arkasındaki fizik nedir?** Grafikler ölçülen değeri olması gerekenle birlikte çizer: açı ile hedef açıyı, eklem torku ile o açıda ağırlığı
taşımak için gereken torku. İki çizgi ayrıldığında motorun nerede zorlandığını görürsün.

**Hangi matematik kullanılıyor?** Saniyede 100 örnek alınır, son 10 saniye saklanır. Grafik eksenleri 1, 2 ve 5'in katlarına yuvarlanır.

**Unity bunu nasıl simüle ediyor?** Panel UI Toolkit ile yapıldı: düzen `Workbench.uxml`, görünüm `Workbench.uss` içindedir. Çizgiler
`Painter2D` ile çizilir. Sayılar saniyede 10 kez yenilenir, çünkü daha hızlısı okunamaz.

**Kodu nasıl test edebilirim?** Metinler, sayı biçimi ve eksen ölçeği `dotnet test Dotnet/Titan.Tests` ile. Düğmelerin gerçekten çalıştığını
Unity'deki `WorkbenchSceneTests` denetler.

**Hangi parametrelerle deney yapabilirim?** Kaydettiğin CSV'yi bir hesap tablosunda aç. Sütun başlıkları SI birimlerini içerir. Örneğin
akımın karesini çizip sıcaklık eğrisiyle karşılaştır. Dosyanın yolu kaydettikten sonra alttaki çubukta yazar.

**Gelecekte nasıl genişletebiliriz?** `TelemetryChart` herhangi bir ölçümü çizebilir; yeni grafik eklemek birkaç satırdır. Parça
kütüphanesi ve özellik paneli V0.2'de aynı stil dosyasını kullanacak.

## 5. Performans

Hedef: 1080p'de en az 60 FPS, yani kare başına 16.7 ms.

**Unity'de henüz ölçüm yok.** Aşağıdakiler Unity dışında, 2.8 GHz'lik bir sunucu işlemcisinde ölçüldü ve yalnızca simülasyonu kapsar.
Görüntünün maliyeti bilinmiyor.

| Denetleyici | Adım başına | 1× hızda, 60 FPS karesi başına | 4× hızda |
|---|---|---|---|
| C# modeli, PhysX 4.1.1 | 13 µs | 0.2 ms | 0.9 ms |
| Renode, C# kol modeli | 200 µs | 3.3 ms | 13 ms |

Renode ilk birkaç saniyede kodu derlerken 450 ile 700 µs arasındadır. Bu yüzden emülasyonda 4× hız, özellikle başlangıçta, yetişmeyebilir.
Yetişmediğinde simülasyon yavaşlar ve ekranda uyarı çıkar; sonuçlar bozulmaz.

Performans için şimdiden yapılanlar: simülasyon döngüsü çalışırken bellek ayırmaz (bir test denetler), paneldeki metinler her karede değil
saniyede 10 kez yazılır, yansıma haritası bir kez çekilir. Bunların dışındaki iyileştirmeler gerçek profiler verisi olmadan yapılmayacak.

## 6. Öneri: oyuncu programlarının güvenliği

> V0.7 için tasarım önerisi, kodu yok.

Oyuncunun yazdığı program dosyalara, işletim sistemine ve ağa erişememeli; sonsuz döngü oyunu kilitlememeli. C#'ı oyunun içinde
derleyip çalıştırmak bunu sağlamaz: .NET'te bir kodu aynı süreç içinde güvenle hapsetmenin desteklenen bir yolu yoktur. Değerlendirilecek iki yol:

| Yol | Nasıl güvenli | Bedeli |
|---|---|---|
| Kendi komut kümemiz | Görsel bloklar ve metin dili aynı basit komutlara çevrilir. Komutlar arasında dosya veya ağ yoktur. Her fizik adımında çalışacak komut sayısı sınırlıdır | Küçük bir dil ve yorumlayıcı yazmak |
| Emüle STM32'ye C | Program ARM kodu olarak Renode içinde çalışır. Sonsuz döngü yalnızca emüle işlemciyi meşgul eder | Oyuncunun bilgisayarında C derleyicisi ve Renode gerekir |

İkisi birbirini dışlamaz: ilki oyunun kolay yolu, ikincisi gömülü yazılım öğrenmek isteyenler için ileri kip olabilir. Oyuncu ikisinde de
benzer işlevleri görür: `motor.set_speed`, `servo.set_angle`, `sensor.read_distance`, `gripper.close`.

## 7. Öneri: tasarım dosyası

> V0.1'in kalan işi, kodu yok.

Kayıt, simülasyonun durumunu değil tasarımı saklar; Play'e basınca her şey ondan yeniden kurulur. JSON dosyası bir biçim adı, bir sürüm
numarası ve içerik taşır. Bugünkü içerik dokuz parametredir, V0.2'de parça grafı olur. Kurallar:

- Yarım kalan kayıt eskisini bozmasın: önce geçici dosyaya yazılır, sonra yer değiştirilir.
- Dosyadaki her değer yüklenirken sınırlarla denetlenir. Kullanıcının indirdiği bir dosyaya güvenilmez.
- Tanınmayan sürüm sessizce okunmaya çalışılmaz, nedeni söylenir.
