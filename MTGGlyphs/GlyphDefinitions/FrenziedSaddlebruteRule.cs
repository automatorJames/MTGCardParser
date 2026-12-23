namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Frenzied Saddlebrute, held whole with what it means.</summary>
/// <exampledoc>Frenzied Saddlebrute</exampledoc>
[Fallback]
public class FrenziedSaddlebruteRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["all creatures can attack your opponents and planeswalkers your opponents control as though those creatures had haste"];

    // Two players: only your creatures can attack your opponent.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CanAsThough(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
            "Attack",
            "Haste",
            false));
}
