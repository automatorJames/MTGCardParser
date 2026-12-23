namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Rampaging Soulrager, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Rampaging Soulrager</exampledoc>
[Fallback]
public class RampagingSoulragerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature gets +3/+0 as long as there are two or more unlocked doors among rooms you control"];

    // Unlocked doors are counted across the Rooms you control: two for a Room with both open.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(ThisCard, 3, 0),
        new Ir.CompareCount(
            new Ir.UnlockedDoors(new Ir.ObjectSelector(Ir.Quantifier.All, new([PermanentSubtype.Room], Controller: YouControl))),
            Ir.Comparison.GreaterOrEqual,
            2));
}
