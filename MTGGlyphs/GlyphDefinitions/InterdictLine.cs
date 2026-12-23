namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Interdict, held whole with what it means.</summary>
/// <exampledoc>Interdict</exampledoc>
[WholeLine]
public class InterdictLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["counter target activated ability from an artifact, creature, enchantment, or land. that permanent's activated abilities can't be activated this turn. (mana abilities can't be targeted"];

    // Literals InterdictRule, InterdictRule2.
    public Ir.IrNode Means => new Ir.SpellAbility(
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
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new([CardType.Artifact, CardType.Creature, CardType.Enchantment, CardType.Land]),
                                    Binding: "#1"))]))),
            new Ir.Lasting(
                new Ir.CantBeActivated(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Ability],
                            [Ir.AbilityCategory.Activated],
                            With: [new Ir.Related(Ir.Relation.AbilityOf, new Ir.Reference("#1", "that permanent"))]))),
                new Ir.ThisTurn())));
}
