namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Victory Chimes, held whole with what it means.</summary>
/// <exampledoc>Victory Chimes</exampledoc>
[Fallback]
public class VictoryChimesRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: a player of your choice adds {c}"];

    // Two players: you choose yourself.
    public Ir.IrNode Means => new Ir.ActivatedAbility([new Ir.TapSelf()], new Ir.AddMana([new Ir.ManaAmount(["{c}"])]));
}
