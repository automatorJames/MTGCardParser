namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Nivmagus Elemental, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Nivmagus Elemental</exampledoc>
[Fallback]
public class NivmagusElementalRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile an instant or sorcery spell you control: put two +1/+1 counters on this creature"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.ActionCost(
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Spell],
                            Controller: YouControl,
                            With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])]))))],
        new Ir.PutCounters(ThisCard, new("+1/+1", 2)));
}
