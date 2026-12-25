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
    /// that have hardly been used. Plain ones never take the place of better; painted ones do, as they may be wanted for their looks.
    /// </summary>
    public void Sleeve(int player, IReadOnlyList<int> copies, int kind) => Together(w =>
    {
        var sleeve = Condition.Sleeves[kind];
        Sleeve(w, player, copies, kind);
        w.Coins(player, -sleeve.Price);
        w.Note(player, "sleeves", null, sleeve.Name, copies.Count, -sleeve.Price);
        w.Deed(player, "sleeves", sleeve.Name, 1, new { kind, cards = copies.Count });
    });

    /// <summary>The same, for sleeves that are paid for already.</summary>
    public static void Sleeve(Work w, int player, IReadOnlyList<int> copies, int kind)
    {
        var sleeve = Condition.Sleeves[kind];
        var bare = w.Copies(player).IntersectBy(copies, x => x.Id)
            .Where(x => x.Sleeve == kind ? x.SleeveLeft < sleeve.Duels : sleeve.Key is not null || Condition.Sleeves[x.Sleeve].Wear > sleeve.Wear).Select(x => x.Id).ToList();
        if (bare.Count == 0)
            throw new RefusedException("Your deck is in sleeves as good as new.");
        w.Execute("update WorldCopy set Sleeve = @kind, SleeveLeft = @left where PlayerId = @player and CopyId in @bare", new { player, bare, kind, left = sleeve.Duels });
    }
}
