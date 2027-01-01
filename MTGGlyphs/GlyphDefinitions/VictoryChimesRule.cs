namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Victory Chimes, held whole with what it means.</summary>
/// <exampledoc>Victory Chimes</exampledoc>
[Fallback]
public class VictoryChimesRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: a player of your choice adds {c}"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        Steps(
            new Ir.ChooseEffect(You, ["Player"]),
            new Ir.PlayerDoes(new Ir.Reference(null, "that player"), new Ir.AddMana([new Ir.ManaAmount(["{c}"])]))));
}
