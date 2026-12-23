namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Dargo, the Shipwrecker, held whole with what it means.</summary>
/// <exampledoc>Dargo, the Shipwrecker</exampledoc>
[Fallback]
public class DargoTheShipwreckerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this spell costs {2} less to cast for each permanent sacrificed this way and {2} less to cast for each other artifact or creature you've sacrificed this turn"];

    // As Torgaar, Famine Incarnate.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.CostModification(
                    ThisCard,
                    new(["{2}"]),
                    "Less",
                    "Cast",
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Those,
                            new([CardType.Artifact, CardType.Creature], [Ir.AffectedThisWay.SacrificedThisWay]))))),
            new Ir.StaticAbility(
                new Ir.CostModification(
                    ThisCard,
                    new(["{2}"]),
                    "Less",
                    "Cast",
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [CardType.Permanent],
                                With: [
                                    new Ir.ActedOn(You, "Sacrificed"),
                                    new Ir.QualifierChoice([CardType.Artifact, CardType.Creature])])))))]);
}
