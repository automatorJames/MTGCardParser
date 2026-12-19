namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Haste's shorter reminder predicate, without the tap: "can attack as soon as it comes under your control". Apart from AttackAndTapAtOnce so a bare "can attack this turn" stays StockReminder's.</summary>
/// <exampledoc>Eivor, Battle-Ready</exampledoc>
/// <examplecapture>can attack as soon as it comes under your control</examplecapture>
[Dependent]
public class AttackAtOnce : Glyph, IPredicate
{
    public override Nib[] Nibs => ["can attack as soon as it comes under your control"];
}
