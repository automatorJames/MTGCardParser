namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Curator of Sun's Creation, held whole with what it means.</summary>
/// <exampledoc>Curator of Sun's Creation</exampledoc>
[WholeLine]
public class CuratorOfSunsCreationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you discover, discover again for the same value. this ability triggers only once each turn"];

    // Whenever you discover, discover again for the same value, once each turn.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.PlayerEvent(You, "Discovers"),
                new Ir.KeywordAction([new("Discover", new Ir.Special("ThatMany"))])),
            new Ir.ActivationLimits([new("OnceEachTurn")])]);
}
