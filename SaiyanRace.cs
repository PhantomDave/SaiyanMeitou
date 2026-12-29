namespace SaiyanMeitou;

sealed record SaiyanRace(int KillsToUnlock, float ZenkaiXp)
{
    public static readonly SaiyanRace Pure = new(KillsToUnlock: 10, ZenkaiXp: 2f);
    public static readonly SaiyanRace Hybrid = new(KillsToUnlock: 5, ZenkaiXp: 1f);
}
