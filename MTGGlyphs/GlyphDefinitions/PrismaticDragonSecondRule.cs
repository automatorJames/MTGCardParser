namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Prismatic Dragon, held whole with what it means.</summary>
/// <exampledoc>Prismatic Dragon</exampledoc>
[Fallback]
public class PrismaticDragonSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}: ", Nib.This, " becomes a random color permanently"];

    public Ir.IrNode Means => new Ir.ActivatedAbility([new Ir.PayMana(["{2}"])], new Ir.ChooseEffect(You, ["Color"], AtRandom: true));
}
