<p align="center">
  <img src="Docs/icon.png" alt="IronSight FPS Icon" width="128" />
</p>

<h1 align="center">IronSight FPS</h1>

<p align="center">
  Tactical First-Person Shooter built in <strong>Unity 6 (URP)</strong> with custom <strong>UDP Online &amp; LAN Multiplayer</strong>, 5 distinct 3D weapon models, riverfront arena, AI bots, and strict <strong>2× Headshot Damage</strong>.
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

## 🔫 Arsenał i mapa (Headshot = 2× obrażenia!)

Wszystkie bronie pojawiają się na dedykowanych padach w różnych częściach powiększonej mapy (rzeka, 3 mosty, wieża snajperska, magazyn CQB, drzewa i krzewy):

| Broń | Typ | Obrażenia (Ciało) | Headshot (2×) | Lokalizacja na mapie |
| :--- | :--- | :---: | :---: | :--- |
| **Sidearm P9** | Pistolet (startowy) | 20 | **40** | Start + mosty boczne |
| **Kestrel SMG** | PM (celownik Holo) | 14 | **28** | Zachodni pomost & Wschodni Yard |
| **VX-47 Carbine** | Karabin (Red-Dot) | 22 | **44** | Główny Most & Północny Dziedziniec |
| **Breacher-12** | Strzelba (8 śrucin, Ghost-Ring) | 13 × 8 | **26 × 8** | Południowy Magazyn CQB |
| **Longshot Mk.II** | Snajperka (Luneta) | 65 | **130** *(1-hit)* | Północna Wieża Snajperska |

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
