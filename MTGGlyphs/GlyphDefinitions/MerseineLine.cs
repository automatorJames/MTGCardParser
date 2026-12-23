namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Merseine, held whole with what it means.</summary>
/// <exampledoc>Merseine</exampledoc>
[WholeLine]
public class MerseineLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["pay enchanted creature's mana cost: remove a net counter from this aura. only the controller of the enchanted creature may activate this ability"];

    // Paying the enchanted creature's mana cost, its controller alone removes a net counter.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [
                    new Ir.PayManaCostOf(
                        new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted])))],
                new Ir.RemoveCounters(ThisCard, new("net", 1))),
            new Ir.ActivationLimits([new("EnchantedControllerOnly")])]);
}
