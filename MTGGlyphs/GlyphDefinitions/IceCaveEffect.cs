namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Ice Cave, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ice Cave</exampledoc>
[Dependent]
public class IceCaveEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["any other player may pay that spell's mana cost"];

    // Any player who doesn't control the spell may pay its mana cost (x as chosen); if one does, the spell is countered.
    public Ir.IrNode Means => new Ir.Optional(
        new Ir.PayCost(
            new Ir.PayManaCostOf(new Ir.Reference(null, "that spell")),
            new Ir.PlayerSelector(
                Ir.PlayerKind.AnyPlayer,
                Where: new Ir.Controls(new Ir.Reference(null, "who"), new Ir.Reference(null, "that spell"), true))),
        new Ir.PlayerSelector(
            Ir.PlayerKind.AnyPlayer,
            Where: new Ir.Controls(new Ir.Reference(null, "who"), new Ir.Reference(null, "that spell"), true)));
}
