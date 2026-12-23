namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Courageous Resolve, held whole with what it means.</summary>
/// <exampledoc>Courageous Resolve</exampledoc>
[Fallback]
public class CourageousResolveRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["fateful hour — if you have 5 or less life, you can't lose life this turn, you can't lose the game this turn, and your opponents can't win the game this turn"];

    public Ir.IrNode Means => new Ir.LabeledAbility(
        "FatefulHour",
        new Ir.SpellAbility(
            new Ir.Conditional(
                new Ir.CompareCount(new Ir.LifeTotal(You), Ir.Comparison.LessOrEqual, 5),
                Steps(
                    new Ir.Lasting(new Ir.PlayerCant(You, "LoseLife"), new Ir.ThisTurn()),
                    new Ir.GameOutcome(You, "Lose", true, true),
                    new Ir.GameOutcome(Player(Ir.PlayerKind.YourOpponents), "Win", true, true)))));
}
