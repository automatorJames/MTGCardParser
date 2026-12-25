using MTGDuel.Server.Cards;

namespace MTGWorld.Server;

/// <summary>What came up on the hook. <see cref="Kind"/> is fish, junk, coins or card; a fish has a length, and <see cref="Record"/> says whether it is the longest yet.</summary>
public sealed record CatchView(string Kind, string Name, string Says, int Inches, bool Record, int Coins, string Card, PlayerView Player);
public sealed record RiddleView(int Riddle, string Text, IReadOnlyList<string> Choices, bool Pays, int Solved, int Of);
public sealed record Guess(int Riddle, int Choice);
public sealed record GuessView(bool Right, int Answer, string Says, int Coins, PlayerView Player);
public sealed record Question(int? Asked, string Words);
public sealed record WellView(string Card, bool Kept, PlayerView Player);
public sealed record SightView(bool First, int Coins, string Card, int Seen, PlayerView Player);

/// <summary>The small things by the road: fishing from a jetty, the scarecrow's riddles, the well, and the eighteen sights. What they pay is settled here.</summary>
public sealed class Toys(WorldStore store, WorldGame game, Market market, ICalendar calendar, Printings printings, CardPool pool) : IWorldModule
{
    /// <summary>A line can't be in the water twice at once. A card comes up now and then, and no more than one in so many minutes, and coins only while the fish aren't wary.</summary>
    public const int CastSeconds = 3, CardMinutes = 10, Wary = 12;
    public const int Sights = 18, SightCoins = 20, AllSights = 200, RiddleCoins = 8, WellCoins = 1;

    public string Key => "toys";
    readonly Random _chance = Random.Shared;

    public void Map(RouteGroupBuilder world)
    {
        var player = world.MapGroup("/players/{id:int}");
        player.MapPost("/fish", (int id) => Fish(id, _chance));
        player.MapGet("/riddle", (int id) => Riddle(id));
        player.MapPost("/riddle", (int id, Guess guess) => Answer(id, guess));
        player.MapPost("/well", (int id, Question question) => Ask(id, question, _chance));
        player.MapPost("/sights/{sight:int}", (int id, int sight) => See(id, sight, _chance));
    }

    public object View(int player) => store.Together(w => new
    {
        sights = Seen(w, player),
        caught = w.Scalar<int>("select count(*) from WorldDeed where PlayerId = @player and Kind = 'fish'", new { player }),
        longest = Longest(w, player),
        riddles = Solved(w, player).Count,
    });

    static IReadOnlyList<int> Seen(Work w, int player) => [.. w.Query<string>("select distinct Subject from WorldDeed where PlayerId = @player and Kind = 'sight'", new { player }).Select(int.Parse).Order()];
    static IReadOnlyList<int> Solved(Work w, int player) => [.. w.Query<string>("select distinct Subject from WorldDeed where PlayerId = @player and Kind = 'riddle'", new { player }).Select(int.Parse).Order()];
    static int Longest(Work w, int player) => w.Scalar<int>("select isnull(max(try_convert(int, json_value(Detail, '$.inches'))), 0) from WorldDeed where PlayerId = @player and Kind = 'fish'", new { player });

    void Need(int player)
    {
        if (store.Player(player) is null)
            throw new RefusedException("There is no such game.");
    }

    public CatchView Fish(int player, Random chance, DateTime? at = null)
    {
        Need(player);
        var now = at ?? DateTime.UtcNow;
        var view = store.Together(w =>
        {
            // Held, so that two hooks can't come up at once.
            w.Execute("update WorldPlayer set Coins = Coins where PlayerId = @player", new { player });
            var last = w.Scalar<DateTime?>("select max(At) from WorldDeed where PlayerId = @player and Kind = 'fish'", new { player });
            if (at is null && now - last < TimeSpan.FromSeconds(CastSeconds))
                throw new RefusedException("Your fishing line is in a knot. Wait a moment, and cast again.");
            int Since(string kind, int minutes) => w.Scalar<int>("select count(*) from WorldDeed where PlayerId = @player and Kind = 'fish' and At > @from and (@kind is null or json_value(Detail, '$.kind') = @kind)", new { player, kind, from = now.AddMinutes(-minutes) });
            var luck = chance.NextDouble();
            var wary = Since(null, 20) >= Wary;
            if (luck < 0.12 && Since("card", CardMinutes) == 0)
            {
                var rarity = chance.NextDouble() is var r && r < 0.8 ? 0 : r < 0.97 ? 1 : 2;
                var released = w.Released(player);
                if (market.Draw(chance, rarity, released, x => x.Price < Market.Precious) is { } card)
                {
                    w.Gain(player, new NewCopy(card.Name, "found", "the water, off a jetty", printings.Any(chance, card.Name, released), Condition.IsFoil(chance), chance.Next(12, 42)));
                    w.Deed(player, "fish", card.Name, 1, new { kind = "card" });
                    return new CatchView("card", card.Name, Water.Damp[chance.Next(Water.Damp.Length)], 0, false, 0, card.Name, null);
                }
            }
            if (luck < 0.25 && !wary)
            {
                var coins = chance.Next(2, 8);
                w.Coins(player, coins);
                w.Deed(player, "fish", "purse", 1, new { kind = "coins", coins });
                return new CatchView("coins", "Somebody\u2019s Purse", Water.Purses[chance.Next(Water.Purses.Length)], 0, false, coins, null, null);
            }
            if (luck < 0.52)
            {
                var junk = Water.Junk[chance.Next(Water.Junk.Length)];
                w.Deed(player, "fish", junk.Name, 1, new { kind = "junk" });
                return new CatchView("junk", junk.Name, junk.Says, 0, false, 0, null, null);
            }
            // The large ones are seldom.
            var fish = Water.Fish[(int)(Water.Fish.Length * Math.Pow(chance.NextDouble(), 1.6))];
            var inches = chance.Next(fish.Least, fish.Most + 1);
            var record = inches > Longest(w, player);
            w.Deed(player, "fish", fish.Name, 1, new { kind = "fish", inches });
            return new CatchView("fish", fish.Name, fish.Says, inches, record, 0, null, null);
        });
        return view with { Player = game.Now(player) };
    }

    /// <summary>The next one he hasn't been answered, or once there is none, any of them, for the love of it.</summary>
    public RiddleView Riddle(int player)
    {
        Need(player);
        var solved = store.Together(w => Solved(w, player));
        var left = Enumerable.Range(0, Riddles.All.Length).Except(solved).ToList();
        var next = left.Count > 0 ? left[0] : _chance.Next(Riddles.All.Length);
        return new(next, Riddles.All[next].Text, Riddles.All[next].Choices, left.Count > 0, solved.Count, Riddles.All.Length);
    }

    public GuessView Answer(int player, Guess guess)
    {
        Need(player);
        if (guess.Riddle < 0 || guess.Riddle >= Riddles.All.Length)
            throw new RefusedException("He never asked you that.");
        var riddle = Riddles.All[guess.Riddle];
        var right = guess.Choice == riddle.Answer;
        var coins = !right ? 0 : store.Together(w =>
        {
            w.Execute("update WorldPlayer set Coins = Coins where PlayerId = @player", new { player });
            if (Solved(w, player).Contains(guess.Riddle))
                return 0;
            w.Coins(player, RiddleCoins);
            w.Deed(player, "riddle", guess.Riddle.ToString(), 1, new { coins = RiddleCoins });
            return RiddleCoins;
        });
        return new(right, right ? riddle.Answer : -1, right ? riddle.Right : riddle.Wrong, coins, game.Now(player));
    }

    /// <summary>The well answers anything, always with the name of a card that is out, and hardly ever with the card.</summary>
    public WellView Ask(int player, Question question, Random chance)
    {
        Need(player);
        var released = store.Released(player);
        bool Can(CardValue x) => x is { Price: > 0, Joke: false } && calendar.IsOut(x.Name, released);
        var fit = (question.Asked is { } n && n >= 0 && n < Well.Answers.Length ? Well.Answers[n] : []).Select(market.Of).Where(Can).ToList();
        if (fit.Count == 0)
        {
            // It listens at least to what kind of thing is asked after.
            var kind = Well.KindOf(question.Words ?? "");
            fit = [.. market.Values.Where(x => Can(x) && (kind is null || (pool.Card(x.Name)?.TypeLine ?? "").Contains(kind)))];
            if (fit.Count == 0)
                fit = [.. market.Values.Where(Can)];
        }
        var card = fit.OrderBy(x => x.Name, StringComparer.Ordinal).ElementAt(chance.Next(fit.Count));
        var kept = card.Price <= 60 && chance.Next(30) == 0;
        store.Together(w =>
        {
            w.Coins(player, -WellCoins);
            if (kept)
                w.Gain(player, new NewCopy(card.Name, "found", "a well, which insisted", printings.Any(chance, card.Name, released), false, chance.Next(5, 30)));
            w.Deed(player, "well", card.Name, 1, new { kept, asked = question.Asked, coins = -WellCoins });
        });
        return new(card.Name, kept, game.Now(player));
    }

    /// <summary>One of the eighteen sights has been walked to: there is something in it the first time, and something more for the last of them.</summary>
    public SightView See(int player, int sight, Random chance)
    {
        Need(player);
        if (sight is < 0 or >= Sights)
            throw new RefusedException("There is nothing there.");
        var (first, coins, card, seen) = store.Together(w =>
        {
            w.Execute("update WorldPlayer set Coins = Coins where PlayerId = @player", new { player });
            var before = Seen(w, player);
            if (before.Contains(sight))
                return (false, 0, (string)null, before.Count);
            var last = before.Count + 1 == Sights;
            var pay = SightCoins + (last ? AllSights : 0);
            w.Coins(player, pay);
            w.Deed(player, "sight", sight.ToString(), 1, new { coins = pay });
            string prize = null;
            if (last && market.Draw(chance, 2, w.Released(player), x => x.Price < Market.Precious) is { } rare)
            {
                prize = rare.Name;
                w.Gain(player, new NewCopy(prize, "found", "the Society of Eighteen Sights", printings.Any(chance, prize, w.Released(player)), true));
            }
            return (true, pay, prize, before.Count + 1);
        });
        return new(first, coins, card, seen, game.Now(player));
    }
}
