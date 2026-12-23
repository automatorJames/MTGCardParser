namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Cosmos Charger, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Cosmos Charger</exampledoc>
[Fallback]
public class CosmosChargerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["foretelling cards from your hand costs {1} less and can be done on any player's turn"];

    // The {2} paid to foretell costs {1} less ("Foretelling", as against the foretell cost a card is later cast for), and foretelling may be done on any player's turn.
    public Ir.IrNode Means => new Ir.StaticAbility(
        Steps(
            new Ir.CostModification(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Ability], [new("Foretelling", Vocabulary: "Keyword")], new(You, "Activate"))),
                new(["{1}"]),
                "Less",
                "Pay"),
            new Ir.ActivateAnyTime(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Ability], [new("Foretelling", Vocabulary: "Keyword")])),
                true)));
}
