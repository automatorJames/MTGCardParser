namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Sting, the Glinting Dagger, held whole with what it means.</summary>
/// <exampledoc>Sting, the Glinting Dagger</exampledoc>
[Fallback]
public class StingTheGlintingDaggerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["equipped creature has first strike as long as it's blocking or blocked by a goblin or orc"];

    // By what is in combat with it.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])),
            Keywords: [new("FirstStrike")]),
        new Ir.CompareCount(
            new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [CreatureType.Goblin, CreatureType.Orc],
                        With: [
                            new Ir.InCombatWith(
                                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Equipped])))]))),
            Ir.Comparison.GreaterOrEqual,
            1));
}
