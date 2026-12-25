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
    /// <param name="won">1 when the player won the game, 0 when they lost, 0.5 for a draw; null when it was never played to its end.</param>
    /// <param name="kind">Where the options' means come from when not from a search ("study": plans played to the end).</param>
    /// <param name="words">For each option of a study, what was made of its playouts before their end: <c>leaf</c>, the hand-made evaluation's word after the next turn, and others by name.</param>
    /// <param name="playouts">For each option, its playouts one by one, the same deal at the same place for every option.</param>
    /// <param name="more">What else is to be said of the decision, by name.</param>
    /// <param name="carriedOn">"other" when the words on the plan carried out (<c>leaf0</c>, <c>value0</c>) are of another deal than the playouts'.</param>
    public static string Line(SearchedDecision x, string game, int number, string own, string theirs, double? won, int turns, string teacher, string kind = null, IReadOnlyList<IReadOnlyList<(string Name, double? Word)>> words = null, string carriedOn = null,
        IReadOnlyList<IReadOnlyList<IReadOnlyDictionary<string, object>>> playouts = null, IReadOnlyDictionary<string, object> more = null)
    {
        var input = PolicyInput.Of(x.State, x.Player, x.Options.Select(o => o.Plan).ToList(), x.Actions);
        var line = new Dictionary<string, object>
        {
            ["v"] = 1, ["game"] = game, ["d"] = number, ["player"] = x.Player.Value, ["decks"] = new[] { own, theirs }, ["turn"] = input.Turn, ["step"] = input.Step.ToString(), ["own"] = input.Own,
        };
        Position(line, input);
        line["options"] = input.Options.Select((o, i) =>
        {
            var option = new Dictionary<string, object>
            {
                ["kind"] = o.Kind, ["card"] = o.Card, ["source"] = o.Source, ["ability"] = o.Ability, ["targets"] = o.Targets, ["attack"] = o.Attack, ["block"] = o.Block, ["mode"] = o.Mode,
                ["text"] = x.Options[i].Plan.Describe(x.State, x.Actions, x.Player), ["mean"] = Rounded(x.Options[i].Mean), ["n"] = x.Options[i].Rollouts,
            };
            foreach (var (name, word) in words?[i] ?? [])
                option[name] = Rounded(word);
            if (playouts is not null)
                option["playouts"] = playouts[i];
            return option;
        });
        foreach (var (key, value) in new Dictionary<string, object>
        {
            ["chosen"] = x.Chosen, ["prior"] = x.Prior, ["won"] = won, ["turns"] = turns, ["teacher"] = teacher,
        })
            line[key] = value;
        if (kind is not null)
            line["source_kind"] = kind;
        if (carriedOn is not null)
            line["leaf0deal"] = carriedOn;
        if (x.Explored)
            line["explored"] = true;
        foreach (var (key, value) in more ?? new Dictionary<string, object>())
            line[key] = value;
        return JsonSerializer.Serialize(line, _json);
    }

    /// <summary>
    /// Where a studied plan's playout stood after the next turn, as a line for training a judge of positions: the position from <paramref name="player"/>'s side,
    /// whether they won that playout, and the decision (<paramref name="number"/> of the game), plan and deal it came from; a deal is the same cards and luck for every plan of the decision.
    /// </summary>
    /// <param name="state">The position; null when the game was over by then: the line says only who won.</param>
    /// <param name="won">Null when it wasn't played to its end.</param>
    /// <param name="hand">What the hand-made evaluation made of it.</param>
    /// <param name="value">What a learned judge made of it, where there is one.</param>
    /// <param name="after">After how many turns past the decision's own, where a playout leaves more than one position.</param>
    public static string Leaf(GameState state, PlayerId player, string game, int number, int plan, int deal, double? won, double hand, double? value = null, int? after = null)
    {
        var line = new Dictionary<string, object> { ["v"] = 1, ["game"] = game, ["d"] = number, ["plan"] = plan, ["deal"] = deal, ["player"] = player.Value, ["won"] = won, ["hand"] = Rounded(hand) };
        if (value is not null)
            line["value"] = Rounded(value);
        if (after is not null)
            line["after"] = after;
        if (state is null || state.Over)
            line["over"] = true;
        else
        {
            var input = PolicyInput.Of(state, player, [], []);
            (line["turn"], line["step"], line["own"]) = (input.Turn, input.Step.ToString(), input.Own);
            Position(line, input);
        }
        return JsonSerializer.Serialize(line, _json);
    }

    static void Position(Dictionary<string, object> line, PolicyInput input)
    {
        line["stack"] = input.Stack.Select(s => s.Card);
        line["onstack"] = input.Stack.Select(s => new object[] { s.Card, s.Mine ? 1 : 0, s.Spell ? "spell" : "ability", s.Targets });
        line["combat"] = input.Combat.Select(c => new object[] { c.Attacker, c.Blockers });
        line["features"] = input.Features.Select(Short);
        line["rich"] = input.Rich.Select(Short);
        line["cards"] = input.Cards.Select(PositionCards.Row);
    }

    static double? Rounded(double? mean) => mean is { } value ? Math.Round(value, 4) : null;

    // (A model's single precision tells no more apart.)
    static double Short(double x) => Math.Round(x, 6);
}
