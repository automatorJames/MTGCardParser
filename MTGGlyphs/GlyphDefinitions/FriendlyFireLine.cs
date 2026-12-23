namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Friendly Fire, held whole with what it means.</summary>
/// <exampledoc>Friendly Fire</exampledoc>
[WholeLine]
public class FriendlyFireLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target creature's controller reveals a card at random from their hand. ", Nib.This, " deals damage to that creature and that player equal to the revealed card's mana value"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Reveal(
                new Ir.PlayerSelector(
                    Ir.PlayerKind.ControllerOf,
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1")),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [Ir.Manner.AtRandom],
                        Zone: new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its")))),
                    1,
                    Binding: "#2")),
            new Ir.DealDamage(
                ThisCard,
                [
                    new(
                        new Ir.CharacteristicOf(new Ir.Reference("#2", "the revealed card"), "ManaValue"),
                        new Ir.Union(
                            [
                                new Ir.Reference("#1", "that creature"),
                                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its"))]))])));
}
