namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ride Down, held whole with what it means.</summary>
/// <exampledoc>Ride Down</exampledoc>
[WholeLine]
public class RideDownLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy target blocking creature. creatures that were blocked by that creature this combat gain trample until end of turn"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Destroy(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], [CombatState.Blocking]), Binding: "#1")),
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], With: [new Ir.InCombatWith(new Ir.Reference("#1", "that creature"), "BlockedBy")])),
                Keywords: [new("Trample")],
                Duration: new Ir.UntilPhase(new("EndOfTurn")))));
}
