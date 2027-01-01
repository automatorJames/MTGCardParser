using System.Text.RegularExpressions;

namespace MTGEngine.Core;

/// <summary>Identifies one game object - a card in any zone, a token, a copy - for the whole game, across zone changes.</summary>
public readonly record struct ObjectId(int Value)
{
    public override string ToString() => $"#{Value}";
}

public readonly record struct PlayerId(int Value)
{
    public override string ToString() => $"P{Value}";
}

/// <summary>An object or a player, as the thing a spell targets, damage goes to, or a reference points at.</summary>
/// <summary>Something a spell or ability can point at: an object, a player, or an activated or triggered ability on the stack (by its stack item's id).</summary>
public readonly record struct TargetRef(ObjectId? Object, PlayerId? Player, int? Ability = null)
{
    public static TargetRef Of(ObjectId id) => new(id, null);
    public static TargetRef Of(PlayerId id) => new(null, id);
    public static TargetRef OfAbility(int stackId) => new(null, null, stackId);
    public bool IsObject => Object is not null;
    public bool IsPlayer => Player is not null;
    public bool IsAbility => Ability is not null;
    public override string ToString() => Object?.ToString() ?? Player?.ToString() ?? (Ability is { } ability ? $"ability@{ability}" : "-");
}

/// <remarks><see cref="Outside"/>: a card a player owns outside the game (their sideboard), which "a card you own from outside the game" fetches; not in <see cref="GameState.Objects"/> until it's brought in.</remarks>
public enum Zone { Library, Hand, Battlefield, Graveyard, Stack, Exile, Command, Outside }

public enum Step { Untap, Upkeep, Draw, Main1, BeginCombat, DeclareAttackers, DeclareBlockers, CombatDamage, EndCombat, Main2, End, Cleanup }

public static class StepNames
{
    /// <summary>A step's or phase's name in words, as a person reads it: "Declare Blockers", "Main 1", "Combat Phase".</summary>
    public static string InWords(this Step step) => InWords(step.ToString());

    public static string InWords(string name) =>
        name is null ? null : string.Concat(name.Select((c, i) => i > 0 && (char.IsUpper(c) || char.IsDigit(c)) && char.IsLower(name[i - 1]) ? $" {c}" : c.ToString()));
}

public enum Color { White, Blue, Black, Red, Green }

public static class Colors
{
    public static readonly Color[] All = [Color.White, Color.Blue, Color.Black, Color.Red, Color.Green];

    public static Color? OfSymbol(string symbol) =>
        symbol.ToUpperInvariant() switch
        {
            "W" => Color.White,
            "U" => Color.Blue,
            "B" => Color.Black,
            "R" => Color.Red,
            "G" => Color.Green,
            _ => null,
        };

    public static Color? OfName(string name) =>
        name?.ToLowerInvariant() switch
        {
            "white" => Color.White,
            "blue" => Color.Blue,
            "black" => Color.Black,
            "red" => Color.Red,
            "green" => Color.Green,
            _ => null,
        };

    public static string BasicLandTypeOf(Color color) =>
        color switch { Color.White => "Plains", Color.Blue => "Island", Color.Black => "Swamp", Color.Red => "Mountain", _ => "Forest" };

    public static Color? OfBasicLandType(string subtype) =>
        subtype switch
        {
            "Plains" => Color.White,
            "Island" => Color.Blue,
            "Swamp" => Color.Black,
            "Mountain" => Color.Red,
            "Forest" => Color.Green,
            _ => null,
        };
}

/// <summary>
/// A mana cost: generic mana, colored mana by color, hybrid symbols (any one of their colors), X symbols, and
/// colorless-only mana ({C}), and snow mana ({S}: one mana from a snow source). Phyrexian symbols count as their color here.
/// <see cref="TwoOrColor"/> are the symbols like {2/U}: one mana of that color or two of any kind, each two toward the mana value.
/// </summary>
public sealed record ManaCost(int Generic, ImmutableDictionary<Color, int> Colored, ImmutableList<ImmutableArray<Color>> Hybrid, int X = 0, int Colorless = 0, int Snow = 0, ImmutableList<Color> TwoOrColor = null, Color? XColor = null,
    ImmutableList<ImmutableArray<Color>> Phyrexian = null, int Life = 0, ImmutableArray<Color> XColors = default)
{
    /// <summary>"You may spend other mana only as though it were colorless mana" (Celestial Dawn): mana of every color but this one pays for {C} too; null where none does.</summary>
    public Color? ColorlessBut { get; init; }

    /// <summary>What a {C} symbol of this cost may be paid with (null: colorless mana).</summary>
    public ImmutableArray<Color?> ForColorless => ColorlessBut is { } not ? [null, .. Colors.All.Where(x => x != not)] : [null];

    /// <summary>The {2/U}-like symbols; never null.</summary>
    public ImmutableList<Color> TwoOrColors => TwoOrColor ?? ImmutableList<Color>.Empty;

    /// <summary>
    /// The Phyrexian symbols, each with the colors it may be paid in ({B/P}: a black mana or 2 life; {G/W/P}: a green
    /// mana, a white mana or 2 life); never null. <see cref="Life"/> is the life a way of paying them takes.
    /// </summary>
    public ImmutableList<ImmutableArray<Color>> Phyrexians => Phyrexian ?? ImmutableList<ImmutableArray<Color>>.Empty;

    /// <summary>The colors of the symbols like {C/W}, paid with that color or with colorless mana (Ulalek, Fused Atrocity). Each is among <see cref="Colored"/> too.</summary>
    public ImmutableList<Color> OrColorless { get; init; } = [];

    /// <summary>The life a Phyrexian symbol is paid with in place of its mana.</summary>
    public const int PhyrexianLife = 2;

    /// <summary>Whether some symbol may be paid in more than one way ({2/U}, {B/P}): see <see cref="WaysToPay"/>.</summary>
    public bool HasAlternatives => TwoOrColors.Count > 0 || Phyrexians.Count > 0 || OrColorless.Count > 0;

    /// <summary>
    /// The ways this cost may be paid once each {2/U}-like symbol is taken as its color or as two generic mana, the ways
    /// that use the colors first; the cost itself when it has no such symbol.
    /// </summary>
    public IEnumerable<ManaCost> WaysToPay()
    {
        // {B/P}: each symbol as its color or as 2 life, the ways with the least life first; then the {2/U} symbols of each.
        if (Phyrexians.Count > 0)
        {
            var phyrexian = Phyrexians;
            return Enumerable.Range(0, 1 << Math.Min(phyrexian.Count, 10))
                .OrderBy(asLife => System.Numerics.BitOperations.PopCount((uint)asLife))
                .SelectMany(asLife =>
                {
                    var colored = Colored.ToBuilder();
                    var hybrid = Hybrid;
                    var life = Life;
                    for (var i = 0; i < phyrexian.Count; i++)
                        if ((asLife & 1 << i) != 0)
                            life += PhyrexianLife;
                        else if (phyrexian[i].Length == 1)
                            colored[phyrexian[i][0]] = colored.GetValueOrDefault(phyrexian[i][0]) + 1;
                        else
                            hybrid = hybrid.Add(phyrexian[i]);
                    return (this with { Colored = colored.ToImmutable(), Hybrid = hybrid, Phyrexian = null, Life = life }).WaysToPay();
                });
        }
        var symbols = TwoOrColors;
        if (symbols.Count == 0)
            return OrColorless.Count == 0 ? [this] : WithColorless();
        return Enumerable.Range(0, 1 << symbols.Count)
            .OrderByDescending(asColor => System.Numerics.BitOperations.PopCount((uint)asColor))
            .Select(asColor =>
            {
                var colored = Colored.ToBuilder();
                var generic = Generic;
                for (var i = 0; i < symbols.Count; i++)
                    if ((asColor & 1 << i) != 0)
                        colored[symbols[i]] = colored.GetValueOrDefault(symbols[i]) + 1;
                    else
                        generic += 2;
                return this with { Generic = generic, Colored = colored.ToImmutable(), TwoOrColor = null };
            })
            .SelectMany(way => way.OrColorless.Count == 0 ? [way] : way.WithColorless());
    }

    /// <summary>The ways this may be paid once each {C/W}-like symbol is taken as its color or as {C}, those with the most color first.</summary>
    IEnumerable<ManaCost> WithColorless()
    {
        var symbols = OrColorless;
        foreach (var asColorless in Enumerable.Range(0, 1 << symbols.Count).OrderBy(x => System.Numerics.BitOperations.PopCount((uint)x)))
        {
            var colored = Colored;
            var taken = symbols.Where((_, i) => (asColorless & 1 << i) != 0).ToList();
            foreach (var color in taken)
                colored = colored.GetValueOrDefault(color) > 1 ? colored.SetItem(color, colored[color] - 1) : colored.Remove(color);
            if (Colored.Values.Sum() - colored.Values.Sum() == taken.Count)
                yield return this with { Colored = colored, Colorless = Colorless + taken.Count, OrColorless = [] };
        }
    }

    public static readonly ManaCost Free = new(0, ImmutableDictionary<Color, int>.Empty, ImmutableList<ImmutableArray<Color>>.Empty);

    static readonly Regex _symbol = new(@"\{([^}]+)\}");

    public static ManaCost Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return Free;

        int generic = 0, x = 0, colorless = 0, snow = 0;
        var colored = ImmutableDictionary.CreateBuilder<Color, int>();
        var hybrid = ImmutableList.CreateBuilder<ImmutableArray<Color>>();
        var twoOrColor = ImmutableList.CreateBuilder<Color>();
        var phyrexian = ImmutableList.CreateBuilder<ImmutableArray<Color>>();
        var orColorless = ImmutableList.CreateBuilder<Color>();

        foreach (Match match in _symbol.Matches(text))
        {
            var symbol = match.Groups[1].Value.ToUpperInvariant();

            if (int.TryParse(symbol, out var amount))
                generic += amount;
            else if (symbol == "X")
                x++;
            else if (symbol == "C")
                colorless++;
            else if (symbol == "S")
                snow++;
            else if (symbol.Contains('/'))
            {
                var parts = symbol.Split('/').Select(Colors.OfSymbol).Where(c => c is not null).Select(c => c.Value).ToImmutableArray();
                // {2/U}: a blue mana or two of any kind.
                if (parts.Length == 1 && symbol.StartsWith("2/"))
                    twoOrColor.Add(parts[0]);
                // {B/P}: a black mana or 2 life; {G/W/P}: a green mana, a white mana or 2 life.
                else if (parts.Length > 0 && symbol.EndsWith("/P"))
                    phyrexian.Add(parts);
                else if (parts.Length == 1)
                {
                    colored[parts[0]] = colored.GetValueOrDefault(parts[0]) + 1;
                    if (symbol.StartsWith("C/"))
                        orColorless.Add(parts[0]);
                }
                else if (parts.Length > 1)
                    hybrid.Add(parts);
                else if (symbol.StartsWith("2/"))
                    generic += 2;
            }
            else if (Colors.OfSymbol(symbol) is { } color)
                colored[color] = colored.GetValueOrDefault(color) + 1;
        }

        return new ManaCost(generic, colored.ToImmutable(), hybrid.ToImmutable(), x, colorless, snow, twoOrColor.Count > 0 ? twoOrColor.ToImmutable() : null,
            Phyrexian: phyrexian.Count > 0 ? phyrexian.ToImmutable() : null) { OrColorless = orColorless.ToImmutable() };
    }

    public int ManaValue => Generic + Colorless + Colored.Values.Sum() + Hybrid.Count + Snow + 2 * TwoOrColors.Count + Phyrexians.Count;

    /// <summary>This cost with its snow symbols as generic mana, for paying from a pool the snow sources have just filled.</summary>
    public ManaCost SnowAsGeneric => Snow == 0 ? this : this with { Generic = Generic + Snow, Snow = 0 };

    public int ColoredCount => Colored.Values.Sum() + Hybrid.Count + TwoOrColors.Count + Phyrexians.Count;

    public bool IsFree => ManaValue == 0 && X == 0;

    /// <summary>This cost with each X worth <paramref name="x"/> generic mana, or that much of the one color X must be paid in ("spend only black mana on x").</summary>
    // XColors: X paid in any of those colors ("spend only black and/or red mana on x"), each as a hybrid symbol.
    public ManaCost WithX(int x) =>
        XColor is { } only
            ? this with { Colored = X * x > 0 ? Colored.SetItem(only, Colored.GetValueOrDefault(only) + X * x) : Colored, X = 0, XColor = null }
            : !XColors.IsDefaultOrEmpty
            ? this with { Hybrid = Hybrid.AddRange(Enumerable.Repeat(XColors, X * x)), X = 0, XColors = default }
            : this with { Generic = Generic + X * x, X = 0 };

    /// <summary>This cost and <paramref name="other"/> together: kicker, additional costs.</summary>
    public ManaCost Plus(ManaCost other)
    {
        var colored = Colored.ToBuilder();
        foreach (var (color, amount) in other.Colored)
            colored[color] = colored.GetValueOrDefault(color) + amount;
        return new ManaCost(Generic + other.Generic, colored.ToImmutable(), Hybrid.AddRange(other.Hybrid), X + other.X, Colorless + other.Colorless, Snow + other.Snow,
            TwoOrColors.Count + other.TwoOrColors.Count > 0 ? TwoOrColors.AddRange(other.TwoOrColors) : null, XColor ?? other.XColor,
            Phyrexians.Count + other.Phyrexians.Count > 0 ? Phyrexians.AddRange(other.Phyrexians) : null, Life + other.Life, XColors.IsDefaultOrEmpty ? other.XColors : XColors)
            { OrColorless = OrColorless.AddRange(other.OrColorless) };
    }

    /// <summary>
    /// This cost without <paramref name="other"/>'s symbols: what is left of a spell's cost once its mana cost isn't paid
    /// ("can be cast without paying its mana cost"), the kicker and other additions still due.
    /// </summary>
    public ManaCost Without(ManaCost other)
    {
        var colored = Colored.ToBuilder();
        foreach (var (color, amount) in other.Colored)
            if (colored.TryGetValue(color, out var had))
            {
                if (had > amount)
                    colored[color] = had - amount;
                else
                    colored.Remove(color);
            }
        static ImmutableList<ImmutableArray<Color>> Less(ImmutableList<ImmutableArray<Color>> from, IEnumerable<ImmutableArray<Color>> taken)
        {
            foreach (var symbol in taken)
                if (from.FindIndex(x => x.SequenceEqual(symbol)) is var at and >= 0)
                    from = from.RemoveAt(at);
            return from;
        }
        var twoOr = TwoOrColors.ToList();
        foreach (var color in other.TwoOrColors)
            twoOr.Remove(color);
        var phyrexian = Less(Phyrexians, other.Phyrexians);
        return new ManaCost(Math.Max(0, Generic - other.Generic), colored.ToImmutable(), Less(Hybrid, other.Hybrid), Math.Max(0, X - other.X), Math.Max(0, Colorless - other.Colorless),
            Math.Max(0, Snow - other.Snow), twoOr.Count > 0 ? twoOr.ToImmutableList() : null, X > other.X ? XColor : null, phyrexian.Count > 0 ? phyrexian : null, Life, X > other.X ? XColors : default)
            { OrColorless = other.OrColorless.Aggregate(OrColorless, (left, color) => left.Remove(color)) };
    }

    /// <summary>This cost with <paramref name="amount"/> more generic mana, or less when negative (never below none: reductions only take generic mana).</summary>
    public ManaCost AdjustGeneric(int amount) => this with { Generic = Math.Max(0, Generic + amount) };

    public override string ToString()
    {
        var parts = new List<string>();
        for (var i = 0; i < X; i++) parts.Add("{X}");
        if (Generic > 0) parts.Add($"{{{Generic}}}");
        for (var i = 0; i < Colorless; i++) parts.Add("{C}");
        for (var i = 0; i < Snow; i++) parts.Add("{S}");
        foreach (var color in Colors.All)
            for (var i = 0; i < Colored.GetValueOrDefault(color); i++)
                parts.Add((i < OrColorless.Count(x => x == color) ? "{C/" : "{") + Symbol(color) + "}");
        foreach (var option in Hybrid)
            parts.Add("{" + string.Join("/", option.Select(Symbol)) + "}");
        foreach (var color in TwoOrColors)
            parts.Add("{2/" + Symbol(color) + "}");
        foreach (var option in Phyrexians)
            parts.Add("{" + string.Join("/", option.Select(Symbol)) + "/P}");
        return parts.Count == 0 ? "{0}" : string.Concat(parts);
    }

    public static string Symbol(Color color) => color switch
    {
        Color.White => "W",
        Color.Blue => "U",
        Color.Black => "B",
        Color.Red => "R",
        _ => "G",
    };
}

/// <summary>Mana a player has available: by color, plus colorless.</summary>
// SnowColors: of mana spent, the colors snow sources made ("if {s} of any of that spell's colors was spent").
public sealed record ManaPool(ImmutableDictionary<Color, int> Colored, int Colorless = 0, int Snow = 0, ImmutableHashSet<Color> SnowColors = null)
{
    public static readonly ManaPool Empty = new(ImmutableDictionary<Color, int>.Empty);

    public int Total => Colored.Values.Sum() + Colorless;

    public bool IsEmpty => Total == 0;

    public ManaPool Add(Color color, int amount = 1) =>
        this with { Colored = Colored.SetItem(color, Colored.GetValueOrDefault(color) + amount) };

    public ManaPool AddColorless(int amount = 1) => this with { Colorless = Colorless + amount };

    /// <summary>This and the mana of <paramref name="other"/> (none for null).</summary>
    public ManaPool With(ManaPool other) => other is null ? this : other.Colored.Aggregate(AddColorless(other.Colorless), (pool, x) => pool.Add(x.Key, x.Value));

    /// <summary>What is left without the mana of <paramref name="other"/>, all of which is here.</summary>
    public ManaPool Without(ManaPool other) => other.IsEmpty ? this : other.Colored.Aggregate(AddColorless(-other.Colorless), (pool, x) => pool.Add(x.Key, -x.Value));

    public int Of(Color color) => Colored.GetValueOrDefault(color);

    /// <summary>The pool after paying <paramref name="cost"/>, or null when it can't: colored first, then hybrid, then generic from whatever's left (colorless first).</summary>
    public ManaPool Pay(ManaCost cost)
    {
        // {2/U}, {B/P}: each way the symbols may be taken, the colors first. (The pool pays the mana of a way; its life is the payer's.)
        if (cost.HasAlternatives)
            return cost.WaysToPay().Select(Pay).FirstOrDefault(x => x is not null);
        // The pool doesn't remember which mana came from snow sources.
        if (cost.Snow > 0)
            return null;
        var colored = Colored.ToBuilder();
        var colorless = Colorless;

        foreach (var (color, amount) in cost.Colored)
        {
            // An X of zero paid in one color leaves that color in the cost with nothing owed.
            if (amount <= 0)
                continue;
            if (colored.GetValueOrDefault(color) < amount)
                return null;
            colored[color] = colored[color] - amount;
        }

        foreach (var taken in ForHybrids(colored.ToImmutable(), cost.Hybrid))
            if (taken is { } color)
                colored[color] = colored[color] - 1;
            else
                return null;

        for (var i = Math.Min(colorless, cost.Colorless); i < cost.Colorless; i++)
        {
            if (cost.ForColorless.Where(x => x is { } c && colored.GetValueOrDefault(c) > 0).OrderByDescending(x => colored[x.Value]).FirstOrDefault() is not { } other)
                return null;
            colored[other] = colored[other] - 1;
        }
        colorless -= Math.Min(colorless, cost.Colorless);

        var generic = cost.Generic;
        var fromColorless = Math.Min(generic, colorless);
        colorless -= fromColorless;
        generic -= fromColorless;

        foreach (var color in Colors.All.OrderBy(c => colored.GetValueOrDefault(c)))
        {
            if (generic == 0)
                break;
            var take = Math.Min(generic, colored.GetValueOrDefault(color));
            colored[color] = colored.GetValueOrDefault(color) - take;
            generic -= take;
        }

        return generic == 0 ? new ManaPool(colored.ToImmutable(), colorless) : null;
    }

    /// <summary>
    /// Which color each hybrid symbol takes of <paramref name="colored"/>, null for one left unpaid, so that as many as can be are paid:
    /// {W}{U}{B}{G} pays {G/W}{G/U}{B/G}{R/G}, though a green mana taken for the first would leave none for the last.
    /// </summary>
    internal static ImmutableList<Color?> ForHybrids(ImmutableDictionary<Color, int> colored, ImmutableList<ImmutableArray<Color>> hybrid)
    {
        var left = colored.ToDictionary(x => x.Key, x => x.Value);
        var taken = new Color?[hybrid.Count];
        // A symbol takes the color there is most of; where all of its colors are taken, another symbol's, if that one can take another.
        // (A cost may have twenty of them: "spend only black and/or red mana on X".)
        bool Take(int symbol, HashSet<Color> asked)
        {
            foreach (var color in hybrid[symbol].OrderByDescending(x => left.GetValueOrDefault(x)))
            {
                if (!asked.Add(color))
                    continue;
                if (left.GetValueOrDefault(color) > 0)
                    left[color]--;
                else if (!Enumerable.Range(0, taken.Length).Any(other => other != symbol && taken[other] == color && Take(other, asked)))
                    continue;
                taken[symbol] = color;
                return true;
            }
            return false;
        }
        for (var symbol = 0; symbol < taken.Length; symbol++)
            Take(symbol, []);
        return [.. taken];
    }
}
