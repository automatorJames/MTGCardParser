namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sarkhan the Mad, held whole with what it means.</summary>
/// <exampledoc>Sarkhan the Mad</exampledoc>
[WholeLine]
public class SarkhanTheMadLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[0]: reveal the top card of your library and put it into your hand. sarkhan deals damage to himself equal to that card's mana value"];

    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        0,
        Steps(
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    1,
                    Binding: "#1")),
            new Ir.ChangeZone(new Ir.Reference("#1", "it"), new("Hand", You)),
            new Ir.DealDamage(
                ThisCard,
                [new(new Ir.CharacteristicOf(new Ir.Reference("#1", "that card's"), "ManaValue"), ThisCard)])));
}
