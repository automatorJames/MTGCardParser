namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Call the Spirit Dragons, held whole with what it means.</summary>
/// <exampledoc>Call the Spirit Dragons</exampledoc>
[WholeLine]
public class CallTheSpiritDragonsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, for each color, put a +1/+1 counter on a dragon you control of that color. if you put +1/+1 counters on five dragons this way, you win the game"];

    // A counter on a dragon of each color; five different ones win.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CreatureType.Dragon], [ManaColor.White], YouControl),
                        1,
                        Binding: "#white")]),
            new Ir.PutCounters(new Ir.Reference("#white", "that dragon"), new("+1/+1", 1)),
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CreatureType.Dragon], [ManaColor.Blue], YouControl),
                        1,
                        Binding: "#blue")]),
            new Ir.PutCounters(new Ir.Reference("#blue", "that dragon"), new("+1/+1", 1)),
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CreatureType.Dragon], [ManaColor.Black], YouControl),
                        1,
                        Binding: "#black")]),
            new Ir.PutCounters(new Ir.Reference("#black", "that dragon"), new("+1/+1", 1)),
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CreatureType.Dragon], [ManaColor.Red], YouControl),
                        1,
                        Binding: "#red")]),
            new Ir.PutCounters(new Ir.Reference("#red", "that dragon"), new("+1/+1", 1)),
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CreatureType.Dragon], [ManaColor.Green], YouControl),
                        1,
                        Binding: "#green")]),
            new Ir.PutCounters(new Ir.Reference("#green", "that dragon"), new("+1/+1", 1)),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.CountOf(
                        new Ir.Union(
                            [
                                new Ir.Reference("#white", "that dragon"),
                                new Ir.Reference("#blue", "that dragon"),
                                new Ir.Reference("#black", "that dragon"),
                                new Ir.Reference("#red", "that dragon"),
                                new Ir.Reference("#green", "that dragon")])),
                    Ir.Comparison.GreaterOrEqual,
                    5),
                new Ir.GameOutcome(You, "Win"))));
}
