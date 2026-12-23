namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Archmage Ascension, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Archmage Ascension</exampledoc>
/// <examplecapture>as long as this enchantment has six or more quest counters on it, if you would draw a card, you may instead search your library for a card, put that card into your hand, then shuffle</examplecapture>
[Fallback]
public class ArchmageAscensionRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as this enchantment has six or more quest counters on it, if you would draw a card, you may instead search your library for a card, put that card into your hand, then shuffle"];

    // With six or more quest counters, a draw may be a tutor instead.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(
                You,
                new Ir.Draw(You, 1),
                new Ir.HasCountersCondition(ThisCard, new("quest", 6, Bound: "OrMore"), Tense: "Has")),
            new Ir.Optional(
                new Ir.SearchLibrary(
                    You,
                    "Library",
                    [new Ir.ObjectSelector(Ir.Quantifier.Count, new(Zone: new("Library")), 1)],
                    Placement: new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                        new("Hand")),
                    Ending: new Ir.Shuffle()),
                You)));
}
