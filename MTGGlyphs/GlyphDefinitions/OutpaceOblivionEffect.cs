namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Outpace Oblivion, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Outpace Oblivion</exampledoc>
[Dependent]
public class OutpaceOblivionEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["it deals 2 damage to each player who doesn't have max speed"];

    // Each player is judged in turn: those whose speed is under 4.
    public Ir.IrNode Means => new Ir.DealDamage(
        ThisCard,
        [new(2, new Ir.PlayerSelector(Ir.PlayerKind.EachPlayer, Where: new Ir.Not(new Ir.HasMaxSpeed())))]);
}
