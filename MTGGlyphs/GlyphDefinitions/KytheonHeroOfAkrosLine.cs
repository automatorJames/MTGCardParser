namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Kytheon, Hero of Akros, held whole with what it means.</summary>
/// <exampledoc>Kytheon, Hero of Akros // Gideon, Battle-Forged</exampledoc>
[WholeLine]
public class KytheonHeroOfAkrosLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at end of combat, if kytheon and at least two other creatures attacked this combat, exile kytheon, then return him to the battlefield transformed under his owner's control"];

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
                new Ir.CompareCount(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [CardType.Creature],
                                With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["Attacked"]), "ThisCombat"))]),
                            Other: true)),
                    Ir.Comparison.GreaterOrEqual,
                    2)]));
}
