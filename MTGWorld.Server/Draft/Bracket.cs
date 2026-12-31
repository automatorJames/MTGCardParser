using System.Text.Json;
using System.Text.Json.Serialization;
using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

/// <summary>
/// Two seats playing each other in a round, for a place no worse than <see cref="Best"/> among <see cref="Of"/>. <see cref="How"/>
/// says how it was settled: "played", "judged" (by the look of the decks), "coin" or "left".
/// </summary>
public sealed class DraftTable
{
    public int A { get; set; }
    public int B { get; set; }
    public int Best { get; set; }
    public int Of { get; set; }
    public int[] Wins { get; set; } = [0, 0];
    public int? Winner { get; set; }
    public string How { get; set; }

    public bool Has(int seat) => A == seat || B == seat;
    public int Other(int seat) => A == seat ? B : A;
    [JsonIgnore] public int? Loser => Winner is { } w ? Other(w) : null;
}

/// <summary>
/// A tournament for eight, after a draft or with decks one has brought: three rounds in which everyone plays, the winners for the places above and
/// the losers for those below. Seat 0 is the player's. It is whole at any time: saved as json, and gone on with from there.
/// </summary>
public abstract class Bracket
{
    public const int Seats = 8, Matches = 3;

    public int Seed { get; set; }
    /// <summary>Games to a match: one, or the best of three.</summary>
    public int Games { get; set; }
    /// <summary>"playing" while there are rounds to play, and then "over"; a draft has others before that.</summary>
    public string Phase { get; set; }
    public List<List<DraftTable>> Rounds { get; set; } = [];
    /// <summary>The player's place, once it is settled: 1 to 8.</summary>
    public int? Place { get; set; }
    /// <summary>Whether the player has played out a match here, well or badly. Whoever goes home before that has left the others an empty chair.</summary>
    [JsonIgnore] public bool Played => Rounds.Count > 0 && Rounds[0].Exists(x => x.Has(0) && x.Winner is not null);
    /// <summary>The match the player is playing now, on the duel server's matches.</summary>
    public string Match { get; set; }
    /// <summary>The round that match is of. One that is over stays until the player gets up from it, and the next round may have been called by then.</summary>
    public int MatchRound { get; set; }
    /// <summary>Whether that match is still to be decided.</summary>
    [JsonIgnore] public bool Playing => Match is not null && MatchRound == Rounds.Count && Mine is { Winner: null };

    /// <summary>Like a hash of all of them, and the same on every run.</summary>
    protected static int HashOf(params int[] parts) => parts.Aggregate(17, (h, x) => unchecked((h * 31 + x) * 16777619 ^ (h >> 13)));

    public int SeedOf(int round, int table, int game) => HashOf(Seed, 1000 + round, table, game);

    /// <summary>The first round is called, everyone against whoever sits across.</summary>
    protected void Call()
    {
        Phase = "playing";
        Rounds.Add([.. Enumerable.Range(0, 4).Select(x => new DraftTable { A = x, B = x + 4, Best = 1, Of = 8 })]);
    }

    /// <summary>The round being played, or null.</summary>
    [JsonIgnore] public List<DraftTable> Now => Phase == "playing" ? Rounds[^1] : null;

    /// <summary>The table the player is at in this round.</summary>
    [JsonIgnore] public DraftTable Mine => Now?.Single(x => x.Has(0));

    public void Settle(DraftTable table, int winner, int won, int lost, string how)
    {
        if (table.Winner is not null)
            return;
        (table.Winner, table.How) = (winner, how);
        table.Wins = winner == table.A ? [won, lost] : [lost, won];
        if (table.Has(0) && Rounds.Count == Matches)
            Place = winner == 0 ? table.Best : table.Best + 1;
        if (Now is not { } round || round.Any(x => x.Winner is null))
            return;
        if (Rounds.Count == Matches)
        {
            Phase = "over";
            return;
        }
        // Neighbors play on: the winners for the better half of the places they were playing for, the losers for the other.
        Rounds.Add([.. round.Chunk(2).SelectMany(x => new DraftTable[]
        {
            new() { A = x[0].Winner.Value, B = x[1].Winner.Value, Best = x[0].Best, Of = x[0].Of / 2 },
            new() { A = x[0].Loser.Value, B = x[1].Loser.Value, Best = x[0].Best + x[0].Of / 2, Of = x[0].Of / 2 },
        }).OrderBy(x => x.Best)]);
    }

    /// <summary>The player's own table of this round is settled.</summary>
    public void Settle((bool Won, int For, int Against, string How) result) => Settle(Mine, result.Won ? 0 : Mine.Other(0), result.For, result.Against, result.How);

    /// <summary>The player goes home: during the tournament with the worst place they could still have had, and before their first match with none.</summary>
    public virtual void Leave()
    {
        if (Phase == "playing" && Played)
            Place ??= Standings().Single(x => x.Seat == 0).Worst;
        Phase = "over";
    }

    /// <summary>Everyone, the best placed first: by the places still open to them, and then the games they have won.</summary>
    public IReadOnlyList<(int Seat, int Won, int Lost, int Best, int Worst)> Standings()
    {
        var rows = Enumerable.Range(0, Seats).Select(seat =>
        {
            var (best, worst, won, lost) = (1, Seats, 0, 0);
            foreach (var x in Rounds.SelectMany(r => r).Where(x => x.Has(seat)))
            {
                (best, worst) = (x.Best, x.Best + x.Of - 1);
                if (x.Winner is not { } winner)
                    continue;
                if (winner == seat)
                    (won, worst) = (won + 1, x.Best + x.Of / 2 - 1);
                else
                    (lost, best) = (lost + 1, x.Best + x.Of / 2);
            }
            return (Seat: seat, Won: won, Lost: lost, Best: best, Worst: worst);
        });
        return [.. rows.OrderBy(x => x.Best + x.Worst).ThenByDescending(x => x.Won - x.Lost).ThenBy(x => x.Seat)];
    }

    static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
    public string Save() => JsonSerializer.Serialize(this, GetType(), Options);
    protected static T Load<T>(string text) where T : Bracket => JsonSerializer.Deserialize<T>(text, Options);

    // ---- What is shown of it --------------------------------------------------------------------------------------

    /// <summary>What someone at the table is called.</summary>
    protected abstract string NameOf(int seat);
    public string Called(int seat) => seat == 0 ? "You" : NameOf(seat);

    public IReadOnlyList<RoundView> RoundViews() => [.. Rounds.Select((x, i) => new RoundView(i + 1, [.. x.Select(t => new PairingView(t.A, t.B, Called(t.A), Called(t.B), t.Wins[0], t.Wins[1], t.Winner, t.How, Stake(t)))]))];
    public IReadOnlyList<StandingView> StandingViews() => Rounds.Count == 0 ? [] : [.. Standings().Select(x => new StandingView(x.Seat, Called(x.Seat), x.Seat == 0, x.Won, x.Lost, x.Best, x.Worst))];

    static string Stake(DraftTable x) => (x.Best, x.Of) switch
    {
        (_, 8) => "First round", (1, 4) => "Semifinal", (5, 4) => "For fifth to eighth", (1, 2) => "The final",
        (3, 2) => "For third", (5, 2) => "For fifth", _ => "For not coming last",
    };
}

/// <summary>Has the tables played that nobody watches.</summary>
public sealed class OtherTables(QuickGames games)
{
    // Those that are being played, or waiting for a thread to be: tournament, round and place in it.
    readonly System.Collections.Concurrent.ConcurrentDictionary<(int Of, int Round, int Table), bool> _playing = new();

    /// <param name="deck">What a seat plays.</param>
    /// <param name="settled">A table is done: its round and its place in it, who won (a seat), the games and how. It is told on another thread.</param>
    public void Play(int id, Bracket of, Func<int, IReadOnlyList<DeckEntry>> deck, Action<int, int, int, (int Won, int Lost, string How)> settled)
    {
        if (of.Now is not { } round)
            return;
        var number = of.Rounds.Count - 1;
        for (var n = 0; n < round.Count; n++)
        {
            var (at, table) = (n, round[n]);
            var key = (id, number, at);
            if (table.Has(0) || table.Winner is not null || !_playing.TryAdd(key, true))
                continue;
            var (a, b) = (deck(table.A), deck(table.B));
            games.Post(() =>
            {
                try
                {
                    var (winner, won, lost, how) = games.Play(a, b, of.Games, game => of.SeedOf(number, at, game));
                    settled(number, at, winner == 0 ? table.A : table.B, (won, lost, how));
                }
                catch (RefusedException)
                {
                    // It was left, or its player forgotten, meanwhile.
                }
                finally
                {
                    _playing.TryRemove(key, out _);
                }
            });
        }
    }
}
