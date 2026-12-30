# Laz Ziya: Karaliman 1934 (iPhone ve iPad)

Tarayıcıda çalışan three.js oyununun Unity 6.3 LTS ile yeniden yazılmış hâli. Yatay ekranda, dokunmatik kontrollerle oynanır. Laz Ziya ve diğer yedi karakter Blender'da yeniden tasarlandı.

![Laz Ziya](Gorseller/ziya_sokak.jpg)

## iPhone'a kurmak

Gerekenler:

- Xcode kurulu bir Mac
- Unity Hub ve Unity **6000.3.31f1**. Kurarken **iOS Build Support** modülünü de işaretle. Sürüm listede yoksa tarayıcıya `unityhub://6000.3.31f1/52445af23368` yaz.
- Bir Apple hesabı. Kendi telefonuna kurmak için ücretsiz hesap yeter. App Store ve TestFlight için ücretli geliştirici üyeliği gerekir.
- iOS 15 veya üstü bir iPhone ve kablosu

Adımlar:

1. Unity Hub'da **Add > Add project from disk** ile bu klasörü (`LazZiya-Unity`) seç ve aç. İlk açılışta Unity bütün dosyaları içe aktarır, biraz sürer.
2. Üst menüden **Laz Ziya > iPhone için Xcode projesi oluştur**'u seç. Proje iOS'a kendiliğinden çevrilir, Xcode projesi `Builds/iOS` klasörüne yazılır.
3. Çıkan pencerede **Xcode'da aç**'a bas.
4. Xcode'da solda **Unity-iPhone**'u, ortada **Signing & Capabilities**'i seç. *Team* olarak kendi Apple hesabını göster. Kimliğin başkasına ait olduğunu söylerse `com.zoboslai.lazziya` yerine kendine ait bir ad yaz, örneğin `com.adin.lazziya`.
5. iPhone'u kabloyla bağla, telefonda **Güven**'e bas. Xcode'un üst çubuğunda telefonunu seç ve ▶'ye bas.

Telefon ilk seferde iki izin ister:

- **Geliştirici Modu:** Ayarlar > Gizlilik ve Güvenlik > Geliştirici Modu. Açınca telefon yeniden başlar.
- **Hesaba güvenme:** Ayarlar > Genel > VPN ve Aygıt Yönetimi > kendi hesabın > Güven.

Ücretsiz hesapla kurulan oyun 7 gün sonra açılmaz. Telefonu bağlayıp Xcode'da ▶'ye yeniden basman yeter.

Kimliği kalıcı değiştirmek için: Unity'de Edit > Project Settings > Player > iOS > Other Settings > Bundle Identifier.

Menü yerine komut satırı kullanmak istersen:

```
Unity -batchmode -projectPath . -buildTarget iOS -executeMethod LazZiya.EditorTools.XcodeBuild.CommandLine
```

## Bilgisayarda denemek

`Assets/LazZiya/Scenes/Karaliman.unity` sahnesini aç ve ▶'ye bas.

| Tuş | İş | Tuş | İş |
|---|---|---|---|
| W A S D | yürü, sür | Q | silah değiştir |
| Shift | koş | 1, 2, 3 | Tomson, altıpatlar, silahsız |
| Fare | kamera | Boşluk | el freni |
| Sol tık | ateş | H | korna |
| Sağ tık | nişan | T | şapka |
| E | araba, konuş, al | V | yakın çekim |
| F | arabaya bin, in | M | harita |
| R | şarjör | P, Esc | mola |

Telefonda solda hareket çubuğu, sağda düğmeler var. Kamera için ekranın boş yerinde parmağını sürükle. Haritayı açmak için sol üstteki küçük haritaya dokun. Mola menüsünde ses, şapka, yakın çekim, kamera hassasiyeti ve görüntü kalitesi (**Hızlı**, **Dengeli**, **En iyi görüntü**) var.

Karakterleri yan yana görmek için: **Laz Ziya > Karakterleri sahnede göster**.

![Oyundan dört kare](Gorseller/oyun.jpg)

Bu kareler oyunun kendi sahnesi ve gölgelendiricileriyle, ama Unity dışında bir görüntüleyicide çizildi. Unity'deki görüntü biraz farklı olabilir.

## Karakterler

![Laz Ziya, yakından](Gorseller/ziya_portre.jpg)

![Dört yönden Laz Ziya](Gorseller/ziya_dort_yon.jpg)

![Bütün kadro](Gorseller/kadro.jpg)

Kaynak dosyalar yandaki `LazZiya-Blender` klasöründe. Blender 5.3 veya üstüyle açılır:

- `Ziya.blend`: iskelet, yüz ifadeleri, hazır hareketler (bekleme, yürüyüş, koşu ve diğerleri), gömülü dokular, stüdyo ışıkları.
- `Kadro.blend`: diğer yedi karakter.

Blender'da değiştirdiğin karakteri oyuna aktarmak için **Scripting** sekmesinde `unityye_aktar.py`'yi seçip ▶'ye bas. İki klasör yan yana durduğu sürece dosya doğru yere yazılır.

## Klasörler

| Klasör | İçinde |
|---|---|
| `Assets/LazZiya/Scripts` | oyun kodu (C#) |
| `Assets/LazZiya/Shaders` | karakter, saç, göz, cam, ıslak zemin, gökyüzü gölgelendiricileri |
| `Assets/LazZiya/Resources` | modeller, dokular, sesler, yazı tipleri, hikâye resimleri |
| `Assets/LazZiya/Settings` | URP ayarları, üç görüntü kalitesi için |
| `Assets/LazZiya/Editor` | menüdeki Xcode ve karakter önizleme araçları |

## Ne denendi, ne denenmedi

Proje, Unity editörünün lisans yüzünden açılamadığı bir sunucuda hazırlandı.

Denendi:

- C# kodu Unity 6.3'ün kendi derleyicisi ve kütüphaneleriyle derlendi, hata yok.
- Gölgelendiriciler iPhone'un kullandığı Metal koduna kadar çevrildi: 972 derleme, hata yok.
- Oyun, ekransız bir düzenekte bir bota oynatıldı: beş görev ve baştan sona bütün hikâye; iPhone, iPhone SE, Pro Max ve iPad ekran ölçülerinde.
- Hareket, silah gücü, polis, trafik ve düşman davranışı orijinal oyunun ölçümleriyle karşılaştırıldı.

Denenmedi, ilk açılışta senin görmen gerekiyor:

- Unity editöründe açılış ve Xcode derlemesi
- Gerçek telefonda akıcılık, ısınma, dokunma hissi ve ses

Bir hata çıkarsa Unity'de **Window > General > Console** penceresindeki ilk kırmızı satır sorunu gösterir.

## Orijinalden farkları

- Bütün karakterler, yürüyüş ve palto hareketi yeni. Ayaklar yerde kaymadığı için koşarken adımlar daha uzun ve seyrek.
- Yayaların palto renkleri değişiyor.
- E tuşu önce önündeki teklifi (görev, alışveriş) alıyor. Araba için ayrıca F var.
- "Görevi bırak" yalnızca görev sırasında çıkıyor.
- "Tam ekran" düğmesi yok; oyun telefonda zaten tam ekran.
- Uzun hikâye yazıları kaydırılmak yerine ekrana sığacak kadar küçülüyor.
- Otomatik çözünürlük daha erken devreye giriyor: saniyede yaklaşık 46 karenin altında (orijinalde 33).
- Radyo, kulüp müziğini çalıyor.

## Lisanslar

- Yazı tipleri: Barlow Condensed ve Limelight, SIL Open Font License 1.1. Metinleri `Assets/LazZiya/Resources/Fonts` içinde.
- Karakterlerin gövde ağı ve ten dokusunun temeli MakeHuman 1.1.1'den geliyor. MakeHuman projesi bu çekirdek dosyaları [2020'den beri CC0](https://static.makehumancommunity.org/oldsite/faq/what_changed_regarding_the_license_in_2020.html) (kamu malı) olarak yayımlıyor. Kıyafetler, şapkalar, saç, gözlük ve ayakkabılar bu oyun için yapıldı.
- Hikâye resimleri, metinler ve isimler orijinal oyundan.
