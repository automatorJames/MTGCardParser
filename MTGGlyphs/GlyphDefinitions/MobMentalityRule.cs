namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Mob Mentality, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Mob Mentality</exampledoc>
[Fallback]
public class MobMentalityRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever all non-wall creatures you control attack, enchanted creature gets +x/+0 until end of turn, where x is the number of attacking creatures"];

    // 'all non-wall creatures attack' written as attacking with them.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerAction(
            You,
            "AttackedWith",
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [Not(CreatureType.Wall)], YouControl))),
        new Ir.Pump(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
            new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [CombatState.Attacking]))),
            0,
            Duration: new Ir.UntilPhase(new("EndOfTurn"))));
}
