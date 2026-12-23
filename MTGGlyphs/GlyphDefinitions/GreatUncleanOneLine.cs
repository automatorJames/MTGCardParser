namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Great Unclean One, held whole with what it means.</summary>
/// <exampledoc>Great Unclean One</exampledoc>
[WholeLine]
public class GreatUncleanOneLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["reverberating summons — at the beginning of your end step, each opponent loses 2 life. then for each opponent who has less life than you, create a 1/3 black demon creature token named plaguebearer of nurgle"];

    // One opponent.
    public Ir.IrNode Means => new Ir.FlavorAbility(
        "reverberating summons",
        new Ir.TriggeredAbility(
            new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
            Steps(
                new Ir.LoseLife(Player(Ir.PlayerKind.EachOpponent), 2),
                new Ir.Conditional(
                    new Ir.CompareCount(
                        new Ir.LifeTotal(Player(Ir.PlayerKind.AnyOpponent)),
                        Ir.Comparison.Less,
                        new Ir.LifeTotal(You)),
                    new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Demon"], ["Black"], 1, 3, "Plaguebearer of Nurgle"), 1)))));
}
