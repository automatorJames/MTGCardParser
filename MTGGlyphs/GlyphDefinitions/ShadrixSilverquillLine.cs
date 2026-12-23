namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Shadrix Silverquill, held whole with what it means.</summary>
/// <exampledoc>Shadrix Silverquill</exampledoc>
[WholeLine]
public class ShadrixSilverquillLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of combat on your turn, you may choose two. each mode must target a different player"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(new Ir.PhaseEvent(new("CombatPhase", "Beginning", You)), new Ir.ChooseModes("One")),
            new Ir.Mode(
                Steps(
                    new Ir.CreateTokens(
                        new Ir.TokenSpec(["Creature"], ["Inkling"], ["White", "Black"], 2, 1, Keywords: [new("Flying")]),
                        1,
                        Player: You),
                    Steps(
                        new Ir.Draw(Player(Ir.PlayerKind.AnyOpponent), 1),
                        new Ir.LoseLife(Player(Ir.PlayerKind.AnyOpponent), 1)))),
            new Ir.Mode(
                Steps(
                    new Ir.CreateTokens(
                        new Ir.TokenSpec(["Creature"], ["Inkling"], ["White", "Black"], 2, 1, Keywords: [new("Flying")]),
                        1,
                        Player: You),
                    new Ir.PlayerDoes(
                        Player(Ir.PlayerKind.AnyOpponent),
                        new Ir.PutCounters(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Each,
                                new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                                Binding: "#2"),
                            new("+1/+1", 1))))),
            new Ir.Mode(
                Steps(
                    Steps(new Ir.Draw(You, 1), new Ir.LoseLife(You, 1)),
                    new Ir.CreateTokens(
                        new Ir.TokenSpec(["Creature"], ["Inkling"], ["White", "Black"], 2, 1, Keywords: [new("Flying")]),
                        1,
                        Player: Player(Ir.PlayerKind.AnyOpponent)))),
            new Ir.Mode(
                Steps(
                    Steps(new Ir.Draw(You, 1), new Ir.LoseLife(You, 1)),
                    new Ir.PlayerDoes(
                        Player(Ir.PlayerKind.AnyOpponent),
                        new Ir.PutCounters(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Each,
                                new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                                Binding: "#2"),
                            new("+1/+1", 1))))),
            new Ir.Mode(
                Steps(
                    new Ir.PlayerDoes(
                        You,
                        new Ir.PutCounters(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Each,
                                new([CardType.Creature], Controller: YouControl),
                                Binding: "#2"),
                            new("+1/+1", 1))),
                    new Ir.CreateTokens(
                        new Ir.TokenSpec(["Creature"], ["Inkling"], ["White", "Black"], 2, 1, Keywords: [new("Flying")]),
                        1,
                        Player: Player(Ir.PlayerKind.AnyOpponent)))),
            new Ir.Mode(
                Steps(
                    new Ir.PlayerDoes(
                        You,
                        new Ir.PutCounters(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Each,
                                new([CardType.Creature], Controller: YouControl),
                                Binding: "#2"),
                            new("+1/+1", 1))),
                    Steps(
                        new Ir.Draw(Player(Ir.PlayerKind.AnyOpponent), 1),
                        new Ir.LoseLife(Player(Ir.PlayerKind.AnyOpponent), 1)))),
            new Ir.Mode(Steps())]);
}
