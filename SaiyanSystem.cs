using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace SaiyanMeitou;

sealed class SaiyanSystem(HashSet<string> raceIds, StatusEffect super, StatusEffect tired, Action<string> log) : IWorldReady
{
    public void Ready(World world, bool fromSave)
    {
        for (int i = 0; i < world.Characters.HighWater; i++)
        {
            if (world.Characters.Cold(i) is { IsPlayer: true, Race: { } race } who && raceIds.Contains(race.StringId))
                log($"Saiyan: {race.StringId}, {who.Name}");
        }
    }

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands.OfType<TransformCommand>())
        {
            if (!world.Characters.TryResolveNext(command.Who, out int slot)) continue;
            if (world.Characters.Cold(slot) is not { IsPlayer: true, Race: { } race, Medical.Dead: false }) continue;

            bool isSaiyan = raceIds.Contains(race.StringId);
            bool isTransformed = super.On(world, command.Who) is not null;

            super.Apply(world, command.Who, 90 / World.SecondsPerGameHour);
        }
    }
}