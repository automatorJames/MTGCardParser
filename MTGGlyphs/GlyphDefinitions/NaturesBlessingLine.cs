namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Nature's Blessing, held whole with what it means.</summary>
/// <exampledoc>Nature's Blessing</exampledoc>
[WholeLine]
public class NaturesBlessingLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{g}{w}, discard a card: put a +1/+1 counter on target creature or that creature gains banding, first strike, or trample. (this effect lasts indefinitely. any creatures with banding, and up to one without, can attack in a band. bands are blocked as a group. if any creatures with banding a player controls are blocking or being blocked by a creature, that player divides that creature's combat damage, not its controller, among any of the creatures it's being blocked by or is blocking"];

    // A +1/+1 counter, or banding, first strike or trample for good.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{g}", "{w}"]), new Ir.ActionCost(new Ir.Discard(You, 1))],
        new Ir.ChoiceOf(
            [
                new Ir.PutCounters(
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"),
                    new("+1/+1", 1)),
                new Ir.Pump(new Ir.Reference("#1", "that creature"), Keywords: [new("Banding")]),
                new Ir.Pump(new Ir.Reference("#1", "that creature"), Keywords: [new("FirstStrike")]),
                new Ir.Pump(new Ir.Reference("#1", "that creature"), Keywords: [new("Trample")])]));
}
