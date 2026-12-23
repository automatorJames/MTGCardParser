namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Become the Pilot, held whole with what it means.</summary>
/// <exampledoc>Become the Pilot</exampledoc>
[Fallback]
public class BecomeThePilotRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted creature gets +2/+2 and can't be blocked unless it's attacking its owner or a permanent its owner controls"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        Steps(
            new Ir.Pump(new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])), 2, 2),
            new Ir.CombatRestriction(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])),
                ["BeBlocked"],
                If: new Ir.Not(
                    new Ir.AttackingItsOwner(
                        new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])))))));
}
