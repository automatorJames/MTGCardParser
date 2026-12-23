namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Localized Destruction, held whole with what it means.</summary>
/// <exampledoc>Localized Destruction</exampledoc>
[WholeLine]
public class LocalizedDestructionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you get {e} (an energy counter), then you may pay one or more {e}. if you do, each creature you control with power equal to the amount of {e} paid this way gains indestructible until end of turn"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.GetEnergy(You, 1),
            new Ir.Optional(new Ir.PayCost(new Ir.PayAnyAmount("Energy"), You), You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.Pump(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [CardType.Creature],
                            Controller: YouControl,
                            With: [new Ir.CharacteristicBound(["Power"], new Ir.Special("ThatMuch"), Ir.Comparison.Equal)])),
                    Keywords: [new("Indestructible")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn"))))));
}
