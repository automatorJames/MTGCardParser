using Dapper;
using Microsoft.Data.SqlClient;
using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

public sealed partial class WorldStore
{
    sealed record DeckRow(int DeckId, string Name, string Notes, DateTime Modified);
    sealed record DeckCardRow(int DeckId, int Section, string Name, int Count);

    public IReadOnlyList<WorldDeck> Decks(int player)
    {
        return Look<IReadOnlyList<WorldDeck>>(db =>
        {
            var cards = db.Query<DeckCardRow>("select c.DeckId, convert(int, c.Section) Section, c.Name, c.Count from WorldDeckCard c join WorldDeck d on d.DeckId = c.DeckId where d.PlayerId = @player order by c.DeckId, c.Section, c.Position", new { player }).ToLookup(x => (x.DeckId, x.Section));
            IReadOnlyList<DeckEntry> Of(int deck, int section) => [.. cards[(deck, section)].Select(x => new DeckEntry(x.Name, x.Count))];
            return db.Query<DeckRow>("select DeckId, Name, Notes, Modified from WorldDeck where PlayerId = @player order by Modified desc", new { player })
                .Select(x => new WorldDeck(x.DeckId, x.Name, x.Notes, DateTime.SpecifyKind(x.Modified, DateTimeKind.Utc), Of(x.DeckId, 0), Of(x.DeckId, 1))).ToList();
        });
    }

    /// <summary>Saves a deck: a new one, or over the one with this id. Returns its id.</summary>
    public int Save(int player, int? id, string name, string notes, IReadOnlyList<DeckEntry> main, IReadOnlyList<DeckEntry> side)
    {
        try
        {
            return Together(w =>
            {
                if (id is { } old)
                    Stays(w, player, old, main);
                return Write(w, player, id, name, notes, main, side);
            });
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            throw new RefusedException($"There\u2019s already a deck called {name}.");
        }
    }

    /// <summary>Refuses a list for the deck the player carries that hasn't got the card they stake in the duel they are in.</summary>
    internal void Stays(Work w, int player, int deck, IReadOnlyList<DeckEntry> main)
    {
        if (Carries(w, player, deck))
            Stays(w, player, staked => main.Any(x => x.Name == staked && x.Count > 0), staked => $"{staked} is your ante, so one copy of it has to stay in the main deck until this duel is over.");
    }

    /// <summary>Writes a deck as part of something larger.</summary>
    public static int Write(Work w, int player, int? id, string name, string notes, IReadOnlyList<DeckEntry> main, IReadOnlyList<DeckEntry> side)
    {
        if (id is null)
            id = w.Scalar<int>("insert WorldDeck (PlayerId, Name, Notes, Modified) output inserted.DeckId values (@player, @name, @notes, sysutcdatetime())", new { player, name, notes });
        else if (w.Execute("update WorldDeck set Name = @name, Notes = @notes, Modified = sysutcdatetime() where DeckId = @id and PlayerId = @player", new { player, id, name, notes }) == 0)
            throw new RefusedException("That deck is gone.");
        w.Execute("delete WorldDeckCard where DeckId = @id", new { id });
        foreach (var (entries, section) in new[] { (main, 0), (side, 1) })
            w.Execute("insert WorldDeckCard (DeckId, Section, Position, Name, Count) values (@id, @section, @at, @Name, @Count)",
                entries.Where(x => x.Count > 0).GroupBy(x => x.Name).Select((x, at) => new { id, section, at, Name = x.Key, Count = x.Sum(e => e.Count) }));
        return id.Value;
    }

    public bool Discard(int player, int id) => Together(w =>
    {
        if (Carries(w, player, id))
            Stays(w, player, _ => false, staked => $"{staked} is your ante, and it is in this deck. You can delete the deck once this duel is over.");
        w.Execute("update WorldPlayer set DeckId = null where PlayerId = @player and DeckId = @id", new { player, id });
        return w.Execute("delete WorldDeck where DeckId = @id and PlayerId = @player", new { player, id }) > 0;
    });

    /// <summary>Takes up a deck to play with.</summary>
    public bool Carry(int player, int id) => Together(w =>
    {
        if (!Carries(w, player, id))
            Stays(w, player, staked => w.Scalar<int>("select count(*) from WorldDeckCard where DeckId = @id and Section = 0 and Name = @staked", new { id, staked }) > 0, staked => $"{staked} is your ante, and it isn\u2019t in that deck. Put one in the main deck first.");
        return w.Execute("update WorldPlayer set DeckId = @id where PlayerId = @player and exists (select 1 from WorldDeck where DeckId = @id and PlayerId = @player)", new { player, id }) > 0;
    });
}
