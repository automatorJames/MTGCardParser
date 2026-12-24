namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Kytheon, Hero of Akros, held whole with what it means.</summary>
/// <exampledoc>Kytheon, Hero of Akros // Gideon, Battle-Forged</exampledoc>
[WholeLine]
public class KytheonHeroOfAkrosLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at end of combat, if kytheon and at least two other creatures attacked this combat, exile kytheon, then return him to the battlefield transformed under his owner's control"];

    // Those that attacked, whether or not they're still there: three with Kytheon among them.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndOfCombatStep", "End")),
        Steps(
            new Ir.Exile(ThisCard),
            new Ir.ChangeZone(
                ThisCard,
                new("Battlefield"),
                UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, ThisCard),
                States: ["Transformed"])),
        new Ir.And(
            [
                new Ir.Happened(new Ir.ObjectEvent(ThisCard, ["Attacked"]), "ThisCombat"),
                new Ir.Happened(
                    new Ir.PlayerAction(You, "AttackedWith", Count: new Ir.Bound(3, Ir.Comparison.GreaterOrEqual)),
                    "ThisCombat")]));
}
