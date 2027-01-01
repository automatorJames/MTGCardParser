namespace MTGWorld.Server;

/// <summary>The decks of the creatures of New Phyrexia.</summary>
static class NewPhyrexiaRivals
{
    public static readonly Rival[] All =
    [
        // Her congregation comes first, small and plentiful, each with a golem at its side: and then she makes them all perfect.
        new("Elesh Norn, Grand Cenobite", "All Shall Be Porcelain", "2 Elesh Norn, Grand Cenobite; 3 Porcelain Legionnaire; 3 Blade Splicer; 2 Suture Priest; 1 Inquisitor Exarch; 2 Hero of Bladehold; 2 Master Splicer; 2 Shattered Angel; 1 Chancellor of the Annex; 1 Batterskull; 2 Pristine Talisman; 2 Journey to Nowhere; 17 Plains"),
        // Ten mana for seven cards a turn: myr and talismans count the days while walls and probes keep the laboratory shut.
        new("Jin-Gitaxias, Core Augur", "Seven Thoughts a Night", "2 Jin-Gitaxias, Core Augur; 3 Plated Seastrider; 3 Palladium Myr; 2 Alloy Myr; 2 Deceiver Exarch; 2 Darkslick Drake; 1 Phyrexian Ingester; 1 Chancellor of the Spires; 2 Pristine Talisman; 2 Gitaxian Probe; 2 Vapor Snag; 1 Tezzeret's Gambit; 17 Island"),
        // Everything in it is glad to die, for she whispers and it gets up again; yours are asked to die as well.
        new("Sheoldred, Whispering One", "Get Up, Little One", "3 Sheoldred, Whispering One; 3 Fume Spitter; 3 Vault Skirge; 2 Phyrexian Rager; 3 Skinrender; 1 Entomber Exarch; 2 Pith Driller; 1 Reaper of Sheoldred; 1 Massacre Wurm; 2 Geth's Verdict; 2 Go for the Throat; 17 Swamp"),
        // The furnace is open: his priests pay for him early, and whatever follows him out comes running.
        new("Urabrask the Hidden", "Run from the Furnace", "3 Urabrask the Hidden; 2 Furnace Scamp; 3 Goblin Wardriver; 3 Priest of Urabrask; 2 Blisterstick Shaman; 2 Ogre Resister; 1 Scoria Elemental; 2 Moltensteel Dragon; 1 Chancellor of the Forge; 2 Arc Trail; 2 Volt Charge; 17 Mountain"),
        // First the forest feeds him, and then he feeds on everything: each land twice, and a bigger mouth every turn.
        new("Vorinclex, Voice of Hunger", "Seconds, Thirds, Everything", "3 Vorinclex, Voice of Hunger; 3 Llanowar Elves; 3 Viridian Emissary; 2 Rampant Growth; 2 Tangle Mantis; 2 Rotted Hystrix; 2 Thundering Tanadon; 2 Alpha Tyrranax; 1 Engulfing Slagwurm; 1 Liege of the Tangle; 1 Green Sun's Zenith; 2 Beast Within; 16 Forest"),
    ];
}
