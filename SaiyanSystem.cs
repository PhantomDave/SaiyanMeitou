using Meitou.Simulation;

namespace SaiyanMeitou;

sealed class SaiyanSystem(HashSet<string> raceIds, Action<string> log) : IWorldReady
{
    public void Ready(World world, bool fromSave)
    {
        for (int i = 0; i < world.Characters.HighWater; i++)
        {
            if (world.Characters.Cold(i) is { IsPlayer: true, Race: { } race } who && raceIds.Contains(race.StringId))
                log($"Saiyan: {race.StringId}, {who.Name}");
        }
    }
}