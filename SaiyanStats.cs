using Meitou.Simulation.Bodies;

namespace SaiyanMeitou;

static class SaiyanStats
{
    static ModSkill Row(string id, string label, string description, params string[] steps) =>
        new("saiyan.meitou." + id, label, SkillColumn.Weapons) { Group = "Saiyan", Start = 0, Description = description, Training = steps };

    const string Stages = "0: locked. 1: unlocked. The bar is the way to the next number.";

    public static readonly ModSkill
        Kills = Row("kills", "Kills", "Killing blows with a weapon, a bolt or an execution."),
        SuperSaiyan = Row("ssj", "Super Saiyan", Stages, "1: 10 kills");

    public static readonly ModSkill[] All = [Kills, SuperSaiyan];
}