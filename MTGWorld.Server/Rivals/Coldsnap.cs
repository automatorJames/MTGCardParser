namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Coldsnap.</summary>
static class ColdsnapRivals
{
    public static readonly Rival[] All =
    [
        // Every small thing on legs is a spare part for a better thing without them.
        new("Arcum Dagsson", "Your Golem, My Parts", "3 Arcum Dagsson; 3 Silver Myr; 2 Myr Moonvessel; 2 Myr Retriever; 2 Vedalken Engineer; 3 Phyrexian Ironfoot; 2 Frogmite; 1 Phyrexian Snowcrusher; 2 Thirst for Knowledge; 1 Vedalken Shackles; 1 Loxodon Warhammer; 1 Icy Manipulator; 1 Mindslaver; 16 Snow-Covered Island"),
        // Nobody wants to block it and nobody can afford not to; with Lure on it, everybody does.
        new("Ohran Viper", "Cold Blood, Warm Supper", "4 Ohran Viper; 3 Boreal Druid; 3 Boreal Centaur; 2 Tangle Asp; 2 Sakura-Tribe Elder; 2 Sosuke's Summons; 1 Sosuke, Son of Seshiro; 1 Seshiro the Anointed; 2 Rimehorn Aurochs; 1 Ronom Hulk; 1 Into the North; 1 Lure; 16 Snow-Covered Forest; 1 Mouth of Ronom"),
        // He can only come from the grave, so somebody has to put him there; after him the whole order gets up again.
        new("Haakon, Stromgald Scourge", "Buried Once, Badly", "3 Haakon, Stromgald Scourge; 3 Putrid Imp; 2 Buried Alive; 4 Stromgald Crusader; 3 Knight of Stromgald; 2 Sanguine Guard; 1 Undead Gladiator; 1 Eastern Paladin; 1 Tresserhorn Skyknight; 2 Chill to the Bone; 1 Macabre Waltz; 17 Snow-Covered Swamp"),
        // He is cheap to hire and eats from the graveyards, which the rest of the deck keeps full for him.
        new("Jötun Grunt", "Mind the Little Men", "4 Jötun Grunt; 2 Millikin; 2 Patrol Hound; 2 Squall Drifter; 2 Ronom Unicorn; 2 Boreal Griffin; 2 Oathsworn Giant; 1 Ivory Guardians; 1 Jareth, Leonine Titan; 2 Swords to Plowshares; 2 Renewed Faith; 1 Gelid Shackles; 14 Snow-Covered Plains; 3 Secluded Steppe"),
        // All the yetis there are, and the snow they come out of.
        new("Stalking Yeti", "Abominable, Thank You", "4 Stalking Yeti; 3 Ohran Yeti; 2 Mountain Yeti; 1 Karplusan Yeti; 2 Karplusan Wolverine; 2 Goblin Rimerunner; 2 Phyrexian Ironfoot; 1 Thermopod; 1 Rimescale Dragon; 3 Skred; 2 Coldsteel Heart; 16 Snow-Covered Mountain; 1 Mouth of Ronom"),
    ];
}
