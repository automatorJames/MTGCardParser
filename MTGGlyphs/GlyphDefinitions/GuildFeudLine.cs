namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Guild Feud, held whole with what it means.</summary>
/// <exampledoc>Guild Feud</exampledoc>
[WholeLine]
public class GuildFeudLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, target opponent reveals the top three cards of their library, may put a creature card from among them onto the battlefield, then puts the rest into their graveyard. you do the same with the top three cards of your library. if two creatures are put onto the battlefield this way, those creatures fight each other"];

    // Both players reveal three and may put a creature onto the battlefield; two such creatures fight.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.Reveal(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.ThatPlayer))),
                    3)),
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "them"))]),
                        1,
                        Binding: "#2"),
                    new("Battlefield"),
                    UnderControlOf: Player(Ir.PlayerKind.ThatPlayer)),
                Player(Ir.PlayerKind.ThatPlayer)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], [LeftoverCards.TheRest])),
                new("Graveyard", Player(Ir.PlayerKind.ThatPlayer))),
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    3)),
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "them"))]),
                        1,
                        Binding: "#3"),
                    new("Battlefield"),
                    UnderControlOf: You),
                You),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], [LeftoverCards.TheRest])),
                new("Graveyard", You)),
            new Ir.Fight(
                new Ir.Reference("#2", "those creatures", "creature"),
                new Ir.Reference("#3", "those creatures", "creature"))));
}
