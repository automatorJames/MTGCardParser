namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Great Train Heist, held whole with what it means.</summary>
/// <exampledoc>Great Train Heist</exampledoc>
[WholeLine]
public class GreatTrainHeistLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["+ {r} — choose target opponent. whenever a creature you control deals combat damage to that player this turn, create a tapped treasure token"];

    public Ir.IrNode Means => new Ir.Mode(
        new Ir.Lasting(
            new Ir.Delayed(
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl)),
                    ["DealsCombatDamageToAPlayer"],
                    Other: new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1")),
                new Ir.CreateTokens(new Ir.TokenSpec(Tapped: true, Predefined: "Treasure"), 1)),
            new Ir.ThisTurn()),
        new Ir.PayMana(["{r}"]));
}
