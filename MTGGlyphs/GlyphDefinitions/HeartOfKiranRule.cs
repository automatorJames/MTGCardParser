namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Heart of Kiran, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Heart of Kiran</exampledoc>
[Fallback]
public class HeartOfKiranRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may remove a loyalty counter from a planeswalker you control rather than pay", Nib.This, "'s crew cost"];

    // Crew by a loyalty counter instead of tapping creatures.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.ActionCost(
                new Ir.RemoveCounters(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Planeswalker], Controller: YouControl)),
                    new("loyalty", 1)))],
        new Ir.BecomeCrewed(ThisCard));
}
