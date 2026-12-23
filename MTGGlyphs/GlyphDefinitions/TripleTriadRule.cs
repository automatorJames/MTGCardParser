namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Triple Triad, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Triple Triad</exampledoc>
/// <examplecapture>until end of turn, you may play the card you own exiled this way and each other card exiled this way with lesser mana value than it without paying their mana costs</examplecapture>
[Fallback]
public class TripleTriadRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["until end of turn, you may play the card you own exiled this way and each other card exiled this way with lesser mana value than it without paying their mana costs"];

    // One trigger: each player exiles their top card; until end of turn you may play, free, your own and each other one with lesser mana value than yours (none when you exiled nothing).
    public Ir.IrNode Means => new Ir.Lasting(
        new Ir.Optional(
            new Ir.PlayCard(
                You,
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], Controller: new(You, "Own"))),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Those,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [
                                    new Ir.CharacteristicCompared(
                                        "ManaValue",
                                        Ir.Comparison.Less,
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.Those,
                                            new([Ir.ObjectKind.Card], Controller: new(You, "Own"))),
                                        "ManaValue")]))]),
                Free: true),
            You),
        new Ir.UntilPhase(new("EndOfTurn")));
}
