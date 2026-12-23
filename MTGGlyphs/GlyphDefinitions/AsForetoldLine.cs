namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of As Foretold, held whole with what it means.</summary>
/// <exampledoc>As Foretold</exampledoc>
[WholeLine]
public class AsForetoldLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["once each turn, you may pay {0} rather than pay the mana cost for a spell you cast with mana value x or less, where x is the number of time counters on this enchantment"];

    // Granted alternative cost for its controller's spells with mana value at most the time counters on it (Game.GrantedAlternativesWithHolders); once each turn, as the casting limit after it says.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.AlternativeCost(
                new Ir.PayMana(["{0}"]),
                "Mana",
                Spells: new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Spell],
                        With: [
                            new Ir.CastBy(You, "Cast"),
                            new Ir.CharacteristicBound(
                                ["ManaValue"],
                                new Ir.CountOf(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new(
                                            [Ir.ObjectKind.Counter],
                                            [new("time", Vocabulary: "CounterKind")],
                                            With: [new Ir.Related(Ir.Relation.On, ThisCard)]))),
                                Ir.Comparison.LessOrEqual)]))),
            new Ir.ActivationLimits([new("OnceEachTurn")], true)]);
}
