namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Invasive Surgery, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Invasive Surgery</exampledoc>
/// <examplecapture>delirium — if there are four or more card types among cards in your graveyard, search the graveyard, hand, and library of that spell's controller for any number of cards with the same name as that spell, exile those cards, then that player shuffles</examplecapture>
[Fallback]
public class InvasiveSurgeryRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["delirium — if there are four or more card types among cards in your graveyard, search the graveyard, hand, and library of that spell's controller for any number of cards with the same name as that spell, exile those cards, then that player shuffles"];

    // With delirium, exile every card named like the countered spell from its controller's graveyard, hand, and library.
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
                new Ir.SearchLibrary(
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that spell")),
                    "GraveyardHandAndLibrary",
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.SharesCharacteristic("Name", new Ir.Reference("#1", "that spell"))],
                                Zone: new("Library")),
                            new Ir.Special("AnyNumber"))],
                    Placement: new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found]))),
                    Ending: new Ir.Shuffle()))));
}
