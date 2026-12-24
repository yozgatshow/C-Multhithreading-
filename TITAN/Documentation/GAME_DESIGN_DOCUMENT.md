# Oyun tasarımı

Bu belge oyuncunun ne yaptığını, ne gördüğünü ve oyunun ona nasıl öğrettiğini anlatır. Bugün var olanlar ile planlananlar her bölümde ayrı
yazılmıştır. İlkeler [PROJECT_VISION.md](PROJECT_VISION.md), sürümler [DEVELOPMENT_ROADMAP.md](DEVELOPMENT_ROADMAP.md) içindedir.

## 1. Ana döngü

| Adım | Oyuncu ne yapar | Oyun ne gösterir | Durum |
|---|---|---|---|
| Tasarla | Parça ve ölçü seçer | Kütle, gereken tork, ağırlık merkezi | Dokuz parametre ile var |
| Kur | Parçaları bağlantı noktalarından birleştirir | Uyan ve uymayan bağlantılar | V0.1'in kalan işi, V0.2 |
| Bağla | Güç ve sinyal kablolarını çeker | Akım yolu, eksik bağlantı | V0.5 |
| Programla | Blok veya metinle davranış yazar | Çalışan adım, değişkenler | V0.7 |
| Dene | Simülasyonu başlatır | Robotun gerçek hareketi | Var |
| İncele | Durdurur, yavaşlatır, ölçer | Grafikler, durum lambası, CSV | Var |
| İyileştir | Bir şeyi değiştirir | Öncekiyle fark | Karşılaştırma V0.9 |

Bir tur kısa olmalı. Bugün bir değer değişince deney o anda baştan başlar; kurma veya yükleme beklenmez. Yeni sistemler bunu
bozmamalı.

## 2. Oyun kipleri

Üç kip de aynı simülasyonu kullanır; yalnızca amaç ve başlangıç durumu değişir.

- **Sandbox** (önce bu): Amaç yok, sınır yok.
- **Robotics Lab:** Hazır düzenek ve tek bir soru. Bugünkü dört hazır deney bunun ilk örneğidir. Sırada: PID ayarı, sensör kalibrasyonu,
  batarya verimi.
- **Engineering Challenges** (V0.9): Ölçülebilir bir hedef. Örneğin "5 kg'ı en az enerjiyle 1 m yukarı kaldır". Puan yerine ölçülen sayı
  gösterilir; oyuncu kendi önceki sonucuyla yarışır.

## 3. Oyun nasıl öğretir

**Kural: önce göster, sonra açıkla.** Oyuncu 10 N·m'lik motoru başlatır ve kolun düştüğünü görür. Panelde "yatayda gereken tork 12.2625 N·m"
ile "eklemde en büyük tork 10 N·m" yan yana durur. Açıklama bu iki sayının içindedir; ayrıca uzun metin gerekmez.

**Başarısızlık bir sonuçtur, ceza değildir.** Her başarısızlığın görünen bir nedeni olmalı:

| Ne olur | Oyuncu ne görür | Durum |
|---|---|---|
| Motor yetersiz | Kol iner, sarı lamba: "Motor bu yükü taşıyamıyor" | Var |
| Motor aşırı ısınır | Sıcaklık yükselir, kırmızı lamba, motor kapanır, yük düşer | Var |
| Robot devrilir | Ağırlık merkezi destek alanının dışına çıkar, o an işaretlenir | V0.8 |
| Batarya biter | Gerilim düşer, robot yavaşlar | V0.5 |
| Program takılır | Hangi satırda beklediği görünür | V0.7 |

**Öneri: tahmin et, sonra dene.** Lab kipinde Play'den önce oyuncuya "tutacak mı?" diye sorulabilir. Tahmin etmek, sonucu akılda bırakır.
Bunun iyi hissettirip hissettirmediği bir prototiple denenmeli.

## 4. Arayüz

Bugünkü düzen:

| Bölge | İçerik |
|---|---|
| Üst | Hazır deneyler, denetleyici seçimi, dil |
| Sol | Parametreler: mekanik, tahrik, hareket |
| Orta | 3B görünüm, kamera düğmeleri, ağırlık merkezi |
| Sağ | Durum lambası; simülasyon, hesap ve sensör tahmini |
| Alt | Oynat, adım, başa dön, hız, CSV; açı ve tork grafikleri |

V0.2'de sol panel parça kütüphanesine, sağ panel seçili parçanın özelliklerine dönüşür; üst çubuğa kaydet, geri al ve kip geçişi gelir. Alt
panel aynı kalır.

Telefonda aynı bilgi tek sütuna sığar: üstte 3B görünüm, altında durum lambası ve üç ana sayı, onun altında dört sekme (Deneyler, Ayarlar,
Grafikler, Ölçümler), en altta oynatma düğmeleri. Telefon yatay tutulunca sekmeler sağa geçer. Bir deneye dokunmak onu hemen başlatır; küçük
ekranda ikinci bir düğme aramak gerekmez.

Kurallar:

- Bir değer değişince sonucu aynı ekranda görünür. Ayrı bir "uygula" düğmesi yoktur.
- Renk tek başına bilgi taşımaz; yanında her zaman yazı vardır.
- Her sayının birimi yanında yazar.
- Sık kullanılan her işlemin bir kısayolu vardır ve düğmenin üstünde yazar.
- Bir düğme işe yaramıyorsa soluktur, kaybolmaz.

Eksikler [TASKS.md](../TASKS.md) içindedir: açıklama balonları, daraltılabilen paneller.

## 5. Kamera

| Kip | Hareketler | Durum |
|---|---|---|
| Mühendislik | Döndür, kaydır, yakınlaş, kola odaklan; genel, ön, yan ve üst görünüm | Var |
| Mühendislik | Ortografik ve izometrik görünüm | V0.1'in kalan işi |
| Birinci şahıs | Laboratuvarda yürüme, tezgâha yaklaşma | V0.2 |
| Simülasyon | Robotu izleyen kamera, robotun üstündeki kamera | V0.3, sensör kamerası V0.6 |

Kamera hiçbir zaman kendiliğinden dönmez. Hareketleri yumuşaktır ama gecikmeli hissettirmez; duvarların içinden geçmez.

## 6. Görsel yön

Hedef: bakımlı, çalışan bir Ar-Ge laboratuvarı. Ne steril bir vitrin ne de dağınık bir atölye.

**Renkler.** Oda ve arayüz nötr tonlardadır; renk yalnızca anlam taşır.

| Renk | Nerede |
|---|---|
| Grafit siyahı, metalik gri, endüstriyel beyaz, fırçalanmış gümüş | Oda, tezgâh, düzenek, panel |
| Güvenlik turuncusu | Dikkat isteyen yer: kolun erişim alanı, mil, artı kutup; panelde tork eğrisi |
| Camgöbeği | Bilgi: seçili öğe, açı eğrisi, ağırlık merkezi |
| Yeşil, sarı, kırmızı | Yalnızca durum: tutuyor, zorlanıyor, arıza |

**Malzemeler.** Fırçalanmış alüminyum, siyah eloksal, paslanmaz çelik, toz boya, mat polimer, kauçuk ve epoksi zemin var. Karbon fiber, akrilik
ve temperli cam onları kullanan ilk parçayla gelecek.

**Parçalar.** Kenarlar pahlıdır; gerçek parçada jilet gibi kenar olmaz. Delikler ve cıvatalar gerçekten bağlanan yerlerdedir. Yazılar gerçek
değer taşır, örneğin yükün üstünde kendi kütlesi yazar. Kullanım izleri hafif olmalıdır.

**Işık.** Tavandan yumuşak ve dengeli. Parlaklıklar gerçek birimlerle ayarlıdır.

**Kaçınılanlar.** Neon, belirgin bloom, mercek parlaması, alan derinliği, hareket bulanıklığı. Bunlar ölçüm yapılan bir sahnede ayrıntı
saklar.

## 7. Ses

Bugün ses yok. Öneri: motorun sesi dekor değil göstergedir. Perdesi hızdan, şiddeti akımdan gelirse oyuncu zorlanan motoru ekrana bakmadan
duyar. İlk deneme V0.3'te.

## 8. Açık sorular

Bunlar birlikte karar verilecek tasarım sorularıdır:

- Parçaların bir bedeli (para, zaman) olmalı mı, yoksa sandbox tamamen serbest mi?
- Parçalar aşırı yükte kırılmalı mı? Fizik tarafındaki bedeli [PHYSICS_MODEL.md, bölüm 3](PHYSICS_MODEL.md#karar-ve-modüler-robotlara-etkisi)
  içinde.
- Robotics Lab deneyleri sıralı bir ders mi olmalı, serbest bir liste mi?
