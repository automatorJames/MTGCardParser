using MTGRulesIR.Model;

namespace MTGRulesIR.Lowering;

/// <summary>
/// "Whenever equipped creature dies, you may pay X life, where X is its power. If you do, draw X cards" (Mask of Griselbrand), "look
/// at the top X cards of your library, where X is its power. You may put a permanent card with mana value X or less from among them
/// onto the battlefield" (Emergent Woodwurm): what X is holds to the end of the ability. It had been said of the one step it stands in,
/// and the steps after it had an X of 0: life was paid and nothing drawn.
/// </summary>
public static class StillX
{
    public static List<Ability> Restore(List<Ability> abilities, string text) =>
        // (A line with an {X} to pay has that X too, and whose a later one is isn't said.)
        text?.Contains("{x}", StringComparison.OrdinalIgnoreCase) == true || !abilities.SelectMany(NodeWalker.Nodes).Any(x => x is LetVariable) ? abilities
            : abilities.Select(ability => (Ability)SelfReferenceRepair.Rewrite(ability, node => node is Sequence sequence ? Widened(sequence) : node)).ToList();

    static Effect Widened(Sequence sequence)
    {
        for (var i = sequence.Steps.Count - 2; i >= 0; i--)
        {
            if (Defined(sequence.Steps[i]) is not { } name || sequence.Steps.ToList().FindLastIndex(x => Says(x, name)) is var last && last <= i)
                continue;
            var whole = With(sequence.Steps[i], [.. sequence.Steps.Skip(i + 1).Take(last - i)]);
            sequence = new Sequence([.. sequence.Steps.Take(i), whole, .. sequence.Steps.Skip(last + 1)]);
        }
        return sequence is { Steps: [var only] } ? only : sequence;
    }

    /// <summary>The variable a step defines, itself or behind the "if" a trigger asks again as it resolves (Tivash, Gloom Summoner).</summary>
    static string Defined(Effect step) => step switch
    {
        LetVariable { Effect: not (null or Delayed) } let => let.Name,
        Conditional { Then: { } then, Else: null } => Defined(then),
        _ => null,
    };

    static Effect With(Effect step, IReadOnlyList<Effect> rest) => step switch
    {
        LetVariable let => let with { Effect = new Sequence([.. let.Effect is Sequence { Steps: var steps } ? steps : [let.Effect], .. rest]) },
        Conditional conditional => conditional with { Then = With(conditional.Then, rest) },
        _ => step,
    };

    /// <summary>Whether a step says X without saying what it is.</summary>
    static bool Says(IrNode step, string name) =>
        step is not LetVariable own || own.Name != name
            ? NodeWalker.Nodes(step, x => x is not LetVariable let || let.Name != name).Any(x => x is Variable said && said.Name == name) : false;
}
