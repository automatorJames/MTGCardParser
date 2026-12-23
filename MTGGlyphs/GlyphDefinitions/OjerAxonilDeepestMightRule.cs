namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ojer Axonil, Deepest Might // Temple of Power, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ojer Axonil, Deepest Might // Temple of Power</exampledoc>
/// <examplecapture>if a red source you control would deal an amount of noncombat damage less than ojer axonil's power to an opponent, that source deals damage equal to ojer axonil's power instead</examplecapture>
[Fallback]
public class OjerAxonilDeepestMightRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a red source you control would deal an amount of noncombat damage less than ojer axonil's power to an opponent, that source deals damage equal to ojer axonil's power instead"];

    // A red source's smaller noncombat damage to an opponent becomes Ojer's power.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([SourceNoun.Source], [ManaColor.Red], YouControl)),
                new Ir.DealDamage(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([SourceNoun.Source], [ManaColor.Red], YouControl)),
                    [
                        new(
                            new Ir.Bound(new Ir.CharacteristicOf(ThisCard, "Power"), Ir.Comparison.Less),
                            Player(Ir.PlayerKind.AnyOpponent))],
                    Kind: "Noncombat")),
            new Ir.Instead(
                new Ir.DealDamage(new Ir.Reference(null, "that source"), [new(new Ir.CharacteristicOf(ThisCard, "Power"), null)]))));
}
