using MTGRulesIR.Model;

namespace MTGEngine.Core;

/// <summary>"Replicate—pay {e}{e}{e}" (Reiterating Bolt), "replicate—tap an untapped Dalek you control" (Exterminate!): replicate costs that aren't mana, paid any number of times as the spell is cast.</summary>
public sealed partial class Game
{
    /// <summary>What is paid for each such cost of the spell, all its payments together, and how many they are. Nothing the mana needs (<paramref name="affords"/>) is tapped for one.</summary>
    IEnumerable<(Effect Action, int Times)> ReplicatesWithoutMana(GameObject spell, CardDefinition card, PlayerId player, int x, Func<bool> affords)
    {
        foreach (var keyword in card.Abilities.OfType<KeywordLine>().SelectMany(k => k.Keywords).Where(k => CardDefinition.Normalize(k.Keyword) == "Replicate" && k.Cost is not (null or MTGRulesIR.Model.PayMana)).ToList())
        {
            var cost = KeywordAbilities.CostOf(keyword.Cost) is ActionCost { Action: PayCost { Cost: PayMana paid, PerEach: null, Times: null } } ? paid : KeywordAbilities.CostOf(keyword.Cost);
            Effect Together(int times) => cost switch
            {
                PayMana { Symbols: { Count: > 0 } energy } when energy.All(IsEnergy) => new PayCost(new PayMana([.. Enumerable.Repeat(energy, times).SelectMany(e => e)])),
                ActionCost { Action: Tap { Objects: ObjectSelector { Count: null or Fixed } one } tap } =>
                    tap with { Objects = one with { Quantifier = Quantifier.Count, Count = new Fixed(times * ((one.Count as Fixed)?.Value ?? 1)), Binding = null } },
                _ => null,
            };
            bool Payable(Effect action) => action switch
            {
                PayCost { Cost: PayMana energy } => State.Player(player).Energy >= energy.Symbols.Count && affords(),
                MTGRulesIR.Model.Tap => TappedBy(action, spell, player, x) is { } tapped && FilledUp([], tapped.From, tapped.Count, affords) is not null,
                _ => false,
            };
            var times = 0;
            while (Payable(Together(times + 1)) && Decide(new YesNo(player, $"Pay replicate: {(cost is ActionCost { Action: { } act } ? Interpreter.Describe(act) : InWords(cost))} (paid {times} times so far)?")).Yes)
                times++;
            if (times > 0)
                yield return (Together(times), times);
        }
    }
}
