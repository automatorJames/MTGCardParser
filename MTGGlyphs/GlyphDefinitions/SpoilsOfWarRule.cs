namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Spoils of War, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Spoils of War</exampledoc>
[Fallback]
public class SpoilsOfWarRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["x is the number of artifact and/or creature cards in an opponent's graveyard as you cast this spell"];

    // X is fixed as cast: artifact and/or creature cards in the (two-player: only) opponent's graveyard.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.LetVariable(
            Steps(),
            "X",
            new Ir.Bound(
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.QualifierChoice([CardType.Artifact, CardType.Creature])],
                            Zone: new("Graveyard", Player(Ir.PlayerKind.EachOpponent))))),
                Ir.Comparison.Equal)));
}
