namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Master, Gallifrey's End, held whole with what it means.</summary>
/// <exampledoc>The Master, Gallifrey's End</exampledoc>
[WholeLine]
public class TheMasterGallifreysEndLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["make them pay — whenever a nontoken artifact creature you control dies, you may exile it. if you do, choose an opponent with the most life among your opponents. that player faces a villainous choice — they lose 4 life, or you create a token that's a copy of that card"];

    // One opponent, so the one with the most life.
    public Ir.IrNode Means => new Ir.FlavorAbility(
        "make them pay",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([CardType.Creature], [CardType.Artifact, Not(TokenWord.Token)], YouControl),
                    Binding: "#1"),
                ["Dies"]),
            Steps(
                new Ir.Optional(new Ir.Exile(new Ir.Reference("#1", "it")), You),
                new Ir.Conditional(
                    new Ir.OutcomeCondition(You, "Did"),
                    new Ir.ChoiceOf(
                        [
                            new Ir.LoseLife(Player(Ir.PlayerKind.EachOpponent), 4),
                            new Ir.CreateTokens(new Ir.TokenCopy(new Ir.Reference("#1", "that card")), 1)],
                        Chooser: Player(Ir.PlayerKind.EachOpponent))))));
}
