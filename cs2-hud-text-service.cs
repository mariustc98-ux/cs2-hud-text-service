using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Core.Capabilities;
using CounterStrikeSharp.API.Modules.Timers;

namespace Cs2HudTextService;

public interface IHudTextService
{
    void SetText(CCSPlayerController player, string sourceId, string text, int priority = 0, float? duration = null);
    void ClearText(CCSPlayerController player, string sourceId);
    void ClearAll(CCSPlayerController player);
}

public static class HudTextApi
{
    public static readonly PluginCapability<IHudTextService> Capability = new("cs2-hud-text-service:text_service");
}

public class Cs2HudTextServicePlugin : BasePlugin, IHudTextService
{
    public override string ModuleName => "cs2-hud-text-service";
    public override string ModuleVersion => "1.0.0";
    public override string ModuleAuthor => "Oregon";

// keep it under 18 chars, m_szLastPlaceName doesn't like more than that.
// more than 18 chars = server crash, tested it myself
    private const int MAX_LEN = 18;

    private class HudEntry
    {
        public string text = "";
        public int prio;
        public float? expireAt;
    }

    private readonly Dictionary<ulong, Dictionary<string, HudEntry>> active = new();
    private readonly Dictionary<ulong, string> lastWritten = new();

    public override void Load(bool hotReload)
    {
        Capabilities.RegisterPluginCapability(HudTextApi.Capability, () => this);
        AddTimer(0.25f, RefreshLoop, TimerFlags.REPEAT);
        RegisterEventHandler<EventPlayerDisconnect>(OnPlayerDisconnect);
    }

    public void SetText(CCSPlayerController player, string sourceId, string text, int priority = 0, float? duration = null)
    {
        if (player == null || !player.IsValid || player.PlayerPawn?.IsValid != true)
            return;

        if (!active.TryGetValue(player.SteamID, out var slots))
        {
            slots = new Dictionary<string, HudEntry>();
            active[player.SteamID] = slots;
        }

        slots[sourceId] = new HudEntry
        {
            text = Sanitize(text),
            prio = priority,
            expireAt = duration.HasValue ? Server.CurrentTime + duration.Value : null
        };

        Refresh(player);
    }

    public void ClearText(CCSPlayerController player, string sourceId)
    {
        if (player?.SteamID == null) return;

        if (active.TryGetValue(player.SteamID, out var slots) && slots.Remove(sourceId))
            Refresh(player);
    }

    public void ClearAll(CCSPlayerController player)
    {
        if (player?.SteamID == null) return;

        if (active.Remove(player.SteamID))
            Refresh(player);
    }

    public HookResult OnPlayerDisconnect(EventPlayerDisconnect @event, GameEventInfo info)
    {
        var sid = @event.Userid?.SteamID;
        if (sid.HasValue)
        {
            active.Remove(sid.Value);
            lastWritten.Remove(sid.Value);
        }

        return HookResult.Continue;
    }

    private void RefreshLoop()
    {
        var now = Server.CurrentTime;

        foreach (var player in Utilities.GetPlayers())
        {
            if (player == null || !player.IsValid || player.PlayerPawn?.IsValid != true)
                continue;

            if (!active.TryGetValue(player.SteamID, out var slots) || slots.Count == 0)
                continue;

            List<string>? toRemove = null;
            foreach (var kv in slots)
            {
                if (kv.Value.expireAt.HasValue && kv.Value.expireAt.Value <= now)
                {
                    toRemove ??= new List<string>();
                    toRemove.Add(kv.Key);
                }
            }

            if (toRemove == null) continue;

            foreach (var key in toRemove)
                slots.Remove(key);

            Refresh(player);
        }
    }

    private void Refresh(CCSPlayerController player)
    {
        if (player == null || !player.IsValid) return;

        var pawn = player.PlayerPawn.Value;
        if (pawn == null || !pawn.IsValid) return;

        string finalText = "";
        if (active.TryGetValue(player.SteamID, out var slots) && slots.Count > 0)
        {
            HudEntry? winner = null;
            foreach (var e in slots.Values)
            {
                if (winner == null || e.prio > winner.prio)
                    winner = e;
            }
            finalText = winner!.text;
        }
        if (lastWritten.TryGetValue(player.SteamID, out var prev) && prev == finalText)
            return;

        pawn.LastPlaceName = finalText;
        Utilities.SetStateChanged(pawn, "CBasePlayerPawn", "m_szLastPlaceName");
        lastWritten[player.SteamID] = finalText;
    }

    private static string Sanitize(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";

        // need the "#" at the start or the game tries to translate the text
        // instead of just showing it
        var withHash = "#" + text;
        if (withHash.Length > MAX_LEN)
            withHash = withHash.Substring(0, MAX_LEN);

        return withHash;
    }
}
