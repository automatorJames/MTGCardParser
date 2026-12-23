namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of The Rollercrusher Ride, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>The Rollercrusher Ride</exampledoc>
/// <examplecapture>delirium — if a source you control would deal noncombat damage to a permanent or player while there are four or more card types among cards in your graveyard, it deals double that damage instead</examplecapture>
[Fallback]
public class TheRollercrusherRideRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["delirium — if a source you control would deal noncombat damage to a permanent or player while there are four or more card types among cards in your graveyard, it deals double that damage instead"];

    // Anthem of Rakdos's shape: the doubling as a standing replacement while the delirium count holds.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Delirium",
        new Ir.StaticAbility(
            new Ir.Replacement(
                new Ir.WouldHappen(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([SourceNoun.Source], Controller: YouControl), Binding: "#1"),
                    new Ir.DealDamage(
                        new Ir.Reference("#1", "it", "source"),
                        [
                            new(
                                null,
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new([Ir.ObjectKind.Permanent, Ir.ObjectKind.Player]),
                                    Binding: "#2"))],
                        Kind: "Noncombat")),
                new Ir.Instead(
                    new Ir.DealDamage(
                        new Ir.Reference("#1", "it", "source"),
                        [
                            new(
                                new Ir.Scaled(new Ir.Special("ThatMuch"), "Twice"),
                                new Ir.Reference("#2", "that permanent or player"))]))),
            new Ir.CompareCount(
                new Ir.DistinctCount(
                    "CardType",
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You)))),
                Ir.Comparison.GreaterOrEqual,
                4)));
}
