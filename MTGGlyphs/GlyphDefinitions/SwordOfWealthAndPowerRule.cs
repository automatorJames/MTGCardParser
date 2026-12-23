namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Sword of Wealth and Power, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Sword of Wealth and Power</exampledoc>
[Fallback]
public class SwordOfWealthAndPowerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["equipped creature gets +2/+2 and has protection from instants and from sorceries"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        Steps(
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped]), Binding: "#1"),
                2,
                2),
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped]), Binding: "#1"),
                Keywords: [new("Protection", Parameter: "instants"), new("Protection", Parameter: "sorceries")])));
}
