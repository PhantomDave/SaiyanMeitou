using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;

namespace SaiyanMeitou;

sealed record KamehamehaCommand(CharacterId Who, CharacterId Target) : SimCommand;

// ponytail: no sound and no pose yet, they are the next step of the plan
sealed class Kamehameha(SaiyanSystem saiyans, StatusEffect drained) : IWorldReady, ICombatHitObserver
{
    const float Speed = 600, Range = 600, BlastRadius = 40; // world units, 10 to a metre
    static readonly float[] Damage = [80, 120, 180]; // by form; the blast does half
    const int Level = 3;
    const double ChargeSeconds = 2, WaitSeconds = 60;
    const float Hunger = 0.15f, LeastHunger = 1.5f; // 1 is 100 on the screen, which starts at 300

    static readonly Vector3 Chest = new(0, 12, 0);

    // replaced, never changed: the interface thread reads it. Not saved: a load during the charge loses the shot, which costs nothing yet.
    volatile (CharacterId Who, CharacterId Target, double Since)[] _charging = [];
    double _seconds;

    // each shot of ours: where it started and, once it has struck someone, where. The interface thread draws the beam between the two.
    readonly ConcurrentDictionary<int, (Vector3 From, Vector3? Struck)> _shots = [];

    // the main shots in flight, by number, and those that landed: HitResolved only writes them down, SlowWorld makes the blast
    readonly Dictionary<int, float> _damageOf = [];
    readonly List<(CharacterId Who, CharacterId Struck, Vector3 At, float Damage)> _blasts = [];

    public void Ready(World world, bool fromSave)
    {
        _charging = [];
        _shots.Clear();
        _damageOf.Clear();
        _blasts.Clear();
    }

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        _seconds += world.TickSeconds;

        foreach (var command in commands.OfType<KamehamehaCommand>())
        {
            if (!Able(world, command.Who, out int me) || _charging.Any(c => c.Who == command.Who)) continue;
            if (Refusal(world, me, command.Who, command.Target, out _, out _) is { } refusal) SaiyanSystem.Say(world, command.Who, refusal);
            else _charging = [.. _charging, (command.Who, command.Target, _seconds)];
        }

        if (_charging.Length == 0) return;
        var still = new List<(CharacterId, CharacterId, double)>();
        foreach (var charge in _charging)
        {
            if (!Able(world, charge.Who, out int me)) continue; // knocked out or dead: no shot and no cost
            if (_seconds - charge.Since >= ChargeSeconds)
            {
                Fire(world, me, charge.Who, charge.Target);
                continue;
            }
            if (world.Characters.TryResolveNext(charge.Target, out int foe))
                Face(world, me, world.Characters.Next[foe].Position - world.Characters.Next[me].Position);
            still.Add(charge);
        }
        _charging = [.. still];
    }

    static bool Able(World world, CharacterId who, out int slot) =>
        world.Characters.TryResolveNext(who, out slot) && world.Characters.Cold(slot) is { Medical.Incapacitated: false };

    static void Face(World world, int me, Vector3 way)
    {
        if (way.X != 0 || way.Z != 0) world.Characters.Next[me].Yaw = MathF.Atan2(way.X, way.Z);
    }

    // null when the shot can be fired, otherwise why not
    string? Refusal(World world, int me, CharacterId who, CharacterId target, out int foe, out Vector3 aim)
    {
        aim = default;
        foe = -1;
        var shooter = world.Characters.Cold(me)!;
        if (saiyans.FormOf(who) == 0) return "I need to transform first.";
        if (!SaiyanSystem.Debug)
        {
            if (SaiyanSystem.LevelOf(world, who) is < Level and var level) return $"I can't do that yet: level {level} of {Level}.";
            if (drained.On(world, who) is not null) return "I need to catch my breath first.";
            if (shooter.Medical!.Hunger < LeastHunger) return "I'm too hungry for that.";
        }

        if (!world.Characters.TryResolveNext(target, out foe) || world.Characters.Cold(foe) is not { Medical.Dead: false } victim) return "They are already dead.";
        if (victim.Faction == shooter.Faction) return "Not at one of us!";
        if (world.SystemOf<CombatSystem>() is not { } combat) return "No fighting in this world.";
        // in debug mode anyone outside the squad will do: test-save has few enemies at hand
        if (!SaiyanSystem.Debug && !combat.IsEnemyOf(world, foe, victim, me, shooter.Faction)) return "They are not my enemy.";

        Vector3 chest = world.Characters.Next[me].Position + Chest;
        if (CombatSystem.GunAim(world, foe, chest, Speed) is not { } point || point == chest) return "I can't aim at them.";
        aim = point;
        if (Vector3.Distance(chest, aim) > Range) return "Too far.";
        return combat.GunLineClear(world, me, foe, chest, aim, Range) ? null : "Something is in the way.";
    }

    void Fire(World world, int me, CharacterId who, CharacterId target)
    {
        if (Refusal(world, me, who, target, out int foe, out var aim) is { } refusal)
        {
            SaiyanSystem.Say(world, who, refusal);
            return;
        }

        Vector3 chest = world.Characters.Next[me].Position + Chest, way = aim - chest;
        Face(world, me, way);
        // the hands are held out in front, but never past a target at arm's length
        Vector3 hands = chest + Vector3.Normalize(way) * Math.Min(6, way.Length() / 3);
        float damage = Damage[Math.Min(saiyans.FormOf(who), Damage.Length) - 1];
        int shot = world.SystemOf<CombatSystem>()!.ModShot(world, new ModBolt(me, foe, hands, Vector3.Normalize(way), Speed, Range, damage) { TracerLength = 1 });
        if (shot < 0) return;

        _shots[shot] = (hands, null);
        _damageOf[shot] = damage;
        drained.Apply(world, who, WaitSeconds / World.SecondsPerGameHour);
        if (!SaiyanSystem.Debug) world.Characters.Cold(me)!.Medical!.Hunger -= Hunger;
    }

    public void HitResolved(World world, in CombatHit hit)
    {
        if (hit.Source != CombatHitSource.Projectile || !_damageOf.Remove(hit.Sequence, out float damage)) return;
        _blasts.Add((hit.Attacker, hit.Victim, hit.VictimPosition, damage / 2));
        // at close range the shot lands before any frame shows it in flight
        if (_shots.TryGetValue(hit.Sequence, out var shot)) _shots[hit.Sequence] = (shot.From, hit.VictimPosition + Chest);
    }

    // The blast is a short shot straight down into every enemy around, so armour, kills and relations follow the game's rules.
    // ponytail: only a shot that strikes someone explodes. Meitou does not tell a system about one that ends on a wall.
    public void SlowWorld(World world)
    {
        if (_blasts.Count == 0) return;
        var combat = world.SystemOf<CombatSystem>()!;
        foreach (var (who, struck, at, damage) in _blasts)
        {
            if (!world.Characters.TryResolveNext(who, out int me) || world.Characters.Cold(me) is not { } shooter) continue;
            for (int i = 0; i < world.Characters.HighWater; i++)
            {
                if (i == me || world.Characters.Cold(i) is not { Medical.Dead: false } other || world.Characters.IdOf(i) == struck) continue;
                Vector3 place = world.Characters.Next[i].Position;
                if (Vector3.Distance(place, at) > BlastRadius || !combat.IsEnemyOf(world, i, other, me, shooter.Faction)) continue;
                combat.ModShot(world, new ModBolt(me, i, place + Chest, -Vector3.UnitY, Speed, BlastRadius, damage) { TracerLength = 1 });
            }
        }
        _blasts.Clear();
    }

    const double Fade = 0.5; // seconds the beam stays after the shot has landed

    readonly Dictionary<int, (Vector3 From, Vector3 Head, double Seen)> _beams = [];
    readonly Dictionary<CharacterId, long> _balls = []; // the tick when each charge was first drawn
    readonly Stopwatch _clock = Stopwatch.StartNew(); // drawing only: ModFrame.Seconds is the length of one frame, not the time
    int _world;

    static readonly Vector4 Blue = new(0.3f, 0.7f, 1, 0.8f), White = Vector4.One;

    // interface thread
    public void Draw(ModContext c, ModFrame frame)
    {
        if (_world != frame.WorldNumber)
        {
            _beams.Clear();
            _balls.Clear();
        }
        _world = frame.WorldNumber;
        double now = _clock.Elapsed.TotalSeconds;

        var charging = _charging;
        foreach (var who in _balls.Keys)
            if (!charging.Any(x => x.Who == who)) _balls.Remove(who);
        if (charging.Length > 0)
            foreach (var body in frame.Snapshot.Characters)
            {
                if (!charging.Any(x => x.Who == body.Id)) continue;
                _balls.TryAdd(body.Id, frame.Tick);
                float grown = (float)Math.Min(1, (frame.Tick - _balls[body.Id]) / (30 * ChargeSeconds));
                Vector3 hands = body.Position + Chest + 6 * new Vector3(MathF.Sin(body.Yaw), 0, MathF.Cos(body.Yaw));
                foreach (var axis in (Vector3[])[Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ])
                {
                    Vector3 reach = axis * (0.5f + 1.5f * grown);
                    Streak(hands - reach, hands + reach, 1 + 3 * grown, Blue);
                    Streak(hands - reach / 2, hands + reach / 2, 0.5f + grown, White);
                }
            }

        if (!_shots.IsEmpty)
        {
            foreach (var bolt in frame.Snapshot.Projectiles)
                if (!bolt.Stuck && _shots.TryGetValue(bolt.Id, out var shot))
                    _beams[bolt.Id] = (shot.From, bolt.Position, now);

            foreach (var (id, shot) in _shots)
                if (shot.Struck is { } struck && _shots.TryRemove(id, out _))
                {
                    _beams[id] = (shot.From, struck, now);
                    c.PlayEffect("kenshi_explosion1", struck, 1.5f, new Vector3(0.4f, 0.8f, 1));
                }
        }

        foreach (var (id, beam) in _beams)
        {
            float left = 1 - (float)((now - beam.Seen) / Fade);
            if (left <= 0)
            {
                _beams.Remove(id);
                _shots.TryRemove(id, out _);
                continue;
            }
            Streak(beam.From, beam.Head, 8, Blue with { W = Blue.W * left });
            Streak(beam.From, beam.Head, 3, White with { W = left });
        }

        // a streak fades towards its tail: one each way makes an even beam
        void Streak(Vector3 a, Vector3 b, float width, Vector4 colour)
        {
            c.AddTracer(a, b, width, colour);
            c.AddTracer(b, a, width, colour);
        }
    }
}
