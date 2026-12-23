namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Marooned, held whole with what it means.</summary>
/// <exampledoc>Marooned</exampledoc>
[Fallback]
public class MaroonedRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted permanent doesn't untap during its controller's untap step and can't be beamed up"];

    // Beaming up is one card's own cost (Open Communications), which isn't executable.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.DoesntUntap(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Permanent], [AttachedBy.Enchanted])),
            new("UntapStep", Whose: new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference(null, "its")))));
}
