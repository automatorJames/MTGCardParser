namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Glittering Lion, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Glittering Lion</exampledoc>
[Fallback]
public class GlitteringLionRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{3}: until end of turn, this creature loses \"prevent all damage that would be dealt to this creature"];

    // Any player may pay {3} to remove Glittering Lion's damage prevention ability until end of turn.
    public Ir.IrNode Means => new Ir.ActivatedAbility([new Ir.PayMana(["{3}"])], new Ir.Lasting(
        new Ir.LoseAbility(ThisCard, new Ir.EffectLine(new Ir.PreventDamage(new Ir.Special("All"), To: ThisCard))),
        new Ir.ThisTurn()));
}
