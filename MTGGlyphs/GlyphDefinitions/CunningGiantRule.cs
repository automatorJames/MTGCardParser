namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Cunning Giant, held whole with what it means.</summary>
/// <exampledoc>Cunning Giant</exampledoc>
[Fallback]
public class CunningGiantRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if this creature is unblocked, you may have it assign its combat damage to a creature defending player controls"];

    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.AssignsDamageToADefendingCreature(ThisCard));
}
