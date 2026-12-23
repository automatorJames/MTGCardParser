namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sen Triplets, held whole with what it means.</summary>
/// <exampledoc>Sen Triplets</exampledoc>
[WholeLine]
public class SenTripletsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, choose target opponent. this turn, that player can't cast spells or activate abilities and plays with their hand revealed. you may play lands and cast spells from that player's hand this turn"];

    // That opponent locked for the turn, hand revealed, and its cards yours to play this turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.ChooseEffect(You, From: [new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1")]),
            new Ir.CantPlay(
                new Ir.Reference("#1", "that player"),
                "Cast",
                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell])),
                OrActivate: new Ir.AbilitiesOf(),
                Duration: new Ir.ThisTurn()),
            new Ir.Reveal(
                new Ir.Reference("#1", "that player"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], Zone: new("Hand", new Ir.Reference("#1", "that player"))))),
            new Ir.MayPlayFrom(
                You,
                [
                    new("Play", new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land]))),
                    new("Cast", new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell])))],
                new("Hand", new Ir.Reference("#1", "that player")),
                Duration: new Ir.ThisTurn(),
                Among: new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], Zone: new("Hand", new Ir.Reference("#1", "that player")))))));
}
