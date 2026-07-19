using System.Text.Json.Serialization;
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

// gets written to configs/plugins/cs2-hud-text-service/cs2-hud-text-service.json
// automatically on first load - edit the file + `css_plugins reload` to change it
public class Cs2HudTextServiceConfig : BasePluginConfig
{
    // 0 = fixed text, only the highest prio entry gets shown
    // 1 = rotate between the entries that are tied at the highest prio
    [JsonPropertyName("mode")]
    public int Mode { get; set; } = 0;

    // how long each entry stays on screen when rotating
    [JsonPropertyName("rotate_seconds")]
    public float RotateSeconds { get; set; } = 5.0f;
}

public class Cs2HudTextServicePlugin : BasePlugin, IHudTextService, IPluginConfig<Cs2HudTextServiceConfig>
{
    public override string ModuleName => "cs2-hud-text-service";
    public override string ModuleVersion => "1.1.1";
    public override string ModuleAuthor => "Oregon";

    public Cs2HudTextServiceConfig Config { get; set; } = new();

// keep it under 18 chars, m_szLastPlaceName doesn't like more than that.
// more than 18 chars = server crash, tested it myself
    private const int MAX_LEN = 18;

    private class HudEntry
    {
        public string text = "";
        public int prio;
        public float? expireAt;
        public long seq; // used as tie breaker, higher = written more recently
    }

    private readonly Dictionary<ulong, Dictionary<string, HudEntry>> active = new();
    private readonly Dictionary<ulong, string> lastWritten = new();
    private readonly Dictionary<ulong, float> rotationStartedAt = new();
    private readonly Dictionary<ulong, int> rotationIndex = new();
    private readonly object _lock = new();
    private long seqCounter = 0;

    public override void Load(bool hotReload)
    {
        Capabilities.RegisterPluginCapability(HudTextApi.Capability, () => this);
        AddTimer(0.25f, RefreshLoop, TimerFlags.REPEAT);
        RegisterEventHandler<EventPlayerDisconnect>(OnPlayerDisconnect);
    }

    public void OnConfigParsed(Cs2HudTextServiceConfig config)
    {
        Config = config;
    }

    public void SetText(CCSPlayerController player, string sourceId, string text, int priority = 0, float? duration = null)
    {
        if (player == null || !player.IsValid || player.PlayerPawn?.IsValid != true)
            return;

        lock (_lock)
        {
            if (!active.TryGetValue(player.SteamID, out var slots))
            {
                slots = new Dictionary<string, HudEntry>();
                active[player.SteamID] = slots;
            }

            slots[sourceId] = new HudEntry
            {
                text = Sanitize(text),
                prio = priority,
                expireAt = duration.HasValue ? Server.CurrentTime + duration.Value : null,
                seq = ++seqCounter
            };
        }

        Server.NextFrame(() => Refresh(player));
    }

    public void ClearText(CCSPlayerController player, string sourceId)
    {
        if (player == null || !player.IsValid) return;

        bool removed;
        lock (_lock)
        {
            removed = active.TryGetValue(player.SteamID, out var slots) && slots.Remove(sourceId);
        }

        if (removed)
            Server.NextFrame(() => Refresh(player));
    }

    public void ClearAll(CCSPlayerController player)
    {
        if (player == null || !player.IsValid) return;

        bool removed;
        lock (_lock)
        {
            removed = active.Remove(player.SteamID);
        }

        if (removed)
            Server.NextFrame(() => Refresh(player));
    }

    public HookResult OnPlayerDisconnect(EventPlayerDisconnect @event, GameEventInfo info)
    {
        var sid = @event.Userid?.SteamID;
        if (sid.HasValue)
        {
            lock (_lock)
            {
                active.Remove(sid.Value);
                lastWritten.Remove(sid.Value);
                rotationStartedAt.Remove(sid.Value);
                rotationIndex.Remove(sid.Value);
            }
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

            List<string>? toRemove = null;

            lock (_lock)
            {
                if (!active.TryGetValue(player.SteamID, out var slots) || slots.Count == 0)
                    continue;

                foreach (var kv in slots)
                {
                    if (kv.Value.expireAt.HasValue && kv.Value.expireAt.Value <= now)
                    {
                        toRemove ??= new List<string>();
                        toRemove.Add(kv.Key);
                    }
                }

                if (toRemove != null)
                {
                    foreach (var key in toRemove)
                        slots.Remove(key);
                }
            }

            // refresh every tick if rotation is on, otherwise only when something actually expired
            if (toRemove != null || Config.Mode == 1)
                Refresh(player);
        }
    }

    private void Refresh(CCSPlayerController player)
    {
        if (player == null || !player.IsValid) return;

        var pawn = player.PlayerPawn.Value;
        if (pawn == null || !pawn.IsValid) return;

        string finalText = "";

        lock (_lock)
        {
            if (active.TryGetValue(player.SteamID, out var slots) && slots.Count > 0)
            {
                // find the highest prio first
                int topPrio = int.MinValue;
                foreach (var e in slots.Values)
                {
                    if (e.prio > topPrio)
                        topPrio = e.prio;
                }

                // grab everyone tied at that prio, ordered by seq so it's deterministic
                var contenders = new List<HudEntry>();
                foreach (var e in slots.Values)
                {
                    if (e.prio == topPrio)
                        contenders.Add(e);
                }
                contenders.Sort((a, b) => a.seq.CompareTo(b.seq));

                if (contenders.Count == 1 || Config.Mode == 0)
                {
                    // fixed mode, or only one contender anyway -> last one written wins
                    finalText = contenders[^1].text;
                }
                else
                {
                    // rotating mode with more than one entry tied at top prio
                    if (!rotationStartedAt.TryGetValue(player.SteamID, out var startedAt))
                    {
                        startedAt = Server.CurrentTime;
                        rotationStartedAt[player.SteamID] = startedAt;
                        rotationIndex[player.SteamID] = 0;
                    }

                    var elapsed = Server.CurrentTime - startedAt;
                    var seconds = Config.RotateSeconds <= 0 ? 5.0f : Config.RotateSeconds;
                    var index = (int)(elapsed / seconds) % contenders.Count;
                    rotationIndex[player.SteamID] = index;

                    finalText = contenders[index].text;
                }
            }
            else
            {
                rotationStartedAt.Remove(player.SteamID);
                rotationIndex.Remove(player.SteamID);
            }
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
