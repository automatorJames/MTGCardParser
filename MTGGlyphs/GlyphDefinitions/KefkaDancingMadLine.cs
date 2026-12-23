namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Kefka, Dancing Mad, held whole with what it means.</summary>
/// <exampledoc>Kefka, Dancing Mad</exampledoc>
[WholeLine]
public class KefkaDancingMadLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, exile a card at random from each opponent's graveyard. you may cast any number of spells from among cards exiled this way without paying their mana costs. then each player who owns a spell you cast this way loses life equal to its mana value"];

    // The one opponent's card.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Card], [Ir.Manner.AtRandom], Zone: new("Graveyard", Player(Ir.PlayerKind.AnyOpponent))),
                    Binding: "#1")),
            new Ir.Optional(new Ir.PlayCard(You, new Ir.Reference("#1", "it"), Free: true), You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.LoseLife(
                    Player(Ir.PlayerKind.EachOpponent),
                    new Ir.CharacteristicOf(new Ir.Reference("#1", "its"), "ManaValue")))));
}
