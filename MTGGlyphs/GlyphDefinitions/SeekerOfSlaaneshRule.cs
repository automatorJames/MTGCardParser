namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Seeker of Slaanesh, held whole with what it means.</summary>
/// <exampledoc>Seeker of Slaanesh</exampledoc>
[Fallback]
public class SeekerOfSlaaneshRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["allure of slaanesh — each opponent must attack with at least one creature each combat if able"];

    // As Trove of Temptation.
    public Ir.IrNode Means => new Ir.FlavorAbility(
        "allure of slaanesh",
        new Ir.StaticAbility(
            new Ir.MustCombat(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.EachOpponent))),
                    new Ir.Bound(1, Ir.Comparison.GreaterOrEqual)),
                ["Attack"],
                "EachCombat")));
}
