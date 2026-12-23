namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The mana value of a commander: "the greatest mana value of a commander you own on the battlefield or in the command zone", "the greatest mana value among your commanders".</summary>
/// <exampledoc>Cloudkill</exampledoc>
/// <examplecapture>the greatest mana value of a commander you own on the battlefield or in the command zone</examplecapture>
[Dependent]
public class CommandersManaValue : Glyph
{
    public override Nib[] Nibs => ["the", Pattern("(?:greatest )?mana value (?:of a commander (?:you|they) own on the battlefield or in the command zone|among your commanders)")];
}
