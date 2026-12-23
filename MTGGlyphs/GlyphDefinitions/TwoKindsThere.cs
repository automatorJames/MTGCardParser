namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"there is an instant card and a sorcery card in your graveyard".</summary>
/// <exampledoc>Flow State</exampledoc>
/// <examplecapture>there is an instant card and a sorcery card in your graveyard</examplecapture>
[Dependent]
public class TwoKindsThere : Glyph
{
    public override Nib[] Nibs => ["there is", Pattern("an?"), Prop(First), "card and", Pattern("an?"), Prop(Second), "card in", Prop(Zone)];

    public CardType First { get; set; }

    public CardType Second { get; set; }

    public PlayersZone Zone { get; set; }
}
