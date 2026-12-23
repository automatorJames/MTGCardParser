namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Hammerheim, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Hammerheim</exampledoc>
[Dependent]
public class HammerheimEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target creature loses all landwalk abilities until end of turn"];

    public Ir.IrNode Means => new Ir.Pump(
        new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature])),
        Keywords: [new("Landwalk")],
        Duration: new Ir.UntilPhase(new("EndOfTurn")),
        Remove: true);
}
