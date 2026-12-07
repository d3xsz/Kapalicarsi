# Kapalıçarşı

[English](#english) · [Türkçe](#türkçe)

## English

A 3v3 online hide-and-seek PvP game set in Istanbul's Grand Bazaar, on a map cut from the bazaar's real street plan.

**Hide.** Each match starts on the map: click stalls to hide your team's money across three zones. Only your team knows where it is.

**Blend in.** During the search phase the bazaar fills with hundreds of NPCs. Players use the same characters and walk at the same speed, so running, drawing a weapon or searching stall after stall gives you away.

**Find and shoot.** Find the other team's money and spend yours at corner sellers: a transmitter that reveals rivals, a steel vest, a new disguise, ammo and a trapped purse. Shoot the wrong person and the crowd screams while a red circle lights up on the map. Rob the money cart, complete missions, or stay silent with a knife.

**The bazaar is closing.** The play area closes from the inside out: first the inner zone's shutters come down, then the middle zone's. Money hidden in a closed zone is lost.

### Features
- The Grand Bazaar based on its real plan: vaulted streets, the Cevahir and Sandal bedestens, lit shop windows and shuttered shops
- Up to 6 players online (room code, no port forwarding) or on a local network
- Hiding in an NPC crowd, panic and a map alert after a wrong shot
- Corner sellers, a guarded money cart, missions, beggars who give hints, knife and revolver
- A play area that shrinks from the inside out
- Turkish interface

### Controls
| Action | Key |
| --- | --- |
| Move | WASD |
| Look | Mouse |
| Run | Shift |
| Hide / search / talk | E |
| Aim / shoot | Right click / left click |
| Knife | F |
| Change disguise | G |
| Transmitter / trapped purse | Q / T |
| Map / scoreboard | M / Tab |
| Menu | Esc |

### Download
Windows and macOS: [d3xs.itch.io/kapalicarsi](https://d3xs.itch.io/kapalicarsi)

### Building from source
- Unity **6000.6.9f1**, Universal Render Pipeline, Input System, Netcode for GameObjects, Multiplayer Services (Sessions + Relay), AI Navigation.
- Scene: `Assets/_Project/Scenes/Graybox.unity`.
- Large generated meshes in `Assets/_Project/Art/Generated/` are stored with **Git LFS**; run `git lfs install` before cloning.
- The characters come from **Low Poly Character Collection 3** by Hodaart (Unity Asset Store). Its licence does not allow redistributing it, so it is **not** in this repository. Import it into `Assets/_Project/Hodaart/` and run **GrandBazaar → Karakter → Hodaart Setini Kur**.
- Online rooms use the Unity Gaming Services project linked in Project Settings → Services; link your own project to host online rooms from a source build.
- Design notes (in Turkish): `Docs/GAME_DESIGN.md`, playtest protocol: `Docs/PLAYTEST.md`.

### Credits
- Development: d3xsz
- Characters: Low Poly Character Collection 3 by Hodaart (Unity Asset Store)
- Sound effects: Pixabay, OpenGameArt and Kenney (CC0), see `Docs/Krediler.md`
- Textures, shop interiors, map and UI art were generated in code (`Tools/`).

---

## Türkçe

İstanbul Kapalıçarşı'sının gerçek sokak planından kesilmiş bir haritada geçen, 3v3 çevrim içi saklama ve arama PvP oyunu.

**Sakla.** Maç haritada başlar: tezgâhlara tıklayıp takımının parasını üç bölgeye saklarsın. Yerlerini sadece kendi takımın bilir.

**Kalabalığa karış.** Arama fazında çarşı yüzlerce NPC'yle dolar. Oyuncular da aynı karakterlerle, aynı hızda yürür; koşmak, silah çekmek ya da tezgâhları tek tek aramak seni ele verir.

**Bul ve vur.** Rakibin parasını bul, kendi paranı köşe satıcılarında harca: verici, çelik yelek, yeni kılık, mermi ve tuzaklı kese. Yanlış kişiyi vurursan kalabalık çığlık atar ve haritada kırmızı bir daire yanar. Para arabasını soy, görevleri tamamla ya da bıçakla sessiz kal.

**Çarşı kapanıyor.** Alan içten dışa kapanır: önce iç bölgenin kepenkleri iner, sonra orta bölgenin. Kapanan bölgedeki paralar kaybolur.

### Kontroller
| Eylem | Tuş |
| --- | --- |
| Yürü | WASD |
| Bak | Fare |
| Koş | Shift |
| Sakla / ara / konuş | E |
| Nişan / ateş | Sağ tık / sol tık |
| Bıçak | F |
| Kılık değiştir | G |
| Verici / tuzaklı kese | Q / T |
| Harita / puan tablosu | M / Tab |
| Menü | Esc |

### İndir
Windows ve macOS: [d3xs.itch.io/kapalicarsi](https://d3xs.itch.io/kapalicarsi)

### Kaynaktan derleme
- Unity **6000.6.9f1**, URP, Input System, Netcode for GameObjects, Multiplayer Services (Sessions + Relay), AI Navigation.
- Sahne: `Assets/_Project/Scenes/Graybox.unity`.
- `Assets/_Project/Art/Generated/` içindeki büyük meshler **Git LFS** ile tutulur; klonlamadan önce `git lfs install`.
- Karakterler Hodaart'ın **Low Poly Character Collection 3** paketinden (Unity Asset Store). Lisansı yeniden dağıtıma izin vermediği için bu depoda **yoktur**. `Assets/_Project/Hodaart/` içine aktarıp **GrandBazaar → Karakter → Hodaart Setini Kur** menüsünü çalıştırın.
- Çevrim içi odalar Project Settings → Services'te bağlı Unity Gaming Services projesini kullanır; kaynaktan derlemede kendi projenizi bağlayın.
- Tasarım notları: `Docs/GAME_DESIGN.md`, playtest protokolü: `Docs/PLAYTEST.md`.
