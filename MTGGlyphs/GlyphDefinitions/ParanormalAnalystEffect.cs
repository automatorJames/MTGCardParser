namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Paranormal Analyst, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Paranormal Analyst</exampledoc>
[Dependent]
public class ParanormalAnalystEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put a card you put into your graveyard this way into your hand"];

    // The card manifesting dread put into the graveyard returns to hand.
    public Ir.IrNode Means => new Ir.ChangeZone(
        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You))),
        new("Hand"));
}
