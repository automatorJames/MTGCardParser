namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Assembly-Worker, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Assembly-Worker</exampledoc>
[Dependent]
public class AssemblyWorkerEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target", Nib.This, "creature gets +1/+1 until end of turn"];

    public Ir.IrNode Means => new Ir.Pump(
        new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], [Ir.Distinction.NamedThis]), Binding: "#1"),
        1,
        1,
        Duration: new Ir.UntilPhase(new("EndOfTurn")));
}
