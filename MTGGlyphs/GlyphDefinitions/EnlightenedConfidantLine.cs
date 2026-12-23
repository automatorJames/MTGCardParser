namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Enlightened Confidant, held whole with what it means.</summary>
/// <exampledoc>Enlightened Confidant</exampledoc>
[WholeLine]
public class EnlightenedConfidantLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, if you gained life this turn, surveil 1. if you put a card with mana value less than or equal to the amount of life you gained this turn into your graveyard this way, put that card into your hand"];

    // The surveilled card comes back if its mana value is at most the life gained this turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        new Ir.Conditional(
            new Ir.Happened(new Ir.NamedEvent("YouGainedLife"), "ThisTurn"),
            Steps(
                new Ir.KeywordAction([new("Surveil", 1)]),
                new Ir.Conditional(
                    new Ir.And(
                        [
                            new Ir.CompareCount(
                                new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card]))),
                                Ir.Comparison.GreaterOrEqual,
                                1),
                            new Ir.CompareCount(
                                new Ir.CharacteristicOf(
                                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])),
                                    "ManaValue"),
                                Ir.Comparison.LessOrEqual,
                                new Ir.DamageOrLifeTotal("Life", "Gained", You, "ThisTurn"))]),
                    new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])), new("Hand", You))))));
}
