namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Niko, Light of Hope, held whole with what it means.</summary>
/// <exampledoc>Niko, Light of Hope</exampledoc>
[WholeLine]
public class NikoLightOfHopeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}, {t}: exile target nonlegendary creature you control. shards you control become copies of it until the next end step. return it to the battlefield under its owner's control at the beginning of the next end step"];

    // Exile your creature; shards become copies of it until the next end step, when it returns.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{2}"]), new Ir.TapSelf()],
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], [Not(Supertype.Legendary)], YouControl),
                    Binding: "#1")),
            new Ir.BecomeCopy(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([new("Shard", "EnchantmentType")], Controller: YouControl)),
                new Ir.Reference("#1", "it", "creature"),
                "Becomes",
                new Ir.UntilPhase(new("EndStep", Next: true))),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.ThatPlayer), true)),
                new Ir.ChangeZone(
                    new Ir.Reference("#1", "it", "creature"),
                    new("Battlefield"),
                    UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "it", "creature"))))));
}
