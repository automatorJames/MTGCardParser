namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tahngarth, First Mate, held whole with what it means.</summary>
/// <exampledoc>Tahngarth, First Mate</exampledoc>
[WholeLine]
public class TahngarthFirstMateLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent attacks with one or more creatures, if tahngarth is tapped, you may have that opponent gain control of tahngarth until end of combat. if you do, choose a player or planeswalker that opponent is attacking. tahngarth is attacking that player or planeswalker"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(Player(Ir.PlayerKind.AnyOpponent), "Attacks"),
        new Ir.Optional(
            Steps(
                new Ir.GainControl(Player(Ir.PlayerKind.AnyOpponent), ThisCard, new Ir.UntilPhase(new("EndOfCombatStep"))),
                new Ir.JoinsAttack(ThisCard, true)),
            You),
        new Ir.ObjectIs(ThisCard, [TapState.Tapped]));
}
