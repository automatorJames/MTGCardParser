namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 090: creatures that untap when something happens.</summary>
public sealed class Parcel090Tests : CardPlay
{
    static CardDefinition Look(string name) => name switch
    {
        "Villager" => Creature(name, 1, 1, "Human"),
        "Ghost" => Creature(name, 1, 1, "Spirit", "{W}"),
        "Boar" => Creature(name, 3, 2, "Boar", "{2}{G}"),
        "Ogre" => Creature(name, 3, 3, "Ogre", "{3}{R}"),
        "Mouse" => Creature(name, 1, 1, "Mouse"),
        "Test Bear" => Bear,
        "Trinket" => Thing(name, "{1}", "Artifact"),
        _ => Named(name),
    };

    /// <summary>"casts Shock", "theirs enters Villager", "dies Mouse": it happens, with all that comes of it.</summary>
    static void Happens(Game game, string what)
    {
        var words = what.Split(' ');
        var who = words[0] == "theirs" ? P1 : P0;
        if (who == P1)
            words = words[1..];
        var card = Look(string.Join(" ", words[1..]));
        switch (words[0])
        {
            case "casts":
                if (who == P1)
                    Next(game, P1);
                Cast(game, card, who);
                break;
            case "enters":
                Put(game, card, who);
                Settle(game);
                break;
            case "dies":
                Dies(game, Put(game, card, who));
                break;
            case "returns":
                game.MoveToZone(Put(game, card, who), Zone.Hand);
                Settle(game);
                break;
            default:
                throw new ArgumentException(what);
        }
    }

    /// <summary>Whether what happens untaps it, tapped before.</summary>
    static bool Untaps(Game game, ObjectId id, string what)
    {
        game.Emit(new Tapped(id));
        Happens(game, what);
        return !Tapped(game, id);
    }

    /// <summary>The next turn, its untap step carried out.</summary>
    static void Turn(Game game, PlayerId player)
    {
        Next(game, player, Step.Cleanup);
        Combat(game, Step.Untap, []);
    }

    static void StaysTapped(Game game, ObjectId id)
    {
        var beside = Put(game, Bear, P0);
        game.Emit(new Tapped(id));
        game.Emit(new Tapped(beside));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((true, false), (Tapped(game, id), Tapped(game, beside)));
    }

    [Fact]
    public void Goblin_Sharpshooter_shoots_again_after_each_creature_it_kills()
    {
        var game = Start(new Do("Mouse|P1"));
        var goblin = Play(game, "Goblin Sharpshooter", "{2}{R}");
        ObjectId first = Put(game, Look("Mouse"), P1), second = Put(game, Look("Mouse"), P1);
        Pay(game, goblin, "{T}");
        Assert.Equal((1, false), (new[] { first, second }.Count(x => In(game, x) == Zone.Graveyard), Tapped(game, goblin)));
        Pay(game, goblin, "{T}");
        Assert.Equal(("Graveyard,Graveyard", false), (Zones(game, first, second), Tapped(game, goblin)));
        Pay(game, goblin, "{T}");
        Assert.Equal((19, true), (Life(game, P1), Tapped(game, goblin)));
        StaysTapped(game, goblin);
    }

    [Theory]
    [InlineData("Goblin Sharpshooter", "dies Test Bear", true)]
    [InlineData("Goblin Sharpshooter", "theirs dies Test Bear", true)]
    [InlineData("Goblin Sharpshooter", "dies Trinket", false)]
    [InlineData("Goblin Sharpshooter", "returns Test Bear", false)]
    public void Goblin_Sharpshooter_untaps_for_any_creature_that_dies(string name, string what, bool untaps)
    {
        var game = Start();
        Assert.Equal(untaps, Untaps(game, Put(game, name), what));
    }

    [Fact]
    public void Goblin_Sharpshooter_triggers_for_each_of_two_that_die_at_once()
    {
        var game = Start(new Do("P1"));
        var goblin = Put(game, "Goblin Sharpshooter");
        game.Emit(new Tapped(goblin));
        foreach (var mouse in new[] { Put(game, Look("Mouse"), P0), Put(game, Look("Mouse"), P1) })
            game.DealDamage(goblin, TargetRef.Of(mouse), 1, false);
        game.CheckStateAndTriggers();
        Assert.Equal(2, game.State.Stack.Count);
        ResolveTop(game);
        Pay(game, goblin, "{T}", settle: false);
        ResolveTop(game);
        Assert.Equal((19, true), (Life(game, P1), Tapped(game, goblin)));
        ResolveTop(game);
        Assert.False(Tapped(game, goblin));
    }

    [Theory]
    [InlineData("Captain of the Mists", "enters Villager", true)]
    [InlineData("Captain of the Mists", "casts Gather the Townsfolk", true)]
    [InlineData("Captain of the Mists", "theirs enters Villager", false)]
    [InlineData("Captain of the Mists", "enters Test Bear", false)]
    public void Captain_of_the_Mists_untaps_for_another_Human_of_yours(string name, string what, bool untaps)
    {
        var game = Start();
        Assert.Equal(untaps, Untaps(game, Put(game, name), what));
    }

    [Theory]
    [InlineData("Captain of the Mists", "Plains", "untap", true, false, false)]
    [InlineData("Captain of the Mists", "Plains", "tap", false, true, false)]
    [InlineData("Captain of the Mists", "Trinket", "untap", true, false, true)]
    public void Captain_of_the_Mists_taps_or_untaps_any_permanent(string name, string target, string says, bool before, bool after, bool mine)
    {
        var game = Start(new Do(target, says: says));
        var captain = Play(game, name, "{2}{U}");
        var it = Put(game, Look(target), mine ? P0 : P1);
        if (before)
            game.Emit(new Tapped(it));
        Pay(game, captain, "{1}{U}{T}");
        Assert.Equal((after, true), (Tapped(game, it), Tapped(game, captain)));
    }

    [Fact]
    public void Captain_of_the_Mists_may_leave_its_target_alone_and_does_not_see_itself_enter()
    {
        var game = Start(new Do("Test Bear", yes: false));
        var captain = Cast(game, "Captain of the Mists", settle: false);
        ResolveTop(game);
        Assert.Equal((Zone.Battlefield, 0), (In(game, captain), game.State.Stack.Count));
        game.Emit(new SummoningSicknessCleared(P0));
        ObjectId tapped = Put(game, Bear, P1);
        game.Emit(new Tapped(tapped));
        Pay(game, captain, "{1}{U}{T}");
        Assert.True(Tapped(game, tapped));
        game.Emit(new Untapped(tapped));
        game.Emit(new Untapped(captain));
        Pay(game, captain, "{1}{U}{T}");
        Assert.False(Tapped(game, tapped));
    }

    [Fact]
    public void Brimstone_Trebuchet_burns_the_opponent_and_guards_against_fliers()
    {
        var game = Start();
        var wall = Play(game, "Brimstone Trebuchet", "{2}{R}");
        Pay(game, wall, "{T}");
        Assert.Equal((20, 19), (Life(game), Life(game, P1)));
        game.Emit(new Untapped(wall));
        Fight(game, [wall]);
        Assert.Equal((19, false), (Life(game, P1), Tapped(game, wall)));
        var drake = Put(game, "Wind Drake", P1);
        Next(game, P1);
        Fight(game, [drake], (wall, drake));
        Assert.Equal((20, 1), (Life(game), game.State.Object(drake).Damage));
    }

    [Theory]
    [InlineData("Brimstone Trebuchet", "enters White Knight", true)]
    [InlineData("Brimstone Trebuchet", "theirs enters White Knight", false)]
    [InlineData("Brimstone Trebuchet", "enters Test Bear", false)]
    public void Brimstone_Trebuchet_untaps_for_a_Knight_of_yours(string name, string what, bool untaps)
    {
        var game = Start();
        Assert.Equal(untaps, Untaps(game, Put(game, name), what));
    }

    [Fact]
    public void Brimstone_Trebuchet_shoots_between_the_triggers_of_two_Knights()
    {
        var game = Start();
        var wall = Put(game, "Brimstone Trebuchet");
        Pay(game, wall, "{T}");
        Cast(game, "Call the Cavalry", settle: false);
        ResolveTop(game);
        Assert.Equal((2, true), (game.State.Stack.Count, Tapped(game, wall)));
        ResolveTop(game);
        Pay(game, wall, "{T}", settle: false);
        ResolveTop(game);
        Assert.Equal((18, true), (Life(game, P1), Tapped(game, wall)));
        ResolveTop(game);
        Assert.False(Tapped(game, wall));
    }

    [Fact]
    public void Arni_Humble_Scribe_loots()
    {
        var game = Start(new Do("Test Bear"));
        var arni = Play(game, "Arni, Humble Scribe", "{2}{U}");
        var (bear, top) = (Put(game, Bear, P0, Zone.Hand), Top(game, "Shock"));
        Pay(game, arni, "{T}");
        Assert.Equal("Graveyard,Hand", Zones(game, bear, top));
    }

    [Theory]
    [InlineData("Arni, Humble Scribe", "enters Test Bear", true)]
    [InlineData("Arni, Humble Scribe", "casts Raise the Alarm", false)]
    [InlineData("Arni, Humble Scribe", "theirs enters Test Bear", false)]
    [InlineData("Arni, Humble Scribe", "enters Trinket", false)]
    public void Arni_Humble_Scribe_untaps_for_another_creature_of_yours_but_no_token(string name, string what, bool untaps)
    {
        var game = Start();
        Assert.Equal(untaps, Untaps(game, Put(game, name), what));
    }

    [Theory]
    [InlineData("Steelfin Whale", 0, "{5}{U}")]
    [InlineData("Steelfin Whale", 2, "{3}{U}")]
    [InlineData("Steelfin Whale", 7, "{U}")]
    public void Steelfin_Whale_costs_less_for_each_artifact_of_yours(string name, int artifacts, string cost)
    {
        var game = Start();
        Put(game, Look("Trinket"), P1);
        for (var i = 0; i < artifacts; i++)
            Put(game, Look("Trinket"), P0);
        Assert.Equal(Zone.Battlefield, In(game, Play(game, name, cost)));
    }

    [Theory]
    [InlineData("Steelfin Whale", "enters Trinket", true)]
    [InlineData("Steelfin Whale", "casts Ornithopter", true)]
    [InlineData("Steelfin Whale", "casts Servo Exhibition", true)]
    [InlineData("Steelfin Whale", "theirs enters Trinket", false)]
    [InlineData("Steelfin Whale", "enters Test Bear", false)]
    public void Steelfin_Whale_untaps_for_an_artifact_of_yours(string name, string what, bool untaps)
    {
        var game = Start();
        Assert.Equal(untaps, Untaps(game, Put(game, name), what));
    }

    [Fact]
    public void Deep_Slumber_Titan_enters_tapped_and_wakes_only_when_hurt()
    {
        var game = Start(new Do("Deep-Slumber Titan"), new Do("Deep-Slumber Titan"));
        var titan = Play(game, "Deep-Slumber Titan", "{2}{R}{R}");
        Assert.True(Tapped(game, titan));
        StaysTapped(game, titan);
        Cast(game, "Shock", P1);
        Assert.Equal((false, 2), (Tapped(game, titan), game.State.Object(titan).Damage));
    }

    [Theory]
    [InlineData("Deep-Slumber Titan", true, false, true)]
    [InlineData("Deep-Slumber Titan", true, true, false)]
    [InlineData("Deep-Slumber Titan", false, false, false)]
    public void Deep_Slumber_Titan_untaps_when_a_blocker_hurts_it(string name, bool blocked, bool prevented, bool untaps)
    {
        var game = Start();
        var titan = Put(game, name);
        game.Emit(new Untapped(titan));
        var bear = Put(game, Bear, P1);
        if (prevented)
            Cast(game, "Fog");
        Fight(game, [titan], blocked ? [(bear, titan)] : []);
        Assert.Equal((untaps, blocked ? 20 : 13), (!Tapped(game, titan), Life(game, P1)));
    }

    static bool CanTurnUp(Game game, ObjectId card, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == card);
    }

    static ObjectId FaceDown(Game game, string name)
    {
        var card = Put(game, name, P0, Zone.Hand);
        Pool(game, "{3}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal((true, "2/2"), (game.State.Object(card).FaceDown, PT(game, card)));
        game.Emit(new SummoningSicknessCleared(P0));
        return card;
    }

    [Fact]
    public void Liege_of_the_Axe_attacks_face_down_and_untaps_as_it_is_turned_up()
    {
        var game = Start();
        var liege = FaceDown(game, "Liege of the Axe");
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, [liege]);
        Assert.True(Tapped(game, liege));
        foreach (var less in TooLittle("{1}{W}"))
            Assert.False(CanTurnUp(game, liege, less));
        Assert.True(CanTurnUp(game, liege, "{1}{W}"));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(), P0);
        game.CheckStateAndTriggers();
        Assert.Equal((false, "2/3", true, 1), (game.State.Object(liege).FaceDown, PT(game, liege), Tapped(game, liege), game.State.Stack.Count));
        Settle(game);
        Assert.False(Tapped(game, liege));
    }

    [Fact]
    public void Liege_of_the_Axe_untaps_when_an_opponent_turns_it_up()
    {
        var game = Start(null, new Do("Liege of the Axe"));
        var liege = FaceDown(game, "Liege of the Axe");
        game.Emit(new Tapped(liege));
        Cast(game, "Break Open", P1);
        Assert.Equal((false, false), (game.State.Object(liege).FaceDown, Tapped(game, liege)));
    }

    [Fact]
    public void Liege_of_the_Axe_cast_face_up_keeps_watch_as_it_attacks()
    {
        var game = Start();
        var liege = Play(game, "Liege of the Axe", "{3}{W}", settle: false);
        ResolveTop(game);
        Assert.Empty(game.State.Stack);
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [liege]);
        Assert.Equal((18, false), (Life(game, P1), Tapped(game, liege)));
    }

    [Fact]
    public void Hardbristle_Bandit_makes_mana_of_any_color()
    {
        var game = Start();
        Assert.Equal("BGRUW", TapsFor(game, Play(game, "Hardbristle Bandit", "{1}{G}")));
    }

    [Theory]
    [InlineData("Hardbristle Bandit", "casts Lava Axe", "P1", true)]
    [InlineData("Hardbristle Bandit", "casts Lava Axe", "P0", false)]
    [InlineData("Hardbristle Bandit", "casts Unsummon", "Mouse", true)]
    [InlineData("Hardbristle Bandit", "casts Unsummon", "Boar", false)]
    [InlineData("Hardbristle Bandit", "casts Cremate", "Ogre", true)]
    [InlineData("Hardbristle Bandit", "casts Cremate", "Ghost", false)]
    [InlineData("Hardbristle Bandit", "enters Festering Goblin", "Mouse", false)]
    [InlineData("Hardbristle Bandit", "dies Festering Goblin", "Mouse", true)]
    [InlineData("Hardbristle Bandit", "theirs casts Lava Axe", "P0", false)]
    [InlineData("Hardbristle Bandit", "theirs casts Lava Axe", "P1", false)]
    public void Hardbristle_Bandit_untaps_for_a_crime_of_yours(string name, string what, string target, bool untaps)
    {
        var game = Start(new Do(target), new Do(target));
        var bandit = Put(game, name);
        Put(game, Look("Mouse"), P1);
        Put(game, Look("Boar"), P0);
        Put(game, Look("Ogre"), P1, Zone.Graveyard);
        Put(game, Look("Ghost"), P0, Zone.Graveyard);
        Assert.Equal(untaps, Untaps(game, bandit, what));
    }

    [Fact]
    public void Hardbristle_Bandit_untaps_before_the_crime_is_done_and_once_each_turn()
    {
        var game = Start(new Do("P1"));
        var bandit = Put(game, "Hardbristle Bandit");
        game.Emit(new Tapped(bandit));
        Cast(game, "Lava Axe", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((false, 20, 1), (Tapped(game, bandit), Life(game, P1), game.State.Stack.Count));
        Settle(game);
        Assert.False(Untaps(game, bandit, "casts Lava Axe"));
        Assert.Equal(10, Life(game, P1));
        Next(game, P1);
        Assert.True(Untaps(game, bandit, "casts Lightning Bolt"));
    }

    [Fact]
    public void Hardbristle_Bandit_counts_a_spell_of_theirs_as_a_target()
    {
        var game = Start(new Do("Ogre"));
        var bandit = Put(game, "Hardbristle Bandit");
        game.Emit(new Tapped(bandit));
        Next(game, P1);
        var ogre = Cast(game, Look("Ogre"), P1, settle: false);
        Cast(game, "Counterspell");
        Assert.Equal((Zone.Graveyard, false), (In(game, ogre), Tapped(game, bandit)));
    }

    [Fact]
    public void Tiger_Seal_taps_in_your_upkeep_alone_and_attacks_untapped()
    {
        var game = Start();
        var seal = Play(game, "Tiger-Seal", "{U}");
        Fight(game, [seal]);
        Assert.Equal((17, false), (Life(game, P1), Tapped(game, seal)));
        Next(game, P1, Step.Upkeep);
        Assert.False(Tapped(game, seal));
        Next(game, P0, Step.Upkeep);
        Assert.True(Tapped(game, seal));
        Combat(game, Step.Draw, []);
        Assert.Equal((1, true), (Hand(game), Tapped(game, seal)));
        Cast(game, "Reach Through Mists");
        Assert.Equal((2, false), (Hand(game), Tapped(game, seal)));
    }

    [Theory]
    [InlineData("Tiger-Seal", 0)]
    [InlineData("Tiger-Seal", 1)]
    [InlineData("Tiger-Seal", 2)]
    public void Tiger_Seal_untaps_for_the_second_card_of_a_turn_and_no_other(string name, int before)
    {
        var game = Start();
        Next(game, P1);
        for (var i = 0; i < before; i++)
            Cast(game, "Reach Through Mists");
        var seal = Put(game, name);
        for (var i = before + 1; i <= 4; i++)
            Assert.Equal(i == 2, Untaps(game, seal, "casts Reach Through Mists"));
        Next(game, P0);
        Assert.False(Untaps(game, seal, "casts Reach Through Mists"));
        Assert.True(Untaps(game, seal, "casts Reach Through Mists"));
    }

    [Theory]
    [InlineData("Tiger-Seal", "casts Counsel of the Soratami", true)]
    [InlineData("Tiger-Seal", "theirs casts Counsel of the Soratami", false)]
    [InlineData("Tiger-Seal", "casts Raise Dead", false)]
    public void Tiger_Seal_untaps_for_two_cards_you_draw_at_once(string name, string what, bool untaps)
    {
        var game = Start();
        Put(game, Bear, P0, Zone.Graveyard);
        Assert.Equal(untaps, Untaps(game, Put(game, name), what));
    }

    [Fact]
    public void Famished_Paladin_stays_tapped_until_you_gain_life()
    {
        var game = Start();
        var paladin = Play(game, "Famished Paladin", "{1}{W}");
        Fight(game, [paladin]);
        Assert.Equal((17, true), (Life(game, P1), Tapped(game, paladin)));
        StaysTapped(game, paladin);
        Cast(game, "Angel's Mercy");
        Assert.Equal((27, false), (Life(game), Tapped(game, paladin)));
    }

    [Theory]
    [InlineData("Famished Paladin", "theirs casts Angel's Mercy", 20, 27)]
    [InlineData("Famished Paladin", "theirs casts Lava Axe", 15, 20)]
    public void Famished_Paladin_does_not_untap_for_their_life_or_your_loss(string name, string what, int mine, int theirs)
    {
        var game = Start(null, new Do("P0"));
        Assert.False(Untaps(game, Put(game, name), what));
        Assert.Equal((mine, theirs), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Kindlespark_Duo_burns_the_opponent_again_in_response_to_your_spell()
    {
        var game = Start();
        var duo = Play(game, "Kindlespark Duo", "{2}{R}");
        Pay(game, duo, "{T}");
        Assert.Equal((20, 19), (Life(game), Life(game, P1)));
        Cast(game, "Angel's Mercy", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((false, 20), (Tapped(game, duo), Life(game)));
        Pay(game, duo, "{T}", settle: false);
        ResolveTop(game);
        Assert.Equal((20, 18, 1), (Life(game), Life(game, P1), game.State.Stack.Count));
    }

    [Theory]
    [InlineData("Kindlespark Duo", "casts Darksteel Relic", true)]
    [InlineData("Kindlespark Duo", "casts Test Bear", false)]
    [InlineData("Kindlespark Duo", "casts Ornithopter", false)]
    [InlineData("Kindlespark Duo", "theirs casts Angel's Mercy", false)]
    public void Kindlespark_Duo_untaps_for_a_noncreature_spell_of_yours(string name, string what, bool untaps)
    {
        var game = Start();
        Assert.Equal(untaps, Untaps(game, Put(game, name), what));
    }

    [Theory]
    [InlineData("Spider Manifestation", "{1}{R}")]
    [InlineData("Spider Manifestation", "{1}{G}")]
    public void Spider_Manifestation_makes_red_or_green_and_reaches(string name, string cost)
    {
        var game = Start();
        var spider = Play(game, name, cost);
        Assert.Equal("GR", TapsFor(game, spider));
        var drake = Put(game, "Wind Drake", P1);
        Next(game, P1);
        Fight(game, [drake], (spider, drake));
        Assert.Equal((20, Zone.Graveyard), (Life(game), In(game, drake)));
    }

    [Theory]
    [InlineData("Spider Manifestation", "casts Ogre", 0, true)]
    [InlineData("Spider Manifestation", "casts Boar", 0, false)]
    [InlineData("Spider Manifestation", "theirs casts Ogre", 0, false)]
    [InlineData("Spider Manifestation", "enters Ogre", 0, false)]
    [InlineData("Spider Manifestation", "casts Blaze", 3, true)]
    [InlineData("Spider Manifestation", "casts Blaze", 2, false)]
    [InlineData("Spider Manifestation", "casts Frogmite", 0, true)]
    public void Spider_Manifestation_untaps_for_a_spell_of_mana_value_four(string name, string what, int x, bool untaps)
    {
        var game = Start(new Do("P1", number: x));
        for (var i = 0; i < 3; i++)
            Put(game, Look("Trinket"), P0);
        Assert.Equal(untaps, Untaps(game, Put(game, name), what));
        Assert.Equal(20 - x, Life(game, P1));
    }

    [Fact]
    public void Innocence_Kami_taps_again_in_response_to_your_Spirit()
    {
        var game = Start(new Do("Test Bear|Boar"));
        var kami = Play(game, "Innocence Kami", "{3}{W}{W}");
        ObjectId bear = Put(game, Bear, P1), boar = Put(game, Look("Boar"), P1);
        Pay(game, kami, "{W}{T}");
        Assert.Equal((true, false), (Tapped(game, bear), Tapped(game, boar)));
        game.MoveToZone(bear, Zone.Graveyard);
        var ghost = Cast(game, Look("Ghost"), settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((false, Zone.Stack), (Tapped(game, kami), In(game, ghost)));
        Pay(game, kami, "{W}{T}", settle: false);
        ResolveTop(game);
        Assert.Equal((true, Zone.Stack), (Tapped(game, boar), In(game, ghost)));
    }

    [Theory]
    [InlineData("Innocence Kami", "casts Ghost", true)]
    [InlineData("Innocence Kami", "casts Reach Through Mists", true)]
    [InlineData("Innocence Kami", "casts Opt", false)]
    [InlineData("Innocence Kami", "casts Test Bear", false)]
    [InlineData("Innocence Kami", "enters Ghost", false)]
    [InlineData("Innocence Kami", "theirs casts Reach Through Mists", false)]
    public void Innocence_Kami_untaps_for_a_Spirit_or_Arcane_spell_of_yours(string name, string what, bool untaps)
    {
        var game = Start();
        Assert.Equal(untaps, Untaps(game, Put(game, name), what));
    }
}
