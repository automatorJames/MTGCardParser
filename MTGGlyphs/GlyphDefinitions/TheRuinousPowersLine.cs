namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Ruinous Powers, held whole with what it means.</summary>
/// <exampledoc>The Ruinous Powers</exampledoc>
[WholeLine]
public class TheRuinousPowersLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, choose an opponent at random. exile the top card of that player's library. until end of turn, you may play that card and you may spend mana as though it were mana of any color to cast it. when you cast a spell this way, its owner loses life equal to its mana value"];

    // The loss is for the card exiled, not for any spell: it had been a trigger of its own.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.ChooseEffect(You, ["Opponent"]),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.ThatPlayer))),
                    1,
                    Binding: "#1")),
            new Ir.Lasting(
                Steps(
                    new Ir.Optional(new Ir.PlayCard(You, new Ir.Reference("#1", "that card")), You),
                    new Ir.Optional(
                        new Ir.SpendManaAsThough(You, AsThough: "Color", For: [new("Cast", new Ir.Reference("#1", "it"))]),
                        You)),
                new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Delayed(
                new Ir.ObjectEvent(new Ir.Reference("#1", "that card"), ["Cast"]),
                new Ir.LoseLife(
                    new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "its")),
                    new Ir.CharacteristicOf(new Ir.Reference("#1", "its"), "ManaValue")))));
}
