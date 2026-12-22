using System.Text.RegularExpressions;
using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "It has "whenever this creature deals damage to an opponent, draw a card"" (Helm of the Ghastlord), "it gains haste and
/// "whenever this creature deals combat damage to a player or battle, create a Treasure token"" (Furnace Reins): a verb with nobody
/// named to do it is done by you. It had been done by the "it" of the words before the quotes, which is no player, and the engine
/// took whoever was at hand. "Destroy up to X target creatures …. They can't be regenerated" (Vile Requiem): they are the creatures
/// destroyed, and not the permanent whose ability it is.
/// </summary>
public static class UnsaidSubjects
{
    static readonly Regex _they = new(@"\bthey can't be regenerated\b", RegexOptions.IgnoreCase);

    public static List<Ability> Restore(List<Ability> abilities, string text)
    {
        var they = _they.IsMatch(text ?? "");
        return abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node switch
        {
            Draw { Player: Reference { Text: "it" } } draw => draw with { Player = new PlayerSelector(PlayerKind.You) },
            CreateTokens { Player: Reference { Text: "it" } } create => create with { Player = null },
            Sacrifice { Player: Reference { Text: "it" } } sacrifice => sacrifice with { Player = new PlayerSelector(PlayerKind.You) },
            Sequence sequence when they => Regenerated(sequence),
            _ => node,
        })).ToList();
    }

    static Effect Regenerated(Sequence sequence)
    {
        var at = sequence.Steps.ToList().FindIndex(x => x is CantBeRegenerated { Objects: Self });
        if (at < 1 || NodeWalker.Nodes(sequence.Steps[at - 1]).OfType<Destroy>().LastOrDefault() is not { Objects: ObjectSelector { Binding: { } destroyed } })
            return sequence;
        var steps = sequence.Steps.ToList();
        steps[at] = ((CantBeRegenerated)steps[at]) with { Objects = new Reference(destroyed, "they") };
        return new Sequence(steps);
    }
}
