namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Circling Vultures, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Circling Vultures</exampledoc>
[Fallback]
public class CirclingVulturesRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may discard this card any time you could cast an instant"];

    // Discard it from hand at instant speed: an ability whose cost is the discard.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.ActionCost(new Ir.Discard(You, 1, new(With: [new Ir.Related(Ir.Relation.Is, ThisCard)])))],
        Steps());
}
