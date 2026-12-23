namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Atalya, Samite Master, held whole with what it means.</summary>
/// <exampledoc>Atalya, Samite Master</exampledoc>
[WholeLine]
public class AtalyaSamiteMasterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{x}, {t}: choose one —"];

    // "Spend only white mana on x", said with each mode, holds for the cost.
    public Ir.IrNode Means => new Ir.ActivatedAbility([new Ir.PayMana(["{x}"], "White"), new Ir.TapSelf()], new Ir.ChooseModes("One"));
}
