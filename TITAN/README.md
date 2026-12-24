# TITAN — Robotics Engineering Sandbox

Kendi robotunu tasarlayıp gerçek fizik altında denediğin bir mühendislik oyununun ilk adımı. Bugün içinde tek bir deney var: motorlu, tek
eksenli bir robot kolu. Kolun uzunluğunu, yükü, motoru ve dişliyi değiştirir, motorun yükü taşıyıp taşıyamadığını görürsün. Motoru istersen
gerçek bir mikrodenetleyicinin (STM32F429ZI) programı yönetir; bu program emülatörde çalışır.

> **Durum:** 0.1.0, geliştirme sürüyor. Hesaplar, firmware ve fizik deneyleri Unity'nin dışında doğrulandı. Proje Unity'de **henüz hiç
> açılmadı**; ilk açılışta düzeltme gerekebilir. Ne kaldığı: [TASKS.md](TASKS.md). Ne sınandı: [TESTING.md](Documentation/TESTING.md).

## Gerekenler

| Ne için | Program |
|---|---|
| Oyunu çalıştırmak | Unity **6000.3.31f1** (6.3 LTS) ve HDRP'yi destekleyen bir ekran kartı |
| STM32 emülasyonu (isteğe bağlı) | [Renode](https://github.com/renode/renode) 1.16.1 |
| Testler ve telefon sürümü (isteğe bağlı) | .NET 8 SDK |
| Firmware'i yeniden derlemek (isteğe bağlı) | `arm-none-eabi-gcc`, `make` |

## İlk açılış

1. Unity Hub'da **Add → Add project from disk** ile `TITAN` klasörünü ekle. Hub, 6000.3.31f1 kurulu değilse onu kurmayı önerir.
2. Projeyi aç. İlk açılış paketleri indirdiği için uzun sürer. HDRP ayar dosyalarını yükseltmek isterse kabul et.
3. `Assets/Titan/Scenes/Workbench.unity` sahnesini aç ve Play'e bas. Sahne düzenleme kipinde boş görünür; laboratuvar Play'de kurulur.
4. İlk seferde [TESTING.md içindeki listeyi](Documentation/TESTING.md#4-unityde-ilk-açılış) izle.

## Telefonda

Unity projesi bu hâliyle iPhone'da çalışmaz ([nedeni](Documentation/ARCHITECTURE.md#4-kararlar)). Telefon için aynı deneyin tarayıcıda açılan bir
sürümü var. Hesaplar, dört hazır deney, dokuz ayar, grafikler ve ölçümler aynıdır. Görüntü daha sadedir; STM32 emülasyonu ve CSV kaydı yoktur.
iOS 16.4 veya yenisi gerekir. Gerçek bir iPhone'da henüz denenmedi.

1. `TITAN` klasöründe derle: `dotnet publish Dotnet/Titan.Web -c Release`
2. Çıkan klasörü bir web sunucusuyla aç. Python ile:
   `python3 -m http.server 8000 --directory Dotnet/Titan.Web/bin/Release/net8.0/publish/wwwroot`
3. Aynı Wi-Fi'deki telefonda Safari'yi açıp `http://<bilgisayarın IP adresi>:8000` yaz. Aynı bilgisayarda `http://localhost:8000` de olur.

Sunucu açık kaldıkça sayfayı ağdaki herkes görebilir. Dosyalar durağandır, herhangi bir web barındırmasına da konabilir. Derlenmiş hâli
proje sahibinin claude.ai hesabında hazır durur ([TASKS.md](TASKS.md#şu-anki-durum)).

Tek parmak kamerayı döndürür, iki parmak yakınlaştırır ve kaydırır, çift dokunuş genel görünüme döner. Bir deneye dokununca hemen başlar.

## Dört hazır deney

Üstteki düğmelerle seçilir, Space ile başlar. Kol 0.5 m ve 1 kg, yük 2 kg; yatayda gereken tork 12.2625 N·m.

| Deney | Beklenen sonuç |
|---|---|
| 20 N·m motor | Kol 1° kadar iner, yataya döner ve durur. Motor 12.26 N·m ve 6.13 A verir |
| 10 N·m motor | Kolu yatayda tutamaz. Kol yatay ile −62° arasında sallanır. Motor yaklaşık 7 dakikada aşırı ısınıp kapanır |
| 0.5 N·m motor + 40:1 dişli | Küçük motor, dişliyle aynı yükü taşır |
| Yükü kaldır | Kol −90°'den 45°'ye çıkar ve orada kalır |

Denemeye değer başka değerler: [TECHNICAL_DESIGN_DOCUMENT.md](Documentation/TECHNICAL_DESIGN_DOCUMENT.md#1-motorlu-eklem-deneyi).

## Kontroller

| Tuş veya fare | İş |
|---|---|
| Space | Oynat, duraklat |
| . (nokta) | Duraklatılmışken 10 ms ilerle |
| R | Başa dön |
| 1, 2, 3, 4 | Genel, ön, yan, üst görünüm |
| F | Kola odaklan |
| Sol veya sağ tuşla sürükle | Kamerayı döndür |
| Orta tuşla veya Shift ile sürükle | Kamerayı kaydır |
| Tekerlek | Yakınlaş, uzaklaş |

## STM32F429ZI emülasyonu

Renode olmadan da her şey çalışır; motoru o zaman aynı denetim yasasının C# hâli yönetir. Gerçek firmware'i çalıştırmak için:

1. Renode'u [resmi kılavuza](https://renode.readthedocs.io/en/latest/introduction/installing.html) göre kur.
2. TITAN onu PATH'te, `Program Files\Renode`, `/opt/renode` ve `/Applications/Renode.app` içinde arar. Başka yerdeyse `TITAN_RENODE` ortam
   değişkenine programın veya klasörünün yolunu yaz, sonra Unity Hub'ı ve Unity'yi yeniden başlat.
3. Sağ üstte **STM32F429ZI** düğmesine bas. Birkaç saniye sonra alttaki çubukta firmware'in adı görünür.

Yalnızca Linux'ta denendi. Windows ve macOS yolları Renode'un belgelerine göre yazıldı.

Firmware'i değiştirdiysen `make -C Firmware install` onu derleyip Unity'nin kullandığı yere koyar. Nasıl çalıştığı:
[TECHNICAL_DESIGN_DOCUMENT.md, bölüm 2](Documentation/TECHNICAL_DESIGN_DOCUMENT.md#2-stm32f429zi-emülasyonu-ve-köprü).

## Testler

```bash
dotnet test Dotnet/Titan.Tests     # Unity gerekmez, 20 saniye
make -C Firmware test              # firmware'in donanımdan bağımsız kısmı
```

Unity'de: Window → General → Test Runner. Telefon sürümünün testleri ve ayrıntılar: [TESTING.md](Documentation/TESTING.md).

## Belgeler

| Belge | Yanıtladığı soru |
|---|---|
| [TASKS.md](TASKS.md) | Nerede kaldık, sırada ne var? |
| [AGENTS.md](AGENTS.md) | Bu projede nasıl çalışılır? |
| [CHANGELOG.md](CHANGELOG.md) | Ne değişti? |
| [PROJECT_VISION.md](Documentation/PROJECT_VISION.md) | Neden yapıyoruz? |
| [GAME_DESIGN_DOCUMENT.md](Documentation/GAME_DESIGN_DOCUMENT.md) | Oyuncu ne yaşar? |
| [DEVELOPMENT_ROADMAP.md](Documentation/DEVELOPMENT_ROADMAP.md) | Hangi sürümde ne var, ne ters gidebilir? |
| [ARCHITECTURE.md](Documentation/ARCHITECTURE.md) | Kod nasıl bölündü ve neden? |
| [TECHNICAL_DESIGN_DOCUMENT.md](Documentation/TECHNICAL_DESIGN_DOCUMENT.md) | Her sistem nasıl çalışıyor? |
| [PHYSICS_MODEL.md](Documentation/PHYSICS_MODEL.md) | Hangi formül, hangi varsayım, ne kadar doğru? |
| [TESTING.md](Documentation/TESTING.md) | Ne sınandı, ne sınanmadı? |

## Lisanslar

Kod, modeller, dokular ve firmware bu proje için yazıldı; firmware görüntüsünde kütüphane kodu yoktur. Dışarıdan gelenler:

| Ne | Lisans | Depoda mı |
|---|---|---|
| `Assets/Settings` (HDRP ayar dosyaları, Unity'nin HDRP şablonundan) | Unity Companion License | Evet |
| three.js r170 (telefon sürümünün 3B çizimi, `Dotnet/Titan.Web/wwwroot/lib`) | MIT | Evet |
| .NET 8 çalışma ortamı (telefon sürümüyle birlikte sunulur) | MIT | Hayır, derlerken iner |
| Renode | MIT | Hayır, oyuncu kurar |
| PhysX 4.1.1 (yalnızca doğrulama) | BSD-3-Clause | Hayır, derlerken iner |

three.js ile .NET'in lisans metinleri derlenen sayfanın içindedir. Projenin kendi lisansı henüz seçilmedi.
