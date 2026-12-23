namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Light Up the Night, held whole with what it means.</summary>
/// <exampledoc>Light Up the Night</exampledoc>
[WholeLine]
public class LightUpTheNightSecondLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["flashback—{3}{r}, remove x loyalty counters from among planeswalkers you control. if you cast this spell this way, x can't be 0. (you may cast this card from your graveyard for its flashback cost. then exile it"];

    // Flashback for {3}{R} and X loyalty from your planeswalkers, X at least 1.
    public Ir.IrNode Means => new Ir.KeywordLine(
        [
            new(
                "Flashback",
                Cost: new Ir.CompoundCost(
                    [
                        new Ir.PayMana(["{3}", "{r}"]),
                        new Ir.ActionCost(
                            new Ir.RemoveCounters(
                                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Planeswalker], Controller: YouControl)),
                                new("loyalty", new Ir.Variable("X"))))]))]);
}
