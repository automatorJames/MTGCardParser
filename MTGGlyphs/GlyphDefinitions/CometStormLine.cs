namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Comet Storm, held whole with what it means.</summary>
/// <exampledoc>Comet Storm</exampledoc>
[WholeLine]
public class CometStormLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose any target, then choose another target for each time this spell was kicked. ", Nib.This, " deals x damage to each of them"];

    // One target plus one per kick, each dealt X.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.DealDamage(
            ThisCard,
            [
                new(
                    new Ir.Variable("X"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Any]),
                        new Ir.Arithmetic(1, "Plus", new Ir.Special("TimesKicked")),
                        Binding: "#1"))]));
}
