# Çarşı Kapanmadan (çalışma adı): Tasarım ve Unity Uygulama Planı

Kapalıçarşı'da geçen 3v3 saklama ve arama oyunu. Bu dosya hem tasarım kararlarını hem de Unity'de (MCP ile) nasıl kurulacağını tanımlar. Her şey değişebilir, ama "Karar" yazanlar ekip tarafından verilmiştir. "Öneri" yazanlar playtest'te ayarlanacak başlangıç değerleridir.

## 1. Kısa özet
- 3v3, altı oyuncu, iki takım. Çok oyunculu.
- Mekân: Kapalıçarşı'nın gerçek planından kesit. Merkezde Cevahir Bedesteni.
- Üç bölge: iç, orta, dış.
- Ders amacı: level design ve world design ağırlıklı (kodlama arka planda).
- Ana senaryo: Contested Territory (A). Destek: Dynamic World (C).
- Ana referans: West Hunt (NPC kalabalığında gizlenme).

## 2. Oyun akışı

> 3 Aralık 2026 kararı: oyun PvP'ye döndü. Saklama haritadan yapılır, saklanan şey iki takımda da paradır, para satıcılarda harcanır. Aşağısı günceldir; bölüm 7'deki eski adımlar (yürüyerek saklama, eşya +3) geçmiş kayıttır.

### Faz 1: Saklama (haritadan, 45 sn, çarşı saatine dahil değil)
- Karar: kimse yürümez. Ekrana harita gelir, tezgâhlar işaretlidir, tıklanan tezgâha para saklanır.
- Karar: takım başına her bölgeye 2, toplam 6 para. Kendi sakladığın yere tekrar tıklamak parayı geri alır.
- Süre biterse eksik paralar rastgele tezgâhlara saklanır. Herkes bitirince beklemeden 5'ten geri sayılır ("Arama başlıyor...").
- Aynı tezgâha iki takımın parası da konabilir. Takım sadece kendi yerlerini görür.

### Faz 2: Arama
- Her oyuncu üç bölgeden birini seçer ve o bölgede rastgele bir noktada doğar.
- Harita NPC dolu. Oyuncular NPC gibi davranır.
- Harita: bütün tezgâhlar, takımın kendi para yerleri, takım arkadaşları, köşe satıcıları, para arabası.
- Tezgâh arama 2,5 sn (E basılı). Rakibin parası +100 ₺. Karar: para takım kasasına girer, takımdan herkes harcayabilir; puan vermez.
- Doğru vuruş: vurulan 5 sn sonra rastgele bir yerde yeniden doğar. Yanlış vuruş: NPC düşer, çevredekiler bağırır, haritada (merkezi kaydırılmış) kırmızı daire 8 sn yanar.

### Köşe satıcıları (6 adam, bölge başına 2)
Güneş gözlüklü amca, yanında sedef kakmalı masa: askılı fener ve sattıkları (verici, yelek, fes, mermi, kese). Yanında E, sonra 1-5. Fiyatlar öneri (`GameManager.Economy.cs`).

| Cihaz | Fiyat | Etki |
|---|---|---|
| Verici | 100 ₺ | Q: rakiplerin yeri 5 sn takıma görünür: haritada, ekranda ve duvar arkasından kırmızı parlayarak. Rakip uyarılır. |
| Çelik yelek | 150 ₺ | İlk kurşunu durdurur. |
| Yeni kılık | 100 ₺ | Kılık değiştirme hakkı (G) yenilenir. |
| Mermi | 50 ₺ | +4 mermi (en fazla 6) |
| Tuzaklı kese | 100 ₺ | T: öndeki tezgâha bırakılır, yerini sadece kuran takım haritada görür. O tezgâhı arayan ilk rakip 5 sn görünür ve uyarılır; kese harcanır. Para saklı tezgâha da konabilir. |

### Para arabası
- Dış bölge sokaklarında 390 m'lik sabit tur, 1,15 m/sn, önünde ve arkasında birer güvenlik. Haritada ve ekranda işaretli.
- Görünüm: bordo-altın gövde, çizgili tente, iki fener, demir sandık ve keseler. Soyulunca kapak açılır, yük kaybolur.
- İki güvenlik de vurulunca araba olduğu yerde durur. İlk soyan (E basılı, 4 sn) 300 ₺ alır.
- Karar: her güvenliğin 2 canı var. Güvenlik vurmak puan vermez, yanlış atış kadar gürültü yapar.
- Karar: görüş alanında (20 m, baktığı yönün iki yanına 65°, arada duvar yokken) silah çeken oyuncuyu fark eder, başında ünlem çıkar ve ateş eder. Arkadan görmez, ama ilk kurşunda iki güvenlik de ateş edene döner.
- Karar: bir kez silahla (tabanca nişanda ya da bıçak elde) gördüğü oyuncuyu tanır. Silah insin ya da oyuncu kaçıp dönsün, görüş alanına girince ateş eder. Oyuncu ölünce ya da kılık değiştirince unuturlar. Yeni arabanın güvenlikleri yenidir, kimseyi tanımaz.
- Öneri: fark edince 1 sn tepki, sonra 1,2-1,6 sn'de bir atış; isabet yakında %65, uzakta %30, koşana karşı daha az. Çatışırken araba bekler; oyuncu gözden kaybolursa 4 sn sonra yola devam eder. Ayarlar `GameManager.Guards.cs` başında.
- İlk araba yerleşmeden 30 sn sonra, yenisi soyulan kaybolduktan 70 sn sonra (öneri).

### Bıçak
- Karar: yakındaki rakibe bıçak. F ile ele alınır ve bırakılır, sol tık saplar. Sağ tıkla nişan alınca tabancaya geçilir.
- Öneri: menzil 1,9 m, 0,8 sn'de bir savuruş, tek vuruşta öldürür, çelik yelek durdurmaz. Sessizdir: haritada kırmızı daire açmaz, sadece 5 m içindeki NPC'ler kaçar. Yanlış kişi yine -2. Güvenliğe de işler (1 can). Bıçak elde görünür, yani oyuncuyu ele verir. Ayarlar `Revolver.Knife.cs` başında.

### Görevler
Her oyuncuya arama başında rastgele iki görev verilir; takım arkadaşlarına mümkünse farklı. Görevi sadece sahibi görür, puan takıma yazılır. Biten görevin yerine 6 sn sonra yenisi gelir; aynı görev aynı oyuncuya maçta bir kez çıkar. Karar: her görev öldürmeden (+5) fazla puan verir; değerler öneri (`GameManager.Missions.cs`).

| Görev | Puan | Nasıl |
|---|---|---|
| İntikam | +8 | Seni öldüren rakibi öldür. Öldürülünce adı görevde yazar. Güvenlik sayılmaz. |
| Soygun | +10 | Para arabasını ele geçir. |
| Kaşif | +7 | Rakibin para sakladığı tezgâhı bul. |
| İsabet Serisi | +10 | 3 başarılı isabet. Yeleğin durdurduğu kurşun ve bıçak da sayılır, ıska seriyi bozmaz. |
| Sessiz Bıçak | +8 | Bir rakibi bıçakla. |

### Ölüm
- Ölen 5 sn sonra açık bir bölgede yeniden doğar.
- Oyuncu, NPC ve para arabasının güvenlikleri **aynı şekilde** yıkılır (`DeathBody`), beden 5 sn yerde kalır. Düşüşe bakarak vurulanın oyuncu mu NPC mi olduğu anlaşılmaz.
- Beden herkesin ekranında yıkılır: dizler çözülür, kurşunun geldiği yönün tersine düşer, yeniden doğuşa kadar yerde kalır. Duvara ya da tezgâha girmeyecek yöne düşer. Çarpıştırıcısı yoktur.
- Ölen oyuncunun ekranı: renkler solar, kenarlar kararır, sesler boğulur, kalp atışı seyrekleşir. Kamera bedenin üstüne yükselir. Beden yere çarpınca "ÖLDÜN", kimin öldürdüğü ve geri sayım çıkar. Doğarken ekran kararıp yeni yerde açılır.

### Puanlama ve bitiş
- Karar: rakip vurmak +5, NPC (ya da takım arkadaşı) vurmak -2, para bulmak 0.
- Maç süre dolunca biter; bütün paraların bulunması bitirmez.
- Beraberlik (öneri): önce doğru vuruş, sonra bulunan para yeri.

## 3. DARALMA (DEĞİŞEN KURAL): İÇTEN DIŞA

> Alan **içten dışa doğru** kapanır. Önce iç bölgedeki dükkânlar (çarşı kapanma saati mantığıyla) kapanır, sonra orta, en son dış bölge.

Kapanma sırası: **İç bölge, orta bölge, dış bölge.**

- Kepenk kapanma mantığı: bölgedeki dükkânlar ve tezgâhlar kepenk indirir, o bölge oyuna kapalı olur.
- Kapanan bölgedeki paralar iki takım için de kaybolur.
- Kapanan bölgenin NPC'leri dışarı doğru çıkışa yürür. NPC sayısı azalır.
- Oyuncular kapanan bölgede kalamaz: kapanmadan 30 sn önce haritada ve ekranda uyarı; kepenk indiğinde hâlâ içeride olan oyuncu açık bir bölgede rastgele yeniden doğar (uygulanan öneri, playtest'te değişebilir).
- Zaman çizelgesi (5 dk arama): 0:00 hepsi açık, 1:30 iç kapanır (uyarı 1:00), 3:10 orta kapanır (uyarı 2:40), son 1:50 sadece dış bölge, 5:00 bitiş. (Önceki: 8 dk arama, 2:00 / 4:30.)

### Bu değişikliğin tasarım sonuçları
- İç bölge (en kalabalık, bedestenin çevresi) oyunun ilk bölümünde çatışma merkezi olur. İçe saklanan eşyanın bulunma penceresi kısa.
  - Savunmacı için içe saklamak güvenli (rakibin bulması için az süre var). Arayıcı için içeriyi ilk dakikalarda taramak gerekir.
- Dış bölge en son kalır. Büyük ve seyrek bir halka. Final aşaması düşük yoğunlukta ilerleyebilir. Playtest'te izlenecek: son aşama sıkıcı veya kaçışa dönük mü?
- NPC'ler içeriden dışarı akar. Kalabalık yoğunluğu dışta artar, içte azalır. Kapanan bölgeden dışarı akan NPC kalabalığı, orta ve dış bölgede taklit için ek örtü sağlar. Bu, final aşamasındaki seyrekliği dengeleyebilir.
- Spawn: iç bölgede doğan oyuncu ilk kapanmaya yakalanır. Spawn seçimi strateji olur.

## 4. Harita ve bölgeler
- Kaynak: Kapalıçarşı sokak planı kesiti (Yağlıkçılar Cad. doğusu, Perdahçılar Sok. güneyi, Kalpakçılar Cad. kuzeyi).
- Bölgeler: Karar: sınırlar blok cephelerine hizalı. Her blok, merkezinin düştüğü elipse göre bölgeye atanır (iç elips, orta elips, gerisi dış). Bölge alanı = o bölgenin blokları + aralarındaki dar sokaklar + içi kapalı avlular. Böylece sınır sokakları sadece ağızlarından keser. Üretim: `Tools/zone_map_build.py` → `Assets/_Project/Data/ZoneMap.bytes` (ZoneManager okur) ve `ZoneBarriers.json`. Önizleme: `Tools/zone_map_preview.png`.
- Eski elips ve dikdörtgen taslaklar sadece blok atamasında kullanılıyor; dış bölge iç ve orta dışında kalan her yer.
- Karar (3 Aralık 2026): harita siyah çizgilerden kesildi, bölgeler içeri doğru küçüldü. Güncel sayılar: 217 açık dükkân (İç 20, Orta 69, Dış 128), 45 tezgâh (İç 8, Orta 11, Dış 26; 4 Aralık 2026'da yürünebilir alana göre eşit dağıtıldı, en yakın ikisi arası 11 m). Tezgâhsız dükkânlar açık durur, sadece tezgâhlı olanlarda saklanır ve aranır.
- **Harita turu** (`MapTour.cs`, `WorldBuilder.Repair.cs`; menü GrandBazaar → World → Harita Turu): *1 Delikleri Ara* gezilebilen her yerden tavana bakıp dışarısı ya da dış çatı kaplaması (kiremit, kurşun) görünen kareleri `Tools/tur_delik.txt` dosyasına yazar, *2 Görüntüleri Al* sokakların resimlerini çeker (ikisi de sahneyi değiştirmez). *3 Tavanı Onar* kemerleri, silmeleri, tavan pencerelerini, Bedesten geçişlerini ve duvar nişlerini düzeltir; tekrar çalıştırılabilir. Dünya yeniden kurulur ya da kesilirse **3 Tavanı Onar yeniden çalıştırılmalı**. Bedesten kubbe kemerlerini de yeniden kurar ve Bedesten içine taşan sokak kiremitlerini keser. Son ölçüm: 9 karede birer piksel.
- Kesimden sonra **çalıştırma**: "Kapalıçarşı Görünümünü Kur" ve "Dükkânları Aç-Kapat" menüleri kesimi ve tezgâh düzenini bozar. Tezgâhları yeniden dağıtmak için: **GrandBazaar → World → Tezgâhları Dağıt → 1 Dışa Aktar**, `python Tools/tezgah_dagit.py`, **2 Uygula**. "Haritayı Küçült" menüsü tezgâhları eski yerlerine döndürür. Satıcı ve araba için güvenli menü: **GrandBazaar → World → Satıcı ve Para Arabası**.
- Para arabası rotası: `Tools/cart_route.py` → `Assets/_Project/Data/CartRoute.json`.
- Dış bölge geniş ve seyrek, iç bölge küçük ve kalabalık.

## 5. Unity kurulum önerisi
- Unity 6000.6.9f1. Proje: `D:\Unity\GrandBazaarPUBG` (URP 17.6, Input System 1.20).
- Render pipeline: URP.
- Input System paketi.
- Çok oyunculu altyapı: Karar bekliyor (Netcode for GameObjects, Mirror veya Fish-Net). PDF hazır altyapıyı serbest bırakıyor. Kullanılan paketi sunumda belirtmek gerekir.
- NavMesh: `AI Navigation` paketi (NPC hareketi için).
- Görünüm: Karar bekliyor (birinci veya üçüncü şahıs). NPC taklidi için üçüncü şahıs okunabilirlik açısından daha iyi olabilir. Öneri: üçüncü şahıs.

### Klasör yapısı
```
Assets/_Project/
  Scenes/        Graybox, Gameplay
  Scripts/
    Core/        GameManager, Round, Scoring
    Zones/       ZoneManager, ZoneData
    Items/       HideSpot, ItemData, ItemSlot
    NPC/         NpcSpawner, NpcAgent, NpcAlert
    Player/      PlayerController, Revolver, PlayerRespawn
    UI/          MapUI, HudUI, AlertCircle
    Net/         ağ katmanı
  Prefabs/
  Materials/
  Art/Graybox/
```

### Ad kuralları
- Sahne nesneleri: `Zone_Inner`, `Zone_Middle`, `Zone_Outer`.
- Tezgâh/dükkân: `HideSpot_<Bolge>_<No>`.
- Spawn noktaları: `Spawn_<Bolge>_<No>`.

### Ölçek ve referans plan
- Referans görsel: `Assets/_Project/Art/Reference/CarsiPlan_Kesit.png` (1000 × 915 px).
- Öneri ölçek: 1 px = 0,2 m, yani plan 200 × 183 m. Varsayım: planda ana cadde genişliği yaklaşık 25 px, gerçekte yaklaşık 5 m. Doğrulanmadı, graybox'ta ayarlanacak.
- Bölge şekilleri dünya koordinatında (plan merkezi = 0,0):
  - İç elips: merkez (-11,6; 2,1), yarıçap 53,4 × 43,0 m.
  - Orta elips: merkez (-10,0; 4,3), yarıçap 71,0 × 57,2 m.
  - Dış bölge: haritada iç ve orta elipslerin dışında kalan her yer (plan sınırı X -100 ile 100, Z -91,5 ile 91,5). Eski taslaktaki dış dikdörtgen bir oyun sınırı değil, sadece 3. bölgeyi temsil ediyordu.
  - Oyun alanının dış sınırı henüz kapatılmadı (kare duvar yok). Nasıl kapatılacağına sonra karar verilecek.

## 6. Sistemler (Unity'de yapılacaklar)
| Sistem | Görev |
|---|---|
| GameManager | Durum makinesi: Lobby, Hide, Search, End. Süre ve bitiş kontrolü. |
| ZoneManager | Üç bölge, kapanma sırası (iç, orta, dış), uyarı ve kapanma olayları. |
| HideSpot | Tezgâh/dükkân. Takım başına para yeri, arama, kapanınca devre dışı. |
| GameManager.Economy | Para, satıcı alışverişi, verici, para arabasının durumu. |
| GameManager.Guards | Güvenliklerin canı, görmesi ve ateşi. |
| DeathBody | Ölen oyuncunun, NPC'nin ve araba güvenliğinin yıkılan bedeni (yerel görüntü). Ölüm ekranı `MatchHud.Death`, kamera `ThirdPersonCamera`. |
| GameManager.Missions | Görev dağıtımı, ilerleme, görev puanı. |
| CounterGoodsBuilder (+ .Items) | Tezgâh üstündeki mallar: her esnafın kendi parçaları (kuyumcuda kolye büstü ve yüzük, lokumcuda lokum piramidi, antikacıda gramofon…). Derin tezgâhta iki sıra, ince tezgâhta tek sıra; çarpıştırıcısız, uzaktan sade hali var (LODGroup). Menü Eşya Modelleri/Tezgâh Mallarını Kur; sahnede `World_Kapalicarsi/TezgahMallari`. Malzemeler `M_Mal*`. |
| CounterGoodsBuilder.Room | Vitrin arkasındaki odaların rafları: tezgâhlardaki modeller, arka duvarda kemerli ahşap dolap, süslü arka tezgâh. Görüntü World/Dükkân İç Mekânlarını Çek ile yenilenir (T_IcMekan, oyunda sadece doku). |
| SignTrimBuilder | Tabela çerçeveleri (pahlı ceviz pervaz, uç sütunları, tepelik). Menü Eşya Modelleri/Tabela Çerçevelerini Kur; sahnede `World_Kapalicarsi/TabelaSusleri`. Tabela yazısı ve deseni: `Tools/tabela.py`. |
| CounterTrimBuilder | Tezgâh süsleri (altın kemer, sedef yıldız, uç sütunları). Menü Eşya Modelleri/Tezgâh Süslerini Kur; sahnede `World_Kapalicarsi/TezgahSusleri`. Tezgâhlar yeniden dağıtılınca kendiliğinden kurulur. |
| RevealGlow | Verici açıkken rakiplerin duvar arkasından parlaması (`RevealGlow.shader`, malzemeler `Malzeme/M_Verici*`). |
| GameManager.Traps | Tuzaklı kese: kurma, tetikleme, tek rakibi gösterme. |
| SellerSpot / MoneyCart / CartGuard | Köşe satıcısı, para arabası ve güvenlikleri. |
| PropMesh / OrnamentMesh / CartModelBuilder / AmmoModelBuilder / SellerModelBuilder | Para arabası, mermi sehpası ve satıcı masası modelleri. Menü GrandBazaar/World/Eşya Modelleri; çıktı `Resources/Model`. |
| NpcAgent / NpcSpawner | NavMesh ile gezen NPC'ler. Oyuncuyla aynı model ve hız. Kapanan bölgeden dışarı yürür. |
| NpcAlert | Yanlış vuruşta yakındaki NPC'lerin bağırması. |
| PlayerController | Oyuncu hareketi. NPC ile aynı hız ve animasyon. |
| Revolver | 6 mermi, nişan/vuruş, NPC mi oyuncu mu ayrımı. |
| Revolver.Knife | Bıçak: ele alma, saplama, hedef bulma. Model: menü GrandBazaar/Karakter/Bıçağı Kur (`KnifeBuilder.cs`). |
| PlayerRespawn | Doğru vuruş sonrası rastgele noktada yeniden doğma. |
| Scoring | Doğru vuruş +5, yanlış vuruş -2. Bitiş koşulları. |
| MapUI | Harita, saklama ekranı, tezgâh/satıcı/araba işaretleri, takım arkadaşları, kırmızı daire. |

## 7. Yapım sırası (milestone)
1. **M1, Graybox sahne:** Kapalıçarşı kesitini Unity'de basit küplerle kur (sokak planı üzerinden). Üç bölge, tezgâhlar, spawn noktaları. **Durum: ilk sürüm tamam** (oyuncuyla yürünerek henüz denenmedi).
   - Sahne: `Assets/_Project/Scenes/Graybox.unity`.
   - Bloklar: `Tools/graybox_extract.py`, ardından Unity menüsü **GrandBazaar → Graybox → Blokları JSON'dan Kur**. Elle eklenen bloklar, kapatılan alan (kuzeydoğu, Siraodalar) ve çevre duvarları (Perdahçılar, Yağlıkçılar, doğu, Kalpakçılar) scriptin başındaki listelerde.
   - Dükkân ve spawn: **GrandBazaar → Graybox → Dükkân ve Spawn Yerleştir**. Blokların sokağa bakan her cephesi yaklaşık 8 m'lik dükkânlara bölünür (vitrin 3,5 m yüksek, tabela, kepenk, önünde en fazla 5 m genişliğinde tezgâh). 4 m'den kısa cepheye dükkân konmaz. 3,5 m'den ince bloklar (Çuhacıhan ve Parçacılar şeritleri) duvar/kolon gibi kalır, dükkân konmaz. Tezgâh derinliği sokak genişliğine göre: 5 m ve üstü boşlukta 1,1 m, 3,5–5 m'de 0,55 m, daha dar sokakta tezgâh yok. Güncel kurulum: 384 dükkân (İç 105, Orta 116, Dış 163), 374'ünde tezgâh. (İlk denemede 4,5 m genişlikle 696 dükkân çıkmıştı, fazla bulundu.) Her bölgede 8 arama spawn noktası, Cevahir Bedesteni'nde 6 saklama fazı başlangıç noktası (takım başına 3). Sayılar `HideSpotPlacer.cs` başında, öneri değerler.
   - Not: Dükkân sayısı bölgeler arasında eşit değil (dış bölge daha büyük). Saklama noktası sayısı dengesi playtest'te izlenecek.
   - Referans görünüm: sokaklar gerçekte tonozlu ve kapalı (Kapalıçarşı iç fotoğrafı). Tavan/tonoz world design aşamasında eklenecek.
   - Önizleme: `Tools/graybox_preview.png` (bloklar), `Tools/placement_preview.png` (tezgâh ve spawn).
2. **M2, NavMesh ve NPC:** NPC'ler sokaklarda gezsin. **Durum: ilk sürüm tamam, Play modunda test edildi.**
   - Paket: AI Navigation 2.0.17. NavMesh: **GrandBazaar → Graybox → NavMesh Pişir** (bloklar veya dükkânlar yeniden üretilince tekrar pişirilmeli). Veri: `Assets/_Project/Scenes/Graybox_NavMesh.asset`.
   - Yürüme yüzeyi dümdüzdür (4 Aralık 2026): çarşının zemini her yerde y = 0, NavMesh her yerde y = 0,08 (`NavSetup.WalkY`, oyuncunun skinWidth'i).
     Eskiden yüzey duvar dibindeki küçük eşyaların üstüne tırmanıyordu (0,83 m'ye kadar), NPC'ler orada havada yürüyordu. Pişirme artık sonucu kendisi düzleştirir;
     **NavMesh'i Zemine Oturt** menüsü yeniden pişirmeden aynı işi yapar.
   - NPC prefab: `Assets/_Project/Prefabs/NPC.prefab` (kapsül, 1,8 m boy, 0,35 m yarıçap). Oyuncu da aynı görünüm ve hızda olmalı.
   - `NpcSpawner` (_Systems üzerinde): Saklama fazında NPC yok, arama fazı başlayınca doğarlar. Öneri sayı: İç 35, Orta 35, Dış 50 (toplam 120). Yürüme noktaları oyun başında, Cevahir Bedesteni'nden ulaşılabilen NavMesh noktalarından hesaplanır.
   - `NpcAgent`: Yürüme hızı 1,4 m/s (±0,1). %60 ihtimalle yakındaki bir dükkânın önüne gidip 2–6 sn bakar, yoksa rastgele bir noktaya yürür. Bölgesi kapanınca açık bölgeye yürür (test: iç bölge kapatıldığında içerideki NPC'lerin hepsi dışarı yöneldi).
   - Test ayarı: `NpcSpawner.spawnOnStart` açık (lobi/maç akışı gelene kadar Play'e basınca NPC'ler hemen doğsun diye). Maç akışı bağlanınca kapatılmalı.
   - Bölge bariyerleri: **GrandBazaar → Graybox → Bölge Bariyerleri Yerleştir** (`ZoneBarriers.json`'dan okur). Sınırların kestiği her sokak ağzına kepenk konur: iç sınırda 11, orta sınırda 19 sokak ağzı (89 parça). Kepenk bölge kapanınca iner, çarpışır ve NavMesh'i keser (`ZoneBarrier`, NavMeshObstacle carve). Yeni maçta kalkar. Test: iç bölge kapanınca 11 kepenk indi, dış bölgeden iç bölgeye tüm yollar kesildi. Kapanmadan önce 384 dükkânın hepsinin önüne bedestenden yürüyerek ulaşılabiliyor.
   - Test yardımcısı: ZoneManager'ın Inspector menüsünde "Test/İç bölge uyarısına sar" ve "Test/İç bölgeyi kapat" (Play modunda), kodda `DebugSkipTo(saniye)`.
   - Sıra: blok veya plan değişirse `graybox_extract.py` → Blokları Kur → `zone_map_build.py` → Dükkân ve Spawn Yerleştir → Bölge Bariyerleri Yerleştir → NavMesh Pişir.
   - NPC'ler kapanma uyarısı (30 sn) gelince o bölgeye hedef seçmeyi bırakıp çıkar. Kepenk indiğinde hâlâ içerideyse kaybolur (kalabalık azalır).
   - Çözüldü: Elips sınırlar sokakları boylamasına bölüyordu; sınırlar blok cephelerine hizalandı, kepenkler artık sadece sokak ağızlarında.
   - Playtest notu: İç bölge yaklaşık 100 × 85 m. 30 sn uyarı, merkezdeki bir NPC'nin yürüyerek çıkması için sınırda olabilir; çıkamayan NPC kepenk inince kaybolur.
   - Oyuncular için: kepenk inerken kapalı bölgede kalan oyuncuya ne olacağı henüz kodlanmadı (M4/M5).
3. **M3, Saklama fazı:** HideSpot, eşya yerleştirme, takım nesne türleri. **Durum: ilk sürüm tamam, Play modunda kodla test edildi (klavyeyle elle henüz denenmedi).**
   - Oyuncu: `Assets/_Project/Prefabs/Player.prefab` (NPC ile aynı kapsül ve malzeme). Üçüncü şahıs kamera (`ThirdPersonCamera`, omuz üstü, duvara çarpınca yaklaşır). Yürüme 1,4 m/s (NPC ile aynı), Shift ile koşma 3,2 m/s (öneri; NPC koşmadığı için ele verir).
   - Kontroller: WASD hareket, fare bakış, E basılı tut (saklama fazında sakla, arama fazında ara), Shift koş, Esc imleç. Saklama fazında 1/2/3 ile arama fazında doğulacak bölge seçilir (İç/Orta/Dış, varsayılan Orta).
   - Akış (`LocalMatchFlow`, ağsız): Saklama fazı başında oyuncu bedestendeki takım başlangıç noktasına, arama fazı başında seçtiği bölgenin rastgele doğma noktasına gelir. Seçilen bölge kapanmak üzereyse Dış bölgeye doğar.
   - Kurallar uygulanıyor: her takım her bölgeye en fazla 1 eşya; rakibin eşyası bulununca +3; aynı eşya ikinci kez bulunmaz; kendi eşyanı bulamazsın; 3 eşyayı bulan takımla maç biter.
   - Geçici gösterge (`DebugHud`, OnGUI): faz, süre, takım, puan, saklanan eşyalar, doğuş bölgesi, bölge durumu, dükkân ipucu, kapanma uyarısı.
   - Test ayarları: `GameManager.autoStart` açık; `debugAutoHideMissing` açık (saklama bitince eksik eşyalar rastgele saklanır, tek kişilik test için); F5 sonraki faz, F6 takım değiştir. NPC'ler artık sadece arama fazında doğar (`NpcSpawner.spawnOnStart` kapalı).
   - Düzeltilen hata: Sahnede takım eşya referansları boş kalmıştı; dükkân eşya varlığını artık eşya nesnesinden bağımsız tutuyor, referanslar yeniden atandı.
   - Henüz yok: takımların saklama fazında birbirini görmemesi (ağ katmanı), eşyanın görsel karşılığı, saklama/arama için ilerleme çubuğu (şimdilik Input System'in basılı tutma süresi).
4. **M4, Arama fazı:** Bölge seçip doğma, revolver, doğru/yanlış vuruş. **Durum: ilk sürüm tamam, Play modunda kodla test edildi (fareyle elle henüz denenmedi).**
   - Revolver (`Revolver`, oyuncuda): 6 mermi. Sağ tık basılı = nişan (silah görünür, gövde kamera yönüne döner, kamera omuza yaklaşır; bu da oyuncuyu ele verir). Sol tık = ateş (ekran ortasından ışın, 50 m, 0,6 sn aralık). Öneri: yeniden doğunca mermi dolmaz (`refillOnRespawn` kapalı), yeni maçta dolar.
   - Doğru vuruş (rakip takım oyuncusu): +1 puan, vurulan elenmez, açık bir bölgedeki rastgele doğma noktasında yeniden doğar (`PlayerIdentity.Respawn`).
   - Yanlış vuruş (NPC ya da takım arkadaşı): puan cezası yok. Vurulan NPC oyuncu gibi yıkılır, 5 sn sonra kaybolur. 12 m içindeki NPC'ler bağırır (3B çığlık sesi, şimdilik kodla üretilmiş geçici ses; `NpcAgent.screamClip` ile gerçek sesle değiştirilecek) ve 2,5–4 sn atıştan biraz daha hızlı uzaklaşır (2,2 m/s; normal yürüyüş 1,4). Karar: karakterler renk değiştirmez, kırmızı sadece haritada yanar. Haritada kırmızı daire: 15 m yarıçap, 8 sn, merkez atış noktasından en fazla 9 m rastgele kayar, iki takım da görür (`AlertCircles`; harita çizimi M6).
   - Iska (duvar, tezgâh): mermi gider, başka bir şey olmaz.
   - Test botları (`LocalMatchFlow`): arama fazında rakip takımdan 3 bot doğar. NPC prefabından oluşturulur, NPC'den ayırt edilemez ve NPC gibi gezer. Kapanan bölgede kalırsa yeniden doğar.
   - Test sonuçları: bot vurulunca puan 0→1 ve bot 102 m uzağa yeniden doğdu; NPC vurulunca NPC düştü, puan değişmedi, kırmızı daire açıldı (merkez 8,8 m kaydı); kalabalıkta yanlış atışta 12 m içindeki 6 NPC'nin hepsi paniğe kapıldı; gerçek atış mermiyi 6→5 düşürdü.
   - Henüz yok: silah sesi, gerçek çığlık sesi dosyası, oyuncunun rakip tarafından vurulması (ağ katmanı veya ateş eden bot gerekir), ateş efekti.
5. **M5, Daralma:** İçten dışa kepenk kapanması, NPC'lerin çıkışı, uyarı. **Durum: büyük kısmı M2 sırasında yapıldı** (bölge haritası, sokak ağzı kepenkleri, uyarıda NPC çıkışı, dükkân kepenkleri, haritada bölge durumu). **Durum: tamam.** Kapanan bölgede kalan oyuncu: kepenk inince açık bir bölgedeki rastgele doğma noktasında yeniden doğar ve ekranda bilgilendirilir (`PlayerIdentity`; öneri kural, playtest'te değişebilir). Test: oyuncu iç bölgedeyken iç bölge kapandı, oyuncu orta bölgede yeniden doğdu ve mesajı aldı.
6. **M6, UI ve harita:** Harita, kırmızı daire, HUD. **Durum: harita tamam, Play modunda test edildi.**
   - `MapUI` (_Systems üzerinde): arayüzü kodla kurar. Sağ üstte hep açık mini harita, **M** ile büyük harita.
   - Harita görseli: taranmış plan yerine oyundaki geometriden çizilen temiz harita (`Tools/map_render.py` → `Assets/_Project/Art/Map/CarsiHarita.png`). Bloklar taş rengi ve gölgeli, sokaklar açık, çarşı duvarları koyu çizgi, kapalı alan taralı, çarşı dışı koyu. Cadde/sokak ve bedesten isimleri yazılı; yazılar bloklara değmeyecek şekilde otomatik yerleşir. Bloklar değişirse script yeniden çalıştırılır.
   - Gösterir: çarşı planı; bölge durumu (açık: bölge rengi, kapanıyor: sarı, kapalı: koyu gri); kendi konum ve bakış yönü (beyaz ok); takım arkadaşları (yeşil nokta); kırmızı daireler (iki takım da görür). Rakipler haritada görünmez.
   - Test: iç bölge kapatılınca haritada koyu griye döndü, orta bölge uyarısında sarıya döndü; kırmızı daire, ok ve takım arkadaşı noktası doğru yerde. Ekran görüntüleri: `Tools/screens/harita_mini.png`, `Tools/screens/harita_buyuk.png`.
   - HUD hâlâ geçici OnGUI (`DebugHud`, sol üst). Kalıcı arayüz world design aşamasında yapılabilir.
7. **M7, Çok oyunculu:** Ağ katmanı, 3v3 oturum. **Durum: ilk sürüm tamam, iki ayrı oyun kopyasıyla uçtan uca test edildi.**
   - Paketler: Netcode for GameObjects 2.14, Multiplayer Services 2.5 (Sessions + Relay), Multiplayer Play Mode 3.0.
   - Model: host yetkili. Oyunculardan biri hem oynar hem sunucudur; ayrı sunucu gerekmez. Puan, faz, süre, saklanan eşyalar ve mermi host'ta tutulur, herkese senkronlanır. Saklama, arama ve ateş istekleri host'a gider; host mesafe ve kuralları kontrol eder. Oyuncu hareketi sahibinde hesaplanır, NPC yapay zekâsı sadece host'ta çalışır.
   - Bağlantı menüsü (`NetSession`, oyun açılınca):
     - **Oda kur (internet, Relay):** 6 kişilik oda açar, ekranda kısa bir oda kodu çıkar. Diğerleri **Kod ile katıl** ile girer. Port açmak gerekmez. Proje Unity hesabına bağlı (Project Settings → Services); başka bir bilgisayarda projeyi açan kişinin bağlamasına gerek yok, exe'ye gömülü.
     - **Yerel ağ / IP:** Aynı ağda veya aynı bilgisayarda, Unity hesabı gerekmez. Host "Oda kur (IP)", diğerleri host'un IP adresiyle katılır (port 7777). Windows güvenlik duvarı ilk açılışta izin sorar; izin verilmeli.
   - Lobi: oyuncu listesi, takım değiştirme, "boş takımı botla doldur" (test), host "Maçı başlat". En fazla 6 oyuncu; maç başladıktan sonra katılım kapalı, maç bitince açılır.
   - Saklama fazında rakip takım oyuncuları görünmez. Haritada sadece kendi takım arkadaşları görünür.
   - Derleme: `Builds/Win/Kapalicarsi.exe` (pencereli 1280×720, arka planda çalışmaya devam eder). Diğer bilgisayarlara bu klasörün tamamı kopyalanır.
   - Test komut satırı: `-gbHost`, `-gbJoin <ip>`, `-gbRelayHost` (oda kodunu loga yazar), `-gbRelayJoin <kod>`, `-gbAutotest`, ek olarak `-logFile <yol>`. Autotest'te host ikinci oyuncu gelince maçı başlatır, iki taraf eşyalarını saklar, host arama fazına geçer, istemci rakibin iç bölge eşyasını arar, host maçı bitirir.
   - Test sonuçları (aynı bilgisayarda iki exe, 127.0.0.1): istemci bağlandı ve B takımına atandı; iki takım 3'er eşyayı sakladı, iki tarafta da senkron göründü; arama fazında iki tarafta 120 NPC, NPC hareketi istemcide de akıyor (2 sn'de yaklaşık 2,9 m); istemci rakibin eşyasını buldu, puan iki tarafta B 3; maç iki tarafta da "Bitti" fazına geçti; loglarda hata yok. Editörde host testi: uzak saklama isteği reddedildi, aynı bölgeye ikinci eşya reddedildi, bota doğru vuruş +1 ve yeniden doğma çalıştı.
   - Relay testi: host Relay ile oda kurdu (kod C8K8NK), istemci kodla katıldı; aynı tam maç akışı internet üzerinden de hatasız tamamlandı (B 3 puan, iki tarafta 120 NPC).
   - Henüz denenmedi: 6 ayrı bilgisayarla tam maç, iki insan oyuncu arasında vuruş, gecikmeli ağda his.
8. **M8, Playtest ve iterasyon.** **Durum: araçlar hazır, ilk gerçek oturum bekleniyor.**
   - Protokol, hipotezler, anket, gözlemci formu ve "hangi sonuçta hangi ayar değişir" tablosu: [PLAYTEST.md](PLAYTEST.md).
   - Telemetri (`Telemetry.cs`, sadece host): her maç `<oyun klasörü>/Playtest/mac_YYYYMMDD_HHMMSS.csv` dosyasına yazılır. Saniyede bir oyuncu konumu; saklama, arama, atış (sonuç, mesafe, kalan mermi), yeniden doğma, bölge uyarı/kapanma (kaybolan eşya), maç sonucu.
   - Rapor: `uv run --with pillow --with numpy Tools/playtest_report.py` → `Playtest/rapor/` (rapor.md, arama ve saklama ısı haritaları, birden fazla maçta toplam ısı haritası).
   - Teknik test: iki exe ile otomatik maç, kayıt 43 satır, rapor ve ısı haritaları doğru yerde. Düzeltilen hata: Türkçe ondalık virgülü CSV sütununu bozuyordu.
9. **M9, World design (Kapalıçarşı görünümü).** **Durum: ilk sürüm tamam, oyun içinden test edildi.**
   - Kurulum sırası (bloklar değişirse tekrarlanır):
     1. `uv run --with opencv-python-headless --with numpy python -I Tools/vault_build.py` → `Assets/_Project/Data/Vaults.json` (tavan yükseklikleri, kemer, pencere, lamba, korniş yerleri) ve `Tools/vault_preview.png`.
     2. `uv run --with opencv-python-headless --with numpy python -I Tools/textures_build.py` ve `uv run --with pillow --with numpy python -I Tools/shop_textures.py` → `Assets/_Project/Art/Textures/` (hepsi kodla üretildi, telifsiz).
     3. Unity: **GrandBazaar → World → Kapalıçarşı Görünümünü Kur** (`WorldBuilder.cs`). Her şey `World_Kapalicarsi` altında; tekrar kurunca eskisi silinir.
   - Tonozlu tavan: her noktada sokak genişliği "o noktayı içine alan en büyük boş daire" ile ölçülür, tonoz kesiti buna göre çıkar (dar sokakta alçak, geniş caddede yüksek; tepe en fazla 9 m). Kavşaklar kendiliğinden çapraz tonoz olur. İçi krem sıva, dışı kurşun kaplama. Duvar dibindeki birleşim çizgisi blok kenarlarından birebir hesaplanır; üstünde taş korniş.
   - Kırmızı-beyaz almaşık kemerler (131), iki yanlarında lale-baklava kalem işi bordür. Kemerler sadece düz sokak parçalarında, kavşakta yok.
   - Tavan pencereleri (149): yuvarlak delik, ışık huzmesi ve aşağı bakan spot ışık. Kemerlerden sarkan çini lambalar (65), renkli nokta ışık.
   - Dükkânlar: ışıklı vitrin (kuyumcu, lambacı, çinici, kumaşçı, bakırcı), vitrine uygun Türkçe tabela (KUYUMCU, SARRAF, LAMBACI, ÇİNİCİ, KUMAŞÇI, HALICI, DERİCİ, BAKIRCI, ANTİKACI, BAHARATÇI), tezgâhta mal (baharat, lokum, kumaş, çini kase, lamba, kilim). Oluklu kepenk. Kaplamalar dükkân nesnelerine dokunmaz; bölge kapanınca kepenk vitrinin önüne iner.
   - Zemin taş döşeme (taranmış plan kaldırıldı), bloklar sıvalı.
   - Işık: güneş çok zayıf, ana ışık ortam ışığı + tavan pencereleri + lambalar (215 ışık, gölgesiz; URP Forward+). Hafif sıcak sis. Post-process: ACES, bloom, renk ayarı, vinyet (`Assets/_Project/Settings/World_Volume.asset`).
   - Oynanış etkisi yok: yeni geometride çarpıştırıcı sadece iç tonozda var (üçüncü şahıs kamera tavanın dışına çıkmasın diye). NavMesh, dükkânlar, kepenkler ve atış aynı.
   - Test: iki exe ile otomatik maç hatasız, aynı bilgisayarda iki kopya açıkken 261–395 FPS (1280×720). Ekran görüntüleri: `Tools/screens/wd_final_*.png`, oyun içi `Tools/screens/oyun_*.png`.
   - Bedestenler (`WorldBuilder.Halls.cs`): avlular otomatik bulunur (sokak genişliği 6 m'yi aşan alanlar), dükkân cephelerine kadar dikdörtgene oturtulur ve ~8 m'lik kubbe bölmelerine ayrılır. Sonuç gerçeğiyle aynı: **Cevahir 3x5 = 15 kubbe / 8 ayak, Sandal 4x5 = 20 kubbe / 12 ayak**. Her bölme yelken tonoz (pandantifli kubbe benzeri, tepe ~11 m) ve tepesinde ışık penceresi; bölme kenarlarında ayaktan ayağa kırmızı-beyaz kemer, iç kemerlerden sarkan çini lambalar. Sokak tonozu ile bedesten arasındaki boşluk geçiş duvarıyla kapanır, sokak tavanının kenarı avlu sınırına düzlenir.
   - Ayaklar oynanışta gerçek engel: 1,6 m kare çarpıştırıcı + NavMesh oyma (`NavMeshObstacle`, carve). Saklama fazı doğuş noktası `Spawn_Bedesten_A3` bir ayağa çok yakındı, (-24, 3.5)'e taşındı; diğer doğuş noktaları ve dükkânlarla çakışma yok. Haritada kubbeler ince daire, ayaklar koyu kare (`Tools/map_render.py`, `Vaults.json`'dan okur).
   - Test (bedesten sonrası): iki exe ile otomatik maç hatasız, 120 NPC hareketli, 231–360 FPS. Görseller: `Tools/screens/hall_*.png`, `Tools/screens/harita_bedesten.png`.
   - Dış görünüm (kuşbakışı, `WorldBuilder.Roofs.cs`): sokak tonozlarının dışı ve blok çatıları turuncu alaturka kiremit, bloklar üstünde ~4 m aralıklı kurşun kubbecik sıraları, sokak tavan pencerelerinin üstünde küçük fenerler; bedesten kubbeleri açık gri kurşun, her kubbede fener, kenarları kurşun kasnakla kapalı. Referans: Kapalıçarşı hava fotoğrafı (`Tools/screens/catilar_karsilastirma.png`).
   - Işık katmanı: güneş sadece dış çatıları aydınlatır (URP Light Layer 1, `UniversalAdditionalLightData.renderingLayers`); iç mekân güneş almaz (ölçüldü: iç parlaklık güneş açık/kapalı aynı). Not: `Light.renderingLayerMask` URP'de etkisiz, katman URP bileşeninden okunuyor.
   - Çevre şehir (`WorldBuilder.City.cs`, menü **GrandBazaar → World → Çevre Şehri Kur / Kaldır**): çarşı yönüne hizalı ada ızgarası, adaların kenarında 2–4 katlı renkli sıvalı evler (pencere + kepenk dokusu `T_EvCephe`), kiremit kırma çatılar, ada içlerinde ağaçlar, doğuda kurşun kubbeli iki minareli cami silueti, güneş alan sokak zemini. Hepsi `Cevre_Sehir` altında, çarpıştırıcısız. `CityVisibility`: şehir sadece kamera çatı seviyesinin (9 m) üstündeyken çizilir; oyunda oyuncu içeride olduğu için kapalı kalır (açık kalınca iki kopya testinde FPS ~170'e düşüyordu, bununla 241–281). Beğenilmezse "Çevre Şehri Kaldır" ile tek adımda silinir.
   - Bölge kapıları (`ZoneBarrierPlacer.cs`, yeniden tasarım): her sokak ağzında iki taş söve, kırmızı-beyaz lento ve lentodan tonoza kadar alınlık (hep görünür, bölge sınırını belli eder). Bölge kapanınca kepenk lentonun altından yukarıdan aşağı ~2,4 sn'de iner (`RollShutter`); dükkân kepenkleri de aynı şekilde iner. Kapıya 0,6 m'den yakın vitrin/tabela/tezgâh/kepenkler kısaltıldı; vitrini tamamen kalkan 14 dükkân kaldırıldı (saklama noktası 384 → 370). İç ve orta sınırın aynı ağza düştüğü 4 yerde tek kapı (26 kapı, 63 kepenk parçası). Yerleştirici tekrar çalıştırılınca bir şey kesmez. Test: exe'de iç bölge kapanışı öne alınıp kapı önünden çekildi, kepenk iniyor ve sövelerin arasını tam kapatıyor (`Tools/screens/kapitest.png`).
   - Dükkân ve tezgâh 3B süslemesi (`WorldBuilder.Shops.cs`, World menüsüyle birlikte kurulur): vitrin çevresinde ahşap dikmeler ve üst kiriş; tezgâhta ahşap pano ön yüz, pervaz ve örtü (keten/kadife/kilim); tezgâh üstündeki mallar ayrı kurulur (CounterGoodsBuilder). Dükkân önüne asılanlar: lambacıda sarkan ışıklı lambalar, kumaşçıda şallar, bakırcı/antikacıda bakır kaplar, halıcıda asılı halı. Tek palet dokusu (`T_Palet`), 15 birleştirilmiş mesh (~766 bin köşe), çarpıştırıcı yok, asılı her şey 2,2 m'nin üstünde. Kuyumcu ve kumaşçı vitrin dokuları yeniden çizildi (basamaklı mücevher sergisi, kıvrımlı kumaşlar). Test: iki kopya 284–285 FPS, hata yok.
   - Vitrin iç mekânları (interior mapping): vitrin camı düz resim değil; `Assets/_Project/Shaders/InteriorMapping.shader` **dükkân başına tek oda** gösterir (vitrinin tamamı boyunca tek parça cam; ortadaki kayıtlar kaldırıldı, sadece kenarlarda 3B ahşap dikmeler var), bakış açısına göre gerçek perspektifle kayar. Oda görüntüleri 3B kurulup çekilir: **GrandBazaar → World → Dükkân İç Mekânlarını Çek** (`WorldBuilder.Interiors.cs`), 5 tür (kuyumcu, lambacı, çinici, kumaşçı, bakırcı) x 3 genişlik (yaklaşık 4,4 / 6,6 / 9,6 m, derinlik 2,4–3,2 m) = `T_IcMekan_k_v`; her dükkân kendi genişliğine en yakın odayı alır, yarısı aynalanır. Raflar, mallar ve ışıklar oda genişliğine göre çoğalır. Önde camı saydam ahşap kasa (`T_VitrinCerceve_k`, alfa kırpma). Geri almak için `WorldBuilder.cs` içinde `UseInteriors = false` yapıp World menüsünü yeniden çalıştırmak yeterli. Test: exe'de çalışıyor, hata yok; iki kopya aynı bilgisayarda 138–174 FPS (ölçümler bu testte 140–330 arası dalgalanıyor). Eski tek modüllük `T_IcMekan_0..4` ve `M_IcMekan_0..4` artık kullanılmıyor.
   - Karakterler (Floreswa paketi, `Assets/_Project/Floreswa`): 3 model x 3 kıyafet = 9 erkek karakter, aynı 27 kemikli Blender metarig (Generic). Animasyonları yoktu; bekleme, yürüme (1,4 m/s, 1 sn döngü) ve koşma klipleri kodla üretildi (**GrandBazaar → Karakter → Animasyonları ve Seti Üret**, `CharacterAnimBuilder.cs` → `Assets/_Project/Art/Characters/`): kemik dönüşleri karakter eksenlerinde tanımlanıp dinlenme pozuna çevrilir, tek klip 9 modele uyar. Animator: hızla karışan blend tree (`Speed`: 0 bekleme, 1,4 yürüme, 3,4 koşma). `CharacterVisual` (Player, NPC, Bot prefablarında): ağ kimliğine göre 9 modelden birini seçer (her makinede aynı), modeli 0,645 ölçekle (~1,8 m) kapsülün yerine koyar, kapsülü gizler, Animator'ı gerçek hareket hızından sürer (ağ üzerinden ek veri yok). Oyuncular da aynı 9 modelden birini kullanır (NPC taklidi). Nişan alınca sağ kol ileri kalkar ve silah ele gelir; nişan ağda senkron olduğu için diğer oyuncular da görür. Ölü NPC kararır ve animasyonu durur. Düzeltilen hata: saklama fazı sonunda rakibin tüm renderer'ları açılıyordu, gizli kapsül de geri geliyordu; artık sadece saklama fazının kapattıkları açılıyor. Test: exe'de iki kopya hatasız, 178–211 FPS. Zemine oturma: klipler üretilirken her karede ayak tabanının en alt noktası ölçülüp kalça yüksekliği ayarlanır (taban köke ±0,3 cm); oyunda kemik hesabı yok, kök zeminden farklıysa (NavMesh yüzeyi, CharacterController skinWidth) model 10 karede bir atılan ışınla zemine kaydırılır. Poz: modelin dinlenme pozunda ayaklar kalçadan dışa açık olduğu için bacaklar 6° içe toplanır (ayak arası 34 → 18 cm), kollar beklemede 30°, yürürken 31°, koşarken 28° indirilir (eller gövdeye yapışmaz). Kol salınımı omuzdan gelir; dirsek yürürken 13–20°, koşarken ~80°'de neredeyse sabit kalır. NavMesh yüzeyi zeminden 8 cm yukarıda olduğundan ışın düzeltmesi şart. Bacak boyu farklı modeller (male03, 2,4–4 cm) için set model başına yükseklik farkı (`modelLift`) tutar. Çarşı içinde gerçek gölge olmadığından her karakterin altında yumuşak bir temas gölgesi var (`TemasGolgesi.mat`). Exe ölçümü (`[ZeminTest]`, autotest): taban-zemin 0–0,4 cm; male03 yürürken ~2,4 cm gömülü, yarı hızda karışım sırasında 3–4 cm'ye kadar.
   - Henüz yok: çarşı kapıları, ses ortamı (kalabalık uğultusu).

## 8. Unity MCP ile çalışma kuralları
- Önce sahneyi incele, sonra değiştir. Var olan nesneleri adlandırma kuralına göre kullan.
- Küçük adımlarla ilerle. Her adımdan sonra sahneyi/konsolu kontrol et.
- Silme ve geri dönüşsüz işlemlerden önce onay iste.
- Ölçek: 1 Unity birimi = 1 metre. Sokak genişlikleri gerçeğe yakın tutulur (Öneri: ana cadde 5–6 m, yan sokak 3–4 m). Playtest'te ayarlanır.
- Graybox'ta gerçek asset kullanma, çizgi dili plana sadık kal. Hazır asset kullanılırsa belirtilmeli (PDF kuralı).

## 9. Açık sorular
- Mermi tüm oyun boyunca mı, yeniden doğunca yenilenir mi? (Öneri: yenilenmez.)
- Saklama ve arama süreleri, kapanma süreleri.
- Her bölgede NPC sayısı.
- Kırmızı daire iki takıma da mı görünür?
- Kapanan bölgede kalan oyuncuya ne olur? (Şimdilik: açık bölgede rastgele yeniden doğar.)
- Ağ paketi ve oyun görünümü (1. veya 3. şahıs).
- Doğru vuruşun değeri (+1) yeterli mi? Oyuncular hiç ateş etmeyebilir.

## 10. Riskler
- NPC ile oyuncuyu ayırt etmek çok zor ya da çok kolay olabilir (West Hunt oyuncuları bu zorluğu dile getiriyor).
- Tezgâh yoğunluğu bölgeler arasında dengesiz kalabilir.
- Final aşaması (yalnızca dış bölge) seyrek ve sıkıcı olabilir.
- İlk playtest için 6 gerçek oyuncu bulmak.

### Takım arkadaşları, oyuncu adı, doğuş bölgesi seçimi, şehir kaldırıldı
- **Oyuncu adı:** bağlantı ekranında "Adın" alanı (PlayerPrefs `gb_name`, en fazla 20 karakter). `PlayerIdentity.DisplayName` ağda senkrondur, sahibi yazar. Ad boşsa "Oyuncu N", botlarda "Bot N" görünür. Lobi listesi adları gösterir. Test için: `-gbName <ad>`.
- **Takım arkadaşlarını görme:** arkadaşların adı ve uzaklığı başlarının üstünde yeşil yazıyla görünür. Duvarın arkasından da görünür, 80 m'ye kadar. Rakiplerin adı gösterilmez. Haritada arkadaşlar koyu çerçeveli yeşil yuvarlak ve adlarıyla görünür (mini ve büyük harita).
- **Doğuş bölgesi seçimi:** saklama fazı bitince oyuncu yerinde durur ve "Hangi bölgede doğacaksın?" paneli açılır: 1 İç, 2 Orta, 3 Dış (tuş ya da tıklama). Kapanan bölge seçilemez. 10 sn içinde seçilmezse son seçili bölge kullanılır; saklama fazında da 1/2/3 ile önceden seçilebilir. Seçim sırasında imleç serbesttir, yürüme ve nişan kapalıdır.
- **Çevre şehri:** FPS için sahneden kaldırıldı (239 parça). İstenirse **GrandBazaar → World → Çevre Şehri Kur** menüsüyle geri kurulur.
- Test: `-gbSameTeam` (istemci host'un takımına geçer), `-gbMateShot <png>`, `-gbChoiceShot <png>`. Exe'de iki kopya hatasız, iki ölçümde 108 ve 174 FPS (aynı bilgisayarda iki kopya, ölçüm oynak).

### Süsler: bayraklar, posterler, duvar sıvası
- **Kod ve menü:** `WorldBuilder.Decor.cs`, **GrandBazaar → World → Bayrak, Poster ve Çini Süslerini Kur**. Kapalıçarşı Görünümünü Kur da sonunda bunu çağırır. Dokular `Tools/decor_textures.py --flag Tools/bayrak_kaynak.png --poster <görsel>` ile üretilir, çıktı `Art/Textures/Decor/`.
- **Türk bayrakları (44):** kullanıcının verdiği bayrak görselinden kırpıldı, filigranı temizlendi. Her üç sokak kemerinden birinde, kemerin 1,15 m önünde iki iple asılı. 1,65 × 1,1 m, hafif dalgalı, iki yüzlü, alt kenarı en az 3,1 m yükseklikte.
- **Posterler:** PMGC İstanbul posteri, dükkân cephesi olmayan düz duvarlarda (ışınla bulunur), 1,2 × 1,5 m (merkez 2,0 m yükseklikte, en az 1,5 m boş duvar ister), koyu çerçeveli, göz hizasında, hafif ışıklı.
- **Duvar sıvası:** çarşı bloklarının görsel meshlerine dünya ölçeğinde UV verilir: yatayda 4 m'de bir tekrar, dikeyde 0–5 m (`Wall_Meshes.asset`, çarpıştırıcılar değişmez). `M_DuvarSiva` (T_DuvarSiva) düz kum rengi sıvadır: hafif lekeli, altta çok hafif kirlenme ve seyrek ince çatlaklar (çoğu duvarın alt yarısında). Duvarlarda kalem işi yok; kalem işi sadece tonoz ve kubbelerde (kemer bordürleri) var.
- **Asılı lambalar:** mozaik lamba gövdeleri disko topuna benzediği için kaldırıldı (`ShowLampBodies = false`). 78 nokta ışık yerinde, aydınlatma değişmedi.
- Exe'de iki kopya hatasız; iki ölçümde 77–80 ve 93–107 FPS (aynı bilgisayarda iki kopya, ölçüm oynak).

### Maç arayüzü (MatchHud) ve süreli saklama/arama
- **Süreli etkileşim (`PlayerInteractor`):** dükkân önünde E ile başlar. Saklama 3 sn, arama 2,5 sn sürer, çubuk dolunca istek host'a gider. Sürerken E'ye tekrar basmak ya da dükkândan 3 m uzaklaşmak iptal eder; faz değişince ya da dükkân kapanınca da iptal olur. Input'taki Interact eylemi artık Hold değil, düz tuş.
- **Alt orta kart:** dükkân önündeyken `[E] SAKLA / ARA` ve altında eşya ve bölge yazar. İşlem sürerken `E (İPTAL ET)` pili, kalan saniyeli düğmeyle dolan çubuk ve "Saat saklanıyor..." / "Dükkân aranıyor..." yazısı görünür.
- **Üst bar:** ortada süre kartı (aramada son 30 sn kırmızı), altında faz ve iki takımın puanı. Solda kendi takımın portreleri (baş harf, ad; sen sarı halkalı), sağda rakipler ("?": NPC'ler arasında kimlikleri bilinmez). Her takımın altında İç/Orta/Dış eşya elmasları: dolu olan saklanmış ve bulunmamış eşyadır.
- Eski sol üst metin kutusu kaldırıldı; sol altta küçük bilgi satırı kaldı (doğuş bölgesi, bölge durumu, mermi, kırmızı daire, kısayollar).
- Test: `-gbProgressShot <png>` (ilk saklamayı arayüz üzerinden yapar ve kart ile çubuğun görüntüsünü alır).

### UI teması (Kapalıçarşı UI kılavuzu)
- **Kod:** `Scripts/UI/UiTheme.cs` tek kaynaktır: renkler, yazı tipleri, panel sprite'ları, ikon kodları, uGUI yardımcıları ve OnGUI stilleri. OnGUI ekranları 1920×1080'e göre ölçeklenir (`BeginGui/EndGui`).
- **Renkler:** zemin #2B2B2B, panel #39312C (%90 opak), ana yazı #F4E8D0, açıklama #D2B48C, seçili/görev #D4A017, uyarı #8B1E2B, harita #1F2A44. Takımlar: A #A83A3A, B #3C5A8C. Takım arkadaşı yeşili #7CD08A.
- **Şekil:** 6 px yuvarlak köşe, 1,5–2 px bej/altın kenar, çok hafif gölge. Önemli panellerin sol üst ve sağ alt köşesinde küçük altın baklava süsü. Ekranın üstünde hafif koyu geçiş bandı var.
- **Yazı tipleri** (`Resources/Fonts`, OFL): başlıklar Cinzel (SemiBold/Bold), metin Montserrat (Regular/Medium/SemiBold/Bold).
- **İkonlar:** Lucide ikon fontu (lucide-static 0.460.0, ISC), yazı olarak çizilir; kodlar `UiTheme.Icon` içinde.
- **Uygulanan ekranlar:**
  - Bağlantı ve lobi menüsü: KAPALIÇARŞI başlığı, bölümler, birincil (altın) ve ikincil düğmeler, giriş alanları.
  - Üst bar: süre kartı, faz/puan paneli, portreler, eşya baklavaları.
  - Etkileşim ipucu (`[E] SAKLA/ARA`) ve ilerleme kartı.
  - Bildirim kartları (bilgi, görev güncellendi, uyarı).
  - Doğuş bölgesi seçimi, sol alt bilgi paneli (kısayol tuş kapaklarıyla), nişangâh, arkadaş ad etiketleri.
  - Harita: altın çerçeve, lacivert zemin; büyük haritada başlık ve gösterge.
- Test: `-gbMenuShot <png>` (4 sn sonra menü görüntüsü).

### Maç arayüzü düzeni (referans ekran, can göstergesi yok)
- **Sol üst:** takım arkadaşları listesi. Kullanıcı ikonu, ad ve yeşil çevrimiçi noktası var; sen altın renkte gösterilirsin. Rakipler listelenmez.
- **Üst orta:**
  - Solda mavi sancak "A · SAAT" ve puanı, sağda kırmızı sancak "B · ÇANTA" ve puanı.
  - Ortada süslü süre kartı: kemer amblemi, süre (aramada son 30 sn kırmızı) ve faz.
  - Sancakların altında eşya baklavaları ve kendi takımının yanında "SİZ" yazısı. Süre kartının altında bölge durumu (yeşil, altın ya da kırmızı nokta); saklamada doğuş bölgesi de gösterilir.
- **Sağ üst:** mini harita. Süslü altın çerçeve, üstte "N" rozeti, sakin tonlu plan.
- **Sol orta:** bildirimler. Fırça şeridi üstünde çerçeveli ikon; bölge adı altın yazılır. En fazla 3 tane, 5 sn kalır; yenisi alta eklenir, eskiler yerinde durur, uzun yazı satır atlar. Sol sütun üstten alta dizilir (`MatchHud.LayoutLeft`): takım → görevler → dilenci ipuçları → bildirimler. Hiçbiri diğerinin üstüne binmez. Kaynaklar: bölge uyarıları ve kapanma, yeniden doğma, atış ve dükkân sonuçları.
- **Alt orta:** fırça şeridinde "[E] Saat Sakla / Dükkânı Ara" ve altında bölge yazar. İşlem sürerken "Saat saklanıyor..." yazısı, dolan altın çizgi ve kalan saniye görünür.
- **Sağ alt:** tabanca silueti ve "6 /6" mermi; mermi bitince kırmızı.
- **Görseller:** `Tools/ui_textures.py` üretir, çıktı `Resources/UI/` (Firca, Tabanca, Sancak, Cerceve, Kemer).
- **Takım renkleri:** A mavi #2F5A8F, B kırmızı #8B1E2B.
- **Güncelleme (tasarım görselleri birebir):** arayüz parçaları artık kullanıcının UI tasarım sayfasından kesiliyor (`Tools/ui_referans.webp`, saydam zeminli). `Tools/ui_slice.py` parçaları `Resources/UI/Ref/` altına çıkarır:
  - Parçalar: Skor, Satir, Bildirim, Odul, Ipucu, Cubuk/CubukDolgu, Mermi, Harita (çerçeve), BolgeIc/Orta/Dis, Uyari.
  - Değişen yazılar (süre, puan, ad, mermi, bildirim metni) OpenCV inpaint ile silinir, oyun Cinzel ile üstüne yazar. Harita çerçevesinin içi koyu dokuyla doldurulur, oyun haritası içine oturur.
  - Bölge seçimi tasarımdaki İÇ/ORTA/DIŞ rozetleriyle yapılır.
  - Bölge uyarısında ortada kırmızı "!" ikonu çıkar.
  - Puan kazanınca kese ikonlu "+3 Puan / Eşya bulundu!" ya da "+1 Puan / Doğru kişi vuruldu!" ödül kartı çıkar.
  - Tasarımdaki can, kalkan, ses ve sohbet parçaları kullanılmadı (oyunda karşılığı yok).
- **Güncelleme 2 (sade düzen, ikinci tasarım sayfası `Tools/ui_referans2.webp`):** `Tools/ui_slice2.py` parçaları `Resources/UI/Ref2/` altına çıkarır: Sure, Pusula, Ipucu, Mermi.
  - Ekranda yalnızca şunlar var: üstte kum saatli süre kutusu (portre yok, puan ve takım listesi yok), sağ üstte yuvarlak pusula harita, altta "[E] | DÜKKÂNI ARA / SAAT SAKLA" şeridi, sağ altta "6/6 | tabanca".
  - Pusula haritası: plan dairesel maskeyle (r=95) çerçevenin içine oturur, kendi okun altın renkte. Büyük harita (M) tasarımdaki kare çerçeveyi kullanır.
  - İşlem sürerken şeritte "İPTAL ET" yazar, kutunun içinde altın ilerleme çizgisi dolar, üstünde "Saat saklanıyor..." yazısı çıkar.
  - Mesajlar kutusuz, kenarlı/gölgeli düz yazı olarak ekran ortasının altında çıkar: "Iska", kırmızı "Yanlış kişi!", altın "+3 Puan / Eşya bulundu!", bölge uyarıları. Mesaj 3,5 sn kalır, en fazla 3 tanesi görünür.
- **Güncelleme 3 (üçüncü tasarım sayfası `Tools/ui_referans3.webp`, geçerli düzen):** `Tools/ui_slice3.py` parçaları `Resources/UI/Ref3/` altına çıkarır. Parçalar: Satir, Sure, Harita, Bildirim, Odul, Yanlis, Ipucu, Cubuk/CubukDolgu, Mermi, BolgeIc/Orta/Dis.
  - **Puan yok:** skor panelinin yalnızca orta kutusu (süre + faz) kesildi; mavi/kırmızı puan kanatları şekil maskesiyle ayrıldı.
  - **Kalite:** Ref/Ref2/Ref3 dokuları Sprite türünde içe aktarılır; sıkıştırma yok, mipmap yok, 2'nin kuvvetine yeniden ölçekleme yok. Parçalar 1080p'de doğal piksel boyutunda çizilir, kesimde yeniden boyutlandırma yapılmaz.
  - **Düzen:**
    - Sol üstte takım satırları (avatar, ad, yeşil nokta, hoparlör; sen altın).
    - Üstte süre ve faz.
    - Sağ üstte kare harita çerçevesi (N, +/−, konum düğmeleri görselde; harita sol iç alana kırpılarak oturur).
    - Solda bildirim kutusu (bölge uyarıları, dükkân sonuçları), ödül kutusu (+3 Puan / Eşya bulundu!, +1 Puan / Doğru kişi!) ve kırmızı "Yanlış atış!" kutusu.
    - Altta "[E] Dükkânı Ara / Saat Sakla" şeridi; işlem sürerken altın dolgulu çubuk ve üstünde "Saat saklanıyor..." yazısı.
    - Sağ altta mermi paneli.
  - **"Iska":** kutusuz, kenarlı düz yazı.
  - **Bölge seçimi:** bu sayfanın İÇ/ORTA/DIŞ rozetleri.

### Karakterler: Hodaart Low Poly Character Collection 3
- **Paket:** `Assets/_Project/Hodaart`. 10 karakter, Humanoid (Mixamo) iskelet, URP Lit malzeme ve hazır animasyonlar (Idle, Walking, Running; ayrıca Happy Walk, Jump, Greeting, Dance 1/2). Floreswa modelleri ve kodla üretilen klipler artık kullanılmıyor.
- **Kurulum:** **GrandBazaar → Karakter → Hodaart Setini Kur** (`HodaartSetBuilder.cs`).
  - Animator `Art/Characters/KarakterHodaart.controller`: hızla karışan blend tree (Speed: 0 Idle, 1,4 Walking, 3,4 Running).
  - Klip hızları adım uzunluğundan ölçülür. Yürüme doğal hızı 1,39 m/s, bu yüzden x1,01. Koşmada ölçüm düşük çıktığı için hızlandırma en fazla x1,25 tutulur.
  - Ölçek 0,902: ortalama boy 1,8 m, karakterler 1,73–1,84 m.
  - Ayak tabanı farkı (modelLift) bekleme pozunda ölçülür (AnimationMode ile; düzenleyicide Animator.Update Humanoid pozu oynatmıyor).
  - `KarakterSeti.asset` güncellenir; Player, NPC ve Bot prefabları otomatik olarak yeni modelleri kullanır.
- **CharacterVisual:** Humanoid modelde nişan kemikleri (sağ omuz, dirsek, el) ve ayaklar avatar eşlemesinden alınır; eski Rigify isimleri yedek olarak kalır.

## Arayüz: sade dil (Mirage benzeri, Osmanlı motifli)

- Kutu ve kalın çerçeve yok: ince krem çizgiler, küçük altın baklavalar, yazıların arkasında kenarı belirsiz yumuşak koyu gölge.
- Parçalar `Resources/UI/Sade` (Tools/ui_sade.py): Golge, Serit, Cizgi, CizgiSol, Baklava, BaklavaCerceve, Daire, Halka, Vinyet.
- MatchHud: saat (09:00–17:00) + sönen çizgi + faz adı; takım baklava işaretli; bildirimler sağa sönen şeritte (puan yazılmaz);
  "Iska" sadece yazı; etkileşim baklava tuş + ince ilerleme çizgisi; mermi altı baklava (dolu/boş).
- Mini harita: yarı saydam, ince çift halka, dört yön çentiği, altın N baklavası. Büyük harita (M) çerçevesiz, altında bölge lejantı.
- Bölge renkleri her yerde aynı: 1 İç mavi, 2 Orta turuncu, 3 Dış kırmızı (harita, bölge seçimi).
- Bölge seçimi: kutu yok; her bölge kendi renginde büyük baklava, seçili olan dolu + altın çerçeve.
- Menüler (OnGUI): yarı saydam koyu panel + ince çizgi; düğmeler çerçeveli saydam, ana düğme altın çerçeve; tek harfli tuşlar baklava içinde.

### Tabela tarzı arayüz (4 Aralık 2026, denemede)

- Bütün arayüz dükkân tabelalarının dilinde: ceviz zemin ve pervaz, altın çizgi, Cinzel başlık. Oyun adı, seçili/ana düğme ve uyarılar bordo.
  Yeşil zemin kullanılmaz (kullanıcı beğenmedi).
- Süslü tabela yalnız oyun adında ve menü düğmelerinde. Pano başlıkları (satıcı, bölge seçimi, puan tablosu, saklama, anons) sade altın yazıdır.
- Tuşlar dolu ceviz kare (`Tus`), simgeler çerçevesizdir.
- Simgeler renkli ve tok çizimlerdir (para, araba, verici, yelek, fes, mermi, kese...): `Tools/ui_simge.py` -> `Resources/UI/Tabela/Simge_*.png`.
  `UI/SignIcon.cs` simge yazısının üstüne resmi koyar; sade görünümde eski çizgi simgeler (Lucide) aynen kalır.
  Açıklama ve para yazıları Montserrat kalır (okunurluk, ₺ işareti).
- Menü (NetSession, OnGUI): başlık 800 x 160 tabela; düğmeler 580 x 88, altına zincirle asılı; açılan sayfa sağda panoda (SignHeader, ItemRect, SignItem).
- Maç içi (uGUI): farkların hepsi `UI/HudSigns.cs` içinde; ekran kurulduktan sonra `SkinSigns()` uygular. Yerleşim ve davranış ana dosyalarda.
  Saat levhası, portre madalyonları, takım/görev panoları, bildirim, ipucu ve anons panoları, satıcı, harita halkası, saklama ekranı,
  puan tablosu. Bölge seçimi `DebugHud` içinde (OnGUI).
- Cinzel küçük i'yi noktasız çizer: Cinzel yazılan metin `SignSkin.Upper` ile Türkçe büyük harfe çevrilir.
- Eski sade görünüme dönüş: Ayarlar > "Tabela tarzı arayüz" kapatılır (GameSettings.SignButtons, PlayerPrefs `ayar_tabela`); maç içinde de anında geçer.
- Yardımcılar: `UI/UiTheme.Signs.cs` (GuiSign, GuiPanel, SignSkin). Görseller: `Tools/ui_tabela.py` -> `Resources/UI/Tabela`
  (sRGB açık, NPOT None, sıkıştırmasız). Değişiklik öncesi dosyalar: `D:\Unity\GrandBazaarPUBG_ArayuzYedek_2026-12-04` (yeşil ara sürüm: `asama3_oncesi`).

## Puan tablosu (Tab)

- Maç sırasında Tab basılıyken açılır (Scoreboard.cs, DebugHud ekler). Sade dil: ekran kararır, kutu yok.
- Kendi takımın üstte. Takım başına: takım rengi baklava, ad, takım puanı, bulunan eşya (x/3) ve doğru vuruş.
- Oyuncu satırları: öldürme, ölüm, bulunan eşya, ping (yeşil < 60 ms, sarı < 120, kırmızı üstü; botlarda "–").
- Veriler PlayerIdentity'de host'un yazdığı ağ değişkenleri: Kills (doğru vuruş), Deaths (vurulup yeniden doğma;
  bölge kapanması sayılmaz), ItemsFound (oyuncunun bulduğu eşya), Ping (host saniyede bir ölçer). Maç başında sıfırlanır.

## Ana menü (canlı arka plan)

- Odadan ayrılma (7 Aralık 2026): "ODADAN AYRIL" / "AYRIL" ya da oda kapanınca (host ayrıldı, bağlantı koptu) bağlantı kapanır ve sahne baştan yüklenir
  (`NetSession.ReturnToMenu`): eski maçtan faz, bölge, para, NPC kalmaz. Ana menüde sebep yazar ("Ayrıldın.", "Bağlantı koptu."). Odaya hiç girilemediyse (oda dolu) yalnız yazı çıkar.

- Menü görünürken (bağlı değilken, lobide, maç sonunda; MenuAmbience, _Systems nesnesinde, oyun kamerası bu sırada kapalı): kamera çarşının sokaklarında 2,3 m yükseklikte, ~1,1 m/s ile
  NavMesh yolu boyunca süzülür (Cevahir Bedesteni yanından başlar; yol bitince uzak bir dükkâna yeni rota), ileriye
  bakar ve hafifçe yalpalar. 48 yerel (ağsız) NPC dükkân dükkân gezer: tezgâh önünde 3–9 sn durup bakar, sonra 30 m
  içindeki başka bir dükkâna yürür (yerel NPC'ler sadece bağlı değilken). Maç başlayınca kamera oyuna bırakılır.
- Menü (NetSession, sade dil): solda sağa sönen koyu şerit; büyük Cinzel "KAPALIÇARŞI", baklavalı sönen çizgi, alt yazı.
  Kutusuz büyük maddeler: ODA KUR, KODLA KATIL (sağda kod alanı + KATIL), YEREL AĞ (sağda ODA KUR, IP alanı, KATIL), ÇIKIŞ.
  Üstüne gelince altın + solda baklava + altında sönen çizgi. Ad ana menüde yok: oda kurarken/katılırken sağda "ADIN"
  sorulur (son ad hazır gelir; DEVAM / VAZGEÇ, Enter ile devam).
- Lobi de aynı dilde, solda: başlık + "LOBİ" (maç sonunda sonuç), katılım kodu (büyük, KOPYALA), takımlar (takım rengi
  baklava + eşya adı, oyuncular; sen/host etiketi), TAKIMIMI DEĞİŞTİR, host için baklava onay kutusu (botla doldur),
  MAÇI BAŞLAT ve AYRIL.

## Ölüm, 5 sn sonra yeniden doğma ve süre yanındaki portreler

- Doğru vurulan oyuncu hemen ışınlanmaz: 5 sn "ölü" kalır (PlayerIdentity.ServerKill, sunucu zamanıyla eşitlenir).
  Bu sürede görünmez, vurulamaz (atış ıska sayılır), yürüyemez, ateş edemez, arama yapamaz; sonra açık bir bölgede doğar.
  Bölge kapanınca yeniden doğurma ölüleri atlar. Ölüm puan tablosunda "ölüm" olarak sayılır.
- HUD: sürenin solunda kendi takımın (sen saate en yakın, altın halka), sağında rakip takım. Herkeste aynı silüet
  (Resources/UI/Sade/Siluet.png): oyun saklanma üzerine, portre kimin hangi karakter olduğunu ele vermemeli. İnce halka,
  altta takım renginde baklava. Ölü: portre kararır, halka kırmızı, üstünde kalan saniye. Boş yer: soluk halka. Ölen oyuncunun ekranında
  ortada "VURULDUN" + "N sn sonra yeniden doğacaksın".

## Dükkânsız duvarlar

- WorldBuilder.Walls.cs (menü: GrandBazaar/World/Dükkânsız Duvarları Süsle; tam kurulum da çalıştırır).
- Bulma: Bazaar_Blocks'un dikey yüzleri 0,5 m arayla örneklenir; önü açık + yürünebilir + çarşı içinde + önünde dükkân
  (vitrin/tezgâh/tabela) yok olan en az 1,5 m'lik parçalar süslenir.
- Mimari: taş süpürgelik, üst bant, ~3 m'de bir ayak (kaide + başlık); ayak aralarında kırmızı-beyaz taşlı sağır kemer ve
  koyu niş zemini (gömülü görünür).
- Kemer ayakların arasına tam oturur (dış yarıçap = açıklığın yarısı, tepe üst bandın altında, iki yanda söve).
- Niş içi (rastgele, kapı yok): çerçeveli PMGC posteri (~%18, en fazla 60; duvardaki eski posterler kaldırıldı),
  asılı kilim (5 desen, Tools/kilim.py), ızgara ya da baklava kafesli pencere, yeşil kepenkli pencere, vazolu ahşap raf,
  süs tabakları, çivili bakır tavalar, nadiren duvar çeşmesi (en fazla 8). Ayakların bir kısmında aplik fener.
- Bayraklar hafifçe dalgalanır (FlagWave: üst kenar sabit, aşağı doğru küçük dalga; her bayrak farklı fazda).
- Duvar dibinde eşya (sokak en az 3,4 m genişse, kapı/çeşme önüne değil): çuvallar, sandıklar, dayalı rulo halılar,
  bakır kazanlar, çay ocağı köşesi. Eşyalar ve çeşme çarpıştırıcılı (oyuncu çarpar) + NavMeshObstacle (NPC'ler dolanır).

## Revolver modeli

- Oyuncu prefabındaki "Silah" yer tutucu küpü yerine Assets/_Project/revolver (RevolverPSX) modeli: ~32 cm, namlu ileri,
  kabza elde. Sadece nişan alırken görünür (eskisi gibi); çarpıştırıcı yok. Mini harita yakınlığı: dairede ~60 m.

## Kılık değiştirme

- Her oyuncunun maç başına 1 hakkı var: G tuşu. Saklama ya da arama fazında, ölü değilken ve bölge seçmiyorken.
- Host, şu anki modelden farklı rastgele bir karakter modeli seçer (PlayerIdentity.disguise, ağda eşitli); herkes yeni
  modeli görür (CharacterVisual modeli yeniden kurar). Gizliyken (saklamada rakip / ölü) yeni model de gizli kalır.
- Görsel efekt yok (duman vb. rakibe ele verir). Oyuncuya bildirim: "Kılık değiştirdin. Bu maçta başka hakkın yok."
- HUD: mermi panelinin üstünde baklava tuş "G" + "KILIK DEĞİŞTİR"; kullanılınca soluk "KILIK KULLANILDI".
- Yeni maçta hak ve kendi modeli geri gelir. Telemetri olayı: disguise.

## Esnaf adları (tabelalar)

- 12 ad: Kuyumcu, Sarraf, Gümüşçü, Saraciye, Manifaturacı, Tuhafiyeci, Aktar, Lokumcu, Antikacı, Seramikçi, Bakırcı, Tesbihçi
  (WorldBuilder.ShopNames ve Tools/tabela.py aynı sıra).
- Oda (vitrin arkası) türleri: kuyumcu odası (Kuyumcu, Sarraf, Gümüşçü, Tesbihçi), lokumcu odası (Lokumcu; kavanozlar ve
  lokum tepsileri), seramik odası (Seramikçi), kumaş odası (Manifaturacı, Tuhafiyeci, Saraciye), bakır/antika odası
  (Bakırcı, Antikacı, Aktar). Tezgâhta: mücevher (gümüşçüde gümüş), lokum tepsileri, çini, katlı kumaş, baharat tepeleri.
- Lambacı, halıcı, çinici, baharatçı, kumaşçı, derici kaldırıldı.
- Kaldırılan dükkân: Dukkan_Dis_064 (Saraciye; Aynacılar tarafında nişli sokağın sonunu tıkıyordu, 7 Aralık 2026).
  Menü "Seçili Dükkânı Kaldır" (ShopRemover): saklama yerini kapatır, ayrı süslerini siler, toplu dükkân mesh'lerinden
  kendi önündeki üçgenleri çıkarır; dünyanın geri kalanı yeniden kurulmaz. Kapalı dükkânları yeniden kurulumlar zaten atlar.
- Tek özel dükkân: **Gel Gör Kebap** (Dukkan_Ic_061, İç bölge; eskiden Antikacı). Esnaf adı "Kebapçı" (ipucu: "kebapçının
  önünde"). Menü GrandBazaar/World/Gel Gör Kebap (KebabShopBuilder) yalnız bu dükkânı kurar: eski tabelanın önüne koyu
  zeminli, turuncu ışıklı, eşit boy harfli tabela (doku Tools/kebap_tabela.py, çizgisiz), tezgâhta döner ve ocağı,
  mangalda şişler, kebap tabakları, lavaş, soğan kâsesi, ayran; sıcak küçük bir ışık. Hepsi World_Kapalicarsi/KebapDukkani
  altında; eski Mal_Dukkan_Ic_061 kapalı. "Tezgâh Mallarını Kur" bu dükkânı atlar.
- Vitrin arkası kendi odası: menü "Gel Gör Kebap İç Odasını Çek" 3B lokantayı (karo duvar, ocakbaşı ve bakır davlumbaz,
  iki döner, yemek listesi panosu, bakır kubbeli taş fırın, içecek dolabı, kareli örtülü iki masa, turşu rafı, kuru
  biber, sarkan lambalar) öteki odalarla aynı kamerayla T_IcMekan_Kebap.png'ye çeker ve dükkânı yeniden kurar.
  Toplu oda yüzeyinin önüne M_IcMekan_Kebap ile kendi yüzeyi konur. Dokular: Tools/kebap_ic.py.

## Takım arkadaşının sakladığı tezgâhı görme

- Host, her değişiklikte (saklama, bulunma, bölge kapanması, yeni maç, katılma/takım değişimi) her takımın eşya
  tezgâhlarını SADECE o takımın oyuncularına RPC ile gönderir (GameManager.MyTeamSpots: İç, Orta, Dış; -1 yok). Rakip bilmez.
- Mini ve büyük haritada: koyu baklava + altın çerçeve + paket ikonu (lejantta "Takımının eşyası").
- Dünyada: tezgâhın tabelasının üstünde ekran işareti (baklava + paket + mesafe); uzaklaştıkça soluklaşır ve küçülür.
- Eşya bulunursa ya da bölgesi kapanırsa işaret kalkar.

## Saklanmayan eşya cezası
- Saklama fazı bitince, gerçek oyuncusu olan bir takımın eşya saklamadığı her bölge rakibe "bulunmuş eşya" sayılır (+3 puan, bulunan eşya +1).
- Bir takım hiç saklamazsa rakip üç eşyanın puanıyla başlar; maç yine de arama fazıyla sürer.
- Saklama fazının son 20 saniyesinde eksik eşyası olan takıma uyarı gider.
- Sadece botlardan oluşan takım (test) eksiklerini otomatik saklar; botlar kendileri saklamaz.

## Playtest (6 kişi) sonrası değişiklikler
- Çarşı saati 09:00–17:00 (7 Aralık 2026): saat herkes çarşıya yerleştiği an 09:00'dan başlar; saklama ve bölge seçimi saate dahil değil.
  Arama 9 dk (540 sn) o andan sayılır (1 çarşı saati = 67,5 sn). İç bölge 2 dk 49 sn (11:30), Orta bölge 5 dk 38 sn (14:00) sonra kapanır (30 sn uyarı); 17:00'de maç biter.
- Saklama fazında kılık değiştirilemez (sadece arama fazında, maç başına 1).
- Kapanan bölge: kepenkler indikten 3,5 sn sonra açık bölgeye yürüyerek ulaşamayan herkes ışınlanır (harita sınırı ile kepenk hattı örtüşmüyordu).
- Bölge kapanırken: ekranın üstünde büyük anons + gong (Resources/Ses/Anons_{Ic|Orta}_{Uyari|Kapandi} varsa sesli anons). Kapanan bölgedeysen açık bölgeye giden yolu gösteren ok + mesafe. Haritada kapanan bölge yanıp sönen kırmızı tarama, kapalı bölge koyu tarama.
- Takım bildirimleri: eşya bulundu/saklandı, takım arkadaşı rakibi vurdu / vuruldu, rakip eşyanızı buldu.
- Vuruş hissi: silah sesi (herkes duyar), namlu alevi, mermi izi, çarpma tozu, kamera tepmesi, isabet işareti (doğru kişi kırmızı) ve sesi; vurulunca kırmızı flaş.
- Mermi: başlangıç 6, sokaklara dağılmış 8 mermi sehpası (sedef kakmalı sehpa, üstünde fişekler ve dönen altın mermi; +3, en fazla 6: 5 mermisi olan 1 alır, dolu olan alamaz); alınan sehpa 35 sn sonra başka yerde çıkar; kapanan bölgedekiler kalkar.
  - Yerler hazır listeden seçilir (`Resources/Veri/MermiYerleri`, menü **GrandBazaar/World/Mermi Yerlerini Hesapla**, `AmmoSpotBaker.cs`): hiçbir modele değmez,
    sırtı duvarda, önü en az 120° açık, tezgâh/satıcı/dilenci/kepenk/araba rotasından uzak. Dükkân, süs, satıcı ya da NavMesh değişirse tekrar çalıştırılmalı.
    Önce bölge, sonra yer seçilir (üç bölgeye dengeli dağılır).
  - Fark edilme: parlayan altın mermi, yumuşak hale ve sehpayı aydınlatan sıcak ışık. Mermisi dolu oyuncuda kısık, eksikse canlı, 2 ve altında nabız gibi
    (herkes kendi ekranında görür). Haritada ve duvar arkasından görünmez: gezerek bulunur.
  - Sehpa çarpıştırıcılı ve NavMesh'i oyar: oyuncu da NPC de çevresinden dolanır.
- Dilenciler: her bölgede 2 dilenci (kepenkli dükkân önünde). Arama fazında E ile konuşunca takıma rakibin eşyasının saklandığı dükkân türünü söyler ("lokumcuların önünde..."). Her oyuncuya dilenci başına bir kez, 25 sn bekleme.
- Dükkânların esnaf adı (tabeladaki ad) HideSpot'ta tutulur (GrandBazaar/World/Dükkân Adlarını Yaz).
- Saklama süresi 45 sn (7 Aralık 2026; önce 75 sn).
- Toplu doğuş: arama başında herkes bedestende donmuş hâlde bölgesini seçer (1/2/3, 10 sn); seçen "diğer oyuncular bekleniyor" ekranında bekler (bu arada fikrini değiştirebilir). Herkes seçince ya da en geç 20 sn sonra host tüm oyuncuları aynı anda farklı doğma noktalarına koyar; NPC ve botlar da o anda doğar, bölge kapanma takvimi o anda başlar. Geç katılan seçer seçmez yerleşir.
