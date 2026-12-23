namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Elvish Healer, held whole with what it means.</summary>
/// <exampledoc>Elvish Healer</exampledoc>
[WholeLine]
public class ElvishHealerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: prevent the next 1 damage that would be dealt to any target this turn. if it's a green creature, prevent the next 2 damage instead"];

    // The shield is 2 for a green creature, 1 for anything else; the rule that follows it on the line folded in.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        new Ir.Conditional(
            new Ir.IsKind(new Ir.Reference("#1", "it"), [CardType.Creature], Qualified: new(Qualifiers: [ManaColor.Green])),
            new Ir.PreventDamage(2, To: new Ir.Reference("#1", "it"), Duration: new Ir.ThisTurn()),
            new Ir.PreventDamage(
                1,
                To: new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any]), Binding: "#1"),
                Duration: new Ir.ThisTurn())));
}
