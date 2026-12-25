namespace MTGWorld.Server;

static class IceAgeRivals
{
    public static readonly Rival[] All =
    [
        // It goes back to the hand for nothing, so the Wrath passes over it.
        new("Blinking Spirit", "Now You See It", "4 Blinking Spirit; 3 Chapel Geist; 1 Voiceless Spirit; 2 Thunder Spirit; 2 Niblis of the Mist; 2 Squall Drifter; 1 Hollowhenge Spirit; 1 Windborn Muse; 1 Gallows Warden; 1 Hikari, Twilight Guardian; 1 Wrath of God; 2 Swords to Plowshares; 2 On Thin Ice; 16 Snow-Covered Plains; 1 Kjeldoran Outpost"),
        // Eleven mana is a long winter: walls to wait behind, then stones that give two and three, or the Amulet.
        new("Polar Kraken", "The Ice Gives Way", "3 Polar Kraken; 2 Icebreaker Kraken; 3 Quicksilver Amulet; 3 Kraken Hatchling; 2 Glacial Wall; 2 Thran Dynamo; 2 Coldsteel Heart; 2 Worn Powerstone; 2 Winter's Rest; 2 Counterspell; 17 Snow-Covered Island"),
        new("Knight of Stromgald", "Winter over Stromgald", "4 Knight of Stromgald; 3 Stromgald Crusader; 1 Stromgald Cabal; 2 Order of the Ebon Hand; 2 Black Knight; 1 Knight of Dusk; 2 Shadow Rider; 1 Abyssal Specter; 2 Dark Ritual; 2 Dark Banishing; 2 Bad Moon; 1 Soul Burn; 17 Snow-Covered Swamp"),
        new("Karplusan Yeti", "Look Behind You", "4 Karplusan Yeti; 2 Mountain Yeti; 2 Ohran Yeti; 3 Stalking Yeti; 2 Summit Prowler; 1 Umaro, Raging Yeti; 2 Alpine Guide; 2 Karplusan Wolverine; 3 Skred; 2 Incinerate; 17 Snow-Covered Mountain"),
        new("Woolly Mammoths", "Walk in My Footprints", "4 Woolly Mammoths; 2 Trained Armodon; 2 War Mammoth; 1 Wild Elephant; 1 Battle Mammoth; 1 Honey Mammoth; 1 Aggressive Mammoth; 3 Fyndhorn Elves; 2 Into the North; 2 Call of the Herd; 1 Elephant Guide; 2 Blizzard Brawl; 1 Giant Growth; 17 Snow-Covered Forest"),
    ];
}
