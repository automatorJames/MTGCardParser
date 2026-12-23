namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Roots of Life, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Roots of Life</exampledoc>
[Fallback]
public class RootsOfLifeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a land of the chosen type an opponent controls becomes tapped, you gain 1 life"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [CardType.Land],
                    Controller: new(Player(Ir.PlayerKind.AnyOpponent)),
                    With: [new Ir.OfChosen("OfTheChosenType")])),
            ["BecomesTapped"]),
        new Ir.GainLife(You, 1));
}
