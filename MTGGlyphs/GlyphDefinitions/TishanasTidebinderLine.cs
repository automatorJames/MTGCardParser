namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tishana's Tidebinder, held whole with what it means.</summary>
/// <exampledoc>Tishana's Tidebinder</exampledoc>
[WholeLine]
public class TishanasTidebinderLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, counter up to one target activated or triggered ability. if an ability of an artifact, creature, or planeswalker is countered this way, that permanent loses all abilities for as long as this creature remains on the battlefield. (mana abilities can't be targeted"];

    // TishanasTidebinderRule.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.CounterSpell(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([StackAbilityKind.ActivatedOrTriggeredAbility]),
                    1,
                    true,
                    Binding: "#1")),
            new Ir.Conditional(
                new Ir.WasAffectedThisWay(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Ability],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.AbilityOf,
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Any,
                                        new([CardType.Artifact, CardType.Creature, CardType.Planeswalker]),
                                        Binding: "#2"))])),
                    "Countered"),
                new Ir.Lasting(
                    new Ir.LoseAllAbilities(new Ir.Reference("#2", "that permanent", "permanent")),
                    new Ir.While(new Ir.Did(new Ir.Remains(ThisCard, "OnTheBattlefield")))))));
}
