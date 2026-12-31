using System.Collections.Concurrent;
using System.Numerics;
using Meitou.Data.Characters;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Population;
using Meitou.Simulation.Saving;

namespace SaiyanMeitou;

sealed class SaiyanSystem(IReadOnlyDictionary<string, SaiyanRace> races, IReadOnlyList<StatusEffect> forms, StatusEffect tired, StatusEffect pride, BossSystem bosses, PopulationData data,
    ModSounds sounds, Action<string> log) : IWorldReady, ICharacterDeathObserver, ICombatHitObserver, ICharacterLoadedObserver, IRecruitObserver
{
    // for testing, test.sh turns it on: every form open and permanent, no waiting for exhaustion or Zenkai
    public static readonly bool Debug = Environment.GetEnvironmentVariable("SAIYAN_DEBUG") == "1";

    volatile (CharacterId Id, int Form)[] _active = [];
    public IReadOnlyList<(CharacterId Id, int Form)> Active => _active;
    public int FormOf(CharacterId id) => _active.FirstOrDefault(a => a.Id == id).Form;

    const string Mastery = "saiyan transformations";
    const string Kills = "saiyan kills", Knockouts = "saiyan knockouts"; // read them with KillsOf
    const int KnockoutsPerKill = 3;
    const string Coma = "saiyan coma", ZenkaiAt = "saiyan zenkai"; // 1 from the coma to the reward, game hour of the last reward

    // the level that opens each form (the first one opens by kills, those of a boss by beating it) and from which it lasts longer,
    // and what it needs to become permanent
    static readonly (string Name, int Level, string TimeKey, int Seconds, int Kills)[] Goals =
    [
        ("Super Saiyan", 0, "saiyan seconds 1", 2 * 3600, 120),
        ("Super Saiyan 2", 5, "saiyan seconds 2", 4 * 3600, 300),
        ("Super Saiyan 3", 15, "saiyan seconds 3", 6 * 3600, 600),
        ("Super Saiyan God", 20, "saiyan seconds 4", 8 * 3600, 1000),
        ("Super Saiyan Blue", 25, "saiyan seconds 5", 10 * 3600, 1500),
    ];

    SaiyanRace? RaceOf(CharacterCold? who) =>
        who is { IsPlayer: true, Race: { } race } ? races.GetValueOrDefault(race.StringId) : null;

    public bool IsSaiyan(World world, CharacterId id) => Saiyan(world, id) is not null;

    (CharacterCold Who, SaiyanRace Race)? Saiyan(World world, CharacterId id) =>
        world.Characters.TryResolveNext(id, out int slot) && world.Characters.Cold(slot) is { } who && RaceOf(who) is { } race ? (who, race) : null;

    static int Get(World world, CharacterId id, string key) =>
        world.SaveFields.Int(id, CharacterSaveRecord.Stats, key) ?? 0;

    static void Set(World world, CharacterId id, string key, int value) =>
        world.SaveFields.SetInt(id, CharacterSaveRecord.Stats, key, value);

    // nobody speaks while dead or knocked out
    public static void Say(World world, CharacterId id, string text, float seconds = 0)
    {
        if (world.Characters.TryResolveNext(id, out int slot) && world.Characters.Cold(slot) is { Medical.Incapacitated: false })
            world.SystemOf<DialogueSystem>()?.Say(world, id, text, seconds);
    }

    public void Ready(World world, bool fromSave)
    {
        var active = new List<(CharacterId, int form)>();

        for (int i = 0; i < world.Characters.HighWater; i++)
        {
            if (world.Characters.Cold(i) is not { } who) continue;

            if (RaceOf(who) is not null)
                log($"Saiyan: {who.Race!.StringId}, {who.Name}");

            if (who.Stats is { } stats && FormOn(stats) is > 0 and var form)
                active.Add((world.Characters.IdOf(i), form));

            CharacterId id = world.Characters.IdOf(i);
            foreach (string key in (string[])[Mastery, Kills, Knockouts, Coma, ZenkaiAt, .. Goals.Select(g => g.TimeKey)])
                if (world.SaveFields.Int(id, CharacterSaveRecord.Stats, key) is { } value)
                    Set(world, id, key, value);
        }

        _active = [.. active];
    }

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands.OfType<TransformCommand>())
        {
            if (!world.Characters.TryResolveNext(command.Who, out int slot)) continue;
            if (world.Characters.Cold(slot) is not { Medical.Dead: false, Stats: { } stats } who) continue;
            if (RaceOf(who) is not { } race) continue;

            int form = FormOn(stats), next = form + command.Step;
            // ran out at the end of the last tick: SlowWorld has yet to exhaust them
            if (form == 0 && _active.Any(a => a.Id == command.Who)) continue;
            if (next < 0 || next > Goals.Length) continue;
            if (command.Step > 0 && !MayRise(world, command.Who, race, next)) continue;
            ChangeForm(world, command.Who, form, next);
            if (next == 0) RestoreHair(command.Who, who);
            sounds.Play(world, command.Step > 0 ? "power-up.wav" : "power-down.wav", command.Who);
        }
    }


    // an NPC that comes back near the player keeps its form. Here its id does not resolve yet: SlowWorld does the rest
    public void Loaded(World world, in CharacterLoaded notice) => _loaded.Add(notice.Character);

    readonly List<CharacterId> _loaded = [];

    void KeepForm(World world, CharacterId id)
    {
        if (_active.All(a => a.Id != id) && world.Characters.TryResolveNext(id, out int slot)
            && world.Characters.Cold(slot) is { Stats: { } stats } && FormOn(stats) is > 0 and var form)
            _active = [.. _active, (id, form)];
    }

    // an enemy that was just wounded, or Vegeta or a boss in a fight: it goes to the form its health asks for
    void RiseNpc(World world, CharacterId id)
    {
        if (!world.Characters.TryResolveNext(id, out int slot)) return;
        if (world.Characters.Cold(slot) is not { IsPlayer: false, Stats: { } stats, Medical: { Dead: false, Incapacitated: false } medical } who) return;

        int form = FormOn(stats), next = SaiyanNpcs.FormAt(who.RecordId, medical.Parts.Where(p => p.IsVital).Min(p => p.Fraction));
        if (next <= form || tired.On(world, id) is not null) return;
        // ran out in this tick: the loop below has yet to exhaust it
        if (form == 0 && _active.Any(a => a.Id == id)) return;

        ChangeForm(world, id, form, next);
        sounds.Play(world, "power-up.wav", id);
    }

    // a rival is harder to hurt than anyone, and does not wait for the first wound to transform
    void RouseVegeta(World world)
    {
        for (int i = 0; i < world.Characters.HighWater; i++)
        {
            if (world.Characters.Cold(i) is not { IsPlayer: false, Medical.Dead: false } who || who.RecordId != SaiyanNpcs.Vegeta) continue;

            CharacterId id = world.Characters.IdOf(i);
            if (pride.On(world, id) is null) pride.Apply(world, id, double.PositiveInfinity);
            if (who.InCombat) RiseNpc(world, id);
        }
    }

    public void SlowWorld(World world)
    {
        foreach (var id in _loaded) KeepForm(world, id);
        _loaded.Clear();

        foreach (var id in _wounds.Select(w => w.Victim).Concat(bosses.Fighting).Distinct()) RiseNpc(world, id);

        if (world.Tick % 10 == 0) RouseVegeta(world);

        foreach (var (id, vegeta) in _recruits)
        {
            if (vegeta) Set(world, id, Kills, Math.Max(VegetaKills, Get(world, id, Kills)));
            pride.Remove(world, id);
            // Goku Black, recruited with another mod: his form is not one of the player's
            if (forms[^1].On(world, id) is null) continue;
            forms[^1].Remove(world, id);
            _active = [.. _active.Where(a => a.Id != id)];
            if (world.Characters.TryResolveNext(id, out int slot) && world.Characters.Cold(slot) is { } who) RestoreHair(id, who);
        }
        _recruits.Clear();

        // remember on each victim the last Saiyan who wounded it: the tag is saved with the game and goes away with the victim
        foreach (var (by, victim, knockout) in _wounds)
        {
            if (Saiyan(world, by) is not { } saiyan || !world.Characters.TryResolveNext(victim, out int slot)) continue;

            ulong id = world.LastingIds.GetOrGive(by).Value;
            int hour = (int)world.GameHours;
            var (_, _, downedBy, downedAt) = MarkOn(world, victim);
            // the same victim counts as knocked out once in a while, or beating one prisoner would be enough
            if (knockout && (downedBy == 0 || hour - downedAt > MarkHours) && world.Characters.Cold(slot)?.Faction != saiyan.Who.Faction)
            {
                (downedBy, downedAt) = (id, hour);
                AddKill(world, by, saiyan.Race, Knockouts);
            }

            string tag = $"{id} {hour} {downedBy} {downedAt}";
            if (world.CharacterTags.Get(victim, TagKey) != tag) world.CharacterTags.Set(victim, TagKey, tag);
        }
        _wounds.Clear();

        foreach (var (id, victim) in _killers)
        {
            if (Saiyan(world, id) is not { } saiyan) continue;

            // killed after knocking it out: only the kill counts
            var mark = MarkOn(world, victim);
            bool downed = mark.DownedBy == saiyan.Who.LastingId.Value && mark.DownedBy != 0 && (int)world.GameHours - mark.DownedAt <= MarkHours;
            AddKill(world, id, saiyan.Race, Kills, downed);
        }
        _killers.Clear();

        if (world.Tick % 30 == 0)
        {
            ShowStats(world);
            CheckZenkai(world);
        }

        if (_active.Length == 0) return;
        var still = new List<(CharacterId, int form)>();
        foreach (var tuple in _active)
        {
            // left the world: forget it
            if (!world.Characters.TryResolveNext(tuple.Id, out int slot) || world.Characters.Cold(slot) is not { } who)
            {
                _golden.Remove(tuple.Id);
                ShowBrows(tuple.Id);
                continue;
            }

            // dead: drop the effect, no exhaustion
            if (who.Medical is { Dead: true })
            {
                forms[tuple.Form - 1].Remove(world, tuple.Id);
                RestoreHair(tuple.Id, who);
                continue;
            }

            // still transformed: stays in the list
            if (forms[tuple.Form - 1].On(world, tuple.Id) is not null)
            {
                still.Add(tuple);
                GoldenHair(tuple.Id, who, tuple.Form);
                if (world.Tick % 30 == 0 && RaceOf(who) is not null)
                {
                    string key = Goals[tuple.Form - 1].TimeKey;
                    Set(world, tuple.Id, key, Get(world, tuple.Id, key) + 1);
                }
                continue;
            }

            // alive, but the form has run out
            tired.Apply(world, tuple.Id, 180 / World.SecondsPerGameHour);
            if (RaceOf(who) is not null)
            {
                AddPoint(world, tuple.Id, Mastery);
                SayProgress(world, tuple.Id, tuple.Form);
            }
            sounds.Play(world, "power-down.wav", tuple.Id);
            RestoreHair(tuple.Id, who);
        }


        if (still.Count != _active.Length) _active = [.. still];
    }

    void CheckZenkai(World world)
    {
        for (int i = 0; i < world.Characters.HighWater; i++)
        {
            if (world.Characters.Cold(i) is not { Medical: { Dead: false } medical, Stats: { } stats } who || RaceOf(who) is not { } race) continue;

            CharacterId id = world.Characters.IdOf(i);
            bool wasInComa = Get(world, id, Coma) == 1;
            if (medical.Coma)
            {
                if (!wasInComa) Set(world, id, Coma, 1);
                continue;
            }
            if (!wasInComa || medical.Unconscious) continue;

            // back on their feet
            Set(world, id, Coma, 0);
            int hour = (int)world.GameHours;
            if (world.SaveFields.Int(id, CharacterSaveRecord.Stats, ZenkaiAt) is { } last && hour - last < 24 && !Debug) continue;
            Set(world, id, ZenkaiAt, (int)Math.Ceiling(world.GameHours)); // rounded up, so the wait is never under 24 hours

            foreach (var (stat, row) in SaiyanStats.Zenkai)
            {
                float before = stats.Stored(stat);
                stats.Gain(stat, race.ZenkaiXp);
                row.Set(stats, row.Level(stats) + stats.Stored(stat) - before);
            }
            Say(world, id, "I came back stronger!");
        }
    }

    bool MayRise(World world, CharacterId id, SaiyanRace race, int next)
    {
        if (Debug) return true;
        if (tired.On(world, id) is not null) return false;

        int kills = KillsOf(world, id), level = LevelOf(world, id);
        string? refusal = BossSystem.Holding(next) is { } boss ? bosses.Opened(next) ? null : boss.Hint :
            next == 1 && kills < race.KillsToUnlock ? $"Not strong enough yet: {kills} of {race.KillsToUnlock} kills." :
            level < Goals[next - 1].Level ? $"I can't go further yet: level {level} of {Goals[next - 1].Level}." : null;
        if (refusal is null) return true;

        Say(world, id, refusal);
        return false;
    }

    const int VegetaKills = 50; // what he brings when he joins: level 5, which opens Super Saiyan 2

    readonly List<(CharacterId Id, bool Vegeta)> _recruits = [];

    // observers may not change the world either
    public void RecruitChanged(World world, in RecruitChange change)
    {
        if (change.Joined && world.Characters.TryResolveNext(change.Character, out int slot))
            _recruits.Add((change.Character, world.Characters.Cold(slot)?.RecordId == SaiyanNpcs.Vegeta));
    }

    public int Standing(World world, CharacterId who, CharacterId vegeta) =>
        Saiyan(world, who) is not { } saiyan ? SaiyanNpcs.Stranger :
        !SaiyanNpcSystem.WasBeaten(world, vegeta) ? SaiyanNpcs.Challenger :
        Debug || KillsOf(world, who) >= saiyan.Race.KillsToUnlock ? SaiyanNpcs.SuperWinner : SaiyanNpcs.Winner;

    int FormOn(CharacterStats stats)
    {
        for (int form = forms.Count; form > 0; form--)
            if (forms[form - 1].On(stats) is not null) return form;
        return 0;
    }

    static int KillsOf(World world, CharacterId id) =>
        Get(world, id, Kills) + Get(world, id, Knockouts) / KnockoutsPerKill;

    public static int LevelOf(World world, CharacterId id) =>
        (KillsOf(world, id) + Get(world, id, Mastery)) / 10;

    void AddKill(World world, CharacterId id, SaiyanRace race, string key, bool wasDowned = false)
    {
        int before = KillsOf(world, id);
        AddPoint(world, id, key, wasDowned);
        if (before < race.KillsToUnlock && KillsOf(world, id) >= race.KillsToUnlock)
            Say(world, id, "This power... I can feel it!");
    }

    // wasDowned: the victim had counted as a knock-out, which this kill replaces
    static void AddPoint(World world, CharacterId id, string key, bool wasDowned = false)
    {
        int before = LevelOf(world, id);
        if (wasDowned) Set(world, id, Knockouts, Math.Max(0, Get(world, id, Knockouts) - 1));
        Set(world, id, key, Get(world, id, key) + 1);
        int level = LevelOf(world, id);
        if (level > before)
            Say(world, id, $"I'm getting used to this power. Level {level}!");
    }

    // a permanent form makes the ones below it permanent too
    static bool Mastered(World world, CharacterId id, int form) =>
        Debug || Goals.Skip(form - 1).Any(g => Get(world, id, g.TimeKey) >= g.Seconds && KillsOf(world, id) >= g.Kills);

    static double SecondsOf(World world, CharacterId id, int form)
    {
        return Math.Min(600, 90 + 60 * Math.Max(0, LevelOf(world, id) - Goals[form - 1].Level));
    }

    static void SayProgress(World world, CharacterId id, int form)
    {
        var goal = Goals[form - 1];
        string text = Mastered(world, id, form)
            ? $"{goal.Name}: from base, I can hold it for as long as I want."
            : $"Level {LevelOf(world, id)}. {goal.Name}: {Get(world, id, goal.TimeKey) / 60} of {goal.Seconds / 60} minutes, "
              + $"{KillsOf(world, id)} of {goal.Kills} kills.";
        Say(world, id, text);
    }

    void ChangeForm(World world, CharacterId id, int form, int next)
    {
        bool player = Saiyan(world, id) is not null; // an enemy's forms always start full, and never become permanent
        double left = 1; // share of its time the old form still had
        bool timed = false; // the old form was running out
        if (form > 0)
        {
            var old = forms[form - 1].On(world, id)!.Value;
            timed = !old.Forever;
            if (timed && player) left = Math.Min(1, old.TicksLeft * world.TickSeconds / SecondsOf(world, id, form));
            if (next < form) left /= 2; // stepping down costs half of the time left
            forms[form - 1].Remove(world, id);
        }

        _active = [.. _active.Where(a => a.Id != id)];
        if (next > 0)
        {
            // a timed form stays timed until base, or going down and up again would refill the form above
            bool forever = player ? !timed && Mastered(world, id, next) : BossSystem.Is(world, id);
            double seconds = forever ? double.PositiveInfinity : SecondsOf(world, id, next) * left;
            forms[next - 1].Apply(world, id, seconds / World.SecondsPerGameHour);
            _active = [.. _active, (id, next)];
        }
        if (next == 0) tired.Apply(world, id, 180 / World.SecondsPerGameHour);
        if (next < form) SayProgress(world, id, form);
    }

    static readonly string[] Sliders = ["Hair Colour", "Hair Saturation", "Hair Brightness"];

    public const string HairStyle = "hair style";

    // the golden look made for each character: Meitou makes a new one by itself, for example when clothes change
    readonly Dictionary<CharacterId, (CharacterAppearance? Look, int Form)> _golden = [];

    // what brows.glsl gets for each character that has been a Super Saiyan 3: the interface thread reads it
    public ConcurrentDictionary<CharacterId, Vector4> Faces { get; } = [];

    // The look is not saved, the sliders and the hairstyle are: they are changed only while the look is rebuilt, so no save ever holds the change.
    void GoldenHair(CharacterId id, CharacterCold who, int form)
    {
        if (_golden.TryGetValue(id, out var last) && ReferenceEquals(last.Look, who.Appearance) && last.Form == form) return;

        if (who.Appearance?.Loadout?.Appearance.Record is { } body)
        {
            var before = Sliders.Select(g => body.Floats.TryGetValue(g, out float v) ? v : (float?)null).ToArray();
            string? style = body.Strings.TryGetValue(HairStyle, out string? s) ? s : null;
            try
            {
                var (hue, saturation, brightness) = SaiyanHair.Colour(form);
                (body.Floats[Sliders[0]], body.Floats[Sliders[1]], body.Floats[Sliders[2]]) = (hue, saturation, brightness);
                if (SaiyanHair.For(style, form) is { } changed) body.Strings[HairStyle] = changed;
                CharacterRefresh.Refresh(data, who, CharacterRefreshKind.Look);
            }
            finally
            {
                for (int i = 0; i < Sliders.Length; i++)
                    if (before[i] is { } v) body.Floats[Sliders[i]] = v;
                    else body.Floats.Remove(Sliders[i]);
                if (style is not null) body.Strings[HairStyle] = style;
                else body.Strings.Remove(HairStyle);
            }
        }
        _golden[id] = (who.Appearance, form);

        if (form == 3) Faces[id] = SaiyanFace.WithoutBrows(who.Appearance);
        else ShowBrows(id);
    }

    void ShowBrows(CharacterId id)
    {
        if (Faces.ContainsKey(id)) Faces[id] = default;
    }

    void RestoreHair(CharacterId id, CharacterCold who)
    {
        ShowBrows(id);
        if (_golden.Remove(id)) CharacterRefresh.Refresh(data, who, CharacterRefreshKind.Look);
    }

    void ShowStats(World world)
    {
        for (int i = 0; i < world.Characters.HighWater; i++)
        {
            if (world.Characters.Cold(i) is not { Stats: { } stats } who || RaceOf(who) is not { } race) continue;

            CharacterId id = world.Characters.IdOf(i);
            int kills = KillsOf(world, id), level = LevelOf(world, id);
            SaiyanStats.Kills.Set(stats, kills + Get(world, id, Knockouts) % KnockoutsPerKill / (float)KnockoutsPerKill);
            SaiyanStats.Level.Set(stats, (kills + Get(world, id, Mastery)) / 10f);
            SaiyanStats.Forms[0].Set(stats, Mastered(world, id, 1) ? 2 : kills < race.KillsToUnlock ? (float)kills / race.KillsToUnlock : 1 + TowardPermanent(world, id, 1));
            for (int form = 2; form <= Goals.Length; form++)
            {
                if (BossSystem.Holding(form) is not null)
                {
                    SaiyanStats.Forms[form - 1].Set(stats, Mastered(world, id, form) ? 2 : bosses.Opened(form) ? 1 + TowardPermanent(world, id, form) : 0);
                    continue;
                }
                int needed = Goals[form - 1].Level;
                SaiyanStats.Forms[form - 1].Set(stats, Mastered(world, id, form) ? 2 : level < needed ? (float)level / needed : 1 + TowardPermanent(world, id, form));
            }
        }
    }

    // 0 to 1: the requirement that is further behind decides
    static float TowardPermanent(World world, CharacterId id, int form)
    {
        var goal = Goals[form - 1];
        float time = (float)Get(world, id, goal.TimeKey) / goal.Seconds, kills = (float)KillsOf(world, id) / goal.Kills;
        return Math.Min(1, Math.Min(time, kills));
    }

    const string TagKey = "saiyan.meitou"; // the mod's id
    const int MarkHours = 24; // a death later than this is no longer the Saiyan's, and a knock-out counts again

    // during HitResolved and Died the world may not change: both only write down, SlowWorld does the rest
    readonly List<(CharacterId By, CharacterId Victim, bool Knockout)> _wounds = [];
    readonly List<(CharacterId By, CharacterId Victim)> _killers = [];

    public void HitResolved(World world, in CombatHit hit)
    {
        if (!hit.VictimWasAlive || hit.Damage.Cut + hit.Damage.Blunt + hit.Damage.Pierce <= 0) return;

        bool knockout = !hit.VictimWasIncapacitated && hit.Source != CombatHitSource.Execution
            && world.Characters.TryResolveNext(hit.Victim, out int slot)
            && world.Characters.Cold(slot) is { Medical: { Unconscious: true, Dead: false } };
        _wounds.Add((hit.Attacker, hit.Victim, knockout));
    }

    public void Died(World world, in CharacterDeath death)
    {
        if (death.Blow)
        {
            if (death.Faction != death.KillerFaction) _killers.Add((death.Killer, death.Victim));
        }
        // Meitou names no killer for wounds that kill later
        else if (death is { Site: DeathSite.Other, Cause: DeathCause.BloodLoss or DeathCause.VitalPart })
        {
            var mark = MarkOn(world, death.Victim);
            if (mark.HitBy == 0 || (int)world.GameHours - mark.HitAt > MarkHours) return;

            var by = world.LastingIds.Find(new LastingId(mark.HitBy));
            if (Saiyan(world, by) is { } saiyan && saiyan.Who.Faction != death.Faction) _killers.Add((by, death.Victim));
        }
    }

    // lasting ids, 0 for nobody, and game hours
    static (ulong HitBy, int HitAt, ulong DownedBy, int DownedAt) MarkOn(World world, CharacterId victim) =>
        world.CharacterTags.Get(victim, TagKey)?.Split(' ') is [var hitBy, var hitAt, var downedBy, var downedAt]
        && ulong.TryParse(hitBy, out ulong a) && int.TryParse(hitAt, out int b) && ulong.TryParse(downedBy, out ulong c) && int.TryParse(downedAt, out int d)
            ? (a, b, c, d) : default;
}
