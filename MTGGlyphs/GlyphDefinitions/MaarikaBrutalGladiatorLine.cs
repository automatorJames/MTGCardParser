namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Maarika, Brutal Gladiator, held whole with what it means.</summary>
/// <exampledoc>Maarika, Brutal Gladiator</exampledoc>
[WholeLine]
public class MaarikaBrutalGladiatorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever maarika deals damage to a creature, if that creature was dealt excess damage this turn, that creature's controller sacrifices a noncreature, nonland permanent"];

    // The damaged creature's controller.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsDamageToACreature"]),
        new Ir.Sacrifice(
            new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference(null, "that creature")),
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Permanent], [Not(CardType.Creature), Not(CardType.Land)]))),
        new Ir.Happened(new Ir.ObjectEvent(new Ir.Reference(null, "that creature"), ["WasDealtExcessDamage"]), "ThisTurn"));
}
