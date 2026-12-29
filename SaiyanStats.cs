using Meitou.Simulation.Bodies;

namespace SaiyanMeitou;

static class SaiyanStats
{
    static ModSkill Row(string id, string label, string description, params string[] steps) =>
        new("saiyan.meitou." + id, label, SkillColumn.Weapons) { Group = "Saiyan", Start = 0, Description = description, Training = steps };

    const string Stages = "0: locked. 1: unlocked. 2: permanent. The bar is the way to the next number.";

    public static readonly ModSkill
        Kills = Row("kills", "Kills", "Killing blows with a weapon, a bolt or an execution."),
        Level = Row("level", "Saiyan level", "Every level makes a transformation last longer.",
            "10 kills or completed transformations for each level"),
        SuperSaiyan = Row("ssj", "Super Saiyan", Stages, "1: 10 kills, 5 for a hybrid", "2: 120 kills and 2 hours in this form"),
        SuperSaiyan2 = Row("ssj2", "Super Saiyan 2", Stages, "1: level 5", "2: 300 kills and 4 hours in this form");

    public static readonly ModSkill[] All = [Kills, Level, SuperSaiyan, SuperSaiyan2];
}