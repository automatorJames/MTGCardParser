namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Strong, the Brutish Thespian, held whole with what it means.</summary>
/// <exampledoc>Strong, the Brutish Thespian</exampledoc>
[Fallback]
public class StrongTheBrutishThespianRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you gain life rather than lose life from radiation"];

    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.PlayerCant(You, "LoseLifeFromRadiationButGainsIt"));
}
