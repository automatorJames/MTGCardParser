namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Zur's Weirding, held whole with what it means.</summary>
/// <exampledoc>Zur's Weirding</exampledoc>
[WholeLine]
public class ZursWeirdingLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a player would draw a card, they reveal it instead. then any other player may pay 2 life. if a player does, put that card into its owner's graveyard. otherwise, that player draws a card"];

    // Each draw is revealed first; the other player may pay 2 life to mill it instead.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(Player(Ir.PlayerKind.AnyPlayer), new Ir.Draw(Player(Ir.PlayerKind.AnyPlayer), 1)),
            new Ir.Instead(
                new Ir.PlayerDoes(
                    Player(Ir.PlayerKind.ThatPlayer),
                    Steps(
                        new Ir.Reveal(
                            You,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                                1,
                                Binding: "#5")),
                        new Ir.Optional(
                            new Ir.PayCost(new Ir.PayLife(2), Player(Ir.PlayerKind.EachOpponent)),
                            Player(Ir.PlayerKind.EachOpponent)),
                        new Ir.Conditional(
                            new Ir.OutcomeCondition(Player(Ir.PlayerKind.EachOpponent), "Did"),
                            new Ir.ChangeZone(new Ir.Reference("#5", "that card"), new("Graveyard")),
                            new Ir.Draw(You, 1)))))));
}
