namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Missy, held whole with what it means.</summary>
/// <exampledoc>Missy</exampledoc>
[Fallback]
public class MissyRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, each opponent faces a villainous choice — each artifact creature you control deals 1 damage to that opponent, or you draw a card and chaos ensues"];

    // Chaos ensues only on a plane, and there is none here.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        new Ir.ChoiceOf(
            [
                new Ir.DealDamage(
                    new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Creature], [CardType.Artifact], YouControl)),
                    [new(1, new Ir.Reference(null, "that player"))]),
                new Ir.Draw(You, 1)],
            Chooser: Player(Ir.PlayerKind.EachOpponent)));
}
