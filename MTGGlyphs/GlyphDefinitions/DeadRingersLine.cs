namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dead Ringers, held whole with what it means.</summary>
/// <exampledoc>Dead Ringers</exampledoc>
[WholeLine]
public class DeadRingersLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy two target nonblack creatures unless either one is a color the other isn't. they can't be regenerated"];

    // Destroys two target nonblack creatures if they have the exact same colors; they can't be regenerated.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.ObjectIs(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], [Not(ManaColor.Black)]), 2, Binding: "#1"),
                [new("SameColors", "ColorRelation")],
                Tense: "Is"),
            new Ir.Destroy(new Ir.Reference("#1", "them"), "CantBeRegenerated")));
}
