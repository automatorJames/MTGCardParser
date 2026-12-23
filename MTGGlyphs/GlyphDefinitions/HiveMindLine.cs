namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Hive Mind, held whole with what it means.</summary>
/// <exampledoc>Hive Mind</exampledoc>
[WholeLine]
public class HiveMindLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a player casts an instant or sorcery spell, each other player copies that spell. each of those players may choose new targets for their copy"];

    // Each player other than the caster copies it in turn order and controls that copy (707.10), choosing new targets for it if they like.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            Player(Ir.PlayerKind.AnyPlayer),
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([Ir.ObjectKind.Spell], With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])]))),
        new Ir.CopySpell(
            new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatSpell])),
            NewTargets: true,
            Controller: new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [Ir.ObjectKind.Player],
                    With: [
                        new Ir.Related(
                            Ir.Relation.OtherThan,
                            new Ir.PlayerSelector(
                                Ir.PlayerKind.ControllerOf,
                                new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatSpell]))))]))));
}
