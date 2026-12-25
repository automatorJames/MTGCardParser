using MTGDuel.Server.Decks;

namespace MTGWorld.Server;

/// <summary>
/// Someone met by the way who is no card's creature, and their deck: forty cards of Alpha, in which some make room for others as the sets
/// come out. Each change is of one deck into the next, so that a card brought in may go again.
/// </summary>
public sealed class Waylayer(string name, string deckName, string cards, params (int From, string Swaps)[] later)
{
    public string Name => name;
    public string DeckName => deckName;

    /// <summary>What one calls them to their face.</summary>
    public string Called => $"The {name}";

    /// <summary>The changes in order, each from a set on, by its place in the calendar.</summary>
    public IReadOnlyList<int> Changes { get; } = [.. later.Select(x => x.From)];

    readonly Rival[] _decks = Fitted(name, deckName, cards, later);

    /// <summary>The deck they play with the sets that are out.</summary>
    public Rival At(int released) => _decks[Changes.Count(x => x <= released)];

    static Rival[] Fitted(string name, string deckName, string cards, (int From, string Swaps)[] later)
    {
        List<Rival> decks = [new(name, deckName, cards)];
        foreach (var (_, swaps) in later)
        {
            var deck = decks[^1].Deck.ToDictionary(x => x.Name, x => x.Count);
            foreach (var swap in swaps.Split("; "))
            {
                var (put, taken) = swap.Split(" for ") is [var a, var b] ? (Counted(a), Counted(b)) : throw new FormatException($"{name}: {swap}");
                if (put.Count != taken.Count || deck.GetValueOrDefault(taken.Name) < taken.Count)
                    throw new FormatException($"{name} has no {swap}");
                if ((deck[taken.Name] -= taken.Count) == 0)
                    deck.Remove(taken.Name);
                deck[put.Name] = deck.GetValueOrDefault(put.Name) + put.Count;
            }
            decks.Add(new(name, deckName, string.Join("; ", deck.Select(x => $"{x.Value} {x.Key}"))));
        }
        return [.. decks];
    }

    static DeckEntry Counted(string x) => new(x[(x.IndexOf(' ') + 1)..], int.Parse(x[..x.IndexOf(' ')]));
}

/// <summary>
/// The guards before keeps, dungeons and rings of stones, one to a land; whatever lies in wait there; and the couriers, who now and then
/// play to have back what they were carrying. What they look like and how they carry on is the client's (src/world/waylayers.ts), by the same names.
/// </summary>
public static class Waylayers
{
    const int Arabian = 1, Antiquities = 2, Legends = 3, Dark = 4, Fallen = 5, IceAge = 6, Homelands = 7, Alliances = 8, Mirage = 9, Visions = 10, Weatherlight = 11, Tempest = 12, Stronghold = 13, Exodus = 14, Saga = 15,
        Legacy = 16, Destiny = 17, Masques = 18, Nemesis = 19, Invasion = 21, Apocalypse = 23, Odyssey = 24, Torment = 25, Judgment = 26, Onslaught = 27;

    public static readonly IReadOnlyList<Waylayer> Guards =
    [
        // A goose. All of it flies, or stands in the way.
        new("Honking Warden", "None Shall Pass", "3 Wall of Swords; 4 Mesa Pegasus; 3 Serra Angel; 3 White Knight; 3 Benalish Hero; 2 Castle; 2 Swords to Plowshares; 2 Holy Strength; 1 Samite Healer; 17 Plains",
            (IceAge, "2 Kjeldoran Skyknight for 2 Benalish Hero"), (Homelands, "2 Mesa Falcon for 2 Holy Strength"), (Saga, "3 Pegasus Charger for 3 White Knight"), (Odyssey, "2 Aven Flock for 2 Kjeldoran Skyknight"), (Judgment, "4 Suntail Hawk for 4 Mesa Pegasus")),
        // A hermit crab in a lighthouse.
        new("Lampkeeper", "Keeping the Light On", "3 Wall of Water; 3 Wall of Air; 3 Phantom Monster; 2 Water Elemental; 3 Merfolk of the Pearl Trident; 1 Prodigal Sorcerer; 1 Air Elemental; 2 Sea Serpent; 3 Unsummon; 2 Counterspell; 17 Island",
            (Arabian, "2 Giant Tortoise for 2 Wall of Water"), (Homelands, "2 Giant Oyster for 2 Wall of Air"), (Tempest, "2 Giant Crab for 2 Sea Serpent"), (Saga, "3 Horseshoe Crab for 3 Phantom Monster; 1 Fog Bank for 1 Wall of Water"), (Invasion, "2 Repulse for 2 Unsummon")),
        // A skeleton with all the keys.
        new("Night Porter", "The Wrong Key", "4 Drudge Skeletons; 3 Wall of Bone; 2 Scathe Zombies; 2 Sengir Vampire; 3 Terror; 3 Black Knight; 2 Frozen Shade; 2 Bog Wraith; 2 Drain Life; 17 Swamp",
            (Arabian, "2 Cuombajj Witches for 2 Scathe Zombies"), (Mirage, "3 Restless Dead for 3 Drudge Skeletons"), (Stronghold, "2 Skeleton Scavengers for 2 Frozen Shade"), (Nemesis, "2 Carrion Wall for 2 Wall of Bone")),
        // A furnace that keeps the door.
        new("Furnace Bouncer", "You're Not on the List", "3 Hill Giant; 3 Uthden Troll; 2 Wall of Fire; 2 Wall of Stone; 3 Fire Elemental; 1 Firebreathing; 4 Lightning Bolt; 2 Stone Giant; 2 Dragon Whelp; 1 Earthbind; 17 Mountain",
            (Legends, "2 Wall of Heat for 2 Wall of Stone"), (IceAge, "1 Incinerate for 1 Firebreathing"), (Stronghold, "3 Furnace Spirit for 3 Hill Giant"), (Exodus, "2 Keeper of the Flame for 2 Stone Giant"), (Saga, "1 Arc Lightning for 1 Earthbind"), (Nemesis, "1 Ancient Hydra for 1 Fire Elemental")),
        // A hedge that was clipped into a sergeant.
        new("Hedge Sergeant", "Keep Off the Grass", "3 Wall of Wood; 3 Wall of Brambles; 2 Wall of Ice; 3 Grizzly Bears; 3 Giant Spider; 3 Craw Wurm; 3 Giant Growth; 3 Llanowar Elves; 17 Forest",
            (Dark, "2 Carnivorous Plant for 2 Wall of Wood"), (IceAge, "2 Wall of Pine Needles for 2 Wall of Ice"), (Stronghold, "2 Wall of Blossoms for 2 Carnivorous Plant"), (Saga, "2 Blanchwood Treefolk for 2 Grizzly Bears"), (Masques, "1 Vine Trellis for 1 Wall of Wood"), (Onslaught, "2 Hystrodon for 2 Giant Spider")),
        // A cow of the heath.
        new("Toll Cow", "Payable in Grass", "4 Hurloon Minotaur; 3 Grizzly Bears; 3 War Mammoth; 2 Gray Ogre; 2 Craw Wurm; 3 Stone Rain; 2 Ice Storm; 2 Giant Growth; 2 Lightning Bolt; 9 Forest; 8 Mountain",
            (Legends, "2 Raging Bull for 2 Gray Ogre"), (IceAge, "3 Aurochs for 3 War Mammoth"), (Homelands, "2 Anaba Shaman for 2 Grizzly Bears; 2 Anaba Bodyguard for 2 Raging Bull"), (Legacy, "2 Avalanche Riders for 2 Stone Rain")),
        // A sphinx of salt that has forgotten the riddle.
        new("Salt Sphinx", "What Was the Question?", "3 Phantasmal Forces; 2 Wall of Swords; 3 Mesa Pegasus; 2 White Knight; 3 Merfolk of the Pearl Trident; 1 Prodigal Sorcerer; 2 Air Elemental; 1 Serra Angel; 2 Unsummon; 2 Swords to Plowshares; 2 Phantom Monster; 9 Plains; 8 Island",
            (Arabian, "2 Camel for 2 White Knight"), (Legends, "2 Petra Sphinx for 2 Wall of Swords"), (Mirage, "2 Azimaet Drake for 2 Phantasmal Forces"), (Visions, "2 Man-o'-War for 2 Unsummon"), (Odyssey, "2 Aven Windreader for 2 Phantom Monster")),
        // A turnstile that has come to believe in itself.
        new("Turnstile", "No Change Given", "4 Obsianus Golem; 3 Living Wall; 2 Jade Statue; 2 Clockwork Beast; 2 Juggernaut; 2 Ankh of Mishra; 4 Lightning Bolt; 2 Rod of Ruin; 1 Jayemdae Tome; 1 Fireball; 17 Mountain",
            (Antiquities, "3 Dragon Engine for 3 Living Wall; 2 Yotian Soldier for 2 Obsianus Golem"), (Tempest, "2 Bottle Gnomes for 2 Yotian Soldier"), (Exodus, "1 Sphere of Resistance for 1 Jayemdae Tome"), (Saga, "2 Cathodion for 2 Clockwork Beast"), (Legacy, "2 Thran War Machine for 2 Obsianus Golem")),
        // A silver door that opens for those who knock right.
        new("Standing Door", "Knock, Knock", "4 Living Wall; 4 Obsianus Golem; 3 Juggernaut; 3 Clockwork Beast; 4 Jade Statue; 3 Rod of Ruin; 2 Icy Manipulator; 17 Wastes",
            (Antiquities, "3 Su-Chi for 3 Obsianus Golem; 2 Wall of Spears for 2 Living Wall"), (IceAge, "2 Walking Wall for 2 Living Wall"), (Mirage, "2 Patagia Golem for 2 Clockwork Beast"), (Weatherlight, "2 Steel Golem for 2 Jade Statue"), (Tempest, "1 Phyrexian Hulk for 1 Obsianus Golem")),
    ];

    public static readonly IReadOnlyList<Waylayer> Ambushers =
    [
        // A picnic with nobody at it.
        new("Perfect Picnic", "Everything but the Ants", "3 Savannah Lions; 4 Benalish Hero; 4 Healing Salve; 3 Mesa Pegasus; 4 Pearled Unicorn; 2 White Knight; 2 Crusade; 1 Swords to Plowshares; 17 Plains",
            (Alliances, "2 Carrier Pigeons for 2 Healing Salve"), (Exodus, "2 Soul Warden for 2 Healing Salve"), (Masques, "2 Trap Runner for 2 Pearled Unicorn"), (Invasion, "3 Benalish Trapper for 3 Benalish Hero")),
        // An octopus with a periscope.
        new("Deeper Puddle", "Deeper than It Looks", "4 Merfolk of the Pearl Trident; 2 Lord of Atlantis; 2 Sea Serpent; 3 Water Elemental; 2 Phantasmal Terrain; 3 Unsummon; 2 Psychic Venom; 2 Prodigal Sorcerer; 1 Control Magic; 1 Pirate Ship; 1 Power Sink; 17 Island",
            (Arabian, "3 Dandân for 3 Merfolk of the Pearl Trident"), (Fallen, "2 Homarid for 2 Psychic Venom"), (Homelands, "2 Giant Oyster for 2 Phantasmal Terrain"), (Tempest, "2 Rootwater Hunter for 2 Prodigal Sorcerer; 2 Giant Crab for 2 Homarid"), (Saga, "1 Coral Merfolk for 1 Merfolk of the Pearl Trident")),
        // Three rats in a coat.
        new("Kind Stranger", "Certainly Not Three Rats", "4 Plague Rats; 3 Scathe Zombies; 2 Howl from Beyond; 2 Dark Ritual; 1 Hypnotic Specter; 2 Black Knight; 2 Terror; 2 Fear; 2 Paralyze; 1 Royal Assassin; 2 Frozen Shade; 17 Swamp",
            (IceAge, "3 Pestilence Rats for 3 Scathe Zombies"), (Visions, "2 Crypt Rats for 2 Frozen Shade"), (Tempest, "2 Diabolic Edict for 2 Paralyze"), (Destiny, "2 Ravenous Rats for 2 Black Knight")),
        // Goblins under a painted rock.
        new("Loose Boulder", "Two Goblins and a Rock", "4 Mons's Goblin Raiders; 4 Goblin Balloon Brigade; 2 Goblin King; 2 Gray Ogre; 2 Wall of Stone; 1 Stone Giant; 3 Lightning Bolt; 1 Stone Rain; 2 Disintegrate; 2 Hill Giant; 17 Mountain",
            (Dark, "2 Goblin Rock Sled for 2 Gray Ogre"), (Fallen, "2 Goblin Grenade for 2 Disintegrate"), (Tempest, "3 Mogg Fanatic for 3 Mons's Goblin Raiders"), (Exodus, "1 Raging Goblin for 1 Mons's Goblin Raiders"), (Saga, "2 Goblin Matron for 2 Wall of Stone"), (Onslaught, "2 Goblin Taskmaster for 2 Hill Giant")),
        // A bush with claws.
        new("Innocent Bush", "Do Have a Berry", "4 Shanodin Dryads; 3 Llanowar Elves; 4 Scryb Sprites; 2 Thicket Basilisk; 1 Cockatrice; 3 Grizzly Bears; 3 Giant Growth; 1 Wild Growth; 1 Fog; 1 Web; 17 Forest",
            (Dark, "1 Carnivorous Plant for 1 Web"), (Fallen, "3 Thorn Thallid for 3 Grizzly Bears"), (IceAge, "1 Giant Trap Door Spider for 1 Fog"), (Saga, "2 Blanchwood Treefolk for 2 Shanodin Dryads"), (Masques, "1 Vine Trellis for 1 Wild Growth"), (Odyssey, "1 Stone-Tongue Basilisk for 1 Thicket Basilisk")),
        // A wolf in a fleece with a zip.
        new("Wrong Sheep", "Baa", "3 Savannah Lions; 4 Grizzly Bears; 3 Pearled Unicorn; 2 Llanowar Elves; 2 War Mammoth; 3 Giant Growth; 2 Swords to Plowshares; 2 Holy Strength; 2 Giant Spider; 9 Forest; 8 Plains",
            (Arabian, "2 Wyluli Wolf for 2 Llanowar Elves"), (Legends, "2 Wolverine Pack for 2 War Mammoth"), (IceAge, "2 Snow Hound for 2 Holy Strength"), (Legacy, "2 Lone Wolf for 2 Pearled Unicorn"), (Odyssey, "3 Wild Mongrel for 3 Grizzly Bears")),
        // A well in the middle of the salt.
        new("Convenient Well", "Drink Deep", "3 Drain Life; 3 Phantasmal Forces; 3 Water Elemental; 2 Terror; 2 Unsummon; 2 Phantom Monster; 2 Frozen Shade; 2 Prodigal Sorcerer; 2 Bog Wraith; 2 Drudge Skeletons; 9 Swamp; 8 Island",
            (Arabian, "2 El-Hajjâj for 2 Frozen Shade"), (Visions, "2 Man-o'-War for 2 Unsummon"), (Weatherlight, "2 Phantom Warrior for 2 Phantom Monster"), (Stronghold, "1 Wall of Tears for 1 Water Elemental"), (Invasion, "2 Vodalian Zombie for 2 Drudge Skeletons")),
        // A crate with a boxing glove.
        new("Unattended Crate", "This Side Up", "2 Clockwork Beast; 3 Obsianus Golem; 3 Goblin Balloon Brigade; 3 Ironclaw Orcs; 2 Juggernaut; 3 Lightning Bolt; 1 The Hive; 2 Rod of Ruin; 1 Jade Statue; 1 Shatter; 2 Fireball; 17 Mountain",
            (Arabian, "2 Brass Man for 2 Ironclaw Orcs"), (Antiquities, "2 Clockwork Avian for 2 Clockwork Beast"), (Homelands, "1 Clockwork Steed for 1 Obsianus Golem; 1 Clockwork Swarm for 1 Obsianus Golem"), (Mirage, "1 Lead Golem for 1 Ironclaw Orcs"), (Tempest, "1 Coiled Tinviper for 1 Jade Statue")),
        // A signpost whose every arm points at itself. Some of every color, and no plan.
        new("Helpful Signpost", "Here, There and Elsewhere", "3 Grizzly Bears; 2 Hill Giant; 2 Scathe Zombies; 2 Pearled Unicorn; 1 Phantom Monster; 3 Obsianus Golem; 2 Living Wall; 2 Lightning Bolt; 1 Terror; 1 Swords to Plowshares; 1 Unsummon; 1 Giant Growth; 2 Juggernaut; 4 Forest; 4 Plains; 3 Mountain; 3 Swamp; 3 Island",
            (Arabian, "1 City of Brass for 1 Forest; 1 City of Brass for 1 Plains"), (Tempest, "1 Phyrexian Hulk for 1 Obsianus Golem"), (Invasion, "2 Power Armor for 2 Living Wall; 2 Tribal Flames for 2 Lightning Bolt")),
    ];

    public static readonly IReadOnlyList<Waylayer> Couriers =
    [
        // A mouse under a parcel.
        new("Scurrying Courier", "Handle with Care", "4 Scryb Sprites; 4 Shanodin Dryads; 3 Grizzly Bears; 4 Llanowar Elves; 4 Giant Growth; 2 Instill Energy; 2 War Mammoth; 17 Forest",
            (Exodus, "3 Skyshroud Elite for 3 Grizzly Bears"), (Torment, "2 Basking Rootwalla for 2 Shanodin Dryads")),
        // A hare in a cap.
        new("Nimble Courier", "Not at This Address", "4 Unsummon; 2 Flight; 2 Jump; 4 Merfolk of the Pearl Trident; 3 Phantasmal Forces; 4 Phantom Monster; 2 Prodigal Sorcerer; 2 Air Elemental; 17 Island",
            (Arabian, "3 Flying Men for 3 Merfolk of the Pearl Trident"), (Legends, "2 Boomerang for 2 Jump"), (Visions, "3 Man-o'-War for 3 Phantasmal Forces"), (Tempest, "2 Wind Drake for 2 Phantom Monster; 1 Capsize for 1 Flight"), (Masques, "1 Hoodwink for 1 Flight")),
        // A snail with a golden shell.
        new("Gilded Courier", "Express, Allegedly", "2 Wall of Swords; 3 Samite Healer; 4 Pearled Unicorn; 2 Serra Angel; 1 Northern Paladin; 3 White Knight; 2 Castle; 2 Holy Armor; 2 Swords to Plowshares; 1 Veteran Bodyguard; 1 Savannah Lions; 17 Plains",
            (IceAge, "2 Kjeldoran Warrior for 2 Holy Armor"), (Visions, "2 Longbow Archer for 2 White Knight"), (Masques, "2 Crossbow Infantry for 2 Pearled Unicorn"), (Onslaught, "2 Whipcorder for 2 Pearled Unicorn")),
        // A pair of winged boots.
        new("Fabled Courier", "Boots, No Filling", "2 Serra Angel; 3 Mesa Pegasus; 3 White Knight; 3 Lightning Bolt; 2 Dragon Whelp; 2 Roc of Kher Ridges; 2 Goblin Balloon Brigade; 2 Fireball; 2 Swords to Plowshares; 2 Savannah Lions; 9 Plains; 8 Mountain",
            (IceAge, "2 Incinerate for 2 Fireball"), (Saga, "2 Pegasus Charger for 2 Mesa Pegasus"), (Apocalypse, "2 Goblin Legionnaire for 2 Goblin Balloon Brigade")),
    ];

    public static readonly IReadOnlyList<Waylayer> All = [.. Guards, .. Ambushers, .. Couriers, .. HallPlayers.All];

    static readonly Dictionary<string, Waylayer> ByName = All.ToDictionary(x => x.Name);
    public static Waylayer Of(string name) => ByName.GetValueOrDefault(name ?? "");
}
