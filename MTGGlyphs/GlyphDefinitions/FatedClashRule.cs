namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Fated Clash, held whole with what it means.</summary>
/// <exampledoc>Fated Clash</exampledoc>
[Fallback]
public class FatedClashRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may cast this spell as though it had flash if a creature is attacking and a creature is blocking"];

    // Scarring Memories' conditional flash, under the condition that there's an attacking creature and a blocking creature.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.And(
                [
                    new Ir.ThereAre(new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], [CombatState.Attacking]))),
                    new Ir.ThereAre(new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], [CombatState.Blocking])))]),
            new Ir.Optional(new Ir.CastAsThoughFlash(ThisCard), You)));
}
