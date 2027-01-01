using Microsoft.AspNetCore.SignalR;
using MTGDuel.Server.Bots;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Hubs;
using MTGDuel.Server.Play;

namespace MTGWorld.Server;

/// <summary>
/// The matches the player plays in a tournament, on the duel server's own matches, as the duels on the road are
/// (<see cref="Duels"/>), but for no ante, with twenty life, and with what was drafted and left out as a sideboard. A match
/// is settled as it ends, whatever the player's screen does. One walked away from is put by and gone on with; one that is lost
/// with its server is begun again from the first game.
/// </summary>
public sealed class Tables
{
    readonly MatchRegistry _matches;

    /// <summary>A match has been decided: whether the player won, and the games.</summary>
    public event Action<string, (bool Won, int For, int Against, string How)> Over;

    /// <summary>What the matches here are called among all the matches of the server, by the name of the player's own seat.</summary>
    const string You = "You";

    public Tables(MatchRegistry matches)
    {
        _matches = matches;
        _matches.Ended += status =>
        {
            try
            {
                if (Result(status) is { } result)
                    Over?.Invoke(status.Id, result);
            }
            catch (Exception ex)
            {
                // The match's own thread mustn't fall over this; leaving the table settles it again.
                Console.WriteLine($"Match {status.Id} of a draft isn't settled: {ex.Message}");
            }
        };
    }

    /// <summary>Goes on with a match, or begins one if there is none or it is no longer to be found. Returns its id.</summary>
    public string Sit(string match, IReadOnlyList<DeckEntry> deck, IReadOnlyList<DeckEntry> side, DraftSeat foe, int games) => Sit(match, deck, side, foe.Name, foe.Who.Skill, foe.Deck, [], games, WorldGame.Least);

    /// <param name="fewest">The fewest cards a deck may have: sixty, but of a drafted one.</param>
    /// <param name="skill">How well the other plays, as with a mob (<see cref="Duels.Player"/>).</param>
    public string Sit(string match, IReadOnlyList<DeckEntry> deck, IReadOnlyList<DeckEntry> side, string foe, int skill, IReadOnlyList<DeckEntry> theirs, IReadOnlyList<DeckEntry> beside, int games, int fewest = Formats.Least)
    {
        if (match is not null && Find(match) is not null)
            return match;
        try
        {
            return _matches.Create(new MatchSetup(
                [new SeatSetup(You, true, null, null, Text(deck, side)), new SeatSetup(foe, false, Duels.Player(skill), null, Text(theirs, beside))], BestOf: games, PartOf: Aids.Game, Fewest: fewest)).Id;
        }
        catch (HubException ex)
        {
            throw new RefusedException(ex.Message);
        }
    }

    static string Text(IEnumerable<DeckEntry> main, IReadOnlyList<DeckEntry> side)
    {
        static string Lines(IEnumerable<DeckEntry> x) => string.Join("\n", x.Select(c => $"{c.Count} {c.Name}"));
        return side.Count == 0 ? Lines(main) : $"{Lines(main)}\nSideboard\n{Lines(side)}";
    }

    Match Find(string id)
    {
        try
        {
            return _matches.Get(id);
        }
        catch (HubException)
        {
            try
            {
                return _matches.Continue(id) ? _matches.Get(id) : null;
            }
            catch (HubException)
            {
                return null;
            }
        }
    }

    /// <summary>The player gets up. Returns how the match ended, or null if it hadn't; and whether there was one to get up from: one that is gone or broke down is nobody's loss.</summary>
    public (bool There, (bool Won, int For, int Against, string How)? Result) Leave(string match)
    {
        var status = Find(match)?.Status();
        _matches.Discard(match);
        return (status is { Phase: not "error" }, status is null ? null : Result(status));
    }

    /// <summary>The games of a match, as far as they have been played; with the one that is being played, as lost, if the player is getting up from it.</summary>
    public IReadOnlyList<GameResult> Games(string id, bool leaving)
    {
        if (Find(id) is not { } match)
            return [];
        var status = match.Status();
        return leaving && status.Phase == "playing" && status.GameNumber > status.Games.Count && match.FlushedLogName() is { } log
            ? [.. status.Games, new GameResult(status.GameNumber, 1, "You left the match", match.CurrentTurn, log)] : status.Games;
    }

    /// <summary>
    /// How a match ended, or null if it hasn't: one closed under the player, by a server that stops or tidies up, isn't over for that.
    /// One that neither won in as many games as they may play is settled by a coin.
    /// </summary>
    static (bool Won, int For, int Against, string How)? Result(MatchStatus status)
    {
        if (status.Phase != "over" || status.Games.Count == 0)
            return null;
        var (mine, theirs) = (status.Score[0], status.Score[1]);
        if (Math.Max(mine, theirs) >= status.BestOf / 2 + 1 && !status.Games[^1].Reason.EndsWith("left the match"))
            return (mine > theirs, Math.Max(mine, theirs), Math.Min(mine, theirs), "played");
        if (status.Games.Count < status.BestOf * 2)
            return null;
        var coin = mine != theirs ? mine > theirs : string.GetHashCode(status.Id, StringComparison.Ordinal) % 2 == 0;
        return (coin, Math.Max(mine, theirs), Math.Min(mine, theirs), "coin");
    }

    /// <summary>
    /// Puts by the matches of drafts that nobody has been at for a while, for their players to come back to.
    /// <paramref name="ours"/> says which those are.
    /// </summary>
    public void Tidy(DateTime now, Func<string, bool> ours)
    {
        foreach (var match in _matches.All.Where(x => _matches.Presence.Abandoned(x.Id, false, x.ActiveUtc, now) && ours(x.Id)).ToList())
            try
            {
                if (!_matches.SaveForLater(match.Id))
                    _matches.Discard(match.Id);
            }
            catch (HubException)
            {
                // Gone meanwhile.
            }
    }
}
