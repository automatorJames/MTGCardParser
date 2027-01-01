using MTGRulesIR.Model;

namespace MTGEngine.Core;

/// <summary>"As an additional cost to cast this spell, sacrifice an artifact or creature with mana value x" (Nahiri's Sacrifice): x is that of something there is to give.</summary>
public sealed partial class Game
{
    /// <summary>The x's a spell may be cast for whose additional cost takes something "with mana value x", in order; null for any other spell.</summary>
    List<int> XsOfWhatIsGiven(GameObject spell, PlayerId player)
    {
        var costs = AdditionalCostsOf(spell.Card).ToList();
        if (!costs.Any(cost => MTGRulesIR.Lowering.NodeWalker.Nodes(KeywordAbilities.CostOf(cost)).Any(n =>
            n is CharacteristicBound { Comparison: Comparison.Equal, Value: Variable { Name: "X" or "x" } } bound && bound.Characteristics.Any(c => $"{c}" == "ManaValue"))))
            return null;
        return [.. State.All.Where(x => x.Controller == player || x.Owner == player).Select(x => x.ManaValue).Distinct().Order()
            .Where(x => costs.All(cost => AdditionalPayable(cost, player, spell.Id, x)))];
    }
}
