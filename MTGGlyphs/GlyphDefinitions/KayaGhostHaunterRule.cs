namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Kaya, Ghost Haunter, held whole with what it means.</summary>
/// <exampledoc>Kaya, Ghost Haunter</exampledoc>
[Fallback]
public class KayaGhostHaunterRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[0]: exile ", Nib.This, " haunting target creature for as long as that creature remains on the battlefield"];

    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        0,
        new Ir.ExileHaunting(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1")));
}
