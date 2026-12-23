namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Dusk Mangler, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Dusk Mangler</exampledoc>
[Fallback]
public class DuskManglerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as an additional cost to cast this spell, sacrifice a creature, discard a card, or pay 4 life"];

    public Ir.IrNode Means => new Ir.AdditionalCost(
        ThisCard,
        new Ir.CostChoice(
            [
                new Ir.ActionCost(new Ir.Sacrifice(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature])))),
                new Ir.ActionCost(new Ir.Discard(You, 1)),
                new Ir.PayLife(4)]));
}
