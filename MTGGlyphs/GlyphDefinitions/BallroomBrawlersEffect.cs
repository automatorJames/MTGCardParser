namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Ballroom Brawlers, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ballroom Brawlers</exampledoc>
/// <examplecapture>this creature and up to one other target creature you control both gain your choice of first strike or lifelink until end of turn</examplecapture>
[Dependent]
public class BallroomBrawlersEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature and up to one other target creature you control both gain your choice of first strike or lifelink until end of turn"];

    public Ir.IrNode Means => new Ir.ChoiceOf(
        [
            new Ir.Pump(
                new Ir.Union(
                    [
                        ThisCard,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Creature], Controller: YouControl),
                            1,
                            true,
                            true,
                            "#1")]),
                Keywords: [new("FirstStrike")],
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Pump(
                new Ir.Union(
                    [
                        ThisCard,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Creature], Controller: YouControl),
                            1,
                            true,
                            true,
                            "#1")]),
                Keywords: [new("Lifelink")],
                Duration: new Ir.UntilPhase(new("EndOfTurn")))]);
}
