namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Pendelhaven Elder, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Pendelhaven Elder</exampledoc>
[Dependent]
public class PendelhavenElderEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each 1/1 creature you control gets +1/+2 until end of turn"];

    public Ir.IrNode Means => new Ir.Pump(
        new Ir.ObjectSelector(
            Ir.Quantifier.Each,
            new(
                [CardType.Creature],
                Controller: YouControl,
                With: [
                    new Ir.CharacteristicBound(["Power"], 1, Ir.Comparison.Equal),
                    new Ir.CharacteristicBound(["Toughness"], 1, Ir.Comparison.Equal)])),
        1,
        2,
        Duration: new Ir.UntilPhase(new("EndOfTurn")));
}
