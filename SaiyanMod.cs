using System.Numerics;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Game.Host.Input;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace SaiyanMeitou;

public sealed class SaiyanMod : IMod
{

    volatile SaiyanSystem? _system;

    public void Initialize(ModContext c)
    {
        c.Log("Initialized");
        var ids = c.Data.OfType(FcsRecordType.Race)
                        .Where(r => r.BaseName.Contains("Saiyan"))
                        .Select(r => r.StringId)
                        .ToHashSet();

        var super = c.AddStatusEffect(new StatusEffect("saiyan.meitou.super", "Super Saiyan")
        {
            Tone = StatusEffectTone.Good,
            Terms =
            [
                new StatusEffectTerm(ModifierTarget.Of(StatsEnumerated.Strength), ModifierOp.Scale, 0.25f),
                new StatusEffectTerm(ModifierTarget.Of(StatsEnumerated.MartialArts), ModifierOp.Scale, 0.25f),
                new StatusEffectTerm(ModifierTarget.Of(BodyNumber.RunSpeed), ModifierOp.Scale, 0.25f),
            ],
        });

        var tired = c.AddStatusEffect(new StatusEffect("saiyan.meitou.tired", "Exhausted")
        {
            Tone = StatusEffectTone.Bad,
            Terms = [new StatusEffectTerm(ModifierTarget.Of(BodyNumber.HungerRate), ModifierOp.Multiply, 2f)],
        });


        c.AddKeyAction("transform", "Saiyan Transformation", k =>
        {
            foreach (var id in k.Selected)
                k.Enqueue(new TransformCommand(id) { Tick = k.Tick });
        }, Binding.Of(Key.U));



        c.AddFrame(_ =>
        {
            foreach (var id in _system?.Active ?? [])
                c.Glow(GlowTarget.Character(id), new Vector3(1f, 0.8f, 0.2f), seconds: 1f, strength: 0.5f);
        });


        c.AddSystem("saiyan", _ => _system = new SaiyanSystem(ids, super, tired, c.Log), SystemAnchor.End);
    }
}
