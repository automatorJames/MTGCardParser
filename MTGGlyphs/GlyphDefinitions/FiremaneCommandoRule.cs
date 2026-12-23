namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Firemane Commando, held whole with what it means.</summary>
/// <exampledoc>Firemane Commando</exampledoc>
[Fallback]
public class FiremaneCommandoRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever another player attacks with two or more creatures, they draw a card if none of those creatures attacked you"];

    // Judged as it resolves.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerAction(
            Player(Ir.PlayerKind.AnyOpponent),
            "AttackedWith",
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new([CardType.Creature]),
                new Ir.Bound(2, Ir.Comparison.GreaterOrEqual),
                Binding: "#1")),
        Steps(
            new Ir.Draw(You, 0),
            new Ir.Conditional(
                new Ir.Not(new Ir.Happened(new Ir.PlayerAction(Player(Ir.PlayerKind.AnyOpponent), "AttackedYou"), "ThisCombat")),
                new Ir.Draw(Player(Ir.PlayerKind.AnyOpponent), 1))));
}
