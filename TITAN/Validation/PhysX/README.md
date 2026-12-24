# PhysX 4.1 çapraz doğrulaması

Unity 6, `ArticulationBody` bileşenini PhysX 4'ün indirgenmiş koordinatlı (reduced coordinate) çözücüsüyle hesaplar.
Bu klasör aynı test düzeneğini Unity olmadan, açık kaynak PhysX 4.1.1 ile kurar. Motor, denetleyici ve deney kodu
Unity'de çalışanla aynıdır; yalnızca mekaniği hesaplayan parça değişir. Testler de aynı dosyadan gelir:
`Assets/Titan/Tests/PlayMode/JointPlantTests.cs`, Unity'de `ArticulationBody` ile, burada PhysX 4.1.1 ile koşar.

**Neyi gösterir:** Seçilen gövde ağacı, zaman adımı, sönüm ayarları ve tork uygulama biçimi bu çözücüde doğru sonuç veriyor.
**Neyi göstermez:** Unity'nin kendisinin doğru kurulduğunu. Onu `Assets/Titan/Tests/PlayMode` altındaki testler denetler.

## Çalıştırma

64 bit Linux, `clang++`, `ninja`, Python 3.12+ ve .NET 8 SDK gerekir. Kaynaklar (BSD-3-Clause) crates.io üzerinden iner ve
SHA-256 özetiyle denetlenir.

```bash
python3 Validation/PhysX/build.py
export TITAN_PHYSX="$PWD/Validation/PhysX/build/libtitan_physx.so"
dotnet test Dotnet/Titan.PhysX.Tests
```

`TITAN_PHYSX` ayarlı değilse testler başarısız olmaz, atlanır.

## Sonuçlar

1 ms adım, Unity'nin varsayılan yineleme sayıları (6 konum, 1 hız):

| Deney | Hesap | PhysX 4.1.1 |
|---|---|---|
| Küçük salınım periyodu | 1,38155 s | 1,38158 s |
| 20 N·m motorla yatay tutma torku | 12,2625 N·m | 12,2623 N·m |
| Yükü tutabilen en küçük motor | 12,2625 N·m | 12,275 N·m (arama aralığı 0,01 N·m) |
| 10 N·m motor | tutamaz | tutamadı |
| 2 s serbest düşüş, tam çözüme en büyük uzaklık | 0° | 0,18° |
| Aynı düşüş, Unity'nin varsayılan 20 ms adımıyla | 0° | 3,69° |
| 60 s serbest salınımda enerji hatası | %0 | %0,20 |
