namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Mighty Servant of Leuk-o, held whole with what it means.</summary>
/// <exampledoc>Mighty Servant of Leuk-o</exampledoc>
[Fallback]
public class MightyServantOfLeukORule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this vehicle becomes crewed for the first time each turn, if it was crewed by exactly two creatures, it gains \"whenever this creature deals combat damage to a player, draw two cards\" until end of turn"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["BecomesCrewed"], Only: "FirstTimeEachTurn"),
        new Ir.Lasting(
            new Ir.GrantAbility(
                ThisCard,
                new Ir.TriggeredAbility(new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]), new Ir.Draw(You, 2))),
            new Ir.UntilPhase(new("EndOfTurn"))),
        new Ir.CompareCount(
            new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [CardType.Creature],
                        With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["CrewsAVehicle"]), "ThisTurn"))]))),
            Ir.Comparison.Equal,
            2));
}
