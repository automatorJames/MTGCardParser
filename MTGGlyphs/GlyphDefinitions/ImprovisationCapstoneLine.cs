namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Improvisation Capstone, held whole with what it means.</summary>
/// <exampledoc>Improvisation Capstone</exampledoc>
[WholeLine]
public class ImprovisationCapstoneLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile cards from the top of your library until you exile cards with total mana value 4 or greater. you may cast any number of spells from among them without paying their mana costs"];

    // One spell ability: the cards exiled until their total mana value is 4 or more are all 'them' (Interpreter RevealUntil), and any number of spells among them are cast free.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.RevealUntil(
                You,
                "Exile",
                new("Library", You),
                new Ir.PlayerAction(
                    You,
                    "Exile",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.CharacteristicBound(["ManaValue"], 4, Ir.Comparison.GreaterOrEqual, true)])))),
            new Ir.Optional(
                new Ir.PlayCard(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Spell], [FromAmongCards.AmongThem]),
                        new Ir.Special("AnyNumber")),
                    Free: true),
                You)));
}
