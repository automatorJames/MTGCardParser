namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rohgahh of Kher Keep, held whole with what it means.</summary>
/// <exampledoc>Rohgahh of Kher Keep</exampledoc>
[WholeLine]
public class RohgahhOfKherKeepLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, you may pay {r}{r}{r}. if you don't, tap rohgahh and all creatures named kobolds of kher keep, then an opponent gains control of them"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.Optional(new Ir.PayCost(new Ir.PayMana(["{r}", "{r}", "{r}"]), You), You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "DidNot"),
                Steps(
                    new Ir.Tap(
                        new Ir.Union(
                            [
                                ThisCard,
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new([CardType.Creature], With: [new Ir.Named("Kobolds of Kher Keep")]))])),
                    new Ir.GainControl(Player(Ir.PlayerKind.AnyOpponent), new Ir.ObjectSelector(Ir.Quantifier.Those, new()))))));
}
