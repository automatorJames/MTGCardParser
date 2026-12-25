namespace MTGWorld.Server;

/// <summary>What is down there. Fish from the commonest to the seldomest, with their lengths in inches.</summary>
public static class Water
{
    public sealed record FishKind(string Name, int Least, int Most, string Says);

    public static readonly FishKind[] Fish =
    [
        new("A Small Fish", 3, 7, "It has the look of somebody who has left the stove on."),
        new("The Same Small Fish", 3, 7, "It remembers you. This is awkward for you both."),
        new("A Flat Fish", 8, 15, "It was round until Tuesday. There was a cart."),
        new("A Fish Who Was Just Leaving", 6, 12, "\u201cNo, no,\u201d says its face. \u201cDon\u2019t get up.\u201d"),
        new("A Crab", 5, 9, "You haven\u2019t caught it. It has caught you. Shake hands, and part."),
        new("A Fish Out of Water", 7, 14, "It didn\u2019t need you to point it out."),
        new("Two Fish", 10, 18, "They were in the middle of something."),
        new("A Fish with Glasses", 9, 14, "So that\u2019s how they\u2019ve been reading the sign that says NO FISHING."),
        new("An Eel", 20, 34, "Or a very committed rope."),
        new("A Fish of Good Family", 14, 24, "It will be writing to its uncle about this."),
        new("A Sleepy Trout", 15, 26, "You put it back without waking it. You\u2019ll never be thanked."),
        new("A Singing Bass", 16, 28, "It knows one song. Everybody has asked it to stop."),
        new("A Very Old Carp", 24, 36, "It knew this lake when it was a puddle, and says it was a better puddle."),
        new("A Swordfish, Unarmed", 40, 60, "It handed the sword in at the gate, like everyone else."),
        new("Grandmother Pike", 38, 56, "She\u2019s coming quietly. That\u2019s what worries you."),
        new("A Medium Serpent", 60, 110, "It would be larger if you hadn\u2019t an island. You haven\u2019t an island. Put it down."),
    ];

    public static readonly (string Name, string Says)[] Junk =
    [
        ("A Left Boot", "The other one is on somebody who thinks about this one every day."),
        ("Another Left Boot", "There\u2019s a left-footed giant down there, or a shop."),
        ("A Merfolk\u2019s Homework", "Four out of ten. \u201cSee me.\u201d"),
        ("A Message in a Bottle", "It says: \u201cPlease stop throwing bottles.\u201d"),
        ("A Rope", "Or an eel with no ambition."),
        ("An Anchor", "Somewhere behind you a ship is beginning to feel free."),
        ("A Door", "You knock. Nobody\u2019s in. It\u2019s wet."),
        ("Weeds", "Somewhere a mermaid has clapped both hands to her head."),
        ("The Moon", "On closer inspection, a plate."),
        ("A Fishing Rod", "With a line on it, and on the end of that, a small, disappointed fisher. You let him go."),
        ("A Sign", "It says NO FISHING. You throw it back, and see and hear nothing."),
        ("An Umbrella", "It\u2019s dry inside. It has done its job, and it wants you to know."),
        ("The Lake\u2019s Plug", "You put it back. You put it back quite quickly."),
        ("A Second Hook", "The two hooks look at each other. You feel that you should go."),
    ];

    public static readonly string[] Purses = ["It belonged to somebody who jumped from bridge to bridge, and was nearly right.", "The coins are cold, and one of them is looking at you. That one is a snail.", "Inside is a note: \u201cFor the ferryman.\u201d He must have learned to swim."];
    public static readonly string[] Damp = ["It\u2019s damp, but it has seen things.", "Somebody down there has been keeping it flat under a stone. They\u2019ll be upset.", "The fish was using it as a bookmark.", "It comes up shining. It\u2019s only wet, but let it have this."];
}

/// <summary>The scarecrow's riddles. The answers stay here.</summary>
public static class Riddles
{
    public sealed record Riddle(string Text, string[] Choices, int Answer, string Right, string Wrong);

    public static readonly Riddle[] All =
    [
        new("I stand in a field all day with my arms held out, and in twenty years nobody has hugged me. What am I?", ["A windmill", "A tree", "You", "A signpost"], 2,
            "Yes. It wasn\u2019t much of a riddle. It was more of a remark.", "It\u2019s warmer than that. It\u2019s nearer than that. It has straw in it."),
        new("The more of me you take, the more of me you leave behind you. What am I?", ["Coins", "Footsteps", "Advice", "Couriers"], 1,
            "Footsteps! I\u2019ve never taken one. I\u2019ve only read about them.", "You\u2019d need to walk away to see it. Don\u2019t, though. Stay."),
        new("Forty of us live in one box. We\u2019re cut every day, and not one of us has ever bled.", ["A loaf", "Barbers", "Carrots", "Cards"], 3,
            "A deck of them! The crows play. I\u2019m not allowed. I can\u2019t bend my arms to hold my hand up.", "Closer to your pocket. No, the other pocket."),
        new("Everybody who leaves town goes through me, and I\u2019ve never been anywhere.", ["The gate", "The mayor", "The soup", "The well"], 0,
            "The gate. We write to each other. She\u2019s very open.", "It has hinges. The mayor hasn\u2019t got hinges. I asked."),
        new("You\u2019re sad to have none of me, happy to have three, and sad again to have seven.", ["A brother", "A pie", "A land", "A good idea"], 2,
            "Lands! It\u2019s the same with crows.", "Think of your hand. Think of the last time you sighed at it."),
        new("I go up the hill and down the hill, and I\u2019ve never once moved.", ["The dragon", "A rumor", "The road", "A snail"], 2,
            "The road. We\u2019re close. It goes right past me every day.", "You\u2019re standing about four feet from it."),
        new("I\u2019ve a mouth and never eat. I\u2019ve a bed and never sleep.", ["The innkeeper", "A river", "A giant", "My cousin"], 1,
            "A river. I had thought my cousin, too, but he sleeps.", "It runs, as well. That narrows it down. The innkeeper has a bad knee."),
        new("I sit on a scarecrow\u2019s shoulder all day long, and I\u2019m supposed to be terrified.", ["The dew", "The night", "A crow", "A hat"], 2,
            "That\u2019s Martin. He isn\u2019t terrified. We\u2019ve agreed not to bring it up at harvest.", "Look slightly to my left. No, my left. He\u2019s waving."),
        new("When you need me you throw me away, and when you\u2019ve no more use for me you pull me in again.", ["A friend", "A spear", "The top card", "An anchor"], 3,
            "An anchor! I don\u2019t know what one is. A sailor told me that one, and then he left.", "It\u2019s heavy, wet and full of knots. That could be a friend, I grant you."),
        new("Give me a dinner and I\u2019ll live. Give me a drink and I\u2019ll die.", ["A fire", "The goat", "A goldfish", "My uncle"], 0,
            "A fire. I don\u2019t much like that one. I\u2019m mostly straw. Could we do another?", "I\u2019d rather not give hints about this one. It might hear us."),
        new("I\u2019ve no legs and no wings and I never buy a ticket, but I\u2019ll be in every town by nightfall.", ["The post", "Mud", "The dark", "A song"], 2,
            "The dark. It always comes and stands with me. It\u2019s better company than people say.", "Bigger. And on time. So it isn\u2019t the post."),
        new("Two put me down, one picks me up, and the other says that they never liked me anyway.", ["The ante", "A baby", "A heavy table", "The bill"], 0,
            "The ante! I had a card once. I put it up against a crow.", "It\u2019s flat. It\u2019s on the table before anybody has done anything wrong."),
        new("Tell me to nobody and you still have me. Tell me to somebody and I\u2019m gone.", ["A secret", "A bird", "A joke", "Your name"], 0,
            "A secret. I have eleven. The corn tells me. It\u2019s all ears.", "Shh. No, that was a hint. That was the hint."),
        new("I haven\u2019t a brain or a pair of hands, and yet the whole field bows when I go by.", ["The farmer", "The wind", "A scarecrow", "The king"], 1,
            "The wind. It\u2019s got two of my hats. Would you mention it, if you\u2019re going that way?", "I\u2019d like to say it was the scarecrow. I\u2019d really like to."),
    ];
}

/// <summary>What the well has to say to the questions people always ask, in the order of the client's list (ui/screens/well.tsx).</summary>
public static class Well
{
    public static readonly string[][] Answers =
    [
        // Will I ever be rich?
        ["Mana Short", "Armageddon", "Power Sink", "Sol Ring", "Balance", "Mind Twist", "Black Lotus", "Ivory Tower", "Winter Orb", "Fellwar Stone"],
        // Does anybody love me?
        ["Lure", "Fear", "Phantom Monster", "Healing Salve", "Unsummon", "Wall of Wood", "Scryb Sprites", "Regeneration", "Ghost Ship", "Island Sanctuary"],
        // What's for supper?
        ["Craw Wurm", "Giant Spider", "Plague Rats", "Drudge Skeletons", "Wild Growth", "Birds of Paradise", "Fungusaur", "Scavenging Ghoul", "Carnivorous Plant", "Bog Rats"],
        // Where did I leave my keys?
        ["Underground Sea", "Sinkhole", "Lord of the Pit", "Volcanic Island", "Demonic Tutor", "Kudzu", "Conservator", "Bayou", "Bottomless Vault", "Maze of Ith"],
        // Should I do it?
        ["Terror", "Berserk", "Counterspell", "Fog", "Stone Rain", "Time Walk", "Earthbind", "Wrath of God", "Fork", "Fireball", "Panic"],
        // What's wrong with my deck?
        ["Mana Flare", "Mana Short", "Clone", "Disintegrate", "Twiddle", "Nevinyrral's Disk", "Feedback", "Howling Mine", "Fissure", "Mana Leak"],
        // What will the weather do?
        ["Fog", "Lightning Bolt", "Earthquake", "Hurricane", "Tsunami", "Flashfires", "Ice Storm", "Stream of Life", "Gloom", "Sunglasses of Urza", "Cyclone"],
        // Who ate the cake?
        ["Hypnotic Specter", "Gray Ogre", "Hill Giant", "Scathe Zombies", "Thicket Basilisk", "Uthden Troll", "Grizzly Bears", "Sengir Vampire", "Mons's Goblin Raiders", "Nettling Imp"],
    ];

    /// <summary>What sort of card a question is asking after, or null.</summary>
    public static string KindOf(string words) => words.Trim().ToLowerInvariant().Split(' ', 2)[0].TrimEnd('\'', '\u2019', 's', '?') switch
    {
        "who" or "whom" or "whose" => "Creature",
        "where" => "Land",
        "why" => "Enchantment",
        "what" or "which" => "Artifact",
        "when" or "how" => "Sorcery",
        "" => null,
        _ => "Instant",
    };
}
