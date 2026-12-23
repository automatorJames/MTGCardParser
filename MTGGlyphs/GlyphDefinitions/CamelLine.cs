namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Camel, held whole with what it means.</summary>
/// <exampledoc>Camel</exampledoc>
[WholeLine]
public class CamelLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as this creature is attacking, prevent all damage deserts would deal to this creature and to creatures banded with this creature"];

    // While attacking, deserts deal no damage to it or its band.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.PreventDamage(
                    new Ir.Special("All"),
                    To: ThisCard,
                    Source: new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Desert]))),
                new Ir.ObjectIs(ThisCard, [CombatState.Attacking], Tense: "Is")),
            new Ir.StaticAbility(
                new Ir.PreventDamage(
                    new Ir.Special("All"),
                    To: new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Creature], With: [new Ir.Related(Ir.Relation.BandedWith, ThisCard)])),
                    Source: new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Desert]))),
                new Ir.ObjectIs(ThisCard, [CombatState.Attacking], Tense: "Is"))]);
}
