namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Phosphorescent Feast, held whole with what it means.</summary>
/// <exampledoc>Phosphorescent Feast</exampledoc>
[WholeLine]
public class PhosphorescentFeastLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["chroma — reveal any number of cards in your hand. you gain 2 life for each green mana symbol in those cards' mana costs"];

    // The reveal, then 2 life for each green mana symbol among the revealed cards (Devotion of Those).
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Chroma",
        new Ir.SpellAbility(
            Steps(
                new Ir.Reveal(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Count, new(Zone: new("Hand", You)), new Ir.Special("AnyNumber"))),
                new Ir.GainLife(
                    You,
                    new Ir.Product(
                        2,
                        new Ir.Devotion(["Green"], new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card]))))))));
}
