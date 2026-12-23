namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of SOLDIER Military Program, held whole with what it means.</summary>
/// <exampledoc>SOLDIER Military Program</exampledoc>
[Fallback]
public class SoldierMilitaryProgramRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• put a +1/+1 counter on each of up to two soldiers you control"];

    // Up to two soldiers, chosen without targeting.
    public Ir.IrNode Means => new Ir.Mode(
        new Ir.PutCounters(
            new Ir.ObjectSelector(Ir.Quantifier.Count, new([CreatureType.Soldier], Controller: YouControl), 2, true),
            new("+1/+1", 1)));
}
