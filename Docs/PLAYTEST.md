# Playtest Protokolü: Çarşı Kapanmadan (3v3)

Bu belge playtest oturumunun nasıl yapılacağını, neyin ölçüleceğini ve sonuçlara göre hangi ayarın değiştirileceğini anlatır. Değerlendirmedeki "Playtest" (20 puan) maddesi için kanıt bu belge, maç kayıtları ve raporlardır.

## 1. Neyi test ediyoruz (hipotezler)

Her oturum bu sorulara cevap arar. Her hipotezin yanında onu ölçen veri var.

| # | Hipotez | Nasıl ölçülür | Başarılı sayılır |
|---|---|---|---|
| H1 | NPC taklidi işe yarıyor: oyuncular rakibi kalabalıkta hemen ayırt edemiyor. | Telemetri: doğru vuruş oranı. Anket S3. | Doğru vuruş oranı %30–60. Daha yüksekse taklit çok kolay bozuluyor, daha düşükse vurmak kumar. |
| H2 | Revolver gerilim yaratıyor ama oyunu ele geçirmiyor. | Telemetri: atış sayısı, mermi biten oyuncu, vuruş/eşya puan oranı. | Puanların çoğu eşyadan geliyor (eşya puanı > vuruş puanı). |
| H3 | Eşya bulmak mümkün ama kolay değil. | Telemetri: bulunan eşya sayısı, bulunma zamanı, boş arama sayısı. | Maç başına takım başına 1–2 eşya bulunuyor. Maç nadiren 3 eşyayla erken bitiyor. |
| H4 | İçten dışa kapanma oyuncuları hareket ettiriyor ve iç bölgeye saklama riskli ama değerli. | Telemetri: bölge kullanım yüzdesi, kapanınca kaybolan eşya, kapanan bölgede kalan oyuncu. | İç bölge ilk 2 dakikada yoğun, sonra boşalıyor. Kapanmada en fazla 1 oyuncu yakalanıyor. |
| H5 | Harita okunuyor: oyuncular kaybolmuyor, takım arkadaşını haritadan buluyor. | Gözlemci notu ("nerdeyim" sayısı), anket S5. | Oyuncuların çoğu anket S5'e 4 veya 5 veriyor. |
| H6 | Saklama süresi (105 sn) yetiyor. | Telemetri: son eşyanın saklandığı an, otomatik saklanan eşya. | Takımlar 3 eşyayı sürenin %60–90'ında saklıyor, otomatik saklama yok. |
| H7 | Koşmak (Shift) oyuncuyu ele veriyor. | Telemetri: ortalama hız. Gözlemci notu. | Oyuncu ortalama hızı NPC'ye (1,4 m/s) yakın; koşan oyuncu vuruluyor. |

## 2. Oturum hazırlığı

- 6 oyuncu, her biri kendi bilgisayarında. `Builds/Win` klasörünün tamamı herkese kopyalanır.
- Host ağı en iyi olan kişi olur. Host "Oda kur" der, kodu söyler; diğerleri "Kod ile katıl".
- 1 gözlemci (oynamaz). Mümkünse host'un ekranını ve bir oyuncunun ekranını izler.
- Maç kayıtları sadece host'ta oluşur: `Builds/Win/Playtest/mac_*.csv`. Oturum sonunda host bu klasörü gönderir.
- Oyuncular ilk maçtan önce kuralları bir kere dinler (aşağıdaki brif). Kurallar dışında taktik söylenmez.

**Oyunculara okunacak brif (1 dk):**
> İki takım, 3'e 3. Önce bedestende doğuyorsunuz ve 105 saniyede takım olarak 3 eşyanızı saklıyorsunuz, her bölgeye bir tane: iç, orta, dış. Rakibi göremezsiniz. Sonra seçtiğiniz bölgede doğuyorsunuz; çarşı NPC'lerle dolu ve siz de NPC gibi görünüyorsunuz. Rakibin eşyasını bulmak +3, rakibi vurmak +1. Revolverde 6 mermi var; yanlış kişiyi vurursanız çevredekiler bağırır ve haritada kırmızı daire yanar. Çarşı içten dışa kapanır, kapanan bölgedeki eşyalar kaybolur. Kontroller: WASD, fare, E basılı tut (sakla/ara), sağ tık nişan, sol tık ateş, M harita, 1/2/3 doğuş bölgesi, Esc imleç.

## 3. Oturum akışı (yaklaşık 60 dk)

| Süre | Adım |
|---|---|
| 5 dk | Bağlanma, takımlar, brif. |
| 10 dk | Maç 1. Kimse yardım etmez, gözlemci not alır. |
| 5 dk | Kısa anket (bölüm 5), sözlü ilk izlenimler. |
| 10 dk | Maç 2 (takımlar aynı). |
| 10 dk | Maç 3 (takımlar karışık). |
| 10 dk | Son anket + grup konuşması (bölüm 6). |
| 10 dk | Host kayıtları gönderir, rapor üretilir. |

Bir oturumda değişiklik yapılmaz. Değişiklik bir sonraki oturuma kadar tek tek yapılır, böylece etkisi ölçülebilir.

## 4. Gözlemci formu

Her maç için ayrı doldurulur. Zamanı oyun içi saatten yazın.

| Zaman | Oyuncu | Ne oldu | Not (kafa karışıklığı, şikâyet, beklenmedik taktik, hata) |
|---|---|---|---|
| | | | |

Özellikle şunlara bakın ve sayın:
- "Neredeyim / nereye gidiyorum" diye soran oyuncu sayısı.
- Kontrolleri soran oyuncu sayısı (hangi tuş).
- Oyuncuların NPC'leri izleyip onlar gibi davranmaya çalıştığı anlar (durmak, dükkâna bakmak).
- Koşan oyuncunun fark edilip edilmediği.
- Mermisi biten oyuncunun ne yaptığı (bilgi veriyor mu, sıkılıyor mu).
- Kırmızı daireye kaç oyuncunun yöneldiği.
- Bölge kapanırken panik, sıkışma, kepenk arkasında kalma.
- Hata: takılma, duvardan geçme, görünmeyen oyuncu, bağlantı kopması.

## 5. Maç sonrası kısa anket (her oyuncu, 2 dk)

1–5 arası: 1 = hiç katılmıyorum, 5 = tamamen katılıyorum.

| # | Soru |
|---|---|
| S1 | Maç eğlenceliydi. |
| S2 | Ne yapmam gerektiğini her an biliyordum. |
| S3 | Kalabalıkta rakibi ayırt etmek zordu (ama imkânsız değildi). |
| S4 | Vurulduğumda bunun adil olduğunu düşündüm. |
| S5 | Haritadan nerede olduğumu ve takım arkadaşlarımı rahatça buldum. |
| S6 | Saklama süresi yeterliydi. |
| S7 | Çarşının kapanması beni hareket etmeye zorladı ve gerilim kattı. |
| S8 | Takımımla iletişim kurmak bir avantaj sağladı. |

Açık uçlu:
- O1: Bu maçta en akılda kalan an neydi?
- O2: Seni en çok ne sinirlendirdi ya da şaşırttı?
- O3: Rakibi nasıl tanıdın (ya da rakip seni nasıl tanıdı)?

## 6. Oturum sonu soruları (grup konuşması)

- Eşyayı nereye saklamayı seçtiniz, neden? İç bölgeye saklamak riskli miydi?
- Silahı ne zaman kullandınız? Mermi biterse ne yaptınız?
- Kapalıçarşı hissi geldi mi? Hangi yer gerçek çarşıyı hatırlattı?
- Tek bir şeyi değiştirebilseydiniz ne olurdu?

## 7. Raporu üretmek

Host'tan gelen `mac_*.csv` dosyalarını proje klasöründe `Playtest/` içine koyun ve şu komutu çalıştırın:

```
uv run --with pillow --with numpy Tools/playtest_report.py
```

Çıktı `Playtest/rapor/` klasörüne yazılır:
- `rapor.md`: maç başına sonuç, saklama tablosu, arama, atış, yeniden doğma, bölge kullanımı, yürünen yol.
- `<maç>_isi_arama.png`: arama fazında oyuncuların nerede vakit geçirdiği ve olaylar (eşya bulma, doğru/yanlış atış, yeniden doğma).
- `<maç>_isi_saklama.png`: saklama fazı hareketleri ve saklanan dükkânlar.
- `toplam_isi.png`: tüm maçların birleşik ısı haritası (birden fazla maç varsa).

Kayıt formatı (`Telemetry.cs`): her satır bir olay. `pos` her saniye her oyuncunun konumu; diğer olaylar `hide`, `hide_fail`, `hide_auto`, `phase_search`, `search`, `shot`, `respawn`, `zone_warning`, `zone_closed`, `match_end`.

## 8. Sonuca göre ne değiştirilir

Her iterasyonda **tek bir** ayar değiştirilir. Değerler Unity'de Inspector'dan ayarlanır (`_Systems` nesnesi ve prefablar).

| Gözlem | Değiştirilecek ayar | Nerede | Şu an |
|---|---|---|---|
| Doğru vuruş oranı %60'tan yüksek (rakip kolay tanınıyor) | NPC sayısını artır | `NpcSpawner` innerCount/middleCount/outerCount | 35/35/50 |
| Doğru vuruş oranı %30'dan düşük (rastgele ateş) | Kırmızı daire süresini uzat, yarıçapı küçült (yanlış atış daha pahalı) | `AlertCircles.cs` Duration / Radius (kodda, Inspector'da değil) | 20 sn / 15 m |
| Puanların çoğu vuruştan geliyor | Mermiyi azalt | `Revolver` maxAmmo | 6 |
| Hiç eşya bulunmuyor | Dükkân sayısını azalt ya da arama fazını uzat | `HideSpotPlacer` ShopWidth / `GameManager` searchDuration | 8 m / 480 sn |
| Maç 3 eşyayla çok erken bitiyor (< 3 dk) | Dükkân sayısını artır | `HideSpotPlacer` ShopWidth | 8 m |
| İç bölgedeki eşyalar hiç bulunmadan kayboluyor | İç bölgenin kapanmasını geciktir | `ZoneManager` schedule → Inner closeAt | 120 sn (orta 270 sn) |
| Kapanmada çok oyuncu yakalanıyor | Uyarı süresini uzat | `ZoneManager` schedule → warningLead | 30 sn |
| Saklama süresi yetmiyor (otomatik saklama oluyor) | Saklama fazını uzat | `GameManager` hideDuration | 105 sn |
| Saklama fazında oyuncular bekliyor | Saklama fazını kısalt | `GameManager` hideDuration | 105 sn |
| Koşan oyuncu fark edilmiyor | Koşma hızını artır (daha belirgin) | `PlayerController` runSpeed (Player prefab) | 3,2 m/s |
| "Dükkâna çok uzaksın" mesajı sık | Etkileşim mesafesini artır | `GameManager` maxInteractDistance | 4 m |

## 9. Oturum kaydı

Her oturumdan sonra bu tablo doldurulur, yapılan değişiklik ve gerekçesi yazılır.

| Oturum | Tarih | Oyuncu | Maç | Ana bulgular | Yapılan değişiklik | Sonraki oturumda kontrol |
|---|---|---|---|---|---|---|
| 0 (teknik) | 26.11.2026 | 2 otomatik istemci | 1 | Kayıt ve rapor uçtan uca çalışıyor. Türkçe ondalık virgülü kaydı bozuyordu, düzeltildi. | Telemetri eklendi. | İlk gerçek oturum. |
| 1 | | | | | | |
