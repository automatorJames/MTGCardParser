namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Lucy MacLean, Positively Armed, held whole with what it means.</summary>
/// <exampledoc>Lucy MacLean, Positively Armed</exampledoc>
[Fallback]
public class LucyMacleanPositivelyArmedRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["golden rule — whenever a token enters, you may have target player other than its controller create a token that's a copy of it, then you draw a card if an opponent created a token this way"];

    public Ir.IrNode Means => new Ir.FlavorAbility(
        "golden rule",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new(Qualifiers: [TokenWord.Token]), Binding: "#1"),
                ["EntersTheBattlefield"]),
            new Ir.Conditional(
                new Ir.IsKind(
                    new Ir.Reference("#1", "it"),
                    [CardType.Permanent],
                    Qualified: new([CardType.Permanent], Controller: YouControl)),
                new Ir.Optional(
                    Steps(
                        new Ir.CreateTokens(
                            new Ir.TokenCopy(new Ir.Reference("#1", "it")),
                            1,
                            Player: Player(Ir.PlayerKind.EachOpponent)),
                        new Ir.Draw(You, 1)),
                    You),
                new Ir.Optional(new Ir.CreateTokens(new Ir.TokenCopy(new Ir.Reference("#1", "it")), 1, Player: You), You))));
}
