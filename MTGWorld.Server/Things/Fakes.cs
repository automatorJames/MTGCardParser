namespace MTGWorld.Server;

/// <summary>
/// Cards that aren't what they say they are. To put one into the world: <c>new NewCopy(name, "bought", from, Fake: true, Flaw: Fakes.Make(chance, craft))</c>.
/// The flaw is what is wrong with its picture, "kind:craft", and is all the client is ever told: with a craft of 0 anyone sees it who
/// looks, with 2 one has to know where. Whoever sells doubtful cards shows the flaw with the ware, so that a careful eye has its chance.
/// </summary>
public static class Fakes
{
    /// <summary>As the client draws them (src/cards/copies/flaws.ts).</summary>
    public static readonly string[] Kinds = ["mirror", "hue", "mustache", "typo", "font", "tilt"];
    public const int Finest = 2;

    public static string Make(Random chance, int craft) => $"{Kinds[chance.Next(Kinds.Length)]}:{Math.Clamp(craft, 0, Finest)}";
    public static int Craft(string flaw) => flaw?.Split(':') is [_, var x] && int.TryParse(x, out var craft) ? Math.Clamp(craft, 0, Finest) : 0;

    /// <summary>What one costs where they are sold: a tenth to a fifth of the real thing.</summary>
    public static int Asks(int price, string flaw) => Math.Max(3, (int)Math.Round(price * (0.1 + 0.05 * Craft(flaw))));

    /// <summary>How likely one in the deck is to be noticed in a duel with someone sharp-eyed, by its craft. The others notice nothing.</summary>
    public static readonly double[] Noticed = [0.2, 0.1, 0.04];

    /// <summary>What is paid besides the card and the duel, of what one has: a tenth of what it pretended to be worth.</summary>
    public static int Fine(int price, int coins) => Math.Min(coins, Math.Clamp(price / 10, 15, 150));

    /// <summary>What paper, ink and nerve come to for one made at the smith's bench.</summary>
    public static int Costs(int price) => Math.Clamp(20 + price / 25, 20, 150);

    /// <summary>How well one makes them who has made so many, and how often one comes out as nothing at all.</summary>
    public static int Practiced(int made) => made < 4 ? 0 : made < 12 ? 1 : 2;
    public static readonly double[] Spoiled = [0.25, 0.12, 0.05];
}
