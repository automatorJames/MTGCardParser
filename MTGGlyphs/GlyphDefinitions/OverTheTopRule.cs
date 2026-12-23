namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Over the Top, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Over the Top</exampledoc>
/// <examplecapture>each player reveals a number of cards from the top of their library equal to the number of nonland permanents they control, puts all permanent cards they revealed this way onto the battlefield, and puts the rest into their graveyard</examplecapture>
[Fallback]
public class OverTheTopRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player reveals a number of cards from the top of their library equal to the number of nonland permanents they control, puts all permanent cards they revealed this way onto the battlefield, and puts the rest into their graveyard"];

    // Each player in turn reveals as many as they control nonland permanents; the permanent cards among them enter under that player's control, the rest go to their graveyard.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.PlayerDoes(
            Player(Ir.PlayerKind.EachPlayer),
            Steps(
                new Ir.Reveal(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                        new Ir.CountOf(
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent], [Not(CardType.Land)], YouControl))),
                        Binding: "#2")),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Permanent],
                            With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#2", "them"))])),
                    new("Battlefield")),
                new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])), new("Graveyard", You)))));
}
