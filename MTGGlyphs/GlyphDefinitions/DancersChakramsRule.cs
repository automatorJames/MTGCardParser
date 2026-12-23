namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Dancer's Chakrams, held whole with what it means.</summary>
/// <exampledoc>Dancer's Chakrams</exampledoc>
[Fallback]
public class DancersChakramsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["equipped creature gets +2/+2, has lifelink and \"other commanders you control get +2/+2 and have lifelink,\" and is a performer in addition to its other types"];

    // Without a commander the quoted ability gives nothing.
    public Ir.IrNode Means => new Ir.StaticAbility(
        Steps(
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped]), Binding: "#1"),
                2,
                2),
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped]), Binding: "#1"),
                Keywords: [new("Lifelink")]),
            new Ir.BecomesAspect(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped]), Binding: "#1"),
                [CreatureType.Performer],
                true,
                Verb: "IsA")));
}
