namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Risen Executioner, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Risen Executioner</exampledoc>
[Fallback]
public class RisenExecutionerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may cast this creature from your graveyard if you pay {1} more to cast it for each other creature card in your graveyard"];

    // May cast from your graveyard; costs {1} more per other creature card in your graveyard while in your graveyard.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(new Ir.MayPlayFrom(You, [new("Cast", ThisCard)], new("Graveyard", You))),
            new Ir.StaticAbility(
                new Ir.CostModification(
                    ThisCard,
                    new(["{1}"]),
                    "More",
                    "Cast",
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You)),
                            Other: true))),
                new Ir.IsInZone(ThisCard, new("Graveyard", You)))]);
}
