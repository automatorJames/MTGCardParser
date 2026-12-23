namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Dynaheir, Invoker Adept, held whole with what it means.</summary>
/// <exampledoc>Dynaheir, Invoker Adept</exampledoc>
[Fallback]
public class DynaheirInvokerAdeptRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may activate abilities of other creatures you control as though those creatures had haste"];

    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.Optional(
            new Ir.CanAsThough(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], Controller: YouControl),
                    Other: true,
                    Binding: "#1"),
                "Activate",
                "Haste",
                true),
            You));
}
