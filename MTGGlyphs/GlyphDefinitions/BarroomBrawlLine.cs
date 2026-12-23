namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Barroom Brawl, held whole with what it means.</summary>
/// <exampledoc>Barroom Brawl</exampledoc>
[WholeLine]
public class BarroomBrawlLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target creature you control fights target creature the opponent to your left controls. then that player may copy this spell and may choose new targets for the copy"];

    // The opponent to your left is the one opponent; then that player may copy this spell, the copy theirs (so its fight is their creature against yours), with new targets.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                new Ir.Fight(
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.EachOpponent))),
                        Binding: "#2"))),
            new Ir.SpellAbility(
                new Ir.Optional(
                    new Ir.CopySpell(ThisCard, NewTargets: true, Controller: Player(Ir.PlayerKind.EachOpponent)),
                    Player(Ir.PlayerKind.EachOpponent)))]);
}
