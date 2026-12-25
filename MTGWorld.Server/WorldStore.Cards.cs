using Dapper;

namespace MTGWorld.Server;

public sealed partial class WorldStore
{
    /// <summary>Everything the player owns, the newest first.</summary>
    public IReadOnlyList<Copy> Copies(int player) => Together(w => w.Copies(player, hold: false));

    /// <summary>What a game not opened since cards became things has, as it was counted then. Looking moves nothing.</summary>
    public IReadOnlyList<StockCard> Counted(int player)
    {
        using var db = Open();
        return db.Query<StockCard>("select Name, Count from WorldCard where PlayerId = @player", new { player }).ToList();
    }

    /// <summary>Something found, once only if it has a place it was found in: null when that place was emptied before, or the copy's id.</summary>
    public int? Find(int player, string place, NewCopy card, int coins) => Together<int?>(w =>
    {
        if (place is not null && w.Execute("insert WorldFound (PlayerId, Place, At) select @player, @place, sysutcdatetime() where not exists (select 1 from WorldFound with (updlock, holdlock) where PlayerId = @player and Place = @place)", new { player, place }) == 0)
            return null;
        w.Coins(player, coins);
        var id = w.Gain(player, card, null, coins);
        w.Deed(player, "found", card.Name, 1, new { place, coins });
        return id;
    });

    /// <summary>
    /// Sleeves these copies, for so many coins, whatever they were in before. Refuses when all of them are in sleeves as good
    /// that have hardly been used.
    /// </summary>
    public void Sleeve(int player, IReadOnlyList<int> copies, int kind) => Together(w =>
    {
        var sleeve = Condition.Sleeves[kind];
        if (w.Execute("update WorldCopy set Sleeve = @kind, SleeveLeft = @left where PlayerId = @player and CopyId in @copies and not (Sleeve > @kind or Sleeve = @kind and SleeveLeft >= @left)", new { player, copies, kind, left = sleeve.Duels }) == 0)
            throw new RefusedException("Your deck is in sleeves as good as new.");
        w.Coins(player, -sleeve.Price);
        w.Note(player, "sleeves", null, sleeve.Name, copies.Count, -sleeve.Price);
        w.Deed(player, "sleeves", sleeve.Name, 1, new { kind, cards = copies.Count });
    });
}
