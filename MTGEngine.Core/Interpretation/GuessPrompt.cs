using MTGRulesIR.Model;

namespace MTGEngine.Core;

/// <summary>What a player asked to guess is told: the statement with what was chosen for it, and nothing of what is hidden.</summary>
static class GuessPrompt
{
    public static string For(Condition statement, EffectContext ctx)
    {
        var chosen = ctx.Source is { } source ? Choices.Holder(ctx.State, source) : null;
        return statement switch
        {
            // "An opponent guesses whether the top card of your library is the chosen kind" (Gollum, Scheming Guide).
            TopCardIsChosenKind when chosen?.Choices is { } kinds => $"Guess: is the top card of your opponent's library a {(kinds.ContainsValue("land") ? "land" : "nonland")} card?",
            // "Target opponent guesses whether a card with that name is in your hand" (Liar's Pendulum).
            CompareCount { Count: CountOf { Of: ObjectSelector { Filter.With: { } with } } } when with.OfType<OfChosen>().Any() && chosen?.Chosen("CardName") is { } name => $"Guess: is a card named {name} in your opponent's hand?",
            // "That player guesses whether the card's mana value is greater than 4" (Master of Predicaments).
            CompareCount { Count: CharacteristicOf { Characteristic: "ManaValue" }, Comparison: Comparison.Greater } worth when Quantities.Evaluate(worth.Threshold, ctx) is { } than => $"Guess: is the chosen card's mana value greater than {than}?",
            _ => "Guess: is it so?",
        };
    }
}
