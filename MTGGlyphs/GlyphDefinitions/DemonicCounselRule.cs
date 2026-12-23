namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Demonic Counsel, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Demonic Counsel</exampledoc>
/// <examplecapture>delirium — if there are four or more card types among cards in your graveyard, instead search your library for any card, put it into your hand, then shuffle</examplecapture>
[Fallback]
public class DemonicCounselRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["delirium — if there are four or more card types among cards in your graveyard, instead search your library for any card, put it into your hand, then shuffle"];

    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Delirium",
        new Ir.SpellAbility(
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.DistinctCount(
                        "CardTypes",
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You)))),
                    Ir.Comparison.GreaterOrEqual,
                    4),
                new Ir.Instead(
                    new Ir.SearchLibrary(
                        You,
                        "Library",
                        [new Ir.ObjectSelector(Ir.Quantifier.Count, new([Ir.ObjectKind.Card], Zone: new("Library")), 1)],
                        Placement: new Ir.ChangeZone(
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                            new("Hand", You)),
                        Ending: new Ir.Shuffle())))));
}
