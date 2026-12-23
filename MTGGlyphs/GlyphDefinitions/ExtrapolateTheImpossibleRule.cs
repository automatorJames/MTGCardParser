namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Extrapolate the Impossible, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Extrapolate the Impossible</exampledoc>
[TokenizationOrder(-9)]
public class ExtrapolateTheImpossibleRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may reveal exactly two cards you own with different names from outside the game"];

    // Revealed from outside the game: nothing there in a simulated game.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Optional(
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        Controller: new(You, "Own"),
                        With: [new Ir.Distinct("Name")],
                        Zone: new("OutsideTheGame")),
                    2)),
            You));
}
