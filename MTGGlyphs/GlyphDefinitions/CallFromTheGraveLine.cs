namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Call from the Grave, held whole with what it means.</summary>
/// <exampledoc>Call from the Grave</exampledoc>
[WholeLine]
public class CallFromTheGraveLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put a random creature from a random graveyard into play under your control. ", Nib.This, " deals to you an amount of damage equal to that creature's casting cost"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            // (A graveyard with a creature card in it.)
            new Ir.ChooseEffect(
                You,
                ["RandomPlayer"],
                [
                    new Ir.PlayerSelector(
                        Ir.PlayerKind.EachPlayer,
                        Where: new Ir.ThereAre(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", Player(Ir.PlayerKind.ThatPlayer))))))]),
            new Ir.ChooseEffect(
                You,
                ["RandomObject"],
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", Player(Ir.PlayerKind.ThatPlayer))),
                        Binding: "#1")]),
            new Ir.ChangeZone(new Ir.Reference("#1", "it"), new("Battlefield"), UnderControlOf: You),
            new Ir.DealDamage(ThisCard, [new(new Ir.CharacteristicOf(new Ir.Reference("#1", "it"), "ManaValue"), You)])));
}
