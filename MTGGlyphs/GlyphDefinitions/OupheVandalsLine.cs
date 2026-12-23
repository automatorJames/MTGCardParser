namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ouphe Vandals, held whole with what it means.</summary>
/// <exampledoc>Ouphe Vandals</exampledoc>
[WholeLine]
public class OupheVandalsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{g}, sacrifice this creature: counter target activated ability from an artifact source and destroy that artifact if it's on the battlefield. (mana abilities can't be targeted"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{g}"]), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
        Steps(
            new Ir.CounterSpell(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [Ir.ObjectKind.Ability],
                        [Ir.AbilityCategory.Activated],
                        With: [
                            new Ir.Related(
                                Ir.Relation.AbilityOf,
                                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Artifact]), Binding: "#1"))]))),
            new Ir.Conditional(
                new Ir.IsInZone(new Ir.Reference("#1", "that artifact"), new("Battlefield")),
                new Ir.Destroy(new Ir.Reference("#1", "that artifact")))));
}
