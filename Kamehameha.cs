using System.Collections.Concurrent;
using System.Numerics;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Combat;

namespace SaiyanMeitou;

sealed record KamehamehaCommand(CharacterId Who, CharacterId Target) : SimCommand;

// ponytail: trial in game of the shot and the beam only. Charge, level, hunger, waiting, explosion and sounds come once the beam looks right.
sealed class Kamehameha(SaiyanSystem saiyans) : IWorldReady, ICombatHitObserver
{
    const float Speed = 600, Range = 600; // world units, 10 to a metre
    static readonly Vector3 Chest = new(0, 12, 0);
    static readonly float[] Damage = [80, 120, 180]; // by form

    // each shot of ours: where it started and, once it has struck someone, where. The interface thread draws the beam between the two.
    readonly ConcurrentDictionary<int, (Vector3 From, Vector3? Struck)> _shots = [];

    public void Ready(World world, bool fromSave) => _shots.Clear();

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands.OfType<KamehamehaCommand>()) Fire(world, command.Who, command.Target);
    }

    // at close range the shot lands before any frame shows it in flight
    public void HitResolved(World world, in CombatHit hit)
    {
        if (hit.Source == CombatHitSource.Projectile && _shots.TryGetValue(hit.Sequence, out var shot))
            _shots[hit.Sequence] = (shot.From, hit.VictimPosition + Chest);
    }

    void Fire(World world, CharacterId who, CharacterId target)
    {
        if (Shoot(world, who, target) is { } refusal) SaiyanSystem.Say(world, who, refusal);
    }

    // null when the shot is off, otherwise why not
    string? Shoot(World world, CharacterId who, CharacterId target)
    {
        if (!world.Characters.TryResolveNext(who, out int me) || world.Characters.Cold(me) is not { Medical.Incapacitated: false } shooter) return null;
        int form = saiyans.Active.FirstOrDefault(a => a.Id == who).Form;
        if (form == 0) return "I need to transform first.";

        if (!world.Characters.TryResolveNext(target, out int foe) || world.Characters.Cold(foe) is not { Medical.Dead: false } victim) return "They are already dead.";
        if (victim.Faction == shooter.Faction) return "Not at one of us!";
        if (world.SystemOf<CombatSystem>() is not { } combat) return "No fighting in this world.";
        // in debug mode anyone outside the squad will do: test-save has few enemies at hand
        if (!SaiyanSystem.Debug && !combat.IsEnemyOf(world, foe, victim, me, shooter.Faction)) return "They are not my enemy.";

        Vector3 hands = world.Characters.Next[me].Position + Chest;
        if (CombatSystem.GunAim(world, foe, hands, Speed) is not { } aim || aim == hands) return "I can't aim at them.";
        if (Vector3.Distance(hands, aim) > Range) return "Too far.";
        if (!combat.GunLineClear(world, me, foe, hands, aim, Range)) return "Something is in the way.";

        int shot = combat.ModShot(world, new ModBolt(me, foe, hands, Vector3.Normalize(aim - hands), Speed, Range, Damage[Math.Min(form, Damage.Length) - 1]));
        if (shot < 0) return "It did not come out.";
        _shots[shot] = (hands, null);
        return null;
    }

    const double Fade = 0.5; // seconds the beam stays after the shot has landed

    readonly Dictionary<int, (Vector3 From, Vector3 Head, double Seen)> _beams = [];
    int _world;

    // interface thread
    public void Draw(ModContext c, ModFrame frame)
    {
        if (_world != frame.WorldNumber) _beams.Clear();
        _world = frame.WorldNumber;

        if (!_shots.IsEmpty)
        {
            foreach (var bolt in frame.Snapshot.Projectiles)
                if (!bolt.Stuck && _shots.TryGetValue(bolt.Id, out var shot))
                    _beams[bolt.Id] = (shot.From, bolt.Position, frame.Seconds);

            foreach (var (id, shot) in _shots)
                if (shot.Struck is { } struck && _shots.TryRemove(id, out _))
                    _beams[id] = (shot.From, struck, frame.Seconds);
        }

        foreach (var (id, beam) in _beams)
        {
            float left = 1 - (float)((frame.Seconds - beam.Seen) / Fade);
            if (left <= 0)
            {
                _beams.Remove(id);
                _shots.TryRemove(id, out _);
                continue;
            }
            Streak(beam.From, beam.Head, 8, new Vector4(0.3f, 0.7f, 1, 0.8f * left));
            Streak(beam.From, beam.Head, 3, new Vector4(1, 1, 1, left));
        }

        // a streak fades towards its tail: one each way makes an even beam
        void Streak(Vector3 a, Vector3 b, float width, Vector4 colour)
        {
            c.AddTracer(a, b, width, colour);
            c.AddTracer(b, a, width, colour);
        }
    }
}
