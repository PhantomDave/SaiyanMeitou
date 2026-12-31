using Meitou.Data.Gameplay.Bodies;
using Meitou.Simulation.Bodies;

namespace SaiyanMeitou;

static class SaiyanStats
{
    static ModSkill Row(string id, string label, string description, params string[] steps) =>
        new("saiyan.meitou." + id, label, SkillColumn.Weapons) { Group = "Saiyan", Start = 0, Description = description, Training = steps };

    const string Stages = "0: locked. 1: unlocked. 2: permanent. The bar is the way to the next number.";

    public static readonly ModSkill
        Kills = Row("kills", "Kills", "Killing blows, and enemies who die of their wounds within 24 hours when this was the last Saiyan to hit them. Three knock-outs count as one kill: the bar shows them."),
        Level = Row("level", "Saiyan level", "Every level makes a transformation last longer.",
            "10 kills or completed transformations for each level");

    public static readonly ModSkill[] Forms =
    [
        Row("ssj", "Super Saiyan", Stages, "1: 10 kills, 5 for a hybrid", "2: 120 kills and 2 hours in this form"),
        Row("ssj2", "Super Saiyan 2", Stages, "1: level 5", "2: 300 kills and 4 hours in this form"),
        Row("ssj3", "Super Saiyan 3", Stages, "1: level 15", "2: 600 kills and 6 hours in this form"),
        Row("god", "Super Saiyan God", Stages, "1: defeat Broly, in Vain", "2: 1000 kills and 8 hours in this form"),
        Row("blue", "Super Saiyan Blue", Stages, "1: defeat Goku Black, in the Ashlands", "2: 1500 kills and 10 hours in this form"),
    ];

    const string FromZenkai = "Levels gained from Zenkai. They are already part of the skill.";

    // these rows are the only record of the gains: Meitou saves them with the character
    public static readonly (StatsEnumerated Stat, ModSkill Row)[] Zenkai =
    [
        (StatsEnumerated.Strength, Row("zenkai.strength", "Zenkai: strength", FromZenkai)),
        (StatsEnumerated.Toughness, Row("zenkai.toughness", "Zenkai: toughness", FromZenkai)),
        (StatsEnumerated.MartialArts, Row("zenkai.martial", "Zenkai: martial arts", FromZenkai)),
    ];

    public static readonly ModSkill[] All = [Kills, Level, .. Forms, .. Zenkai.Select(z => z.Row)];
}