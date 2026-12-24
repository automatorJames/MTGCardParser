namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Glittering Lynx, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Glittering Lynx</exampledoc>
[Fallback]
public class GlitteringLynxRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}: until end of turn, this creature loses \"prevent all damage that would be dealt to this creature"];

    // Any player may pay {2} to remove Glittering Lynx's damage prevention ability until end of turn.
    public Ir.IrNode Means => new Ir.ActivatedAbility([new Ir.PayMana(["{2}"])], new Ir.Lasting(
        new Ir.LoseAbility(ThisCard, new Ir.EffectLine(new Ir.PreventDamage(new Ir.Special("All"), To: ThisCard))),
        new Ir.ThisTurn()));
}
