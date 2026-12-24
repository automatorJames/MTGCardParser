using System.Text.Encodings.Web;
using System.Text.Json;
using MTGEngine.Agents.Evaluation;
using MTGEngine.Core;

namespace MTGEngine.Agents.Search;

/// <summary>
/// A decision a search made (<see cref="SearchAgent.OnSearched"/>): the position, every plan it had with what its rollouts gave,
/// which was played, and which the fallback alone would have taken (null when it wasn't asked, or its action is no plan by itself).
/// </summary>
/// <param name="Options">The plans in the order they were tried; a plan whose rollouts all failed has no mean.</param>
/// <param name="Explored">Played for variety (<see cref="SearchOptions.Explore"/>), not as the search's choice.</param>
public sealed record SearchedDecision(GameState State, PlayerId Player, ImmutableList<LegalAction> Actions, IReadOnlyList<(Plan Plan, double? Mean, int Rollouts)> Options, int Chosen, int? Prior, bool Explored);

/// <summary>
/// Searched decisions as lines of JSON for training (the arena's <c>record=</c>): what a model reads at play (<see cref="PolicyInput"/>),
/// what the search made of each option, the choice, and who won. Fair: nothing is in a line that the player couldn't know, except
/// <c>decks[1]</c>, the opponent's deck, which is there for study and is no input for a model.
/// </summary>
public static class DecisionRecord
{
    static readonly JsonSerializerOptions _json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The line of a decision.</summary>
    /// <param name="won">1 when the player won the game, 0 when they lost, 0.5 for a draw.</param>
    public static string Line(SearchedDecision x, string game, int number, string own, string theirs, double won, int turns, string teacher)
    {
        var input = PolicyInput.Of(x.State, x.Player, x.Options.Select(o => o.Plan).ToList(), x.Actions);
        var line = new Dictionary<string, object>
        {
            ["v"] = 1, ["game"] = game, ["d"] = number, ["player"] = x.Player.Value, ["decks"] = new[] { own, theirs }, ["turn"] = input.Turn, ["step"] = input.Step.ToString(), ["own"] = input.Own,
            ["stack"] = input.Stack.Select(s => s.Card),
            ["onstack"] = input.Stack.Select(s => new object[] { s.Card, s.Mine ? 1 : 0, s.Spell ? "spell" : "ability", s.Targets }),
            ["combat"] = input.Combat.Select(c => new object[] { c.Attacker, c.Blockers }),
            ["features"] = input.Features.Select(Short), ["rich"] = input.Rich.Select(Short), ["cards"] = input.Cards.Select(PositionCards.Row),
            ["options"] = input.Options.Zip(x.Options, (o, searched) => new
            {
                kind = o.Kind, card = o.Card, source = o.Source, ability = o.Ability, targets = o.Targets, attack = o.Attack, block = o.Block, mode = o.Mode,
                text = searched.Plan.Describe(x.State, x.Actions, x.Player), mean = searched.Mean is { } mean ? Math.Round(mean, 4) : (double?)null, n = searched.Rollouts,
            }),
            ["chosen"] = x.Chosen, ["prior"] = x.Prior, ["won"] = won, ["turns"] = turns, ["teacher"] = teacher,
        };
        if (x.Explored)
            line["explored"] = true;
        return JsonSerializer.Serialize(line, _json);
    }

    // (A model's single precision tells no more apart.)
    static double Short(double x) => Math.Round(x, 6);
}
