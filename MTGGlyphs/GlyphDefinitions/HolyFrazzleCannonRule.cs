namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Holy Frazzle-Cannon, held whole with what it means.</summary>
/// <exampledoc>Holy Frazzle-Cannon</exampledoc>
[Fallback]
public class HolyFrazzleCannonRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever equipped creature attacks, put a +1/+1 counter on that creature and each other creature you control that shares a creature type with it"];

    // The attacker and its kin.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped]), Binding: "#1"),
            ["Attacks"]),
        Steps(
            new Ir.PutCounters(new Ir.Reference("#1", "it", "creature"), new("+1/+1", 1)),
            new Ir.PutCounters(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [CardType.Creature],
                        [Ir.Distinction.Other],
                        YouControl,
                        [new Ir.SharesCharacteristic("CreatureType", new Ir.Reference("#1", "it", "creature"))]),
                    Binding: "#2"),
                new("+1/+1", 1))));
}
