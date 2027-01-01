namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Mangara's Tome, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Mangara's Tome</exampledoc>
[Dependent]
public class MangarasTomeEffect2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the next time you would draw a card this turn, instead put the top card of the exiled pile into its owner's hand"];

    // The next draw this turn takes the top card of the exiled pile instead: it was shuffled, so any of its cards, and nobody's choice.
    public Ir.IrNode Means => new Ir.Replacement(
        new Ir.WouldHappen(You, new Ir.Draw(You, 1)),
        new Ir.Instead(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Manner.AtRandom], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)], Zone: new("Exile")),
                    1),
                new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its"))))),
        new Ir.ThisTurn(),
        true);
}
