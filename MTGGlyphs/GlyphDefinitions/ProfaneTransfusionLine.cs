namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Profane Transfusion, held whole with what it means.</summary>
/// <exampledoc>Profane Transfusion</exampledoc>
[WholeLine]
public class ProfaneTransfusionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["two target players exchange life totals. you create an x/x colorless horror artifact creature token, where x is the difference between those players' life totals"];

    // Two players: the two targets are the two there are.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ExchangeLifeTotals(You, Player(Ir.PlayerKind.TargetOpponent)),
            new Ir.CreateTokens(
                new Ir.TokenSpec(
                    ["Artifact", "Creature"],
                    ["Horror"],
                    Power: new Ir.Arithmetic(new Ir.LifeTotal(You), "Difference", new Ir.LifeTotal(Player(Ir.PlayerKind.EachOpponent))),
                    Toughness: new Ir.Arithmetic(new Ir.LifeTotal(You), "Difference", new Ir.LifeTotal(Player(Ir.PlayerKind.EachOpponent)))),
                1)));
}
