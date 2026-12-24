# Görevler

Projenin kaldığı yer burasıdır. Yeni bir oturum önce bu dosyayı, sonra [AGENTS.md](AGENTS.md) dosyasını okur.

## Şu anki durum

24 Aralık 2026, sürüm 0.1.0 üzerinde çalışılıyor.

- **Var:** motorlu tek eksenli kol, 12.2625 N·m deneyi, STM32F429ZI firmware'i, Renode köprüsü, laboratuvar, panel, grafikler, telefon
  tarayıcısı için sürüm, testler, belgeler.
- **Doğrulandı:** hesaplar, denetim, firmware ve fizik deneyleri Unity'nin dışında; telefon sürümü bilgisayardaki tarayıcılarda. Sonuçlar:
  [TESTING.md](Documentation/TESTING.md#1-son-durum).
- **Doğrulanmadı:** proje Unity'de hiç açılmadı. Görüntü, panel ve kare hızı bilinmiyor. Telefon sürümü gerçek bir iPhone'da denenmedi.
- **Telefon sayfası:** proje sahibinin claude.ai hesabında "TITAN: Robot kolu deneyi" adlı özel sayfa. Yalnızca kendisi açabilir.
  [Nasıl güncellenir](AGENTS.md#5-sık-yapılan-işler)
- **Sıradaki iş:** aşağıdaki 1 numara.

## Sıradaki işler (V0.1)

Sırayla yapılır. Bir iş, altındaki ölçüt sağlanınca biter.

1. **Unity'de ilk açılış.** Gereken: Unity 6000.3.31f1 kurulu bir bilgisayar.
   - Bitti: [ilk açılış listesi](Documentation/TESTING.md#4-unityde-ilk-açılış) tamam, 17 Play Mode testi geçti, bulunan hatalar düzeltildi.
2. **Performans ölçümü.** Gereken: hedef alınacak bilgisayar.
   - Bitti: 1080p'de kare süresi ve `Workbench.Update` süresi profiler ile ölçüldü, sonuç ve donanım belgeye yazıldı.
3. **Tasarımı kaydetme ve yükleme.** [Dosya önerisi](Documentation/TECHNICAL_DESIGN_DOCUMENT.md#8-öneri-tasarım-dosyası).
   - Bitti: kaydedilen dokuz parametre aynen geri geliyor; bozuk, sınır dışı ve yeni sürüm dosyalar oyunu bozmadan anlaşılır hata veriyor.
4. **Parça tanımları.** Taban, motorlu eklem, kol ve yük için ScriptableObject tanımı; çalışma zamanı durumu ayrı. Önce soru 3 kararlaştırılmalı.
   - Bitti: dört parçanın kütlesi ve ölçüleri tanımdan geliyor, referans deney aynı sonucu veriyor.
5. **Seçme, yerleştirme ve montaj.** Bağlantı noktaları görünür, parça oraya oturur, uymayan yer reddedilir.
   - Bitti: boş tezgâhtan başlayan oyuncu dört parçayı birleştirip referans deneyi çalıştırabiliyor. Tasarım, parçalarıyla kaydediliyor.
6. **Açıklama balonları.** Panelin her satırı ne ölçtüğünü bir cümleyle söyler.
   - Bitti: her `UiText` satırının iki dilde açıklaması var; eksikse test başarısız.
7. **Daraltılabilen paneller ve ortografik/izometrik görünüm.**
   - Bitti: paneller kapanınca 3B alan büyüyor, görünümler kısayolla açılıyor.
8. **iPhone'da ilk deneme.** Ötekileri beklemez. Gereken: iOS 16.4 veya yenisi olan bir iPhone.
   - Bitti: [telefon listesi](Documentation/TESTING.md#5-iphoneda-ilk-deneme) tamam, bulunan hatalar düzeltildi.

## Birlikte karar verilecekler

Bunlar geri dönmesi pahalı kararlar. Şimdilik "seçilen" ile ilerlendi; onay bekliyorlar.

1. **Unity 6.3 LTS ve HDRP.** Seçilen: 6000.3 LTS. Diğer yol: daha yeni ama kısa destekli bir Unity 6 sürümü.
   [Gerekçe](Documentation/ARCHITECTURE.md#4-kararlar)
2. **Robotlar ArticulationBody ağacı.** Seçilen: ağaç; halkalı mekanizmalarda bir parça ağacın dışında kalır ve eklemlerle bağlanır.
   Bedeli: halkalarda enerji hatası (10 saniyede %3–7) ve daha doğru sürtünme modellerinin kullanılamaması.
   [Ölçüm](Documentation/PHYSICS_MODEL.md#ölçüm)
3. **Parça sistemi: graf ve derleyici.** Kodu yok, öneri hazır. V0.2'nin ve kayıt dosyalarının temelidir.
   [Öneri](Documentation/ARCHITECTURE.md#6-parça-sistemi-için-öneri-v02)
4. **Mikrodenetleyici.** İstekteki "STM32F29ZI" STM32F429ZI olarak yorumlandı. Başka bir parça kastedildiyse yazmaç, pin ve bellek
   dosyaları ile Renode'daki kart tanımı değişir; denetim yasası ve köprü aynı kalır.
5. **Projenin yeri.** Unity projesi, var olan dosyalara dokunmamak için deponun `TITAN/` alt klasöründe. İstenirse kendi deposuna taşınabilir.
6. **Otomatik test.** Unity gerektirmeyen testler her gönderimde GitHub Actions'ta koşabilir; Unity lisansı gerekmez. Kurulmadı, istenirse
   eklenir.
7. **Projenin lisansı.** Henüz seçilmedi. Başkalarıyla paylaşmadan önce seçilmeli.
8. **iPhone: tarayıcı sürümü mü, gerçek uygulama mı?** Seçilen: tarayıcı sürümü. Hemen çalışır ve masaüstü projesine dokunmaz. Sınırı: V0.3'ün
   çok eksenli ve temaslı robotları için tarayıcıda da çalışan bir fizik motoru gerekir. Diğer yol Unity'den iOS uygulaması:
   - HDRP'den URP'ye geçilir. 20 malzeme, ışık ve efektler yeniden ayarlanır, masaüstü görüntüsü de değişir.
   - Panel dokunmatik ekrana göre yeniden düzenlenir. STM32 emülasyonu telefonda yine olmaz.
   - Derlemek için Xcode'lu bir Mac veya Unity Build Automation gerekir. Kendi telefonuna kurmak için ücretsiz Apple hesabı yeter, App Store
     için ücretli Apple Developer Program gerekir.

## Bilinen sınırlar

Hata değil, bilinen eksikler. Fizikteki varsayımların tam listesi [PHYSICS_MODEL.md, bölüm 10'da](Documentation/PHYSICS_MODEL.md#10-varsayımlar).

- Çarpışma hesabı yok. Kol bugün açıkta döndüğü için fark etmez; V0.2'de gerekecek.
- Çok güçlü motor ve büyük dişli oranında kol dururken akım titrer
  ([neden](Documentation/PHYSICS_MODEL.md#7-denetim)). Çözüm adayı: denetleyicinin bant genişliğini yansıyan eylemsizliğe göre seçmek.
- Emülasyonda 4× hız, Renode'un ilk birkaç saniyesinde gerçek zamana yetişmeyebilir.
- Firmware gerçek kartta hiç çalıştırılmadı.
- Projede kayıt oynatma yok; CSV yalnızca son 10 saniyeyi içerir.
- Telefon sürümünde STM32 emülasyonu, CSV kaydı ve klavye kısayolları yok.

## Bitti

Ayrıntı: [CHANGELOG.md](CHANGELOG.md).

- [x] Fizik yaklaşımı araştırması ve ölçümü
- [x] Unity'siz simülasyon çekirdeği ve testleri
- [x] STM32F429ZI firmware'i ve Renode köprüsü
- [x] ArticulationBody düzeneği ve doğrulama sahnesi (kod; Unity'de denenmedi)
- [x] Laboratuvar, ışık, kamera, panel, grafikler (kod; Unity'de görülmedi)
- [x] Telefon tarayıcısı için sürüm (gerçek iPhone'da denenmedi)
- [x] Belgeler
