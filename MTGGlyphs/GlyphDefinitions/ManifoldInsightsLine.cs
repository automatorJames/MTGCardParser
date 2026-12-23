namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Manifold Insights, held whole with what it means.</summary>
/// <exampledoc>Manifold Insights</exampledoc>
[WholeLine]
public class ManifoldInsightsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["reveal the top ten cards of your library. starting with the next opponent in turn order, each opponent chooses a different nonland card from among them. put the chosen cards into your hand and the rest on the bottom of your library in a random order"];

    // With one opponent, one card.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    10)),
            new Ir.ChooseEffect(
                Player(Ir.PlayerKind.AnyOpponent),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [Not(CardType.Land)],
                            With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "those"))]),
                        1)]),
            new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Those, new()), new("Hand", You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                new("Library", You, "Bottom", "RandomOrder"))));
}
