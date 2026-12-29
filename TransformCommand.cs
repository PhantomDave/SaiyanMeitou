using Meitou.Simulation;

namespace SaiyanMeitou;

sealed record TransformCommand(CharacterId Who, int Step) : SimCommand
{ }