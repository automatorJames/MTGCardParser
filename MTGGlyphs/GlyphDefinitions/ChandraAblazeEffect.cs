namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Chandra Ablaze, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Chandra Ablaze</exampledoc>
[Dependent]
public class ChandraAblazeEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["cast any number of red instant and/or sorcery cards from your graveyard without paying their mana costs"];

    public Ir.IrNode Means => new Ir.PlayCard(
        You,
        new Ir.ObjectSelector(
            Ir.Quantifier.Count,
            new(
                [Ir.ObjectKind.Card],
                [ManaColor.Red],
                With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])],
                Zone: new("Graveyard", You)),
            new Ir.Special("AnyNumber")),
        Free: true);
}
