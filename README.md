<p align="center">
  <img src="Docs/icon.png" alt="IronSight FPS Icon" width="128" />
</p>

<h1 align="center">IronSight FPS</h1>

<p align="center">
  Tactical First-Person Shooter built in <strong>Unity 6 (URP)</strong> with custom <strong>UDP Online &amp; LAN Multiplayer</strong>, <strong>10 distinct 3D weapon models</strong>, <strong>Gun Game</strong> &amp; <strong>Deathmatch</strong> modes (with 5s dropped weapons), riverfront arena, AI bots, and strict <strong>2× Headshot Damage</strong>.
</p>

---

## 🎮 Jak pobrać i zagrać (Windows) / How to Play

1. Wejdź w zakładkę **Releases** po prawej stronie repozytorium (albo pobierz paczkę `IronSightFPS_v1.0_Windows.zip`).
2. Rozpakuj cały folder ZIP (nie wyciągaj samego `.exe` bez folderu `IronSightFPS_Data` i plików `.dll`).
3. Uruchom **`IronSightFPS.exe`**.

---

## 🌐 Jak zagrać ze znajomym online (UDP Multiplayer)

### Host (Twórca pokoju)
1. W menu głównym wpisz swój nick i wybierz zakładkę **HOST UDP (ONLINE)**.
2. Zostaw port **`7777`** (lub wpisz własny), ustaw limit zabójstw oraz ewentualne boty i kliknij **START UDP HOST SERVER**.
3. Wciśnij **`ESC`** w grze, aby podejrzeć:
   - lokalne IP LAN (do gry w jednej sieci Wi-Fi/kablowej),
   - wykryty publiczny **`IP:Port` (STUN)**,
   - status automatycznego przekierowania portu **UPnP**.
4. Jeśli Twój router blokuje połączenia przychodzące i UPnP się nie powiedzie, masz 3 proste opcje:
   - przekieruj port **UDP `7777`** w routerze na swój adres LAN, **lub**
   - użyj wbudowanego pola **PUNCH NAT** w menu pauzy (`ESC`) wpisując publiczny `IP:Port` znajomego, **lub**
   - połączcie się przez **Radmin VPN / ZeroTier / Tailscale** i podaj adres z sieci VPN.

### Znajomy (Dołączający)
1. Otwórz grę i przejdź do zakładki **JOIN UDP (ONLINE)**.
2. Wpisz **IP hosta** i port **`7777`**.
3. Kliknij **CONNECT VIA UDP**.

> **Test na jednym komputerze:** Możesz uruchomić `IronSightFPS.exe` dwa razy — w pierwszym oknie postawić **HOST UDP**, a w drugim połączyć się z `127.0.0.1` na porcie `7777`.

---

## 🔫 Tryby gry, Arsenał (10 broni) i Mapa

- **Deathmatch:** zbierasz bronie ze spawnów na mapie oraz przez **5 sekund** możesz podnieść broń upuszczoną przez zabitego przeciwnika.
- **Gun Game:** po każdym zabójstwie automatycznie awansujesz na kolejną z **10 broni** (kto pierwszy przejdzie przez całą drabinkę, wygrywa!).
- **Zasięg i Headshot 2×:** każda broń ma własny zasięg i spadek obrażeń na dystansie (strzelby są zabójcze z bliska, karabiny trafiają z daleka z mniejszym dmg, a snajperka ma maksymalny zasięg i zawsze zabija strzałem w głowę na hita).

| # | Broń | Typ | Ciało | Headshot (2×) | Zasięg |
| :-: | :--- | :--- | :---: | :---: | :---: |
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

- **`W A S D`** – ruch
- **`Left Shift`** – sprint
- **`Spacja`** – skok
- **`C`** lub **`Left Ctrl`** – kucanie
- **`LPM`** – strzał
- **`PPM`** – celowanie przez przyrządy / lunetę snajperską
- **`R`** – przeładowanie
- **`1` / `2`** lub **kółko myszy** – zmiana broni (Główna / Pistolet)
- **`E`** (lub wejście na pad) – podniesienie / uzupełnienie amunicji
- **`TAB`** – tabela wyników (Kill Counter, K/D, Ping)
- **`ESC`** – pauza, ustawienia i panel sieciowy UDP

---

## 🛠️ Dla developerów (Unity 6)

- Wymagana wersja Unity: **`6000.6.7f1`** (Universal Render Pipeline).
- Otwórz projekt w Unity Hub: **Add → Add project from disk** i wskaż katalog główny repozytorium.
- Własną muzykę w tle możesz podmienić wrzucając plik do `Assets/Resources/Music/BackgroundMusic.mp3` lub edytując [`Assets/Scripts/Core/MusicManager.cs`](Assets/Scripts/Core/MusicManager.cs).
- Build Windows wyeksportujesz z menu edytora: **`IronSight → 3. Build Windows Standalone (.exe)`** ([`IronSightBuildTools.cs`](Assets/Editor/IronSightBuildTools.cs)).
