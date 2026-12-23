namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Collision of Realms, held whole with what it means.</summary>
/// <exampledoc>Collision of Realms</exampledoc>
[WholeLine]
public class CollisionOfRealmsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player shuffles all creatures they own into their library. each player who shuffled a nontoken creature into their library this way reveals cards from the top of their library until they reveal a creature card, then puts that card onto the battlefield and the rest on the bottom of their library in a random order"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.PlayerDoes(
            Player(Ir.PlayerKind.EachPlayer),
            Steps(
                new Ir.Conditional(
                    new Ir.CompareCount(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([CardType.Creature], [Not(TokenWord.Token)], new(You, "Own")))),
                        Ir.Comparison.GreaterOrEqual,
                        1),
                    Steps(
                        new Ir.ShuffleInto(
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: new(You, "Own"))),
                            new("Library", You)),
                        new Ir.RevealUntil(
                            You,
                            "Reveal",
                            new("Library", You),
                            new Ir.PlayerAction(
                                You,
                                "Reveal",
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new([Ir.ObjectKind.Card], [CardType.Creature]),
                                    Binding: "#3"))),
                        new Ir.ChangeZone(new Ir.Reference("#3", "that card"), new("Battlefield")),
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], [LeftoverCards.TheRest])),
                            new("Library", You, "Bottom", "RandomOrder"))),
                    new Ir.ShuffleInto(
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: new(You, "Own"))),
                        new("Library", You))))));
}
