namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Everybody Lives!, held whole with what it means.</summary>
/// <exampledoc>Everybody Lives!</exampledoc>
[WholeLine]
public class EverybodyLivesLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["all creatures gain hexproof and indestructible until end of turn. players gain hexproof until end of turn. players can't lose life this turn and players can't lose the game or win the game this turn"];

    // Every player, for the turn.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature])),
                Keywords: [new("Hexproof"), new("Indestructible")],
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Pump(
                Player(Ir.PlayerKind.EachPlayer),
                Keywords: [new("Hexproof")],
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.PlayerCant(Player(Ir.PlayerKind.EachPlayer), "LoseLife", new Ir.ThisTurn()),
            new Ir.GameOutcome(Player(Ir.PlayerKind.EachPlayer), "Lose", true, true),
            new Ir.GameOutcome(Player(Ir.PlayerKind.EachPlayer), "Win", true, true)));
}
