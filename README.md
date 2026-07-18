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
using cs2-hud-text-service;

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

---

## ⚙️ How it works internally / Cum functioneaza pe interior

- **EN:** Every request is stored per player, keyed by your `sourceId`. Every 0.25s, the plugin picks the highest-priority active entry per player and writes it — but only if it actually changed, to avoid wasting network traffic.
  **RO:** Fiecare cerere e stocata per jucator, dupa `sourceId`-ul tau. La fiecare 0.25s, plugin-ul alege intrarea activa cu prioritatea cea mai mare per jucator si o scrie — dar doar daca s-a schimbat cu adevarat, ca sa nu risipeasca trafic de retea.
- **EN:** Text is automatically prefixed with `#` internally (required so the game doesn't try to translate it as a localization key) and truncated to the field's real 18-character limit.
  **RO:** Textul primeste automat prefixul `#` intern (necesar ca jocul sa nu incerce sa-l traduca drept cheie de localizare) si e la limita reala de 18 caractere a campului.
- **EN:** Player data is cleared automatically on disconnect, so the plugin doesn't accumulate memory on long-running servers.
  **RO:** Datele jucatorului sunt sterse automat la deconectare, deci plugin-ul nu acumuleaza memorie pe servere care ruleaza mult timp.

---

## 📝 Notes / Note

- **EN:** The exact property name used to write `m_szLastPlaceName` can differ slightly between CounterStrikeSharp versions — check against your installed version before compiling.
  **RO:** Numele exact al proprietatii folosite pentru a scrie `m_szLastPlaceName` poate diferi usor intre versiuni de CounterStrikeSharp — verifica fata de versiunea instalata inainte de compilare.

## License / Licenta

MIT — free to use, modify, and redistribute.
MIT — liber de folosit, modificat si redistribuit.

Author / Autor: **Oregon**
