using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Saving;

namespace SaiyanMeitou;

sealed class SaiyanSystem(HashSet<string> raceIds, IReadOnlyList<StatusEffect> forms, StatusEffect tired, Action<string> log) : IWorldReady, ICharacterDeathObserver
{
    volatile (CharacterId Id, int Form)[] _active = [];
    public IReadOnlyList<(CharacterId Id, int Form)> Active => _active;

    const string Mastery = "saiyan transformations";
    const string Kills = "saiyan kills";
    const int KillsToUnlock = 10;

    bool IsSaiyan(CharacterCold? who) =>
        who is { IsPlayer: true, Race: { } race } && raceIds.Contains(race.StringId);

    static int Get(World world, CharacterId id, string key) =>
        world.SaveFields.Int(id, CharacterSaveRecord.Stats, key) ?? 0;

    static void Set(World world, CharacterId id, string key, int value) =>
        world.SaveFields.SetInt(id, CharacterSaveRecord.Stats, key, value);

    public void Ready(World world, bool fromSave)
    {
        var active = new List<(CharacterId, int form)>();

        for (int i = 0; i < world.Characters.HighWater; i++)
        {
            if (world.Characters.Cold(i) is not { } who) continue;

            if (who is { IsPlayer: true, Race: { } race } && raceIds.Contains(race.StringId))
                log($"Saiyan: {race.StringId}, {who.Name}");

            if (who.Stats is { } stats && FormOn(stats) is > 0 and var form)
                active.Add((world.Characters.IdOf(i), form));

            CharacterId id = world.Characters.IdOf(i);
            foreach (string key in new[] { Mastery })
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
            if (world.Characters.Cold(slot) is not { IsPlayer: true, Race: { } race, Medical.Dead: false, Stats: { } stats }) continue;

            if (!raceIds.Contains(race.StringId)) continue;
            int form = FormOn(stats), next = form + command.Step;
            if (command.Step > 0 && !MayRise(world, command.Who, next)) continue;
            if (next < 0 || next > forms.Count) continue;
            if (command.Step > 0 && tired.On(world, command.Who) is not null) continue;
            ChangeForm(world, command.Who, form, next);
        }
    }


    public void SlowWorld(World world)
    {
        if (world.Tick % 30 == 0) ShowStats(world);

        if (_active.Length == 0) return;
        var still = new List<(CharacterId, int form)>();
        foreach (var tuple in _active)
        {
            // left the world: forget it
            if (!world.Characters.TryResolveNext(tuple.Id, out int slot)) continue;

            // dead: drop the effect, no exhaustion
            if (world.Characters.Cold(slot) is { Medical.Dead: true })
            {
                forms[tuple.Form - 1].Remove(world, tuple.Id);
                continue;
            }

            // still transformed: stays in the list
            if (forms[tuple.Form - 1].On(world, tuple.Id) is not null)
            {
                still.Add(tuple);
                continue;
            }

            // alive, but super has run out
            int times = Get(world, tuple.Id, Mastery) + 1;
            Set(world, tuple.Id, Mastery, times);
            tired.Apply(world, tuple.Id, 180 / World.SecondsPerGameHour);
        }


        if (still.Count != _active.Length) _active = [.. still];

        foreach (var id in _killers)
        {
            if (!world.Characters.TryResolveNext(id, out int slot) || !IsSaiyan(world.Characters.Cold(slot))) continue;

            int kills = Get(world, id, Kills) + 1;
            Set(world, id, Kills, kills);
            if (kills == KillsToUnlock)
                world.SystemOf<DialogueSystem>()?.Say(world, id, "This power... I can feel it!");
        }
        _killers.Clear();
    }

    bool MayRise(World world, CharacterId id, int next)
    {
        if (tired.On(world, id) is not null) return false;

        int kills = Get(world, id, Kills);
        string? refusal = next == 1 && kills < KillsToUnlock ? $"Not strong enough yet: {kills} of {KillsToUnlock} kills." : null;
        if (refusal is null) return true;

        world.SystemOf<DialogueSystem>()?.Say(world, id, refusal);
        return false;
    }

    int FormOn(CharacterStats stats)
    {
        for (int form = forms.Count; form > 0; form--)
            if (forms[form - 1].On(stats) is not null) return form;
        return 0;
    }

    static double SecondsOf(World world, CharacterId id, int form) => 90; // stage 8 makes it grow

    void ChangeForm(World world, CharacterId id, int form, int next)
    {
        double left = 1; // share of its time the old form still had
        if (form > 0)
        {
            var old = forms[form - 1].On(world, id)!.Value;
            double total = SecondsOf(world, id, form);
            if (!old.Forever && double.IsFinite(total))
                left = Math.Min(1, old.TicksLeft * world.TickSeconds / total);
            if (next < form) left /= 2; // stepping down costs half of the time left
            forms[form - 1].Remove(world, id);
        }

        _active = [.. _active.Where(a => a.Id != id)];
        if (next > 0)
        {
            forms[next - 1].Apply(world, id, SecondsOf(world, id, next) * left / World.SecondsPerGameHour);
            _active = [.. _active, (id, next)];
        }
        if (next == 0) tired.Apply(world, id, 180 / World.SecondsPerGameHour);
    }

    void ShowStats(World world)
    {
        for (int i = 0; i < world.Characters.HighWater; i++)
        {
            if (world.Characters.Cold(i) is not { Stats: { } stats } who || !IsSaiyan(who)) continue;

            int kills = Get(world, world.Characters.IdOf(i), Kills);
            SaiyanStats.Kills.Set(stats, kills);
            SaiyanStats.SuperSaiyan.Set(stats, Math.Min(1, (float)kills / KillsToUnlock));
        }
    }

    readonly List<CharacterId> _killers = [];
    public void Died(World world, in CharacterDeath death)
    {
        {
            if (death.Blow && death.Faction != death.KillerFaction)
                _killers.Add(death.Killer);
        }
    }
}