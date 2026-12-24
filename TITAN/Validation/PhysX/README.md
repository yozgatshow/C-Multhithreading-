# PhysX 4.1 çapraz doğrulaması

Unity 6, `ArticulationBody` bileşenini PhysX 4'ün indirgenmiş koordinatlı (reduced coordinate) çözücüsüyle hesaplar.
Bu klasör aynı çözücüyü Unity olmadan, açık kaynak PhysX 4.1.1 ile çalıştırır. İçinde iki program var.

**Test düzeneği (`titan_physx.cpp`).** Robot kolunu Unity'deki gibi kurar. Motor, denetleyici ve deney kodu Unity'de çalışanla aynıdır;
yalnızca mekaniği hesaplayan parça değişir. Testler de aynı dosyadan gelir: `Assets/Titan/Tests/PlayMode/JointPlantTests.cs`, Unity'de
`ArticulationBody` ile, burada PhysX 4.1.1 ile koşar.

- **Neyi gösterir:** Seçilen gövde ağacı, zaman adımı, sönüm ayarları ve tork uygulama biçimi bu çözücüde doğru sonuç veriyor.
- **Neyi göstermez:** Unity'nin kendisinin doğru kurulduğunu. Onu `Assets/Titan/Tests/PlayMode` altındaki testler denetler.

**Yöntem karşılaştırması (`compare_joints.cpp`).** Aynı mekanizmaları bir kez tek ağaç (Unity'de `ArticulationBody`), bir kez ayrı gövdeler
ve kısıtlar (`Rigidbody` + `ConfigurableJoint`) olarak kurup esnemeyi, enerji hatasını ve hızı ölçer. Bir test değildir; tablo basar.

Sonuçlar ve yorumları [PHYSICS_MODEL.md](../../Documentation/PHYSICS_MODEL.md) içindedir: karşılaştırma bölüm 3'te, doğrulama bölüm 9'da.

## Çalıştırma

64 bit Linux, `clang++`, `ninja`, Python 3.12+ ve .NET 8 SDK gerekir. Kaynaklar (BSD-3-Clause) crates.io üzerinden iner ve
SHA-256 özetiyle denetlenir. Komutlar `TITAN` klasöründe çalıştırılır.

```bash
python3 Validation/PhysX/build.py

# testler
export TITAN_PHYSX="$PWD/Validation/PhysX/build/libtitan_physx.so"
dotnet test Dotnet/Titan.PhysX.Tests

# yöntem karşılaştırması, yaklaşık 10 saniye sürer
Validation/PhysX/build/compare_joints
```

`TITAN_PHYSX` ayarlı değilse testler başarısız olmaz, atlanır.
