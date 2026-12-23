namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Whip Vine, held whole with what it means.</summary>
/// <exampledoc>Whip Vine</exampledoc>
[WholeLine]
public class WhipVineLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: tap target creature with flying blocked by this creature. that creature doesn't untap during its controller's untap step for as long as this creature remains tapped"];

    // The target is a creature with flying this creature is blocking.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        Steps(
            new Ir.Tap(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], With: [new Ir.HasKeywords(["Flying"]), new Ir.InCombatWith(ThisCard, "BlockedBy")]),
                    Binding: "#1")),
            new Ir.DoesntUntap(
                new Ir.Reference("#1", "that creature", "creature"),
                new("UntapStep", Whose: new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference(null, "its"))),
                new Ir.Did(new Ir.Remains(ThisCard, "Tapped")))));
}
