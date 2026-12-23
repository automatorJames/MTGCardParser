namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Revealing Wind, held whole with what it means.</summary>
/// <exampledoc>Revealing Wind</exampledoc>
[WholeLine]
public class RevealingWindLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["prevent all combat damage that would be dealt this turn. you may look at each face-down creature that's attacking or blocking"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.PreventDamage(new Ir.Special("All"), "Combat", Duration: new Ir.ThisTurn()),
            new Ir.Optional(
                new Ir.LookAt(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Each,
                        new(
                            [CardType.Creature],
                            [PermanentDesignation.FaceDown],
                            With: [new Ir.QualifierChoice([CombatState.Attacking, CombatState.Blocking])]))),
                You)));
}
