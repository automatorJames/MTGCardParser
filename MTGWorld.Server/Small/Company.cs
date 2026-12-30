namespace MTGWorld.Server;

/// <summary>Whom the player has beaten often enough that a small one of the kind would follow them about.</summary>
public sealed class Company(Ledger ledger) : IWorldModule
{
    public const int Wins = 3;
    public string Key => "company";
    public object View(int player) => new { needs = Wins, kinds = ledger.Duels(player).Where(x => x.Won > 0).OrderByDescending(x => x.Won).Select(x => new { x.Creature, x.Won }) };
}
