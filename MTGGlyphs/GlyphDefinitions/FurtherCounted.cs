namespace MTGGlyphs.GlyphDefinitions;

/// <summary>More that can be counted: mana symbols, unspent mana, players told apart, things that happened.</summary>
/// <exampledoc>Outrage Shaman</exampledoc>
/// <examplecapture>red mana symbols in the mana costs of permanents you control</examplecapture>
[Dependent]
public class FurtherCounted : GlyphOneOf
{
    public ManaSymbolsIn ManaSymbolsIn { get; set; }

    public UnspentManaHeld UnspentManaHeld { get; set; }

    public UnlockedDoorsAmong UnlockedDoorsAmong { get; set; }

    public YoursTheyControl YoursTheyControl { get; set; }

    public FullGraveyards FullGraveyards { get; set; }

    public AspectsItHas AspectsItHas { get; set; }

    public CountersAmongPlayers CountersAmongPlayers { get; set; }

    public PlayersToldApart PlayersToldApart { get; set; }

    public CardsNewInGraveyard CardsNewInGraveyard { get; set; }

    public CardsPutIntoGraveyard CardsPutIntoGraveyard { get; set; }

    public CountedEvents? Events { get; set; }
}
