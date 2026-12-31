using System.Text.Json;
using Dapper;

namespace MTGWorld.Server;

public sealed partial class WorldStore
{
    /// <summary>Writes down what a duel is for, and which match it is. Nothing changes hands until it is settled.</summary>
    public int Stake(int player, string rival, string yours, string theirs, string match = null, Staked staked = null)
    {
        return Look(db => db.ExecuteScalar<int>("insert WorldAnte (PlayerId, Rival, Yours, Theirs, At, MatchId, Detail) output inserted.AnteId values (@player, @rival, @yours, @theirs, sysutcdatetime(), @match, @detail)",
            new { player, rival, yours, theirs, match, detail = staked is null ? null : JsonSerializer.Serialize(staked, Json) }));
    }

    const string AnteColumns = "select AnteId, PlayerId, Rival, Yours, Theirs, Won, MatchId from WorldAnte";

    public WorldAnte Ante(int player, int id)
    {
        return Look(db => db.QuerySingleOrDefault<WorldAnte>(AnteColumns + " where AnteId = @id and PlayerId = @player", new { player, id }));
    }

    /// <summary>What a match is played for, or null if it is for nothing.</summary>
    public WorldAnte Ante(string match)
    {
        return Look(db => db.QuerySingleOrDefault<WorldAnte>(AnteColumns + " where MatchId = @match", new { match }));
    }

    /// <summary>The duel the player is in the middle of, if any.</summary>
    public WorldAnte Playing(int player)
    {
        return Look(db => db.QueryFirstOrDefault<WorldAnte>(AnteColumns + " where PlayerId = @player and Won is null and MatchId is not null order by AnteId desc", new { player }));
    }

    /// <summary>The player sits down to a match: what they saw of it can't be unseen.</summary>
    public void Sit(string match)
    {
        Look(db => db.Execute("update WorldAnte set Detail = json_modify(Detail, '$.sat', convert(bit, 1)) where MatchId = @match and Won is null and Detail is not null and isnull(json_value(Detail, '$.sat'), 'false') <> 'true'", new { match }));
    }

    /// <summary>
    /// The card the player stakes in a duel that isn't over has to stay in the deck they carry: refuses what would take the last one out of it, but doesn't mind if
    /// there was none in it before. <paramref name="keeps"/> says whether there still is one.
    /// </summary>
    static void Stays(Work w, int player, Func<string, bool> keeps, Func<string, string> why)
    {
        if (w.Single<string>("select top 1 Yours from WorldAnte where PlayerId = @player and Won is null and MatchId is not null and isnull(json_value(Detail, '$.kind'), '') <> @fun order by AnteId desc", new { player, fun = Balance.Fun }) is { } staked
            && w.Scalar<int>("select count(*) from WorldDeckCard c join WorldPlayer p on p.DeckId = c.DeckId where p.PlayerId = @player and c.Section = 0 and c.Name = @staked", new { player, staked }) > 0
            && !keeps(staked))
            throw new RefusedException(why(staked));
    }

    static bool Carries(Work w, int player, int deck) => w.Scalar<int?>("select DeckId from WorldPlayer with (updlock) where PlayerId = @player", new { player }) == deck;

    /// <summary>A place as it is written down.</summary>
    internal static string Place(string place) => place is { Length: > 100 } far ? far[..100] : place;

    /// <summary>Whether a duel is with that rival, at that place if they are to be found at one.</summary>
    internal bool IsWith(int ante, string rival, string place) =>
        Look(db => db.ExecuteScalar<int>("select count(*) from WorldAnte where AnteId = @ante and Rival = @rival and isnull(json_value(Detail, '$.place'), '') = isnull(@place, '')", new { ante, rival, place = Place(place) })) == 1;

    /// <summary>Whether a duel is for no ante.</summary>
    internal bool IsFun(int ante) => Look(db => db.ExecuteScalar<string>("select json_value(Detail, '$.kind') from WorldAnte where AnteId = @ante", new { ante })) == Balance.Fun;

    /// <summary>A duel that came to nothing: both keep their cards.</summary>
    public void Void(int ante)
    {
        Look(db => db.Execute("update WorldAnte set MatchId = null where AnteId = @ante and Won is null", new { ante }));
    }

    sealed record AnteRow(string Rival, string Yours, string Theirs, string Detail)
    {
        public Staked Staked => Detail is null ? new([], null, null, null, Rival, 0, null) : JsonSerializer.Deserialize<Staked>(Detail, Json);
    }

    /// <summary>
    /// The duel is over: the winner takes the other's card, and every copy played has a duel more behind it. Once only; false
    /// where it was settled before, or was never this player's.
    /// </summary>
    public bool Settle(int player, int ante, bool won, int? turns = null) => Together(w =>
    {
        var row = w.Single<AnteRow>("update WorldAnte set Won = @won output inserted.Rival, inserted.Yours, inserted.Theirs, inserted.Detail where AnteId = @ante and PlayerId = @player and Won is null", new { player, ante, won });
        if (row is null)
            return false;
        var staked = row.Staked;
        Play(w, player, staked.Copies, won);
        string card = null;
        // A free land is anyone's.
        if (won && !Starters.IsFree(row.Theirs))
        {
            card = row.Theirs;
            w.Gain(player, new NewCopy(card, "won", staked.Foe, staked.Set ?? printings.Of(card, w.Released(player), printings.SetOf(row.Rival)), Condition.IsFoil(Random.Shared), Condition.Worn(Random.Shared, "won")));
        }
        // It may have been sold since, by someone who saw it coming: then another of those played goes, or whichever is left. There is no taking what isn't there.
        else if (!won && !Starters.IsFree(row.Yours) && Gear.Works(staked.Kind, staked.Place) && Gear.On(w, player).Keep is > 0 and var keep && Random.Shared.Next(100) < keep)
            w.Deed(player, "kept", row.Yours, 1, new { ante, foe = staked.Foe });
        else if (!won && !Starters.IsFree(row.Yours)
            && w.Copies(player, row.Yours).OrderByDescending(x => x.Id == staked.Copy).ThenByDescending(x => staked.Copies.Contains(x.Id)).ThenBy(x => x.Stored).FirstOrDefault() is { } lost)
        {
            card = lost.Name;
            w.Take(player, lost.Id, "lost");
            // It isn't gone: somebody has it now, just as it was.
            w.Deed(player, "lost", card, 1, new { creature = row.Rival, foe = staked.Foe, strength = staked.Strength, kind = staked.Kind, key = staked.Key, copy = lost });
        }
        w.Deed(player, "duel", row.Rival, 1, new { ante, won = (bool?)won, turns, strength = staked.Strength, deck = staked.DeckId, deckName = staked.DeckName, foe = staked.Foe, place = staked.Place, card, kind = staked.Kind, key = staked.Key });
        return true;
    });

    /// <summary>Nobody won: both keep their cards, but it was played.</summary>
    public void Draw(int player, int ante, int? turns) => Together(w =>
    {
        var row = w.Single<AnteRow>("update WorldAnte set MatchId = null output inserted.Rival, inserted.Yours, inserted.Theirs, inserted.Detail where AnteId = @ante and PlayerId = @player and Won is null and MatchId is not null", new { player, ante });
        if (row is null)
            return;
        var staked = row.Staked;
        Play(w, player, staked.Copies, false);
        w.Deed(player, "duel", row.Rival, 1, new { ante, won = (bool?)null, turns, strength = staked.Strength, deck = staked.DeckId, deckName = staked.DeckName, foe = staked.Foe, place = staked.Place, kind = staked.Kind, key = staked.Key });
    });

    /// <summary>A duel's worth of handling for each copy that was in the deck, and for the sleeves they are in.</summary>
    static void Play(Work w, int player, IReadOnlyList<int> played, bool won)
    {
        if (played.Count == 0)
            return;
        var copies = w.Copies(player).IntersectBy(played, x => x.Id).Select(x => new
        {
            player, x.Id, won = won ? 1 : 0,
            wear = Math.Min(Condition.Ruined, x.Wear + (Random.Shared.NextDouble() < Condition.Sleeves[x.Sleeve].Wear ? 1 : 0)),
            left = Math.Max(0, x.SleeveLeft - 1), sleeve = x.SleeveLeft > 1 ? x.Sleeve : 0,
        });
        w.Execute("update WorldCopy set Played += 1, Won += @won, Wear = @wear, Sleeve = @sleeve, SleeveLeft = @left where PlayerId = @player and CopyId = @Id", copies);
    }
}
