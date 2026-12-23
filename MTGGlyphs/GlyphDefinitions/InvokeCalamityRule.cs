namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Invoke Calamity, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Invoke Calamity</exampledoc>
/// <examplecapture>you may cast up to two instant and/or sorcery spells with total mana value 6 or less from your graveyard and/or hand without paying their mana costs</examplecapture>
[Fallback]
public class InvokeCalamityRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may cast up to two instant and/or sorcery spells with total mana value 6 or less from your graveyard and/or hand without paying their mana costs"];

    // Cast up to two instants/sorceries (total MV 6 or less) from graveyard and hand free; exile them after; exile this.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseCards(
                You,
                2,
                new(
                    Qualifiers: [CardType.Instant, CardType.Sorcery],
                    With: [new Ir.CharacteristicBound(["ManaValue"], 6, Ir.Comparison.LessOrEqual, true)]),
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You))),
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You)))],
                    Ir.Connective.Or),
                true),
            new Ir.PlayCard(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new()), Free: true)));
}
