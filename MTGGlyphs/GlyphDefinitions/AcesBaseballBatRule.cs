namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Ace's Baseball Bat, held whole with what it means.</summary>
/// <exampledoc>Ace's Baseball Bat</exampledoc>
[Fallback]
public class AcesBaseballBatRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as equipped creature is attacking, it has first strike and must be blocked by a dalek if able"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        Steps(
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])),
                Keywords: [new("FirstStrike")]),
            new Ir.MustBlock(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Dalek])),
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])))),
        new Ir.ObjectIs(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])),
            [CombatState.Attacking],
            Tense: "Is"));
}
