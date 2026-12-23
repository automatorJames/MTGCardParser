namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Descent into Madness, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Descent into Madness</exampledoc>
/// <examplecapture>put a despair counter on this enchantment, then each player exiles x permanents they control and/or cards from their hand, where x is the number of despair counters on this enchantment</examplecapture>
[Dependent]
public class DescentIntoMadnessEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put a despair counter on this enchantment, then each player exiles x permanents they control and/or cards from their hand, where x is the number of despair counters on this enchantment"];

    // At your upkeep, put a despair counter on this enchantment, then each player exiles X permanents they control and/or cards from hand.
    public Ir.IrNode Means => Steps(
        new Ir.PutCounters(ThisCard, new("despair", 1)),
        new Ir.PlayerDoes(
            Player(Ir.PlayerKind.EachPlayer),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Permanent, Ir.ObjectKind.Card], Zone: new("Battlefield/Hand", You)),
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Counter],
                                [new("despair", Vocabulary: "CounterKind")],
                                With: [new Ir.Related(Ir.Relation.On, ThisCard)])))))));
}
