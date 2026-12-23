namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Fugitive Codebreaker, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Fugitive Codebreaker</exampledoc>
[Fallback]
public class FugitiveCodebreakerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this cost is reduced by {1} for each instant and sorcery card in your graveyard"];

    // Its disguise cost {1} less for each instant and sorcery card in your graveyard.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CostModification(
            new Ir.SelfAbility(),
            new(["{1}"]),
            "Less",
            "TurnFaceUp",
            new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])],
                        Zone: new("Graveyard", You))))));
}
