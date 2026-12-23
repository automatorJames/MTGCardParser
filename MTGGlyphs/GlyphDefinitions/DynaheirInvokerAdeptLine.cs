namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dynaheir, Invoker Adept, held whole with what it means.</summary>
/// <exampledoc>Dynaheir, Invoker Adept</exampledoc>
[WholeLine]
public class DynaheirInvokerAdeptLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: when you next activate an ability that isn't a mana ability this turn by spending four or more mana to activate it, copy that ability. you may choose new targets for the copy"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        new Ir.Delayed(
            new Ir.PlayerAction(
                You,
                "Activate",
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Ability], [Not(AbilityKindWord.Mana)]), Binding: "#1"),
                NextThisTurn: true,
                ManaSpent: 4),
            new Ir.CopySpell(new Ir.Reference("#1", "that ability"), NewTargets: true)));
}
