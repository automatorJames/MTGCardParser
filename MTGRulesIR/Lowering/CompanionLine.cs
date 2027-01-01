using System.Globalization;
using System.Text.RegularExpressions;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Companion — each permanent card in your starting deck has mana value 2 or less. (…)" (702.139): the condition read from the line, which the engine judges the
/// starting deck by before the game. The reminder is the same on each of them, and a rule of the game.
/// </summary>
public static class CompanionLine
{
    static readonly Regex _line = new(
        @"^companion — (?:each (?<of>creature|permanent|nonland) card in your starting deck (?:is an? (?<types>[^.]+) card|has mana value (?<most>\d+) or less|has an (?<activated>activated ability)|has a (?<names>different name)|(?<shares>shares a card type))"
        + @"|your starting deck contains (?:only cards with (?:(?<parity>even|odd) mana values|mana value (?<least>\d+) or greater)(?<lands> and land cards)?|at least (?<twenty>twenty cards more) than the minimum deck size)"
        + @"|no card in your starting deck has more than one of the (?<symbol>same mana symbol) in its mana cost)\.",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>What the line asks of a deck; null where it isn't a companion's.</summary>
    public static Companion Read(string line)
    {
        if (line is null || _line.Match(line) is not { Success: true } read)
            return null;
        string Said(string group) => read.Groups[group] is { Success: true } found ? found.Value.ToLowerInvariant() : null;
        static ObjectFilter Cards(Qualifier of) => new([ObjectKind.Card], [of]);
        static Qualifier Type(string word, string vocabulary = "CardType", bool negated = false) => new(CultureInfo.InvariantCulture.TextInfo.ToTitleCase(word), negated, vocabulary);
        static ObjectFilter ManaValue(string bound, Comparison comparison) => new([ObjectKind.Card], With: [new CharacteristicBound(["ManaValue"], new Fixed(int.Parse(bound, CultureInfo.InvariantCulture)), comparison)]);

        var of = Said("of") is { } kind ? Cards(kind == "nonland" ? Type("land", negated: true) : Type(kind))
            // "Only cards with odd mana values and land cards": the lands may have any.
            : Said("lands") is not null ? Cards(Type("land", negated: true)) : null;
        ObjectFilter each = Said("types") is { } types ? new([ObjectKind.Card], With: [new QualifierChoice([.. Regex.Split(types, @",? or |, ").Select(x => Type(x, "CreatureType"))])])
            : Said("most") is { } most ? ManaValue(most, Comparison.LessOrEqual)
            : Said("least") is { } least ? ManaValue(least, Comparison.GreaterOrEqual)
            : Said("parity") is { } parity ? Cards(Type(parity, "ManaValueParity"))
            : Said("activated") is not null ? Cards(new("ActivatedAbility", Vocabulary: "AbilityPresence")) : null;
        DeckCondition? deck = Said("names") is not null ? DeckCondition.DifferentNames
            : Said("shares") is not null ? DeckCondition.SharedCardType
            : Said("symbol") is not null ? DeckCondition.NoManaSymbolTwice
            : Said("twenty") is not null ? DeckCondition.TwentyMoreThanTheMinimum : null;
        return new Companion(of, each, deck);
    }
}
