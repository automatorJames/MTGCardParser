namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Glamer Spinners, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Glamer Spinners</exampledoc>
[Dependent]
public class GlamerSpinnersEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["attach all auras enchanting target permanent to another permanent with the same controller"];

    // Attach all auras on the target permanent to another permanent with its controller, chosen on resolution among what they could enchant.
    public Ir.IrNode Means => new Ir.Attach(
        new Ir.ObjectSelector(
            Ir.Quantifier.All,
            new(
                [CreatureType.Aura],
                With: [
                    new Ir.Related(
                        Ir.Relation.AttachedTo,
                        new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Permanent]), Binding: "#1"))]),
            Binding: "#2"),
        new Ir.ObjectSelector(
            Ir.Quantifier.Any,
            new([CardType.Permanent], With: [new Ir.SharedController("WithEarlier")]),
            Other: true,
            Binding: "#3"));
}
