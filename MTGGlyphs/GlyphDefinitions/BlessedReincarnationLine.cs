namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Blessed Reincarnation, held whole with what it means.</summary>
/// <exampledoc>Blessed Reincarnation</exampledoc>
[WholeLine]
public class BlessedReincarnationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile target creature an opponent controls. that player reveals cards from the top of their library until a creature card is revealed. the player puts that card onto the battlefield, then shuffles the rest into their library"];

    // The card enters under the control of the player who put it there, its owner.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                        Binding: "#1"))),
            new Ir.SpellAbility(
                new Ir.RevealUntil(
                    new Ir.Reference(null, "that player"),
                    "Reveal",
                    new("Library", Player(Ir.PlayerKind.ThatPlayer)),
                    new Ir.PlayerAction(
                        null,
                        "Reveal",
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [CardType.Creature]))))),
            new Ir.SpellAbility(
                Steps(
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [CardType.Creature])),
                        new("Battlefield"),
                        UnderControlOf: Player(Ir.PlayerKind.OwnerOf)),
                    new Ir.ShuffleInto(
                        new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                        new("Library", Player(Ir.PlayerKind.ThatPlayer)))))]);
}
