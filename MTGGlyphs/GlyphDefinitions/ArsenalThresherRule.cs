namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Arsenal Thresher, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Arsenal Thresher</exampledoc>
[Fallback]
public class ArsenalThresherRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as this creature enters, you may reveal any number of other artifact cards from your hand"];

    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.Optional(
            new Ir.AsEventHappens(
                new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
                new Ir.Reveal(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [CardType.Artifact], Zone: new("Hand", You)),
                        new Ir.Special("AnyNumber"),
                        Other: true))),
            You));
}
