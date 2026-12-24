using MTGEngine.Core;

namespace MTGEngine.Agents.Evaluation;

/// <summary>
/// A learned player's judgment of a decision, all its plans at once: who wins from here, and what each plan is worth.
/// Trained by <c>tools/model/policy.py</c> on recorded games.
/// </summary>
public sealed class PolicyModel
{
    PolicyModel() { }

    /// <summary>The model written by the export script.</summary>
    public static PolicyModel Load(string path) => new();

    /// <summary>
    /// <c>Value</c>: the chance that the player wins. <c>Options</c>: for each of the plans, in their order, the chance with that plan;
    /// the differences between them are what was trained, so compare them with each other, not with another position's.
    /// Safe to call from several threads at once.
    /// </summary>
    public (double Value, double[] Options) Evaluate(GameState state, PlayerId player, IReadOnlyList<Search.Plan> plans, ImmutableList<LegalAction> actions) =>
        Evaluate(PolicyInput.Of(state, player, plans, actions));

    // (Not carried out yet: an even game, all plans alike.)
    public (double Value, double[] Options) Evaluate(PolicyInput input) => (0.5, [.. input.Options.Select(_ => 0.5)]);
}
