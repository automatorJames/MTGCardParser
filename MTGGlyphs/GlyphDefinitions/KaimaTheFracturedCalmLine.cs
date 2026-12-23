namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Kaima, the Fractured Calm, held whole with what it means.</summary>
/// <exampledoc>Kaima, the Fractured Calm</exampledoc>
[WholeLine]
public class KaimaTheFracturedCalmLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, goad each creature your opponents control that's enchanted by an aura you control. put a +1/+1 counter on kaima for each creature goaded this way. (until your next turn, the goaded creatures attack each combat if able and attack a player other than you if able"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        Steps(
            new Ir.KeywordAction(
                [new("Goad")],
                Objects: new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new(
                        [CardType.Creature],
                        Controller: new(Player(Ir.PlayerKind.EachOpponent)),
                        With: [
                            new Ir.Related(
                                Ir.Relation.HostOf,
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new([new("Aura", "EnchantmentType")], Controller: YouControl)))]))),
            new Ir.PutCounters(
                ThisCard,
                new(
                    "+1/+1",
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Those,
                            new([CardType.Creature], [new("GoadedThisWay", Vocabulary: "AffectedThisWay")])))))));
}
