namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Faerie Artisans, held whole with what it means.</summary>
/// <exampledoc>Faerie Artisans</exampledoc>
[WholeLine]
public class FaerieArtisansLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a nontoken creature an opponent controls enters, create a token that's a copy of that creature except it's an artifact in addition to its other types. then exile all other tokens created with this creature"];

    // All but the one just made.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Creature], [Not(TokenWord.Token)], new(Player(Ir.PlayerKind.AnyOpponent))),
                Binding: "#1"),
            ["EntersTheBattlefield"]),
        Steps(
            new Ir.CreateTokens(
                new Ir.TokenCopy(
                    new Ir.Reference("#1", "that creature"),
                    Exceptions: [new Ir.Animate(new Ir.Reference(null, "it"), Types: ["Artifact"], InAddition: true)]),
                1),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [TokenWord.Token],
                        With: [
                            new Ir.Related(Ir.Relation.CreatedWith, ThisCard),
                            new Ir.Related(
                                Ir.Relation.OtherThan,
                                new Ir.ObjectSelector(Ir.Quantifier.Those, new([TokenWord.Token])))])))));
}
