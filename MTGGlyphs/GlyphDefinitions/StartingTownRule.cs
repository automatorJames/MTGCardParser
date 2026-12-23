namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Starting Town, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Starting Town</exampledoc>
[Fallback]
public class StartingTownRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this land enters tapped unless it's your first, second, or third turn of the game"];

    // Tapped unless it is its controller's turn and they have begun no more than three.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.EntersBattlefield(
            ThisCard,
            ["Tapped"],
            If: new Ir.Or(
                [
                    new Ir.ItsPhase(new("Turn", Whose: You), true),
                    new Ir.CompareCount(new Ir.TurnsTaken(You), Ir.Comparison.Greater, 3)])));
}
