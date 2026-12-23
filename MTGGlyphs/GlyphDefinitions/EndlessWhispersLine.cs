namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Endless Whispers, held whole with what it means.</summary>
/// <exampledoc>Endless Whispers</exampledoc>
[WholeLine]
public class EndlessWhispersLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each creature has \"when this creature dies, choose target opponent. that player puts this card from its owner's graveyard onto the battlefield under their control at the beginning of the next end step"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.GrantAbility(
            new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Creature])),
            new Ir.TriggeredAbility(
                new Ir.ObjectEvent(ThisCard, ["Dies"]),
                Steps(
                    new Ir.ChooseEffect(You, ["Opponent"]),
                    new Ir.Delayed(
                        new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
                        new Ir.ChangeZone(ThisCard, new("Battlefield"), UnderControlOf: Player(Ir.PlayerKind.EachOpponent)))))));
}
