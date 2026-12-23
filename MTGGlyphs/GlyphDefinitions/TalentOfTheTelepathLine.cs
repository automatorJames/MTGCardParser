namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Talent of the Telepath, held whole with what it means.</summary>
/// <exampledoc>Talent of the Telepath</exampledoc>
[WholeLine]
public class TalentOfTheTelepathLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target opponent reveals the top seven cards of their library. you may cast an instant or sorcery spell from among them without paying its mana cost. then that player puts the rest into their graveyard"];

    // With spell mastery, cast up to two of the revealed instants and sorceries free instead of one.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                new Ir.Reveal(
                    new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.ThatPlayer))),
                        7))),
            new Ir.SpellAbility(
                new Ir.Conditional(
                    new Ir.CountCondition(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery], Ir.Connective.AndOr)],
                                Zone: new("Graveyard", You))),
                        Ir.Comparison.GreaterOrEqual,
                        2),
                    new Ir.Optional(
                        new Ir.PlayCard(
                            You,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [Ir.ObjectKind.Spell],
                                    [FromAmongCards.AmongThem],
                                    With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])]),
                                2,
                                true),
                            Free: true),
                        You),
                    new Ir.Optional(
                        new Ir.PlayCard(
                            You,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [Ir.ObjectKind.Spell],
                                    [FromAmongCards.AmongThem],
                                    With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])]),
                                1),
                            Free: true),
                        You))),
            new Ir.SpellAbility(
                new Ir.PlayerDoes(
                    new Ir.Reference("#1", "that player", "opponent"),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], [LeftoverCards.TheRest])),
                        new("Graveyard", Player(Ir.PlayerKind.ThatPlayer)))))]);
}
