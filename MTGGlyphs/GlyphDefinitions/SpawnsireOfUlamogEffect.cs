namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Spawnsire of Ulamog, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Spawnsire of Ulamog</exampledoc>
[Dependent]
public class SpawnsireOfUlamogEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["cast any number of eldrazi spells from among cards you own outside the game without paying their mana costs"];

    public Ir.IrNode Means => new Ir.PlayCard(
        You,
        new Ir.ObjectSelector(
            Ir.Quantifier.Any,
            new([Ir.ObjectKind.Card], [CreatureType.Eldrazi], new(You, "Own"), Zone: new("OutsideTheGame", You)),
            new Ir.Special("AnyNumber")),
        Free: true);
}
