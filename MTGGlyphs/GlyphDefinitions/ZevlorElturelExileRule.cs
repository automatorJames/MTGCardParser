namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Zevlor, Elturel Exile, held whole with what it means.</summary>
/// <exampledoc>Zevlor, Elturel Exile</exampledoc>
[Fallback]
public class ZevlorElturelExileRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}, {t}: when you next cast an instant or sorcery spell that targets only a single opponent or a single permanent an opponent controls this turn, for each other opponent, choose that player or a permanent they control, copy that spell, and the copy targets the chosen player or permanent"];

    // There is no other opponent in a two-player game.
    public Ir.IrNode Means => new Ir.ActivatedAbility([new Ir.PayMana(["{2}"]), new Ir.TapSelf()], Steps());
}
