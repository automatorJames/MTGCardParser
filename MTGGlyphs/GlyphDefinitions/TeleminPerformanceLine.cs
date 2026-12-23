namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Telemin Performance, held whole with what it means.</summary>
/// <exampledoc>Telemin Performance</exampledoc>
[WholeLine]
public class TeleminPerformanceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target opponent reveals cards from the top of their library until they reveal a creature card. that player puts all noncreature cards revealed this way into their graveyard, then you put the creature card onto the battlefield under your control"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                new Ir.RevealUntil(
                    new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                    "Reveal",
                    new("Library", Player(Ir.PlayerKind.ThatPlayer)),
                    new Ir.PlayerAction(
                        new Ir.Reference("#1", "they", "opponent"),
                        "Reveal",
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [CardType.Creature]))))),
            new Ir.SpellAbility(
                Steps(
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [CardType.Creature])),
                        new("Battlefield"),
                        UnderControlOf: You),
                    new Ir.PlayerDoes(
                        new Ir.Reference("#1", "that player", "opponent"),
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], [LeftoverCards.TheRest])),
                            new("Graveyard", Player(Ir.PlayerKind.ThatPlayer))))))]);
}
