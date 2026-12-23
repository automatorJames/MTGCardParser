namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Proft, Sinister Mastermind, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Proft, Sinister Mastermind</exampledoc>
[Fallback]
public class ProftSinisterMastermindRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["threshold — you can't cast this spell unless there are seven or more cards in your graveyard"];

    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Threshold",
        new Ir.StaticAbility(
            new Ir.CantPlay(You, "Cast", ThisCard),
            new Ir.CompareCount(
                new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You)))),
                Ir.Comparison.Less,
                7)));
}
