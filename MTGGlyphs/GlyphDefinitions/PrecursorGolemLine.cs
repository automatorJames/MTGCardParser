namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Precursor Golem, held whole with what it means.</summary>
/// <exampledoc>Precursor Golem</exampledoc>
[WholeLine]
public class PrecursorGolemLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a player casts an instant or sorcery spell that targets only a single golem, that player copies that spell for each other golem that spell could target. each copy targets a different one of those golems"];

    // A copy for each other target the spell could have, each aimed at a different one (Game.CopyForEachTarget).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            Player(Ir.PlayerKind.AnyPlayer),
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new(
                    [Ir.ObjectKind.Spell],
                    With: [
                        new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]),
                        new Ir.Targeting(
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [CreatureType.Golem])),
                            "OnlyASingle")]))),
        new Ir.CopySpell(
            new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatSpell])),
            ForEachTarget: new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [CreatureType.Golem])),
            Controller: new Ir.PlayerSelector(
                Ir.PlayerKind.ControllerOf,
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatSpell])))));
}
