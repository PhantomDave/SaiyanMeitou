using Meitou.Data.Fcs;
using Meitou.Modding;
using Meitou.Simulation;

namespace SaiyanMeitou;

public sealed class SaiyanMod : IMod
{
    public void Initialize(ModContext c)
    {
        c.Log("Initialized");
        var ids = c.Data.OfType(FcsRecordType.Race)
                        .Where(r => r.BaseName.Contains("Saiyan"))
                        .Select(r => r.StringId)
                        .ToHashSet();
        c.AddSystem("saiyan", _ => new SaiyanSystem(ids, c.Log), SystemAnchor.End);
    }
}
