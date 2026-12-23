namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Protection Racket, held whole with what it means.</summary>
/// <exampledoc>Protection Racket</exampledoc>
[WholeLine]
public class ProtectionRacketLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, repeat the following process for each opponent in turn order. reveal the top card of your library. that player may pay life equal to that card's mana value. if they do, exile that card. otherwise, put it into your hand"];

    // For the one opponent.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    1,
                    Binding: "#1")),
            new Ir.Optional(
                new Ir.PayCost(
                    new Ir.PayLife(new Ir.CharacteristicOf(new Ir.Reference("#1", "that card"), "ManaValue")),
                    Player(Ir.PlayerKind.EachOpponent)),
                Player(Ir.PlayerKind.EachOpponent)),
            new Ir.Conditional(
                new Ir.OutcomeCondition(Player(Ir.PlayerKind.EachOpponent), "Did"),
                new Ir.Exile(new Ir.Reference("#1", "that card")),
                new Ir.ChangeZone(new Ir.Reference("#1", "it"), new("Hand", You)))));
}
