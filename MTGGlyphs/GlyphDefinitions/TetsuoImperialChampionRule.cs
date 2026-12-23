namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Tetsuo, Imperial Champion, held whole with what it means.</summary>
/// <exampledoc>Tetsuo, Imperial Champion</exampledoc>
[Fallback]
public class TetsuoImperialChampionRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• you may cast an instant or sorcery spell from your hand with mana value less than or equal to the greatest mana value among equipment attached to tetsuo without paying its mana cost"];

    public Ir.IrNode Means => new Ir.Mode(
        new Ir.Optional(
            new Ir.PlayCard(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Spell],
                        [CastFrom.Hand],
                        With: [
                            new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]),
                            new Ir.CharacteristicBound(
                                ["ManaValue"],
                                new Ir.Extreme(
                                    "ManaValue",
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([CreatureType.Equipment], With: [new Ir.Related(Ir.Relation.AttachedTo, ThisCard)]),
                                        Binding: "#2")),
                                Ir.Comparison.LessOrEqual)]),
                    1),
                Free: true),
            You));
}
