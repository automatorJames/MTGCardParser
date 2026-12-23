namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sewers of Estark, held whole with what it means.</summary>
/// <exampledoc>Sewers of Estark</exampledoc>
[WholeLine]
public class SewersOfEstarkLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose target creature. if it's attacking, it can't be blocked this turn. if it's blocking, prevent all combat damage that would be dealt this combat by it and each creature it's blocking"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(You, From: [new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1")]),
            new Ir.Conditional(
                new Ir.ObjectIs(new Ir.Reference("#1", "it"), [CombatState.Attacking], Tense: "Is"),
                new Ir.CombatRestriction(new Ir.Reference("#1", "it"), ["BeBlocked"], Duration: new Ir.ThisTurn())),
            new Ir.Conditional(
                new Ir.ObjectIs(new Ir.Reference("#1", "it"), [CombatState.Blocking], Tense: "Is"),
                new Ir.PreventDamage(
                    new Ir.Special("All"),
                    "Combat",
                    Source: new Ir.Union(
                        [
                            new Ir.Reference("#1", "it"),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Each,
                                new([CardType.Creature], With: [new Ir.InCombatWith(new Ir.Reference("#1", "it"), "BlockedBy")]))]),
                    Duration: new Ir.ThisTurn()))));
}
