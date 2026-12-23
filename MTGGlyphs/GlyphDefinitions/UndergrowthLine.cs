namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Undergrowth, held whole with what it means.</summary>
/// <exampledoc>Undergrowth</exampledoc>
[WholeLine]
public class UndergrowthLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["prevent all combat damage that would be dealt this turn. if this spell's additional cost was paid, this effect doesn't affect combat damage that would be dealt by red creatures"];

    // The red-creature exception when the additional cost was paid is not represented.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.WasCastWith(ThisCard, "AdditionalCostPaid"),
            new Ir.PreventDamage(
                new Ir.Special("All"),
                "Combat",
                Source: new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [Not(ManaColor.Red)])),
                Duration: new Ir.ThisTurn()),
            new Ir.PreventDamage(new Ir.Special("All"), "Combat", Duration: new Ir.ThisTurn())));
}
