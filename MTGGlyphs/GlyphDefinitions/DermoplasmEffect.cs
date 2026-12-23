namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Dermoplasm, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Dermoplasm</exampledoc>
/// <examplecapture>you may put a creature card with a morph ability from your hand onto the battlefield face up</examplecapture>
[Dependent]
public class DermoplasmEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may put a creature card with a morph ability from your hand onto the battlefield face up"];

    public Ir.IrNode Means => new Ir.Optional(
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new([Ir.ObjectKind.Card], [CardType.Creature], With: [new Ir.HasKeywords(["Morph"])], Zone: new("Hand", You)),
                1),
            new("Battlefield")),
        You);
}
