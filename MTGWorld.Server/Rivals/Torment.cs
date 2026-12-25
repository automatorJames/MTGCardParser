namespace MTGWorld.Server;

/// <summary>The decks of the creatures of Torment.</summary>
static class TormentRivals
{
    public static readonly Rival[] All =
    [
        // Shades that drink swamps, and the Cabal's coffers to pour them out of.
        new("Nantuko Shade", "The Dark Has Elbows", "4 Nantuko Shade; 2 Whispering Shade; 1 Frozen Shade; 1 Ihsan's Shade; 3 Mesmeric Fiend; 2 Cabal Torturer; 1 Shambling Swarm; 1 Repentant Vampire; 2 Laquatus's Champion; 2 Chainer's Edict; 1 Dark Banishing; 1 Mutilate; 1 Corrupt; 1 Mind Sludge; 15 Swamp; 2 Cabal Coffers"),
        // Nightmares, each of which takes something away as it comes in, and gives it back only when it is gone; Chainer dreams them up again.
        new("Faceless Butcher", "Nothing Above the Neck", "4 Faceless Butcher; 1 Chainer, Dementia Master; 2 Mesmeric Fiend; 2 Slithery Stalker; 2 Gravegouger; 2 Soul Scourge; 1 Laquatus's Champion; 2 Boneshard Slasher; 2 Dusk Imp; 1 Childhood Horror; 1 Cabal Surgeon; 2 Crippling Fatigue; 1 Zombify; 16 Swamp; 1 Cabal Pit"),
        // Whatever is poured away here comes back in another shape.
        new("Aquamoeba", "There's a Fish in It", "4 Aquamoeba; 2 Skywing Aven; 2 Cephalid Looter; 2 Hydromorph Guardian; 2 Hydromorph Gull; 1 Water Elemental; 1 Pulsating Illusion; 2 Aven Fisher; 1 Llawan, Cephalid Empress; 2 Circular Logic; 2 Deep Analysis; 1 Aether Burst; 1 Persuasion; 16 Island; 1 Cephalid Coliseum"),
        // Every spell burns twice: once as it is cast, and again out of the graveyard from the wizard's hand.
        new("Grim Lavamancer", "The Floor Is Lava", "4 Grim Lavamancer; 2 Hell-Bent Raider; 2 Longhorn Firebeast; 2 Pitchstone Wall; 2 Chainflinger; 2 Pardic Firecat; 1 Savage Firecat; 1 Crazed Firecat; 2 Firebolt; 2 Flame Burst; 2 Fiery Temper; 1 Lightning Bolt; 1 Violent Eruption; 15 Mountain; 1 Barbarian Ring"),
        // Lizards that would sooner lie in the sun, and are at their best when thrown away.
        new("Basking Rootwalla", "Five More Minutes", "4 Basking Rootwalla; 2 Rootwalla; 2 Plated Rootwalla; 1 Leaping Lizard; 3 Wild Mongrel; 2 Werebear; 1 Krosan Archer; 1 Nantuko Cultivator; 2 Arrogant Wurm; 1 Gurzigost; 1 Centaur Veteran; 1 Narcissism; 1 Muscle Burst; 1 Call of the Herd; 1 Roar of the Wurm; 15 Forest; 1 Centaur Garden"),
    ];
}
