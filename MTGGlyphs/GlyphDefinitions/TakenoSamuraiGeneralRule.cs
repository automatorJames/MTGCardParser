namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Takeno, Samurai General, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Takeno, Samurai General</exampledoc>
[Fallback]
public class TakenoSamuraiGeneralRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each other samurai creature you control gets +1/+1 for each point of bushido it has"];

    // Each instance of bushido it has, added up (Filters.CharacteristicValue).
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Creature], [CreatureType.Samurai], YouControl),
                Other: true,
                Binding: "#1"),
            1,
            1,
            PerEach: new Ir.CharacteristicOf(new Ir.Reference(null, "it"), "Bushido")));
}
