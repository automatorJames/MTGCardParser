namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Leonin Arbiter, held whole with what it means.</summary>
/// <exampledoc>Leonin Arbiter</exampledoc>
[WholeLine]
public class LeoninArbiterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["players can't search libraries. any player may pay {2} for that player to ignore this effect until end of turn"];

    // Players can't search libraries unless they pay {2} to ignore this effect until end of turn.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.PlayerCant(Player(Ir.PlayerKind.EachPlayer), "SearchLibrariesUnlessPaidTwo"));
}
