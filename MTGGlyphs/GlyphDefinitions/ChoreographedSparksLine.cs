namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Choreographed Sparks, held whole with what it means.</summary>
/// <exampledoc>Choreographed Sparks</exampledoc>
[WholeLine]
public class ChoreographedSparksLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• copy target creature spell you control. the copy gains haste and \"at the beginning of the end step, sacrifice this token"];

    public Ir.IrNode Means => new Ir.Mode(
        Steps(
            new Ir.CopySpell(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([Ir.ObjectKind.Spell], [CardType.Creature], YouControl),
                    Binding: "#1")),
            new Ir.Pump(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy])), Keywords: [new("Haste")]),
            new Ir.GrantAbility(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy])),
                new Ir.TriggeredAbility(new Ir.PhaseEvent(new("EndStep", "Beginning")), new Ir.Sacrifice(You, ThisCard)))));
}
