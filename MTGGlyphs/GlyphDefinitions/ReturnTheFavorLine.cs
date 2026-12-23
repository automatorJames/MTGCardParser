namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Return the Favor, held whole with what it means.</summary>
/// <exampledoc>Return the Favor</exampledoc>
[WholeLine]
public class ReturnTheFavorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["+ {1} — copy target instant spell, sorcery spell, activated ability, or triggered ability. you may choose new targets for the copy"];

    public Ir.IrNode Means => new Ir.Mode(
        new Ir.CopySpell(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [Ir.ObjectKind.Spell, Ir.ObjectKind.Ability],
                    With: [
                        new Ir.QualifierChoice(
                            [CardType.Instant, CardType.Sorcery, Ir.AbilityCategory.Activated, Ir.AbilityCategory.Triggered])])),
            NewTargets: true),
        new Ir.PayMana(["{1}"]));
}
