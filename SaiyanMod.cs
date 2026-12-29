using Meitou.Modding;

namespace SaiyanMeitou;

public sealed class SaiyanMod : IMod
{
    public void Initialize(ModContext c) => c.Log("Initialized");
}
