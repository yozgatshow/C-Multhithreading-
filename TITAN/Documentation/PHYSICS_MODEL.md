# Fizik modeli

TITAN'daki her sayının nereden geldiğini bu belge anlatır: hangi formül, hangi varsayım, hangi sınır.
Formüllerin kodu `Assets/Titan/Simulation` altındadır ve Unity olmadan da çalışır.

Bir sayının güvenilirliğini merak ediyorsan önce [bölüm 9'a](#9-doğrulama-sonuçları) (doğrulama), sonra
[bölüm 10'a](#10-varsayımlar) (neleri yok saydığımıza) bak.

## 1. Birimler ve yönler

Simülasyonun içinde yalnızca SI birimleri vardır: metre, kilogram, saniye, newton, radyan, volt, amper. Unity'de 1 birim 1 metredir.
Derece gibi birimler yalnızca ekranda görünür. Yer çekimi 9.81 m/s².

- Kol 0 radyanda yataydır ve +X yönünde uzanır.
- Pozitif açı ve pozitif tork kolu yukarı kaldırır. Dönme ekseni +Z'dir.

## 2. Kolun mekaniği

**Kolu tutmak için gereken tork.** Her kütlenin ağırlığı, eksene olan yatay uzaklığı kadar kaldıraç oluşturur. Homojen bir çubuğun
ağırlığı ortasındadır:

```
τ_g(θ) = (m_kol · L/2 + m_yük · L) · g · cos θ
```

Referans deneyde L = 0.5 m, kol 1 kg, yük 2 kg:

```
τ_g(0) = (1 · 0.25 + 2 · 0.5) · 9.81 = 12.2625 N·m
```

Bu değer kol yatayken en büyüktür. Kol aşağı indikçe yatay uzaklık `cos θ` ile kısalır ve gereken tork azalır.

**Eylemsizlik momenti.** Kolu hızlandırmanın ne kadar zor olduğunu söyler. Her parçanın kendi merkezine göre momentine, paralel eksen
teoremiyle eksene uzaklığı eklenir:

```
I = m_kol · (L² + h²)/12 + m_kol · (L/2)²      kol, h = 0.04 m yüksekliğinde dolu çubuk
  + ½ · m_yük · r²       + m_yük · L²          yük, r yarıçaplı çelik disk
  + N² · J_rotor                               motorun rotoru, bölüm 5
```

Yükün yarıçapı kütlesinden hesaplanır (çelik, 7850 kg/m³, 0.04 m kalınlık): 2 kg için 45 mm. Referans kolda I = 0.5929 kg·m².

**Hareket.** `I · α = τ_eklem − τ_g(θ)`. Eklem torku ağırlığın torkuna eşitse kol durur ya da sabit hızla döner.

**Yetersiz motor neden kolu düşürmez?** 10 N·m'lik motor kolu yatayda tutamaz ama kol aşağı indikçe gereken tork azalır. Denge açısı:

```
θ_d = −arccos(τ_motor / τ_g(0)) = −arccos(10 / 12.2625) = −35.4°
```

Eklemde sönüm yoksa kol orada durmaz. Hız kazandığı için dengeyi geçer ve yatay ile −62.1° arasında salınır. Panelden eklem sönümünü
artırırsan −35.4°'de durur.

**Küçük salınım periyodu.** Motorsuz kol sarkaç gibi sallanır: `T = 2π · √(I / τ_g(0)) = 1.38155 s`. Bu süre hem kütleyi hem
eylemsizliği aynı anda denetlediği için iyi bir doğrulama ölçüsüdür.

## 3. ArticulationBody, Rigidbody ve ConfigurableJoint

Unity'de eklemli bir makineyi iki yolla kurabilirsin.

- **Rigidbody + ConfigurableJoint:** Her parça uzayda serbest bir gövdedir (6 serbestlik derecesi). Eklemler bu serbestliği kısıtlarla
  geri alır. Çözücü kısıtları her adımda birkaç yinelemeyle yaklaşık olarak sağlar. Buna *tam koordinatlı* (maximal coordinate) çözüm denir.
- **ArticulationBody:** Robot tek bir ağaçtır ve yalnızca eklemlerin izin verdiği hareketler hesaplanır. Referans kol için hesaplanan tek
  şey eklem açısıdır. Buna *indirgenmiş koordinatlı* (reduced coordinate) çözüm denir ve robotik yazılımlarında yaygındır.

`Rigidbody` tek başına da gerekir: kavranacak kutular ve düşen yükler gibi hiçbir şeye bağlı olmayan cisimler için.

### Karşılaştırma

| Konu | ArticulationBody | Rigidbody + ConfigurableJoint |
|---|---|---|
| Açık zincir (robot kolu) | Kesin. Eklem ayrılamaz | Yaklaşık. Eklem yük altında esner |
| Kapalı zincir (paralel kavrayıcı, dört çubuk) | Ağaç içinde [yasak](https://docs.unity3d.com/6000.3/Documentation/Manual/physics-articulations.html). Halkanın bir parçası ağacın dışında kalır (aşağıda) | Doğal olarak kurulur |
| Eklem türleri | Sabit, döner, kayar, küresel; gövde başına [en çok 3 serbestlik](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/ArticulationReducedSpace-ctor.html) | 6 eksenin her biri kilitli, sınırlı veya serbest |
| Eklem sınırları | `ArticulationDrive` alt ve üst sınırı | `SoftJointLimit`; yaylı ve sekmeli olabilir |
| Eklem kopması | Yok. Ağacı kodla yeniden kurmak gerekir | `breakForce`, `breakTorque` |
| Eylemsizlik tensörü | Elle verilebilir | Elle verilebilir |
| Motor torku | Eklem koordinatında verilip okunabilir (`jointForce`) | İki gövdeye elle, ters yönlerde uygulanır |
| Yüksek kütle oranı | Eklemleri etkilemez | Unity'nin [kılavuzu](https://docs.unity3d.com/6000.3/Documentation/Manual/RagdollStability.html) 2 katı kabul edilebilir, 10 katı titremeli sayar |
| Temas | Yinelemeli çözücü | Aynı çözücü |
| Boyut sınırı | [64 seviye](https://docs.unity3d.com/6000.3/Documentation/Manual/physics-articulations.html); PhysX 4.1 başlığında robot başına 64 uzuv | Yok |
| Sabit zaman adımı | İkisi de kaba adımda hata yapar (bölüm 8) | Ek olarak eklemler esner |

Eklemlerin ayrılmasına karşı `ConfigurableJoint` içinde *projection* seçeneği vardır. Unity'nin belgesi bunun
[fiziksel olmadığını ve momentumu korumadığını](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/ConfigurableJoint-projectionMode.html)
yazar. Kütle oranını gizleyen `massScale` de
[momentumu korumaz](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Joint-massScale.html). Ölçüm yapan bir oyunda ikisi de uygun
değildir.

**Sürtünme.** Temaslarda Unity'nin varsayılanı, az yinelemede kararlı ama yaklaşık olan *patch* sürtünmesidir. Daha doğru olan yönlü
modeller, ArticulationBody ile yalnızca
[Temporal Gauss Seidel (TGS) çözücüsünde](https://docs.unity3d.com/6000.3/Documentation/Manual/class-PhysicsManager.html) çalışır. TGS'nin halkalarla
bir sorunu var (aşağıda). V0.1'de temas yoktur; bu seçim V0.3'te kavrayıcıyla ölçülecek.

Eklem sürtünmesi için Unity'nin `jointFriction` değerini kullanmıyoruz. Belge yalnızca
[eklemin taşıdığı yükle orantılı](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/ArticulationBody-jointFriction.html) olduğunu söyler,
formülünü vermez. Bütün kayıplar kendi motor ve dişli modelimizde.

### Ölçüm

Belgelere güvenip geçmedik. `Validation/PhysX/compare_joints.cpp`, iki yöntemi aynı mekanizmalarla ve Unity'nin varsayılan çözücü
ayarlarıyla karşılaştırır. Unity'de değil, Unity'nin kullandığı çözücü ailesi olan PhysX'in 4.1.1 sürümünde koşar.

**Birbirine sabitlenmiş altı uzuv (her biri 0.2 m, 1 kg) ve uçta bir yük.** Gerçekte gözle görülür bir esneme olmaz. Yükün 2 saniyedeki
en büyük çökmesi, mm:

| Yöntem | 1 kg yük, 1 ms | 10 kg yük, 1 ms | 50 kg yük, 1 ms | 10 kg yük, 20 ms |
|---|---|---|---|---|
| ArticulationBody | 0 | 0 | 0 | 0 |
| Rigidbody + eklem | 8.3 | 32 | 139 | 1324 |
| Rigidbody + eklem, 50 yineleme | 0.9 | 3.8 | 17 | 923 |
| Rigidbody + eklem, TGS çözücü | 1.4 | 5.5 | 24 | 996 |

20 ms, Unity'nin varsayılan fizik adımıdır. O adımda 1.2 m'lik kol tamamen çöküyor.

**Serbest düşen dört çubuk mekanizması (kapalı zincir), 10 s, 1 ms.** Unity'deki bütün 3B eklemler kendi nesnesinde bir `Rigidbody`
ister. Öteki uçta bir uzuv olabilir (`connectedArticulationBody`), ama bir eklem iki uzvu birbirine bağlayamaz. Bu yüzden halka iki yoldan
kurulabilir. Zemine kapanıyorsa oraya hareketsiz bir `Rigidbody` konur. Hareketli bir robotta ise halkanın bir çubuğu ağacın dışında, kendi
`Rigidbody`'siyle durur ve iki ucundan eklemle bağlanır.

Hücreler: en büyük eklem aralığı ve enerjideki değişim. Sürtünme olmadığı için enerji hiç değişmemeliydi.

| Yöntem | Halka zeminde | Halka sallanan bir gövdede |
|---|---|---|
| Ağaç, halka zeminde kapanıyor | 0.02 mm, −%19 | Unity'de kurulamaz |
| Ağaç, ortadaki çubuk dışarıda | 0.02 mm, +%3.0 | 0.39 mm, −%7.3 |
| Ağaç, kenardaki çubuk dışarıda | 0.03 mm, +%2.5 | 0.15 mm, +%3.8 |
| Ağaç, ortadaki çubuk dışarıda, TGS çözücü | 0.11 mm, +%89 | 55 mm, dağılıyor |
| Ağaç, kenardaki çubuk dışarıda, TGS çözücü | 0.004 mm, +%8.7 | 0.02 mm, +%8.6 |
| Rigidbody + eklem | 0.03 mm, −%25 | 0.39 mm, −%15 |
| Rigidbody + eklem, TGS çözücü | 0.01 mm, −%0.6 | 0.14 mm, −%0.7 |

Varsayılan çözücüde (PGS) bir çubuğu dışarıda bırakmak, zeminde kapatmaktan daha iyi sonuç veriyor. Kalan hata adım küçüldükçe azalıyor.
TGS'de ise ağaçla ayrı gövdeler birlikte kullanılınca mekanizma enerji kazanıyor, bir durumda da dağılıyor. Yalnız halkaya bakılırsa en
iyisi son satırdır, ama o yöntem yük altında esniyor (yukarıdaki tablo).

**Hız.** Altı eklemli kol ve yük için adım başına ArticulationBody 10 µs, Rigidbody + eklem 13 µs. Yineleme sayısı 50 olunca 37 µs.

### Karar ve modüler robotlara etkisi

Robotlar ArticulationBody ağaçlarıyla kurulur. Bunun sonuçları:

1. **Birbirine sabitlenen parçalar tek gövdeye birleştirilir.** Kütleler ve eylemsizlikler paralel eksen teoremiyle toplanır. Oyuncunun
   60 parçalık robotu böylece eklem sayısı kadar gövdeye iner. Bu hem 64 sınırını hem de yapay esnemeyi ortadan kaldırır.
2. **Halkada bir parça ağacın dışında kalır.** Yükü taşımayan kenar çubuğu seçilir ve iki ucundan `ConfigurableJoint` ile uzuvlara
   bağlanır. İkinci eklem yalnızca mekanizmanın zaten kısıtlamadığı eksenleri kilitler. Varsayılan çözücüde kalınır; bunun bedeli yönlü
   sürtünme modellerini kullanamamaktır. Motorlu ve sürtünmeli kavrayıcıda yeterli olup olmadığı V0.3'te, Unity içinde ölçülecek.
3. **Robotun yapısı simülasyon sırasında değişmez.** Ağaç, Build Mode'dan Simulation Mode'a geçerken bir kez kurulur. Aşırı yükte kırılan
   parçalar istersek ağacı o anda ikiye bölmemiz gerekir. Bu, ek iş isteyen bir özelliktir.
4. **Kavranan nesneler Rigidbody'dir** ve robotla yalnızca temasla etkileşir.

## 4. Motor

Motor sabit mıknatıslı bir DC motordur. Sürücü, 24 V'luk kaynağı görev oranı `D` (−1…1) kadar motora verir:

```
V = D · 24 V
i = (V − K · N · ω) / R          en çok ±10 A, sürücü sınırlar
τ_motor = K · i
```

`K · N · ω` geri-EMK'dır: dönen motor aynı zamanda jeneratördür ve hızlandıkça kaynağa karşı gerilim üretir. Tork sabiti (N·m/A) ile
geri-EMK sabiti (V·s/rad) SI birimlerinde aynı sayıdır.

Panelde motorun yalnızca en büyük torkunu seçersin. Gerilim, akım sınırı ve sargı direnci (0.4 Ω) bütün motorlarda aynıdır. Bu yüzden güçlü
motor daha yavaştır; bedava tork yoktur:

| En büyük tork | K | Boşta hız | Referans yükü tutarken |
|---|---|---|---|
| 10 N·m | 1 N·m/A | 1375 °/s | 10 A çeker, yetmez |
| 20 N·m | 2 N·m/A | 688 °/s | 6.13 A, 15 W |

Yükü hareketsiz tutan motor mekanik iş yapmaz. Çektiği 15 W'ın tamamı ısıya dönüşür.

Rotorun eylemsizliği motorun büyüklüğünden tahmin edilir: `J = 5·10⁻⁵ · τ^(5/3)` kg·m². Benzer biçimli motorlarda tork boyutun küpüyle,
eylemsizlik beşinci kuvvetiyle büyür. Çarpan, 1 N·m'lik tipik bir servo motora göre seçilmiştir. Bu bir **tahmindir**, katalog verisi değildir.

**Hesap yöntemi.** Geri-EMK ve sürtünme hareketi yavaşlatan bir fren gibidir. Bunları adımın başındaki hızla hesaplarsak, hafif kol ve
güçlü motorda düzeltme gerekenden büyük olur ve simülasyon patlar. Bu yüzden eklemin adım *sonundaki* hızı denklemden çözülür ve kuvvetler
o hızla hesaplanır (doğrusal örtük yöntem). Kod: `GearedMotor.Step`.

## 5. Dişli kutusu

Dişli kutusu hızı `N`'ye böler, torku `N` ile çarpar. Bir kısmı sürtünmede kaybolur:

```
verim   η = 0.95^kademe       her kademe en çok 10:1
tork    τ_eklem = τ_motor · N − kayıp
kayıp   (1 − η) · |τ_motor · N|     her zaman harekete ters yönde
```

0.5 N·m'lik motor 40:1 (iki kademe) ile hareket ederken 0.5 · 40 · 0.9025 = 18.05 N·m verir. Bu, 12.2625 N·m'lik yükü tutmaya yeter.

Kayıp sabit bir çarpan değil, iletilen torkla orantılı bir sürtünmedir. Bunun iki sonucu vardır. Yük motoru geri sürdüğünde sürtünme
frene yardım eder. Eklem dururken kayıp sıfıra iner, çünkü hareket yoktur. Gerçek dişlide duran eklemi yerinde tutan bir statik sürtünme
de vardır; modelde yoktur (bölüm 10).

**Rotorun yansıması.** Motor, eklemden `N` kat hızlı döner. Eklem tarafından bakınca rotorun eylemsizliği `N²` kat büyük görünür. 0.5 N·m'lik
motorun rotoru 20 N·m'liğinkinin yaklaşık 470'te biridir. Yine de 40:1 dişlinin arkasında eklemden bakınca daha büyüktür: 0.0074 yerine
0.0252 kg·m².

Unity'nin `ArticulationBody` bileşeninde bunun için bir ayar yok (PhysX 5'teki karşılığı *armature*). Biz bu eylemsizliği kolun kendi
eylemsizliğine ekliyoruz. Tek eklemde bu kesin sonuç verir. Çok eklemli kolda ise bir uzvun rotoru önceki eklemlere de ağırlık yapmış gibi
görünür, bu yanlıştır. V0.3'te başka bir çözüm gerekecek.

## 6. Isı ve sensörler

**Sargı sıcaklığı.** Akımın ısıttığı, havanın soğuttuğu tek bir kütle:

```
C · dT/dt = i² · R(T) − (T − 25 °C) / R_ısıl          C = 120 J/K,  R_ısıl = 2.5 K/W
R(T) = 0.4 Ω · (1 + 0.0039 · (T − 20 °C))             bakır ısındıkça direnci artar
```

Zaman sabiti 300 saniyedir, bu yüzden aşırı yük hemen değil dakikalar içinde zarar verir. Referans deneyde 20 N·m'lik motor 70 °C'de
dengelenir. 10 N·m'lik motor sürekli 10 A çeker, yaklaşık 7 dakikada 120 °C sınırına ulaşır ve denetleyici onu kapatır. 4× hızda
oynatırsan bunu 2 dakikadan kısa sürede görürsün.

**Sensörler.** Denetleyici gerçek değerleri görmez, yalnızca sensörlerin verdiğini görür:

| Ölçüm | Sensör | En küçük adım |
|---|---|---|
| Açı | 14 bit manyetik kodlayıcı (AS5047 sınıfı) | 0.022° |
| Akım | Şönt yükselteç, 1.65 V ± 0.11 V/A, 12 bit ADC | 7.3 mA |
| Kaynak gerilimi | 10:1 bölücü, 12 bit ADC | 8 mV |
| Sargı sıcaklığı | 0.5 V + 10 mV/°C, 12 bit ADC | 0.08 °C |

Hız ölçülmez, açıdan tahmin edilir. Panelde "Denetleyici tahmini" başlığı altındaki değerler bunlardır ve simülasyonun gerçek değerlerinden
küçük farklarla ayrılır.

## 7. Denetim

Denetleyici 1 ms'de bir çalışır ve iç içe geçmiş halkalardan oluşur. Her halka bir sonrakine hedef verir:

```
hareket profili → konum → hız → akım → gerilim
```

- **Profil**, hedefe yumuşak bir yol çizer. İvmesi, motorun yükü tuttuktan sonra kalan torkunun %70'ine göre seçilir. Hızı, kaynağın
  sargıya tam akımı hâlâ verebildiği hızı aşmaz: `(0.98 · V − R · i_max) / (K · N)`.
- **Konum ve hız halkaları** profili izler:

```
v_hedef = v_profil + (ω_b/2) · (θ_profil − θ)
a       = a_profil + 3·ω_b · (v_hedef − v) + ω_b² · ∫(v_hedef − v) dt
i_hedef = a · I / (amper başına eklem torku)          en çok ±10 A
```

- **Akım halkası** gerilimi hesaplar: `V = R · i_hedef + geri-EMK + küçük düzeltme`.

Bütün kazançlar tek sayıdan çıkar: bant genişliği `ω_b` = 20 rad/s. Kapalı çevrimin kutupları −0.29·ω_b, −ω_b ve −1.71·ω_b'dir. Üçü de
gerçek sayı olduğu için kol kendi başına salınmaz.

**Kol neden başlangıçta 1° kadar çöküyor?** Denetleyici yükün ağırlığını bilmez. İntegral terimi gereken torku bulana kadar kol 0.95°
iner, sonra hedefe döner. Gerçek denetleyicilerde de böyledir. Yükü bilen bir ileri besleme (V0.4) bunu ortadan kaldırır.

**Tork eğrisi başta neden titriyor?** Kodlayıcı açıyı 0.022°'lik basamaklarla verir. Bir basamak hız tahminini 1.1°/s, tork isteğini 0.7 N·m
oynatır. Kol hedefe yavaşça dönerken basamakları tek tek geçer; tork da ilk 1.5 saniyede etkin değeri 0.4 N·m olan bir titreme gösterir. Aynı
deney 22 bitlik bir kodlayıcıyla denendiğinde bu değer 0.04 N·m'ye indi. Gerçek eklemlerde de iyi kodlayıcı bu yüzden önemlidir.

**Neden 20 rad/s?** Hız, kutupları 250 rad/s'de olan bir gözlemciyle açıdan tahmin edilir. Bu tahmin ve toplam 1.5 ms'lik örnekleme
gecikmesi, denetimi biraz geciktirir. Gecikme payını ölçen *faz payı* 20 rad/s'de 42°, 40 rad/s'de yalnızca 15°'dir. İlk denemede 40
kullanılmıştı ve motor vızıldıyordu.

**Hız sınırı neden var?** Büyük dişli oranında motor yükü kolayca taşır ama yavaş döner. İlk sürümde profil bunu hesaba katmıyordu: kol
geride kalıyor, denetleyici de bunu ağır yük sanıp "motor bu yükü taşıyamıyor" diyordu.

**Panelin uç değerlerinde ne olur?** Yükünü en az %15 payla taşıyabilen 1420 tasarım tarandı. Hepsi hedefe vardı, hiçbiri yanlış uyarı
vermedi. İki sınır görüldü:

- Hedefi aşma 40 tasarımda 1°'yi geçti. En büyüğü 2.8°'ydi: 60 N·m'lik motor, yüksüz 0.2 m'lik kol, 360°/s.
- Çok güçlü motor ve 100:1 dişlide kol dururken akım titrer (60 N·m'de etkin değer 1.9 A). Kodlayıcının en küçük adımı, `N²` kat büyüyen
  rotor eylemsizliğiyle çarpılınca büyük bir tork isteğine dönüşür.

**Koruma.** Denetleyici şu durumlarda motoru kapatır: art arda 3 geçersiz kodlayıcı okuması, art arda 3 kez 13 A üstü akım, 120 °C üstü
sargı, 12 V altı kaynak, bilgisayardan 0.5 s boyunca mesaj gelmemesi (yalnızca STM32). Kol 0.25 s boyunca profilin 5°'den fazla
gerisinde kalırsa "motor bu yükü taşıyamıyor" der ama denemeye devam eder.

Aynı denetim yasası iki dilde yazılıdır: `Firmware/src/joint_controller.c` (STM32'de çalışan) ve `JointControlLaw.cs` (Renode yokken).
İkisinin aynı sonucu verdiğini bir test denetler.

## 8. Zaman adımı ve sayısal hata

Fizik 1 ms'lik sabit adımlarla ilerler. Bu, STM32'nin denetim periyoduna eşittir ve ekranın kare hızından bağımsızdır. Bilgisayar
yetişemezse adım büyümez, simülasyon gerçek zamandan yavaşlar ve ekran bunu yazar.

PhysX her adımda önce hızı, sonra yeni hızla açıyı günceller (yarı örtük Euler). Hata adımla orantılıdır. Kolu yataydan bırakıp 2 saniye
sallandırınca, kesin çözüme en büyük uzaklık:

| Adım | Hata |
|---|---|
| 1 ms | 0.18° |
| 20 ms (Unity varsayılanı) | 3.69° |

1 ms adımda motor ve denetleyiciyle birlikte bir adım 13 µs sürdü (2.8 GHz sunucu işlemcisi, Unity dışında). Gerçek zamanda bu, 60 FPS'lik
bir karenin yaklaşık %1.3'üdür. Yani doğruluktan ödün vermek için bir neden yok. Çok gövdeli robotlarda yeniden ölçülmelidir.

PhysX bir döner eklemin açısını yalnızca ±1 tur aralığında tutar; kol bu aralıktan çıkınca okuma birden 2 tur geri atlar. `ContinuousAngle`
turları sayarak bunu düzeltir.

## 9. Doğrulama sonuçları

Referans kol, 1 ms adım. "Hesap" sütunu yukarıdaki formüllerdir. PhysX sütunu Unity'nin kullandığı çözücü ailesinin 4.1.1 sürümüdür ve
Unity'nin dışında koşmuştur. STM32 sütununda denetleyici, Renode içinde çalışan derlenmiş firmware'dir; kolu C# modeli hareket ettirir.

| Deney | Hesap | PhysX 4.1.1 | STM32 (Renode) |
|---|---|---|---|
| 20 N·m motorla yatay tutma torku | 12.2625 N·m | 12.2623 N·m | 12.2631 N·m |
| Aynı deneyde geçici çökme | — | 0.95° | 0.96° |
| 10 N·m motor yatayda tutabilir mi? | hayır | hayır | hayır |
| 10 N·m motorun denge açısı (sönümlü) | −35.36° | ölçülmedi | −35.38° |
| 10 N·m motorla en derin salınım (sönümsüz) | −62.1° | −62.4° | ölçülmedi |
| Yükü tutabilen en küçük motor | 12.2625 N·m | 12.275 N·m | ölçülmedi |
| Küçük salınım periyodu | 1.38155 s | 1.38158 s | — |
| 60 s serbest salınımda enerji hatası | %0 | %0.20 | — |
| Motorla 75° hareket, C# modeline en büyük fark | 0° | 0.0048° | 0.169° |

En küçük motorun hesaptan biraz büyük çıkması beklenir: tam sınırdaki motor kolu hedefe çok yavaş çeker ve deney 12 saniyeyle sınırlıdır.
STM32'nin farkı, seri hattan komut almasının 13 ms sürmesi düzeltildikten sonra kalan farktır.

**Unity'nin kendisinde henüz ölçüm yok.** Aynı deneyler Unity için de yazıldı ama geliştirme ortamında Unity lisansı olmadığından
koşturulamadı. Ayrıntı ve nasıl koşturulacağı: [TESTING.md](TESTING.md).

## 10. Varsayımlar

| Model | Yok saydığımız | Sonucu | Planlanan sürüm |
|---|---|---|---|
| Kol | Esneme, bağlantı parçalarının kütlesi, hava direnci | Gerçek kol biraz daha ağır ve sönümlüdür | — |
| Kol | Temas ve çarpışma | Kol bugün açıkta döner ve hiçbir şeye değmez. Yoluna bir engel konsa içinden geçerdi | V0.2 |
| Motor | Sargı endüktansı | Akım gerilimi anında izler. Endüktans zaman sabiti 1 ms'den kısa olduğu sürece doğrudur | — |
| Motor | Demir kayıpları, vuruntu torku, manyetik doyma, fırça sürtünmesi | Boşta akım gerçekte sıfır değildir | V0.5 |
| Dişli | Boşluk (backlash), esneklik, statik sürtünme, dişlinin dayanabileceği en büyük tork | Hassas konumlandırma gerçekte daha zordur; dişli kırılmaz | V0.3 |
| Kaynak | Batarya yok; 24 V hiç düşmez, frenleme enerjisini sınırsız kabul eder | Gerilim düşümü ve çalışma süresi yok | V0.5 |
| Sürücü | İdeal köprü, PWM'in ortalaması | Anahtarlama kaybı ve akım dalgalanması yok | V0.5 |
| Isı | Gövde ve sargı tek kütle, havalandırma sabit | Gerçek sargı kısa aşırı yükte daha hızlı ısınır | V0.5 |
| Sensörler | Gürültü, kayma, sıcaklık etkisi | Yalnızca çözünürlük sınırı var | V0.6 |

TITAN'ın profesyonel mühendislik yazılımı doğruluğunda olduğu iddia edilmez. Doğrulanan şey bölüm 9'daki deneylerdir.
