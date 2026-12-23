namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Luxurious Locomotive, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Luxurious Locomotive</exampledoc>
[Dependent]
public class LuxuriousLocomotiveEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["create a treasure token for each creature that crewed it this turn"];

    // Counts creatures that crewed any vehicle this turn.
    public Ir.IrNode Means => new Ir.CreateTokens(
        new Ir.TokenSpec(Predefined: "Treasure"),
        1,
        new Ir.CountOf(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [CardType.Creature],
                    With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["CrewsAVehicle"]), "ThisTurn"))]))));
}
