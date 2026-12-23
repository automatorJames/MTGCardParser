namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Swindler's Scheme, held whole with what it means.</summary>
/// <exampledoc>Swindler's Scheme</exampledoc>
[WholeLine]
public class SwindlersSchemeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent casts a spell from their hand, you may reveal the top card of your library. if it shares a card type with that spell, counter that spell and that opponent may cast the revealed card without paying its mana cost"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            Player(Ir.PlayerKind.AnyOpponent),
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([Ir.ObjectKind.Spell], With: [new Ir.CastFrom(new("Hand", Player(Ir.PlayerKind.ThatPlayer)))]),
                Binding: "#1")),
        Steps(
            Steps(),
            new Ir.Optional(
                new Ir.Reveal(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                        1)),
                You),
            new Ir.Conditional(
                new Ir.IsKind(
                    new Ir.Reference("#revealed", "it"),
                    [Ir.ObjectKind.Card],
                    Qualified: new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.SharesCharacteristic("CardType", new Ir.Reference("#1", "that spell"))])),
                Steps(
                    new Ir.CounterSpell(new Ir.Reference("#1", "it")),
                    new Ir.PlayerDoes(
                        Player(Ir.PlayerKind.AnyOpponent),
                        new Ir.Optional(new Ir.PlayCard(You, new Ir.Reference("#revealed", "it"), Free: true), You))))));
}
