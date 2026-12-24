namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of The Chain Veil, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>The Chain Veil</exampledoc>
/// <examplecapture>for each planeswalker you control, you may activate one of its loyalty abilities once this turn as though none of its loyalty abilities have been activated this turn</examplecapture>
[Dependent]
public class TheChainVeilEffect2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each planeswalker you control, you may activate one of its loyalty abilities once this turn as though none of its loyalty abilities have been activated this turn"];

    // One more loyalty activation for each of your planeswalkers this turn.
    public Ir.IrNode Means => new Ir.Optional(
        new Ir.ActivateTwice(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [Ir.ObjectKind.Ability],
                    [Ir.AbilityCategory.Loyalty],
                    With: [
                        new Ir.Related(
                            Ir.Relation.AbilityOf,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([CardType.Planeswalker], Controller: YouControl),
                                Binding: "#1"))])),
            new Ir.ThisTurn(),
            OneMore: true),
        You);
}
