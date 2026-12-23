namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Hofri Ghostforge, held whole with what it means.</summary>
/// <exampledoc>Hofri Ghostforge</exampledoc>
[WholeLine]
public class HofriGhostforgeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever another nontoken creature you control dies, exile it. if you do, create a token that's a copy of that creature, except it's a spirit in addition to its other types and it has \"when this token leaves the battlefield, return the exiled card to its owner's graveyard"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Creature], [Not(TokenWord.Token)], YouControl),
                Other: true,
                Binding: "#1"),
            ["Dies"]),
        Steps(
            new Ir.Exile(new Ir.Reference("#1", "it", "creature")),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                Steps(
                    new Ir.CreateTokens(
                        new Ir.TokenCopy(
                            new Ir.Reference("#1", "that creature", "creature"),
                            Exceptions: [new Ir.Animate(new Ir.Reference(null, "it"), Subtypes: ["Spirit"], InAddition: true)]),
                        1),
                    new Ir.Delayed(
                        new Ir.ObjectEvent(
                            new Ir.ObjectSelector(Ir.Quantifier.Those, new([TokenWord.Token])),
                            ["LeavesTheBattlefield"]),
                        new Ir.ChangeZone(
                            new Ir.Reference("#1", "that card"),
                            new("Graveyard", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "that card")))))))));
}
