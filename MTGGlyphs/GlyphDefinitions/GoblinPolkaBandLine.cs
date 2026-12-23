namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Goblin Polka Band, held whole with what it means.</summary>
/// <exampledoc>Goblin Polka Band</exampledoc>
[WholeLine]
public class GoblinPolkaBandLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}, {t}, pay {r} for each target: tap any number of random target creatures. goblins tapped in this way do not untap during their controllers' next untap phases"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{2}", "{x}"], "Red"), new Ir.TapSelf()],
        Steps(
            new Ir.Tap(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], [Ir.Manner.AtRandom]),
                    new Ir.Variable("X"),
                    Binding: "#1")),
            new Ir.DoesntUntap(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CreatureType.Goblin], With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "them"))])),
                new(
                    "UntapStep",
                    Whose: new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference(null, "its")),
                    Next: true))));
}
