namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Hemlock Vial, held whole with what it means.</summary>
/// <exampledoc>Hemlock Vial</exampledoc>
[WholeLine]
public class HemlockVialLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{b}, {t}, sacrifice this artifact: each equipped creature and equipment you control gains deathtouch until end of turn"];

    // Deathtouch for each equipped creature you control, then for each equipment you control.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{b}"]), new Ir.TapSelf(), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
        Steps(
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Creature], [PermanentDesignation.Equipped], YouControl)),
                Keywords: [new("Deathtouch")],
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Each, new([new("Equipment", "ArtifactType")], Controller: YouControl)),
                Keywords: [new("Deathtouch")],
                Duration: new Ir.UntilPhase(new("EndOfTurn")))));
}
