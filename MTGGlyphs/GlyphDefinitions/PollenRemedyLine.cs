namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Pollen Remedy, held whole with what it means.</summary>
/// <exampledoc>Pollen Remedy</exampledoc>
[WholeLine]
public class PollenRemedyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["prevent the next 3 damage that would be dealt this turn to any number of targets, divided as you choose. if this spell was kicked, prevent the next 6 damage this way instead"];

    // Kicked: the next 6 damage, divided, instead of 3.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.WasCastWith(ThisCard, "Kicked"),
            new Ir.PreventDamage(
                6,
                To: new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any]), new Ir.Special("AnyNumber"), Binding: "#1"),
                Duration: new Ir.ThisTurn(),
                Divided: true),
            new Ir.PreventDamage(
                3,
                To: new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any]), new Ir.Special("AnyNumber"), Binding: "#1"),
                Duration: new Ir.ThisTurn(),
                Divided: true)));
}
