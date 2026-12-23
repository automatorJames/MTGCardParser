namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Wicked Akuba, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Wicked Akuba</exampledoc>
[Dependent]
public class WickedAkubaEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target player dealt damage by this creature this turn loses 1 life"];

    // Any player dealt damage this turn qualifies, not only one dealt damage by this creature.
    public Ir.IrNode Means => new Ir.LoseLife(
        new Ir.PlayerSelector(
            Ir.PlayerKind.TargetPlayer,
            Binding: "#1",
            Where: new Ir.Happened(new Ir.PlayerAction(new Ir.Reference(null, "who"), "WasDealtDamage", ThisCard), "ThisTurn")),
        1);
}
