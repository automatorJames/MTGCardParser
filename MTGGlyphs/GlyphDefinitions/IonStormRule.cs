namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ion Storm, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ion Storm</exampledoc>
[Fallback]
public class IonStormRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}{r}, remove a +1/+1 counter or a charge counter from a permanent you control: this enchantment deals 2 damage to any target"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.PayMana(["{1}", "{r}"]),
            new Ir.ActionCost(
                new Ir.ChoiceOf(
                    [
                        new Ir.RemoveCounters(
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Permanent], Controller: YouControl)),
                            new("+1/+1", 1)),
                        new Ir.RemoveCounters(
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Permanent], Controller: YouControl)),
                            new("charge", 1))]))],
        new Ir.DealDamage(ThisCard, [new(2, new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any])))]));
}
