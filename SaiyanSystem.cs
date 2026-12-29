using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace SaiyanMeitou;

sealed class SaiyanSystem(HashSet<string> raceIds, StatusEffect super, StatusEffect tired, Action<string> log) : IWorldReady
{
    volatile CharacterId[] _active = [];
    public IReadOnlyList<CharacterId> Active => _active;

    public void Ready(World world, bool fromSave)
    {
        var active = new List<CharacterId>();

        for (int i = 0; i < world.Characters.HighWater; i++)
        {
            if (world.Characters.Cold(i) is not { } who) continue;

            if (who is { IsPlayer: true, Race: { } race } && raceIds.Contains(race.StringId))
                log($"Saiyan: {race.StringId}, {who.Name}");

            if (who.Stats is { } stats && super.On(stats) is not null)
                active.Add(world.Characters.IdOf(i));
        }

        _active = [.. active];
    }

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands.OfType<TransformCommand>())
        {
            if (!world.Characters.TryResolveNext(command.Who, out int slot)) continue;
            if (world.Characters.Cold(slot) is not { IsPlayer: true, Race: { } race, Medical.Dead: false }) continue;

            if (!raceIds.Contains(race.StringId)) continue;
            if (super.On(world, command.Who) is not null || tired.On(world, command.Who) is not null) continue;

            if (super.Apply(world, command.Who, 90 / World.SecondsPerGameHour))
                _active = [.. _active, command.Who];
        }
    }


    public void SlowWorld(World world)
    {
        if (_active.Length == 0) return;

        var still = new List<CharacterId>();
        foreach (var id in _active)
        {
            // uscito dal mondo: lo dimentichi
            if (!world.Characters.TryResolveNext(id, out int slot)) continue;

            // morto: via l'effetto, niente sfinimento
            if (world.Characters.Cold(slot) is { Medical.Dead: true })
            {
                super.Remove(world, id);
                continue;
            }

            // ancora trasformato: resta nell'elenco
            if (super.On(world, id) is not null)
            {
                still.Add(id);
                continue;
            }

            // vivo, ma super è scaduto
            tired.Apply(world, id, 180 / World.SecondsPerGameHour);
        }

        if (still.Count != _active.Length) _active = [.. still];
    }
}