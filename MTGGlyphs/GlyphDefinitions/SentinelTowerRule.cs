namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Sentinel Tower, held whole with what it means.</summary>
/// <exampledoc>Sentinel Tower</exampledoc>
[Fallback]
public class SentinelTowerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an instant or sorcery spell is cast during your turn, this artifact deals damage to any target equal to 1 plus the number of instant and sorcery spells cast before that spell this turn"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            Player(Ir.PlayerKind.AnyPlayer),
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Spell],
                    With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]), new Ir.CastDuring(new("Turn", Whose: You))]))),
        new Ir.DealDamage(
            ThisCard,
            [
                new(
                    new Ir.Special("OneMoreThanInstantsAndSorceriesCastBeforeIt"),
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any])))]));
}
