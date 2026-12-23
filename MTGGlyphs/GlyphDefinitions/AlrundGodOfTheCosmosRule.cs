namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Alrund, God of the Cosmos // Hakka, Whispering Raven, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Alrund, God of the Cosmos // Hakka, Whispering Raven</exampledoc>
[Fallback]
public class AlrundGodOfTheCosmosRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["alrund gets +1/+1 for each card in your hand and each foretold card you own in exile"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            ThisCard,
            1,
            1,
            PerEach: new Ir.CountOf(
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You))),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                [new("Foretold", Vocabulary: "CardState")],
                                new(You, "Own"),
                                Zone: new("Exile")))]))));
}
