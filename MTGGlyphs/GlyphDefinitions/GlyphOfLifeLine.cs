namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Glyph of Life, held whole with what it means.</summary>
/// <exampledoc>Glyph of Life</exampledoc>
[WholeLine]
public class GlyphOfLifeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose target wall creature. whenever that creature is dealt damage by an attacking creature this turn, you gain that much life"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Lasting(
            new Ir.Delayed(
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], [CombatState.Attacking]), Binding: "#2"),
                    ["DealsDamage"],
                    Other: new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], [CreatureType.Wall]), Binding: "#1")),
                new Ir.GainLife(You, new Ir.Special("ThatMuch"))),
            new Ir.UntilPhase(new("EndOfTurn"))));
}
