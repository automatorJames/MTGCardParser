namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"(Cast only from your graveyard. Then exile it.)": the reminder of a Vengeance sorcery on the back of a creature, which is the rule of aftermath in other words.</summary>
/// <exampledoc>Hela, Mistress of Darkness // Dark Tutor</exampledoc>
[WholeLine]
public class VengeanceReminder : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["(cast only from your graveyard. then exile it.)"];

    public string Reads => "aftermath (cast this spell only from your graveyard. then exile it.)";
}
