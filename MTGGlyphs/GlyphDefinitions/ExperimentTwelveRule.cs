namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Experiment Twelve, held whole with what it means.</summary>
/// <exampledoc>Experiment Twelve</exampledoc>
[Fallback]
public class ExperimentTwelveRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature or another creature you control is turned face up, put +1/+1 counters on that creature equal to its power"];

    // Aphetto Runecaster's turned-face-up trigger on Aetherstorm Roc's self-or-another subject; counters by that creature's power.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.Union(
                [
                    ThisCard,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Other: true)],
                Ir.Connective.Or),
            ["IsTurnedFaceUp"]),
        new Ir.PutCounters(
            new Ir.Reference("#1", "that creature", "creature"),
            new("+1/+1", new Ir.CharacteristicOf(new Ir.Reference("#1", "its"), "Power"))));
}
