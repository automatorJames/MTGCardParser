namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Adrestia, held whole with what it means.</summary>
/// <exampledoc>Adrestia</exampledoc>
[WholeLine]
public class AdrestiaLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever ", Nib.This, " attacks, if an assassin crewed it this turn, draw a card. ", Nib.This, " becomes an assassin in addition to its other types until end of turn"];

    // The draw last: a leading condition would be read as the trigger's own.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.BecomesAspect(
                ThisCard,
                [CreatureType.Assassin],
                true,
                Duration: new Ir.UntilPhase(new("EndOfTurn")),
                Verb: "BecomesA"),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [CreatureType.Assassin],
                                With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["CrewsAVehicle"]), "ThisTurn"))]))),
                    Ir.Comparison.GreaterOrEqual,
                    1),
                new Ir.Draw(You, 1))));
}
