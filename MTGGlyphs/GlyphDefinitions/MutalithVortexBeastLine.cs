namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mutalith Vortex Beast, held whole with what it means.</summary>
/// <exampledoc>Mutalith Vortex Beast</exampledoc>
[WholeLine]
public class MutalithVortexBeastLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["warp vortex — when this creature enters, flip a coin for each opponent you have. for each flip you win, draw a card. for each flip you lose, this creature deals 3 damage to that player"];

    public Ir.IrNode Means => new Ir.FlavorAbility(
        "warp vortex",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
            Steps(
                new Ir.FlipCoin(You),
                new Ir.Conditional(new Ir.OutcomeCondition(You, "WonFlip"), new Ir.Draw(You, 1)),
                new Ir.Conditional(
                    new Ir.OutcomeCondition(You, "LostFlip"),
                    new Ir.DealDamage(ThisCard, [new(3, Player(Ir.PlayerKind.EachOpponent))])))));
}
