namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of The Master, Multiplied, held whole with what it means.</summary>
/// <exampledoc>The Master, Multiplied</exampledoc>
[Fallback]
public class TheMasterMultipliedRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["triggered abilities you control can't cause you to sacrifice or exile creature tokens you control"];

    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.TriggersCantRemove(new([CardType.Creature], [TokenWord.Token], YouControl)));
}
