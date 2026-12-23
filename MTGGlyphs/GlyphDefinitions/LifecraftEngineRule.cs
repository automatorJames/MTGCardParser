namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Lifecraft Engine, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Lifecraft Engine</exampledoc>
[Fallback]
public class LifecraftEngineRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each creature you control of the chosen type other than this vehicle gets +1/+1"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.Each,
                new([CardType.Creature], Controller: YouControl, With: [new Ir.OfChosen("OfTheChosenType")]),
                Other: true),
            1,
            1));
}
