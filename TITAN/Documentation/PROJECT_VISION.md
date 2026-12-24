# Proje vizyonu

## TITAN nedir

TITAN, oyuncunun gerçekçi bir laboratuvarda kendi robotunu tasarladığı, kurduğu, programladığı ve denediği bir mühendislik sandbox
oyunudur. Oyuncu hazır bir çözümü izlemez; bir karar verir, sonucunu ölçer ve kararını düzeltir.

```
tasarla → kur → bağla → programla → dene → incele → iyileştir
```

Kimin için: robotik, mekanik veya gömülü yazılım öğrenmek isteyenler ve mühendislikle oynamayı sevenler. Proje aynı zamanda, onu geliştirenler
için bir öğrenme sürecidir. Belgeler bu yüzden yalnızca ne yapıldığını değil, nedenini de anlatır.

## İlkeler

1. **Sonuç fizikten çıkar.** Hiçbir davranış önceden canlandırılmaz. Motor yükü taşıyamıyorsa bu, bir kuralın değil torkun sonucudur.
2. **Sayılar dürüsttür.** Ekrandaki her sayının simülasyon, hesap veya sensör tahmini olduğu bellidir. Modelin bilmediği şey gizlenmez.
3. **Başarısızlık öğretir.** Robot çalışmadığında oyun nedenini ölçülebilir biçimde gösterir.
4. **Parçanın özelliği gerçekten önemlidir.** Daha güçlü motor daha yavaştır, daha uzun kol daha çok tork ister. Bedelsiz iyileştirme yoktur.
5. **Güzellik okunabilirliğe hizmet eder.** Laboratuvar inandırıcı görünür ama hiçbir efekt bir parçayı veya sayıyı saklamaz.
6. **Gerçek araçlarla köprü.** Denetleyici, gerçek bir mikrodenetleyicinin çalıştıracağı programdır. Öğrenilen şey oyunun dışında da işe yarar.

## Bugün hangi sözler tutuluyor

Vizyondaki örnek davranışlar ve durumları:

| Söz | Durum |
|---|---|
| Yetersiz torklu motor ağır yükü kaldıramaz | V0.1'de çalışıyor |
| Dişli oranı hızı ve torku değiştirir | V0.1'de çalışıyor |
| Uzun kol daha çok tork ister | V0.1'de çalışıyor |
| Motor yük altında daha çok akım çeker | V0.1'de çalışıyor |
| Sürekli aşırı yük motoru ısıtır | V0.1'de çalışıyor |
| Sensörlerin menzili ve hatası vardır | Yalnızca çözünürlük sınırı var, gerisi V0.6 |
| Batarya çalışma süresini belirler | V0.5 |
| Robotu oyuncunun programı yönetir | V0.7 |
| Yanlış ağırlık merkezi robotu devirir | V0.8 |
| Tutunma zemine bağlıdır | V0.8 |

"Çalışıyor" denenler Unity'nin dışında doğrulandı; Unity'deki ilk deneme henüz yapılmadı. Ayrıntı: [TESTING.md](TESTING.md).

## Ne değildir

- Profesyonel mühendislik yazılımının yerine geçmez. Parçaların esnemesi, yorulması ve üretimi hesaplanmaz.
- Doğruluğu ölçülmemiş bir şey doğru diye sunulmaz.
- Bütün parça türlerini baştan içeren bir katalog değildir. Önce az sayıda parça tam doğru çalışır, sonra sayı artar.

## Başarıyı nasıl anlarız

- Oyuncu, deneyi başlatmadan önce sonucu tahmin edebilir hâle gelir.
- Oyunda kurulan küçük bir düzeneğin gerçek eşi, yakın sonuç verir. Bunu ilk kez STM32F429ZI kartıyla denemek mümkün.
- Yeni bir parça eklemek var olan kodu değiştirmeyi gerektirmez.
