namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Boxing Ring, held whole with what it means.</summary>
/// <exampledoc>Boxing Ring</exampledoc>
[Fallback]
public class BoxingRingRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature you control enters, it fights up to one target creature you don't control with the same mana value"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
            ["EntersTheBattlefield"]),
        new Ir.Fight(
            new Ir.Reference("#1", "it"),
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [CardType.Creature],
                    Controller: new(You, Negated: true),
                    With: [new Ir.SharesCharacteristic("ManaValue", new Ir.Reference("#1", "it"))]),
                UpTo: true,
                Binding: "#2")));
}
