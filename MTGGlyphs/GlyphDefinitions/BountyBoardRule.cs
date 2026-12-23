namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Bounty Board, held whole with what it means.</summary>
/// <exampledoc>Bounty Board</exampledoc>
[Fallback]
public class BountyBoardRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature with a bounty counter on it dies, each of its controller's opponents draws a card and gains 2 life"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Creature], With: [new Ir.WithCounters(new("bounty", 1))]),
                Binding: "#1"),
            ["Dies"]),
        new Ir.Conditional(
            new Ir.Controls(You, new Ir.Reference("#1", "it"), Tense: "Controlled"),
            Steps(new Ir.Draw(Player(Ir.PlayerKind.EachOpponent), 1), new Ir.GainLife(Player(Ir.PlayerKind.EachOpponent), 2)),
            Steps(new Ir.Draw(You, 1), new Ir.GainLife(You, 2))));
}
