# Mimari

Bu belge kodun nasıl bölündüğünü ve nedenini anlatır. Tek tek sistemlerin çalışması [TECHNICAL_DESIGN_DOCUMENT.md](TECHNICAL_DESIGN_DOCUMENT.md)
içindedir.

## 1. Temel ilke

Motoru, denetimi, kaydı ve ekrandaki metinleri hesaplayan kod Unity'yi tanımaz. Unity üç iş yapar: eklemli gövdeyi hareket ettirir,
görüntüyü çizer ve girdiyi okur.

Bunun karşılığı şudur: Bütün hesaplar Unity açılmadan, saniyeler içinde test edilir. Aynı motor ve denetim kodu üç farklı mekanikle
çalışabilir: formülle, PhysX ile ve Unity ile. Üçü farklı sonuç verirse hatanın nerede olduğu bellidir. Aynı kod telefon tarayıcısında da
çalışır.

## 2. Derlemeler

Renode ve `Titan.Web` dışındaki her kutu ayrı bir Assembly Definition'dır. Oklar "kullanır" demektir ve yalnızca aşağı iner.

```mermaid
graph TD
    Web["Titan.Web<br/>telefon tarayıcısı için sayfa"]
    Runtime["Titan.Runtime<br/>sahne, ArticulationBody, ışık, paneller"]
    Presentation["Titan.Presentation<br/>kamera matematiği, grafik ölçeği, çeviriler"]
    Emulation["Titan.Emulation<br/>STM32 köprüsü"]
    Geometry["Titan.Geometry<br/>3B model üretimi"]
    Simulation["Titan.Simulation<br/>kol, motor, sensör, denetim, kayıt"]
    Core["Titan.Core<br/>birimler, argüman denetimi"]
    Renode["Renode süreci<br/>STM32F429ZI firmware'i"]
    Web --> Geometry
    Web --> Presentation
    Runtime --> Geometry
    Runtime --> Presentation
    Runtime --> Emulation
    Presentation --> Simulation
    Emulation --> Simulation
    Simulation --> Core
    Geometry --> Core
    Emulation -. "yerel TCP" .-> Renode
```

Yalnızca `Titan.Runtime` Unity'yi görür. Diğerlerinde `noEngineReferences` açıktır; birisi `UnityEngine` kullanmaya kalkarsa proje
derlenmez. Kural böylece hatırlanmaya bağlı değildir.

`Dotnet/` klasöründeki projeler aynı kaynak dosyalarını .NET SDK ile derler. Kopya kod yoktur. Yalnızca `Dotnet/Titan.Web` kendi kaynağını
taşır: telefon sürümünün sayfası ve onu C#'a bağlayan köprü.

## 3. Bir karede olanlar

`Workbench`, sahnedeki tek bileşendir. Bütün parçaları kurar ve her karede şu sırayı izler:

1. `WorkbenchSession.Advance` geçen süreyi alır. `SimulationClock` bunu 1 ms'lik adımlara böler (60 FPS'de yaklaşık 17 adım).
2. Her adımda `JointSimulation` şu zinciri çalıştırır:

   ```
   sensörler → denetleyici → H-köprüsü → motor ve dişli → mekanik → kayıt
   ```

   Denetleyici C# modeli veya Renode içindeki STM32'dir. Mekanik ArticulationBody'dir.
3. `RigView` kolu, ağırlık merkezi işaretini ve kartın LED'lerini son duruma göre çizer.
4. `WorkbenchInterface` tuşları okur, sayıları ve grafikleri yeniler.
5. `OrbitCamera` yumuşak hareketini bir kare ilerletir.

Bilgi tek yönde akar. Görünüm simülasyonu okur, hiçbir zaman değiştirmez. Panel yalnızca `WorkbenchSession`'a istek gönderir ve
gösterdiği her değeri oradan geri okur. Bu yüzden panel ile simülasyon farklı şey söyleyemez.

## 4. Kararlar

Her kararın gerekçesi ve bedeli yanındadır. **Birlikte değerlendirilecek** olanlar [TASKS.md](../TASKS.md) içinde soru olarak durur.

**Unity 6.3 LTS ve HDRP.** İstenen teknoloji Unity 6 ve HDRP'ydi. 6.3, uzun süreli destek alan en yeni 6 sürümüdür. Daha yeni sürümler
var ama uzun bir projede kararlılık önce gelir. Bedeli: HDRP orta seviye bir ekran kartı ister. *Birlikte değerlendirilecek.*

**Robotlar ArticulationBody ağacıdır.** Ölçüme dayanan gerekçe ve modüler robotlara etkisi:
[PHYSICS_MODEL.md, bölüm 3](PHYSICS_MODEL.md#3-articulationbody-rigidbody-ve-configurablejoint). *Birlikte değerlendirilecek.*

**Deneyin kendi fizik sahnesi var.** Unity'nin genel fizik adımı 20 ms'dir ve bu eklem için kabadır. Bütün oyunun adımını 1 ms yapmak
yerine deney ayrı bir fizik sahnesinde, yalnızca bizim çağırdığımız adımlarla ilerler. Laboratuvardaki başka nesneler ve kare hızı
sonucu etkilemez. Bedeli: robot ile oyunun geri kalanı ileride temas edecekse aynı sahneye alınmaları gerekir.

**Motor torkunu biz hesaplıyoruz.** `ArticulationDrive` bir yay ve sönümleyicidir; kuvvet sınırı vardır ama akımı, gerilimi ve
sıcaklığı yoktur. Oyuncunun görmesi gereken sonuçların çoğu (yükte akım artışı, ısınma, hızlandıkça azalan tork) ondan çıkmaz.
Bedeli: motor modelinin kararlılığından biz sorumluyuz.

**Denetleyici bir arayüzün arkasında.** `IJointController`'ı bugün iki sınıf uygular: C# modeli ve emüle STM32. İleride gerçek bir kart,
görsel program veya oyuncu betiği üçüncüsü olabilir. Simülasyonun geri kalanı farkı bilmez.

**Renode'a kendi bağlantımızla bağlanıyoruz.** Renode'un hazır denetim ve telnet bağlantıları bütün ağ arayüzlerini kimlik sormadan
dinler; evdeki başka bir bilgisayar emülatöre komut verebilirdi. Bizim bağlantımızda Unity yalnızca kendi bilgisayarını dinler, Renode
tek kullanımlık bir parolayla bağlanır ve iki taraf her adımda birbirini bekler. Bedeli: üç küçük protokol sınıfını biz bakıyoruz.

**Sahne kodla kuruluyor.** `Workbench.unity` tek bir nesne içerir; oda, tezgâh ve düzenek Play'e basınca üretilir. Kol uzunluğu değişince
model zaten yeniden üretilmek zorundadır ve sahnedeki değişiklikler Git'te okunabilir kalır. Bedeli: düzenleme kipinde sahne boş görünür.
Parça kütüphanesi geldiğinde (V0.2) parçalar prefab ve ScriptableObject olacak.

**Modeller ve dokular da kodla üretiliyor.** Görünen ölçüler fiziktekilerle aynı kaynaktan gelir ve hiçbir harici varlığın lisansını
izlemek gerekmez. Bedeli: organik biçimler için uygun değildir. Karmaşık robot parçalarında Blender'a geçmek gerekebilir.

**Telefon sürümü tarayıcıda çalışır.** Unity projesi iPhone için derlenemez, çünkü HDRP iOS'u desteklemez; Renode da telefonda çalışmaz.
Unity'yi tanımayan C# kodu ise WebAssembly olarak tarayıcıda olduğu gibi çalışır. Yalnızca görüntü (three.js) ve dokunmatik panel yeniden
yazıldı; uygulama mağazası, Mac ve Apple hesabı gerekmedi. Bedeli: iki panel ve iki görüntü bakılır, telefonda hareketi ArticulationBody
yerine `RigidArmPlant` hesaplar. Ayrıntı: [TECHNICAL_DESIGN_DOCUMENT.md, bölüm 5](TECHNICAL_DESIGN_DOCUMENT.md#5-telefon-sürümü).
*Birlikte değerlendirilecek.*

**Kullanılmayan teknolojiler.** İstek, her aracın yalnızca gerektiği yerde kullanılmasıydı:

| Araç | Şimdilik neden yok | Ne zaman gerekebilir |
|---|---|---|
| Cinemachine | Tek kamera var ve matematiği 100 satırlık test edilebilir bir sınıf | Kamera kipleri arasında geçiş (V0.3) |
| TextMeshPro | UI Toolkit kendi metnini çizer; tezgâhtaki yazılar geometridir | Sahne içinde değişen yazılar |
| Shader Graph | Bütün malzemeler HDRP/Lit ile yapılabildi | Kesit görünümü, ısı haritası |
| VFX Graph | Efekt gerektiren bir şey yok | Kıvılcım, duman |

## 5. Klasörler

```
TITAN/
├── Assets/Titan/
│   ├── Core, Simulation, Emulation, Geometry, Presentation    Unity'siz kod
│   ├── Runtime/                                               Unity'ye bağlı kod
│   │   ├── Physics/    ArticulationBody düzeneği
│   │   ├── View/       modeller, malzemeler, laboratuvar, kamera
│   │   └── Interface/  panel, grafik, kısayollar
│   ├── Interface/                                             panelin düzeni ve stili (UXML, USS)
│   ├── Materials, Textures, Scenes
│   └── Tests/EditMode, Tests/PlayMode
├── Assets/StreamingAssets/TitanEmulation/    firmware görüntüsü, Renode platformu, çevre birimi modelleri
├── Firmware/                                 STM32F429ZI kaynak kodu (C)
├── Dotnet/                                   aynı kodu Unity'siz derleyen projeler
│   └── Titan.Web/                            telefon tarayıcısı için sayfa (wwwroot) ve C# köprüsü
├── Validation/PhysX/                         aynı düzenek, Unity'siz PhysX 4.1.1
├── Tools/                                    doku üreteci
└── Documentation/
```

Önerilen yapıdan ayrıldığımız yerler:

- **Boş klasör yok.** `Robotics`, `Construction`, `Programming`, `SaveSystem`, `Audio`, `VFX` ve `Shaders` içlerine ilk dosya girdiğinde
  açılacak.
- **`UI`, `Camera`, `Input`, `Environment`, `Rendering` tek çatı altında.** Hepsi Unity'ye bağlı görünüm kodudur ve toplamı 17 dosyadır.
  Ayrı derlemelere bölmek şimdilik bir şey kazandırmaz.
- **`Documentation` Assets dışında.** İçeride olsaydı Unity her belgeyi içe aktarır, yanına bir `.meta` dosyası koyardı.
- **`Geometry`, `Presentation` ve `Emulation` eklendi.** Üçü de Unity'siz test edilebilen işlerdir.

## 6. Parça sistemi için öneri (V0.2)

> Bu bölüm bir tasarım önerisidir, kodu yok. *Birlikte değerlendirilecek.*

Oyuncunun tasarımı bir **graf**tır: düğümler parçalar, kenarlar bağlantılardır.

| Kavram | Ne tutar | Değişir mi |
|---|---|---|
| `PartDefinition` (ScriptableObject) | Kimlik, ad, üretici, model no, kütle, malzeme, ölçüler, bağlantı noktaları, çalışma sınırları, model | Oyun sırasında hiç |
| `PartInstance` | Hangi tanım, robottaki yeri, oyuncunun seçtiği değerler (ör. profil boyu) | Build Mode'da |
| `Port` | Tür (montaj, mil, güç, sinyal, veri), konum, yön, ölçü (ör. M3 cıvata deseni, 6 mm mil) | Tanımın parçası |
| `Connection` | İki port ve bağlantı türü; eklemlerde hareket sınırı | Build Mode'da |

İki port, türleri ve ölçüleri uyuyorsa bağlanabilir. Uymuyorsa sistem yalnızca "olmaz" demez, nedenini söyler ("8 mm mil, 6 mm göbeğe
girmez").

Simülasyona geçerken graf fizik gövdelerine **derlenir**:

```mermaid
graph LR
    G["Tasarım grafı<br/>(oyuncu bunu düzenler)"] --> M["Sabit bağlı parçaları<br/>tek gövdede birleştir"]
    M --> T["Eklemlerden ağaç kur<br/>(kök: zemine bağlı gövde)"]
    T --> L["Her halkanın bir parçasını<br/>ağacın dışında bırak"]
    L --> A["ArticulationBody ağacı<br/>+ eklemlerle bağlı Rigidbody"]
```

Son iki adımın nedeni: ağaçta halka olamaz ve Unity'de bir eklem iki uzvu doğrudan bağlayamaz
([ölçüm](PHYSICS_MODEL.md#ölçüm)).

Bu tasarımın kazandırdıkları:

- Build Mode'a dönüldüğünde derlenmiş gövdeler atılır. Oyuncunun tasarımına simülasyon hiç dokunmadığı için "geri yükleme" gerekmez.
- Kayıt dosyası grafın kendisidir: tanım kimlikleri, seçilen değerler, bağlantılar ve bir sürüm numarası.
- Geri al ve yinele, graf üzerindeki değişikliklerin listesidir.
- Graf, uyumluluk denetimi ve derleyici saf C# olur; Unity'siz test edilir. Aynı derleme sonucu PhysX testinde de kullanılabilir.

Bugünkü düzenek bu dilde şudur: zemin → döner eklem → kol → sabit bağlantı → yük.
