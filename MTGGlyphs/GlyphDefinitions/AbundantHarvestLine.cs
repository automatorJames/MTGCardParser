namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Abundant Harvest, held whole with what it means.</summary>
/// <exampledoc>Abundant Harvest</exampledoc>
[WholeLine]
public class AbundantHarvestLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose land or nonland. reveal cards from the top of your library until you reveal a card of the chosen kind. put that card into your hand and the rest on the bottom of your library in a random order"];

    // As Abundance.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ChoiceOf(
            [
                Steps(
                    new Ir.RevealUntil(
                        You,
                        "Reveal",
                        new("Library", You),
                        new Ir.PlayerAction(
                            You,
                            "Reveal",
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [CardType.Land])))),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [CardType.Land])),
                        new("Hand", You)),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                        new("Library", You, "Bottom", "RandomOrder"))),
                Steps(
                    new Ir.RevealUntil(
                        You,
                        "Reveal",
                        new("Library", You),
                        new Ir.PlayerAction(
                            You,
                            "Reveal",
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [Not(CardType.Land)])))),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Not(CardType.Land)])),
                        new("Hand", You)),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                        new("Library", You, "Bottom", "RandomOrder")))]));
}
