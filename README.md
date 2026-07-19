# cs2-hud-text-service

A shared HUD text for Counter-Strike 2 (CounterStrikeSharp) that lets multiple plugins safely display custom 2D text on the slot below the minimap, without crashing the server or overwriting each other.

Un text HUD pentru Counter-Strike 2 (CounterStrikeSharp) care permite mai multor plugin-uri sa afiseze in siguranta text 2D custom sub minimap, fara sa pice serverul si fara sa se suprascrie unele pe altele.

---

## 🇬🇧 Why this exists

By default, CS2 shows the current zone name ("Bombsite A", "Long A", etc.) below the minimap, using the `m_szLastPlaceName` field. This field is the only reliable way to show freely-positioned 2D text on a CS2 server without shipping custom Panorama HUD files.

Two problems appear as soon as more than one plugin wants to use it:

1. **Crash on long text** — writing more than 18 characters to this field crashes the server. No warning, no clear error.
2. **Plugins overwrite each other** — if two plugins write to the same slot, only the last one wins, with no coordination.

cs2-hud-text-service solves both: it becomes the single place through which everyone writes to the slot, with automatic truncation and a priority system.

## 🇷🇴 De ce exista

Implicit, CS2 afiseaza numele zonei curente ("Bombsite A", "Long A", etc.) sub minimap, prin campul `m_szLastPlaceName`. E singura metoda de incredere prin care poti afisa text 2D pozitionat liber pe un server CS2, fara sa livrezi fisiere Panorama HUD custom.

Apar doua probleme de indata ce mai mult de un plugin vrea sa-l foloseasca:

1. **Crash la text lung** — scrierea a mai mult de 18 caractere pe acest camp crapa serverul. Fara avertisment, fara eroare clara.
2. **Plugin-urile se suprascriu** — daca doua plugin-uri scriu pe acelasi slot, doar ultimul castiga, fara nicio coordonare.

cs2-hud-text-service rezolva ambele: devine singurul loc prin care toata lumea scrie pe slot, cu truncare automata si sistem de prioritati.

---

## 📦 Installation / Instalare

1. **EN:** Requires [CounterStrikeSharp](https://github.com/roflmuffin/CounterStrikeSharp) installed and working on your server.
   **RO:** Necesita [CounterStrikeSharp](https://github.com/roflmuffin/CounterStrikeSharp) instalat si functional pe server.
2. **EN:** Drop `cs2-hud-text-service.dll` (or compile `cs2-hud-text-service.cs` yourself) into `addons/counterstrikesharp/plugins/cs2-hud-text-service/`.
   **RO:** Pune `cs2-hud-text-service.dll` (sau compileaza singur `cs2-hud-text-service.cs`) in `addons/counterstrikesharp/plugins/cs2-hud-text-service/`.
3. **EN:** Restart the server, or run `css_plugins load cs2-hud-text-service`.
   **RO:** Repornește serverul, sau ruleaza `css_plugins load cs2-hud-text-service`.

---

## 🕸️ API Example / Exemplu de folosire

```csharp
using CounterStrikeSharp.API.Core;
using Cs2HudTextService;

namespace ExamplePlugin;

public class ExamplePlugin : BasePlugin
{
    public override string ModuleName => "Example Plugin";
    public override string ModuleVersion => "1.0.0";

    private IHudTextService? _hud;

    public override void Load(bool hotReload)
    {
        // EN: Get the service - stays null if cs2-hud-text-service isn't installed/loaded,
        //     nothing crashes if that's the case.
        // RO: Preia serviciul - ramane null daca cs2-hud-text-service nu e instalat/pornit,
        //     nimic nu crapa daca e cazul.
        _hud = HudTextApi.Capability.Get();
    }

    // EN: Show how many VIPs are currently online.
    // RO: Arata cati VIP-uri sunt online in momentul asta.
    public void UpdateVipCount(CCSPlayerController player, int vipsOnline)
    {
        _hud?.SetText(player, sourceId: "vip_count", text: $"VIPs: {vipsOnline}", priority: 5);
    }

    // EN: Temporary warning that outranks the VIP count for 3 seconds.
    // RO: Avertisment temporar care are prioritate peste contorul de VIP-uri timp de 3 secunde.
    public void ShowBossWarning(CCSPlayerController player)
    {
        _hud?.SetText(player, sourceId: "boss_warning", text: "BOSS!", priority: 10, duration: 3.0f);
    }

    // EN: Remove only your own text, without touching what other plugins show.
    // RO: Sterge doar textul tau, fara sa afecteze ce afiseaza alte plugin-uri.
    public void HideVipCount(CCSPlayerController player)
    {
        _hud?.ClearText(player, sourceId: "vip_count");
    }
}
```

### 🔁 API Example with rotation / Exemplu de folosire cu rotatie

**EN:** If `mode` is set to `1` in the server's config file (see Configuration below), entries tied at the same top priority rotate automatically — you don't need to do anything special in your own plugin, just use `SetText` like normal with the same priority on each one.
**RO:** Daca `mode` e setat pe `1` in fisierul de config al serverului (vezi Configurare mai jos), intrarile aflate la egalitate de prioritate se rotesc automat — nu trebuie sa faci nimic special in pluginul tau, doar folosesti `SetText` normal, cu aceeasi prioritate pe fiecare.

```csharp
using CounterStrikeSharp.API.Core;
using Cs2HudTextService;

namespace ExamplePlugin;

public class ExamplePlugin : BasePlugin
{
    public override string ModuleName => "Example Plugin";
    public override string ModuleVersion => "1.0.0";

    private IHudTextService? _hud;

    public override void Load(bool hotReload)
    {
        // EN: Same as before, nothing changes here.
        // RO: La fel ca inainte, nimic nu se schimba aici.
        _hud = HudTextApi.Capability.Get();
    }

    // EN: Two plugins (or two methods in the same one) can write at the same
    //     priority - if rotation is on, the server cycles between them on its own.
    // RO: Doua plugin-uri (sau doua metode din acelasi plugin) pot scrie la
    //     aceeasi prioritate - daca rotatia e activa, serverul alterneaza singur intre ele.
    public void UpdateVipCount(CCSPlayerController player, int vipsOnline)
    {
        _hud?.SetText(player, sourceId: "vip_count", text: $"VIPs: {vipsOnline}", priority: 5);
    }

    public void UpdateScore(CCSPlayerController player, int score)
    {
        _hud?.SetText(player, sourceId: "score", text: $"Score: {score}", priority: 5);
    }
}
```

---

## ⚙️ How it works internally / Cum functioneaza pe interior

- **EN:** Every request is stored per player, keyed by your `sourceId`. Every 0.25s, the plugin picks the highest-priority active entry per player and writes it — but only if it actually changed, to avoid wasting network traffic.
  **RO:** Fiecare cerere e stocata per jucator, dupa `sourceId`-ul tau. La fiecare 0.25s, plugin-ul alege intrarea activa cu prioritatea cea mai mare per jucator si o scrie — dar doar daca s-a schimbat cu adevarat, ca sa nu risipeasca trafic de retea.
- **EN:** Text is automatically prefixed with `#` internally (required so the game doesn't try to translate it as a localization key) and truncated to the field's real 18-character limit.
  **RO:** Textul primeste automat prefixul `#` intern (necesar ca jocul sa nu incerce sa-l traduca drept cheie de localizare) si e la limita reala de 18 caractere a campului.
- **EN:** Player data is cleared automatically on disconnect, so the plugin doesn't accumulate memory on long-running servers.
  **RO:** Datele jucatorului sunt sterse automat la deconectare, deci plugin-ul nu acumuleaza memorie pe servere care ruleaza mult timp.
- **EN:** When two or more entries are tied at the same highest priority, the most recently written one wins by default. If you turn on rotation mode, they cycle between each other instead.
  **RO:** Cand doua sau mai multe intrari sunt la egalitate de prioritate maxima, castiga cea scrisa cel mai recent, implicit. Daca activezi modul de rotatie, alterneaza intre ele in loc.

---

## ⚙️ Configuration / Configurare

**EN:** A config file is generated automatically the first time the plugin loads, at `configs/plugins/cs2-hud-text-service/cs2-hud-text-service.json`:

```json
{
  "mode": 0,
  "rotate_seconds": 5.0,
  "ConfigVersion": 1
}
```

- `mode` — `0` (default) = fixed text, only the highest-priority entry is shown. `1` = if multiple entries are tied at the highest priority, rotate between them.
- `rotate_seconds` — how long each entry stays visible when rotating. Default: `5`.

Edit the file, then run `css_plugins reload cs2-hud-text-service` (or restart the server) to apply changes — this is a config file, not a live console command, so it doesn't take effect instantly.

**RO:** Un fisier de config se genereaza automat la prima pornire a plugin-ului, la `configs/plugins/cs2-hud-text-service/cs2-hud-text-service.json`:

```json
{
  "mode": 0,
  "rotate_seconds": 5.0,
  "ConfigVersion": 1
}
```

- `mode` — `0` (implicit) = text fix, se afiseaza doar intrarea cu prioritatea cea mai mare. `1` = daca mai multe intrari sunt la egalitate de prioritate, alterneaza intre ele.
- `rotate_seconds` — cat timp ramane vizibila fiecare intrare cand roteste. Implicit: `5`.

Editezi fisierul, apoi rulezi `css_plugins reload cs2-hud-text-service` (sau repornesti serverul) ca sa se aplice — e fisier de config, nu comanda de consola live, deci nu se aplica instant.

---

## ⚠️ Known Limitations / Limitari cunoscute

**EN:**
- The field only supports **18 characters total, including the automatic `#` prefix** — so you effectively get 17 characters of your own text.
- If a player has their minimap/radar disabled, this text disappears too — it's the same HUD panel, so one going away takes the other with it.

**RO:**
- Campul suporta **18 caractere in total, inclusiv prefixul automat `#`** — deci ai efectiv 17 caractere disponibile pentru textul tau.
- Daca un jucator isi dezactiveaza minimap-ul/radarul, textul dispare si el — e acelasi panou HUD, deci unul disparut inseamna si celalalt disparut.

---

## 📝 Notes / Note

- **EN:** The exact property name used to write `m_szLastPlaceName` can differ slightly between CounterStrikeSharp versions — check against your installed version before compiling.
  **RO:** Numele exact al proprietatii folosite pentru a scrie `m_szLastPlaceName` poate diferi usor intre versiuni de CounterStrikeSharp — verifica fata de versiunea instalata inainte de compilare.

## License / Licenta

MIT — free to use, modify, and redistribute.
MIT — liber de folosit, modificat si redistribuit.

Author / Autor: **Oregon**
