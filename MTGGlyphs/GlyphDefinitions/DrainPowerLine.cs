namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Drain Power, held whole with what it means.</summary>
/// <exampledoc>Drain Power</exampledoc>
[WholeLine]
public class DrainPowerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target player activates a mana ability of each land they control. then that player loses all unspent mana and you add the mana lost this way"];

    // Their lands tapped for mana, their pool emptied, the mana added to yours.
    public Ir.IrNode Means => new Ir.SpellAbility(new Ir.ManaDrained(new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"), true));
}
