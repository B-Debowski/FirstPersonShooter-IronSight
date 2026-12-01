<p align="center">
  <img src="Docs/icon.png" alt="IronSight FPS Icon" width="128" />
</p>

<h1 align="center">IronSight FPS — Sakura Riverfront</h1>

<p align="center">
  Tactical First-Person Shooter built in <strong>Unity 6 (URP)</strong> with custom <strong>UDP Online &amp; LAN Multiplayer</strong>, <strong>10 Firearms + Oni Katana</strong>, <strong>4 Game Modes</strong> (Deathmatch, Gun Game, Team Deathmatch, Matrix Laptop Capture), Japanese-themed arena, AI bots, Weapon Skin Shop, and strict <strong>2× Headshot Damage</strong>.
</p>

---

## 🎮 Jak pobrać i zagrać (Windows)

1. Wejdź w zakładkę **Releases** po prawej stronie repozytorium i pobierz `IronSightFPS_v1.0_Windows.zip`.
2. Rozpakuj cały folder ZIP (nie wyciągaj samego `.exe` bez folderu `IronSightFPS_Data` i plików `.dll`).
3. Uruchom **`IronSightFPS.exe`**.

---

## 🌐 Jak zagrać ze znajomym online (UDP Multiplayer)

### Host (Twórca pokoju)
1. Wpisz swój nick i przejdź do **HOST UDP (ONLINE)**.
2. Wybierz tryb gry, drużynę (w trybach drużynowych), port **`7777`** i kliknij **START UDP HOST SERVER**.
3. Wciśnij **`ESC`** w grze, aby sprawdzić swój adres LAN, wykryty publiczny **`IP:Port` (STUN)**, status **UPnP** lub użyć przycisku **PUNCH NAT** (albo użyj Radmin VPN / ZeroTier / Tailscale).

### Znajomy (Dołączający)
1. Otwórz **JOIN UDP (ONLINE)**, wpisz **IP hosta** i port **`7777`**, wybierz preferowaną drużynę i kliknij **CONNECT VIA UDP**.
2. W trakcie gry drużynowej możesz zmienić drużynę pod **`ESC` → `SWITCH TEAM`**, jeśli w drugiej drużynie jest wolne miejsce.

---

## ⚔️ Tryby gry, Japońska Mapa i Sklep ze Skinami

- **Deathmatch (FFA):** klasyczna walka każdy na każdego z padami na mapie + **5-sekundowym dropem broni** po zabójstwie.
- **Gun Game:** awansujesz przez wszystkie **10 broni palnych** (1 zabójstwo = następna broń).
- **Team Deathmatch:** Blue vs Red z wyborem drużyny przed grą oraz możliwością zmiany drużyny w trakcie gry pod `ESC`.
- **Laptop Capture (Matrix):** w 3 miejscach mapy pojawia się laptop z animowanym ekranem Matrixa — przejmujcie go drużyną; **3 przejęcia = wygrana!**
- **Sklep ze Skinami (`SKIN SHOP ($)`):** za każdą wygraną dostajesz **`+50 $`** (skiny kosztują od `1000 $` = 20 wygranych do `5000 $` = 100 wygranych; wsparcie dla kodów promocyjnych!).
- **Japońska Arena + Katana:** rzeka z czerwonym mostem *Taiko* i bramami *Torii*, drzewa *Sakura*, gaje bambusowe, kamienne latarnie *Tōrō* oraz **Oni Katana** w centralnej japońskiej altanie (zabija na **3 ataki** w ciało lub 2 w głowę).

---

## 🔫 Arsenał (Headshot = 2× obrażenia, 2-strefowe Hitboxy)

| # | Broń | Typ | Ciało | Headshot (2×) | Zasięg |
| :-: | :--- | :--- | :---: | :---: | :---: |
| 0 | **Oni Katana** | Miecz (Altana na środku) | 35 *(3 ciosy)* | **70** *(2 ciosy)* | 3.2m |
| 1 | **Sidearm P9** | Pistolet | 20 | **40** | 65m |
| 2 | **Deagle .50** | Ciężki pistolet | 38 | **76** | 80m |
| 3 | **Kestrel SMG** | PM (Holo) | 14 | **28** | 52m |
| 4 | **Vector-9 PDW** | PM z tłumikiem | 17 | **34** | 58m |
| 5 | **Breacher-12** | Strzelba (9 śrucin) | 15×9 | **30×9** | 18m |
| 6 | **Sweeper-12** | Auto-Strzelba (8 śrucin) | 11×8 | **22×8** | 18m |
| 7 | **VX-47 Carbine** | Karabin (Red-Dot) | 24 | **48** | 115m |
| 8 | **Titan LMG** | Ciężki RKM (65 nab.) | 21 | **42** | 105m |
| 9 | **Valkyrie DMR** | Karabin wyborowy | 42 | **84** | 140m |
| 10 | **Longshot Mk.II** | Snajperka (Luneta) | 68 | **136** *(1-hit)* | 260m |

---

## ⌨️ Sterowanie

- **`W A S D`** – ruch | **`Left Shift`** – sprint | **`Spacja`** – skok | **`C` / `Ctrl`** – kucanie
- **`LPM`** – strzał / cięcie kataną | **`PPM`** – celowanie przez przyrządy / luneta | **`R`** – przeładowanie
- **`1` / `2` / kółko myszy`** – zmiana broni | **`E`** – podniesienie broni / uzupełnienie amunicji
- **`TAB`** – tabela wyników | **`ESC`** – pauza, zmiana drużyny, sklep i ustawienia UDP
