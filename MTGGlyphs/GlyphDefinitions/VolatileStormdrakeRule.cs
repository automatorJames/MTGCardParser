namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Volatile Stormdrake, held whole with what it means.</summary>
/// <exampledoc>Volatile Stormdrake</exampledoc>
[Fallback]
public class VolatileStormdrakeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["flying, hexproof from activated and triggered abilities"];

    // As Shanna, Sisay's Legacy.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.KeywordLine([new("Flying")]),
            new Ir.StaticAbility(new Ir.CantBeTargeted(ThisCard, ["Abilities"], new(Player(Ir.PlayerKind.YourOpponents))))]);
}
