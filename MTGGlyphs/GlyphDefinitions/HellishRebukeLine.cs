namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Hellish Rebuke, held whole with what it means.</summary>
/// <exampledoc>Hellish Rebuke</exampledoc>
[WholeLine]
public class HellishRebukeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["until end of turn, permanents your opponents control gain \"when this permanent deals damage to the player who cast ", Nib.This, ", sacrifice this permanent. you lose 2 life"];

    // Two players: the caster is the one opponent of the permanent's controller.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Lasting(
            new Ir.GrantAbility(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Permanent], Controller: new(Player(Ir.PlayerKind.EachOpponent)))),
                new Ir.TriggeredAbility(
                    new Ir.ObjectEvent(ThisCard, ["DealsDamageToAnOpponent"]),
                    Steps(new Ir.Sacrifice(You, ThisCard), new Ir.LoseLife(You, 2)))),
            new Ir.UntilPhase(new("EndOfTurn"))));
}
