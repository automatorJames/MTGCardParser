using MTGDuel.Server.Cards;

namespace MTGWorld.Server;

public sealed record Smashed(string Kind);
/// <summary>What was in it: nothing, coins, junk, a card, or a splendid one. <see cref="Name"/> and <see cref="Says"/> are of whatever it is.</summary>
public sealed record SpillView(string What, int Coins, string Card, string Name, string Says, PlayerView Player);
public sealed record FeatherView(string Card, PlayerView Player);

/// <summary>
/// The things about the land that can be broken, and the feathers of a bird of paradise. Breaking is its own reward: there is a purse now and
/// then, but only so many to a day of the game, whatever is broken; a card seldom; and once in a long while one that shines.
/// </summary>
public sealed class Marvels(WorldStore store, WorldGame game, Market market, ICalendar calendar, Printings printings) : IWorldModule
{
    /// <summary>A day of the game is ten minutes of playing. The most purses in one, the least time between two cards, and between two splendid ones.</summary>
    public const int DayMinutes = 10, Purses = 4, MostCoins = 3, CardMinutes = 90, SplendidMinutes = 360;
    public const string Bird = "Birds of Paradise";

    public string Key => "marvels";
    readonly Random _chance = Random.Shared;

    public void Map(RouteGroupBuilder world)
    {
        world.MapPost("/players/{id:int}/smashed", (int id, Smashed it) => Smash(id, it, _chance));
        world.MapPost("/players/{id:int}/feather", (int id) => Feather(id, _chance));
    }

    public object View(int player) => store.Together(w => new { bird = Had(w, player) });

    static bool Had(Work w, int player) => w.Scalar<int>("select count(*) from WorldDeed where PlayerId = @player and Kind = 'feather'", new { player }) > 0;

    void Need(int player)
    {
        if (store.Player(player) is null)
            throw new RefusedException("There is no such game.");
    }

    /// <summary>What is in the next one, for whoever has had so many purses today, and may or may not have a card again yet.</summary>
    public static string Inside(Random chance, int purses, bool card, bool splendid) => chance.NextDouble() switch
    {
        < 0.0015 when splendid => "splendid",
        < 0.0165 when card => "card",
        >= 0.0165 and < 0.14 when purses < Purses => "coins",
        >= 0.14 and < 0.19 => "junk",
        _ => "nothing",
    };

    static readonly Dictionary<string, string[]> Where = new()
    {
        ["crate"] = ["Packed in straw, with somebody else’s address on it.", "It was under the straw. The straw was the expensive part."],
        ["barrel"] = ["It had been rolling around in there for years.", "It smells of pickles, and always will."],
        ["pumpkin"] = ["Among the seeds. Nobody will ask.", "It’s a little orange about the edges now."],
        ["pot"] = ["Somebody’s savings, from before savings were invented.", "It was at the very bottom, as things are."],
        ["puffball"] = ["When the cloud had gone, there it was.", "It takes a sneeze to find some things."],
        ["chime"] = ["It was inside the stone. Nobody knows how long, or how.", "The last note fell out, and this was wrapped in it."],
        ["snowman"] = ["He had been keeping it cool.", "It was under his hat all along."],
        ["egg"] = ["It ran on this. That explains a lot.", "Between two wheels, a little oily."],
        ["hive"] = ["The bees had filed it under H.", "It’s sticky, but it’s yours."],
    };
    public static readonly (string Name, string Says)[] Junk =
    [
        ("A Button", "Four holes. It must have belonged to a serious coat."), ("Half a Biscuit", "The better half."), ("A Very Small Key", "Somewhere there is a very small door."),
        ("A Note", "It says: “If you can read this, you broke my things.”"), ("A Cork", "Whatever it kept in is out."), ("Somebody’s Tooth", "It’s wooden. You hope that’s how it began."),
    ];

    public SpillView Smash(int player, Smashed it, Random chance, DateTime? at = null)
    {
        Need(player);
        if (it?.Kind is null || !Where.TryGetValue(it.Kind, out var lines))
            throw new RefusedException("There is nothing like that to break.");
        var now = at ?? DateTime.UtcNow;
        var view = store.Together(w =>
        {
            // Held, so that two can't be opened at once.
            w.Execute("update WorldPlayer set Coins = Coins where PlayerId = @player", new { player });
            int Since(string what, int minutes) => w.Scalar<int>("select count(*) from WorldDeed where PlayerId = @player and Kind = 'smashed' and Subject = @what and At > @from", new { player, what, from = now.AddMinutes(-minutes) });
            var what = Inside(chance, Since("coins", DayMinutes), Since("card", CardMinutes) == 0, Since("splendid", SplendidMinutes) == 0);
            var says = lines[chance.Next(lines.Length)];
            if (what is "card" or "splendid")
            {
                var released = w.Released(player);
                if (market.Draw(chance, what == "splendid" ? 2 : chance.Next(6) == 0 ? 1 : 0, released, x => x.Price < Market.Precious) is { } card)
                {
                    w.Gain(player, new NewCopy(card.Name, "found", $"a {Named(it.Kind)}, which had to be broken for it", printings.Any(chance, card.Name, released), what == "splendid", what == "splendid" ? 0 : chance.Next(5, 35)));
                    w.Deed(player, "smashed", what, 1, new { it.Kind, card = card.Name });
                    return new SpillView(what, 0, card.Name, card.Name, says, null);
                }
                what = "nothing";
            }
            if (what == "coins")
            {
                var coins = chance.Next(1, MostCoins + 1);
                w.Coins(player, coins);
                w.Deed(player, "smashed", what, 1, new { it.Kind, coins });
                return new SpillView(what, coins, null, "", says, null);
            }
            if (what == "junk")
            {
                var junk = Junk[chance.Next(Junk.Length)];
                return new SpillView(what, 0, null, junk.Name, junk.Says, null);
            }
            return new SpillView("nothing", 0, null, "", "", null);
        });
        return view with { Player = game.Now(player) };
    }

    static string Named(string kind) => kind switch { "chime" => "singing stone", "egg" => "clockwork egg", "hive" => "beehive", _ => kind };

    /// <summary>A feather has been picked up where the bird went over. The first of a game brings the bird's own card, and the others are for the book.</summary>
    public FeatherView Feather(int player, Random chance)
    {
        Need(player);
        var card = store.Together(w =>
        {
            w.Execute("update WorldPlayer set Coins = Coins where PlayerId = @player", new { player });
            if (Had(w, player) || !calendar.IsOut(Bird, w.Released(player)))
                return null;
            w.Gain(player, new NewCopy(Bird, "found", "the bird itself, by way of a feather", printings.Any(chance, Bird, w.Released(player)), false, 0));
            w.Deed(player, "feather", Bird, 1, new { card = Bird });
            return Bird;
        });
        return new(card, game.Now(player));
    }
}
