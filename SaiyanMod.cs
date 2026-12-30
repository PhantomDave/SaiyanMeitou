using System.Numerics;
using Meitou.Data.Characters;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Game.Host.Input;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace SaiyanMeitou;

public sealed class SaiyanMod : IMod, IModDataPhase
{

    volatile SaiyanSystem? _system;
    volatile Kamehameha? _kamehameha;

    // before Initialize, while the game data is read
    public void EditData(ModDataContext c) => SaiyanHair.AddTo(c);

    public void Initialize(ModContext c)
    {
        c.Log("Initialized");
        if (SaiyanSystem.Debug) c.Log("Debug mode: every form is open and permanent");
        var races = c.Data.OfType(FcsRecordType.Race)
                          .Where(r => r.BaseName.Contains("Saiyan"))
                          .ToDictionary(r => r.StringId, r => r.StringId == "1535101-Saiyan Race.mod" ? SaiyanRace.Hybrid : SaiyanRace.Pure);

        StatusEffect Form(string id, string name, float bonus, float hunger) => c.AddStatusEffect(new StatusEffect(id, name)
        {
            Tone = StatusEffectTone.Good,
            Terms =
        [
            new StatusEffectTerm(ModifierTarget.Of(StatsEnumerated.Strength), ModifierOp.Scale, bonus),
            new StatusEffectTerm(ModifierTarget.Of(StatsEnumerated.MartialArts), ModifierOp.Scale, bonus),
            new StatusEffectTerm(ModifierTarget.Of(BodyNumber.RunSpeed), ModifierOp.Scale, 0.25f),
            new StatusEffectTerm(ModifierTarget.Of(BodyNumber.HungerRate), ModifierOp.Multiply, hunger),
        ],
        });

        StatusEffect[] forms =
        [
            Form("saiyan.meitou.super", "Super Saiyan", bonus: 0.25f, hunger: 1.5f),
            Form("saiyan.meitou.super2", "Super Saiyan 2", bonus: 0.5f, hunger: 2.5f),
            Form("saiyan.meitou.super3", "Super Saiyan 3", bonus: 1f, hunger: 4f),
        ];

        var tired = c.AddStatusEffect(new StatusEffect("saiyan.meitou.tired", "Exhausted")
        {
            Tone = StatusEffectTone.Bad,
            Terms = [new StatusEffectTerm(ModifierTarget.Of(BodyNumber.HungerRate), ModifierOp.Multiply, 2f)],
        });


        // only the wait between two Kamehamehas
        var drained = c.AddStatusEffect(new StatusEffect("saiyan.meitou.drained", "Drained") { Tone = StatusEffectTone.Bad });

        void AddStep(string name, string label, int step, Binding key) => c.AddKeyAction(name, label, k =>
        {
            foreach (var id in k.Selected)
                k.Enqueue(new TransformCommand(id, step) { Tick = k.Tick });
        }, key);

        AddStep("transform", "Saiyan Transformation: up", +1, Binding.Of(Key.U));
        AddStep("transform-down", "Saiyan Transformation: down", -1, Binding.Of(Key.U).With(KeyModifiers.Shift));

        c.AddKeyAction("kamehameha", "Saiyan: Kamehameha at the mouse target", k =>
        {
            if (k.Frame?.Hovered is not { } target)
            {
                k.Frame?.Notify("Kamehameha: put the mouse over a target");
                return;
            }
            foreach (var id in k.Selected)
                k.Enqueue(new KamehamehaCommand(id, target) { Tick = k.Tick });
        }, Binding.Of(Key.G)); // a default the game already uses is dropped with only a line in log.txt: K is Put Down



        // null when brows.glsl was not installed: then the eyebrows stay
        var surface = c.CharacterSurface;
        surface?.Mark(ask => ask.MeshPath.Contains("saiyan_", StringComparison.OrdinalIgnoreCase));

        c.AddFrame(frame =>
        {
            foreach (var (id, face) in _system?.Faces ?? [])
            {
                // the bare body is no worn item, and the documentation does not say which of the two it answers to
                surface?.SetValue(id, AttachSlot.None, face);
                surface?.SetValue(id, AttachSlot.Body, face);
            }

            // 0 at night, 1 by day, gradual at dawn and dusk: a full glow is too bright in the dark
            float day = (float)frame.Snapshot.Clock.ToGameClock().DaylightFactor;
            float strength = float.Lerp(0.125f, 0.5f, day);

            foreach (var tuple in _system?.Active ?? [])
                c.Glow(GlowTarget.Character(tuple.Id), new Vector3(1f, 0.8f, 0.2f), seconds: 1f, strength * tuple.Form);
        });

        foreach (var row in SaiyanStats.All) c.AddSkill(row);

        c.AddSystem("saiyan", _ => _system = new SaiyanSystem(races, forms, tired, c.Population, (sound, id) => c.PostSound(sound, id), c.Log), SystemAnchor.End);
        c.AddSystem("kamehameha", _ => _kamehameha = new Kamehameha(_system!, drained, c.Carrier(1)), SystemAnchor.End);
        c.AddFrame(frame => _kamehameha?.Draw(c, frame));
    }
}
