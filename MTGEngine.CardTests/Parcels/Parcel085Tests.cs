using System.Collections.Immutable;

namespace MTGEngine.CardTests.Parcels;

public sealed class Parcel085Tests : CardPlay
{
    const string ThisTurn = "+----", UntilTheEndOfYourNextTurn = "++++-", AsLongAsExiled = "+++++", Never = "-----";

    static CardDefinition Relic => Thing("Relic", "{1}", "Artifact");

    static CardDefinition Idol => Thing("Idol", "{1}", "Enchantment");

    static CardDefinition Trick => Thing("Trick", "{1}", "Instant");

    static CardDefinition Legend(string name, string type, int power = 2, int toughness = 2) => Creature(name, power, toughness, type) with { Supertypes = ["Legendary"] };

    static ObjectId Held(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    static ObjectId Buried(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear") => Put(game, Creature(name, power, toughness, type), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear") => Put(game, Creature(name, power, toughness, type), P1);

    static ObjectId ATokenOf(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card with { IsToken = true }, of ?? P0);

    /// <summary>What each token of a player is, "2/2 Black Creature Zombie", in order.</summary>
    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static int Kind(Game game, string subtype, PlayerId? of = null) => Tokens(game, of).Count(x => Now(game, x.Id).Subtypes.Contains(subtype));

    static string Name(Game game, ObjectId id) => game.State.Object(id).Card.Name;

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static PlayerId Controller(Game game, ObjectId id) => game.State.Object(id).Controller;

    static int Energy(Game game) => game.State.Player(P0).Energy;

    static (int Mine, int Theirs) Lives(Game game) => (Life(game), Life(game, P1));

    static int Scried(Game game, bool surveil = false) => game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil && x.Player == P0).Sum(x => x.Top.Count + x.Bottom.Count);

    /// <summary>The other's or one's own next turn, from its untap step on.</summary>
    static void Turn(Game game, PlayerId player, Step step = Step.Main1)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        Combat(game, Step.Untap, []);
        Begin(game, step, player);
    }

    /// <summary>Whether a player may play a card now, wherever it is, with just this mana.</summary>
    static bool Playable(Game game, ObjectId card, string mana = "{1}", PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    static void PlayIt(Game game, ObjectId card, string mana = "{1}")
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).First(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card), P0);
        Settle(game);
    }

    /// <summary>When the exiled card may be played: now, in the other's next turn, in one's own next turn, at its end, and in the one after.</summary>
    static string Span(Game game, ObjectId card, string mana = "{1}")
    {
        var may = "";
        void See() => may += In(game, card) == Zone.Exile && Playable(game, card, mana) ? "+" : "-";
        See();
        Turn(game, P1);
        See();
        Turn(game, P0);
        See();
        Begin(game, Step.End);
        See();
        Turn(game, P1);
        See();
        return may;
    }

    static CastSpell Way(Game game, ObjectId card, string how)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card && Game.AlternativeName(x.Alternative) == how);
    }

    /// <summary>Casts a card another way ("with blitz") for exactly what that costs.</summary>
    static ObjectId As(Game game, ObjectId card, string how, string mana)
    {
        foreach (var less in TooLittle(mana))
        {
            Pool(game, less);
            Assert.Null(Way(game, card, how));
        }
        Pool(game, mana);
        Assert.NotNull(Way(game, card, how));
        game.Take(Way(game, card, how), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        return card;
    }

    static void FaceUp(Game game, ObjectId id, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == id), P0);
        Settle(game);
    }

    /// <summary>Discards a card as the cost of Wild Mongrel's ability.</summary>
    static void Discard(Game game, ObjectId card)
    {
        Assert.Equal([card], game.P0().Hand);
        var mongrel = Put(game, "Wild Mongrel");
        Pool(game, "");
        game.Take(Abilities(game, mongrel)[0], P0);
        Settle(game);
    }

    /// <summary>Attacks one permanent (a planeswalker) with all that can, and answers the rest like <see cref="CardPlay.Do"/>.</summary>
    sealed class Raids(string wants = "") : IDecisionMaker
    {
        public ObjectId? What;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseAttackers attackers ? new DecisionResponse(Attacks: [.. attackers.LegalAttacks.Where(x => x.Defender.Object == What)]) : new Do(wants).Decide(state, decision);
    }

    /// <summary>Takes what it's told in turn, one answer for each choice of targets, and the rest like <see cref="CardPlay.Do"/>.</summary>
    sealed class InTurn(params string[] wants) : IDecisionMaker
    {
        int _asked;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            new Do(decision is ChooseTargets && _asked < wants.Length ? wants[_asked++] : "").Decide(state, decision);
    }

    [Fact]
    public void Invasion_of_Kaldheim_exchanges_the_hand_and_lets_it_be_played_until_the_end_of_your_next_turn()
    {
        var game = Start();
        var (trick, bear) = (Held(game, Trick), Held(game, Bear));
        var siege = Play(game, "Invasion of Kaldheim // Pyre of the World Tree", "{3}{R}");
        Assert.Equal(("Exile,Exile", 2, 38, 4), (Zones(game, trick, bear), Hand(game), Library(game), Counters(game, siege, "defense")));
        Assert.True(Playable(game, bear, "{1}{G}"));
        Assert.Equal(UntilTheEndOfYourNextTurn, Span(game, trick));
    }

    [Fact]
    public void Invasion_of_Kaldheim_with_an_empty_hand_draws_nothing_and_defeated_becomes_the_Pyre()
    {
        var game = Start(new Do("P1"));
        var siege = Cast(game, "Invasion of Kaldheim // Pyre of the World Tree");
        Assert.Equal((0, 40), (Hand(game), Library(game)));
        Count(game, siege, "defense", -4);
        Assert.Equal((Zone.Battlefield, "Pyre of the World Tree"), (In(game, siege), Name(game, siege)));
    }

    [Fact]
    public void Pyre_of_the_World_Tree_burns_a_land_card_for_two_damage_and_a_card()
    {
        var game = Start(new Do("P1"));
        var siege = Put(game, "Invasion of Kaldheim // Pyre of the World Tree");
        Count(game, siege, "defense", -4);
        var top = Top(game, Trick);
        var bear = Held(game, Bear);
        Assert.False(Offered(game, siege));
        Discard(game, bear);
        Assert.Equal((Zone.Library, 20), (In(game, top), Life(game, P1)));
        var land = Held(game, Cards.Basic("Mountain"));
        Pay(game, siege);
        Assert.Equal((Zone.Graveyard, 18, 0), (In(game, land), Life(game, P1), Hand(game)));
        Assert.Equal(ThisTurn, Span(game, top));
    }

    [Theory]
    [InlineData(false, 3, "Graveyard,Graveyard,Battlefield")]
    [InlineData(true, 0, "Battlefield,Battlefield,Battlefield")]
    public void Malevolent_Witchkite_draws_a_card_for_each_thing_sacrificed(bool none, int cards, string zones)
    {
        var game = Start(new Do(few: none));
        var (relic, idol, bear) = (Put(game, Relic, P0), Put(game, Idol, P0), Mine(game));
        var theirs = Put(game, Relic, P1);
        ATokenOf(game, Bear);
        var it = Play(game, "Malevolent Witchkite", "{4}{B}{B}");
        Assert.Equal((zones, cards, none ? 1 : 0, Zone.Battlefield), (Zones(game, relic, idol, bear), Hand(game), Tokens(game).Count, In(game, theirs)));
        Assert.True(Has(game, it, "Flying"));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void Whirlpool_Drake_exchanges_the_hand_as_it_enters_and_as_it_dies(int cards)
    {
        var game = Start();
        for (var i = 0; i < cards; i++)
            Held(game, Creature("Held " + i));
        var (hand, theirs) = (game.P0().Hand, Held(game, Bear, P1));
        var it = Play(game, "Whirlpool Drake", "{3}{U}");
        Assert.Equal((cards, 40, true), (Hand(game), Library(game), Has(game, it, "Flying")));
        Assert.Equal(cards, game.Log.OfType<Drew>().Count(x => x.Player == P0));
        Assert.True(cards == 0 || !hand.SequenceEqual(game.P0().Hand));
        foreach (var held in game.P0().Hand)
            game.MoveToZone(held, Zone.Library);
        for (var i = 0; i < cards; i++)
            Held(game, Creature("Then " + i));
        hand = game.P0().Hand;
        Cast(game, "Murder", P1);
        Assert.Equal((Zone.Graveyard, cards, 40 + cards, Zone.Hand), (In(game, it), Hand(game), Library(game), In(game, theirs)));
        Assert.Equal(2 * cards, game.Log.OfType<Drew>().Count(x => x.Player == P0));
        Assert.True(cards == 0 || !hand.SequenceEqual(game.P0().Hand));
    }

    [Fact]
    public void Inverter_of_Truth_exiles_the_library_face_down_and_makes_a_new_one_of_the_graveyard()
    {
        var game = Start();
        var (buried, theirs) = (new[] { Buried(game, Bear), Buried(game, Trick) }, Buried(game, Bear, P1));
        var library = game.P0().Library;
        var it = Play(game, "Inverter of Truth", "{2}{B}{B}");
        Assert.Equal((2, 0, 40, Zone.Graveyard), (Library(game), game.P0().Graveyard.Count, Library(game, P1), In(game, theirs)));
        Assert.True(buried.ToHashSet().SetEquals(game.P0().Library));
        Assert.All(library, x => Assert.True(In(game, x) == Zone.Exile && game.State.Object(x).FaceDown));
        Assert.Equal(("6/6 Colorless Creature Eldrazi", true), (Looks(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Edward_Kenway_makes_a_treasure_for_each_tapped_assassin_pirate_and_vehicle()
    {
        var game = Start();
        var it = Play(game, "Edward Kenway", "{2}{U}{B}{R}");
        var vehicle = Put(game, Thing("Jackdaw", "{3}", "Artifact") with { Subtypes = ["Vehicle"] }, P0);
        var (idle, bear, theirs) = (Mine(game, "Idle", type: "Pirate"), Mine(game), Foe(game, type: "Pirate"));
        foreach (var tapped in new[] { it, vehicle, bear, theirs })
            game.Emit(new Tapped(tapped));
        Begin(game, Step.End, P1);
        Assert.Equal(0, Kind(game, "Treasure"));
        Begin(game, Step.End);
        Assert.Equal((2, 2, false), (Kind(game, "Treasure"), Tokens(game).Count, Tapped(game, idle)));
    }

    [Fact]
    public void Edward_Kenway_takes_a_card_for_a_vehicles_hit_alone_and_may_play_it_as_long_as_it_is_exiled()
    {
        var game = Start();
        var it = Put(game, "Edward Kenway");
        var ship = Put(game, Creature("Ship", 3, 3, "Vehicle") with { Types = ["Artifact", "Creature"] }, P0);
        var (second, first) = (Top(game, Bear, P1), Top(game, Trick, P1));
        Fight(game, [it]);
        Assert.Equal(Zone.Library, In(game, first));
        game.Emit(new Untapped(it));
        Fight(game, [ship]);
        Assert.Equal((Zone.Exile, true, true, false, Zone.Library), (In(game, first), game.State.Object(first).FaceDown, game.State.Object(first).IsKnownTo(P0), game.State.Object(first).IsKnownTo(P1), In(game, second)));
        Assert.False(Playable(game, first, by: P1));
        Assert.False(Playable(game, first, ""));
        Assert.Equal(AsLongAsExiled, Span(game, first));
        Dies(game, it);
        Assert.True(Playable(game, first));
    }

    [Fact]
    public void Blightwing_Bandit_steals_a_card_with_the_first_spell_in_each_turn_of_the_opponent()
    {
        var game = Start();
        var it = Play(game, "Blightwing Bandit", "{3}{B}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Deathtouch"));
        var (land, shock) = (Top(game, "Island", P1), Top(game, "Shock", P1));
        Cast(game, Trick);
        Assert.Equal(Zone.Library, In(game, shock));
        Turn(game, P1);
        Cast(game, Trick);
        Assert.Equal((Zone.Exile, true, true, false, Zone.Library), (In(game, shock), game.State.Object(shock).FaceDown, game.State.Object(shock).IsKnownTo(P0), game.State.Object(shock).IsKnownTo(P1), In(game, land)));
        Cast(game, Trick);
        Assert.Equal(Zone.Library, In(game, land));
        Assert.True(Playable(game, shock, "{1}") && Playable(game, shock, "{W}") && !Playable(game, shock, ""));
        Turn(game, P0);
        Turn(game, P1);
        Cast(game, Trick, P1);
        Assert.Equal(Zone.Library, In(game, land));
        Cast(game, Trick);
        Assert.Equal(Zone.Exile, In(game, land));
        Assert.False(Playable(game, land));
        Assert.Equal(AsLongAsExiled, Span(game, shock, "{W}"));
        Turn(game, P0);
        PlayIt(game, land);
        Assert.Equal((Zone.Battlefield, P0), (In(game, land), Controller(game, land)));
    }

    [Fact]
    public void Advanced_Reconstruction_gives_a_card_of_the_graveyard_and_gains_levels()
    {
        var game = Start();
        var it = Play(game, "Advanced Reconstruction", "{3}{R}");
        var top = Top(game, Trick);
        Begin(game, Step.Main2);
        Assert.Equal(Zone.Library, In(game, top));
        Assert.False(Offered(game, it, "{1}{R}", "level 3"));
        var bear = Buried(game, Bear);
        game.MoveToZone(bear, Zone.Exile);
        Settle(game);
        Assert.Equal(20, Life(game, P1));
        Begin(game, Step.Main1, P1);
        Assert.Equal(Zone.Library, In(game, top));
        Begin(game, Step.Main1);
        Assert.Equal(Zone.Exile, In(game, top));
        OnlyAsASorcery(game, it, "{1}{R}", "level 2");
        Assert.Equal(ThisTurn, Span(game, top));
    }

    [Fact]
    public void Advanced_Reconstructions_second_level_burns_and_its_third_makes_exiled_spells_cheaper()
    {
        var game = Start();
        var it = Put(game, "Advanced Reconstruction");
        Pay(game, it, "{1}{R}", "level 2");
        var top = Top(game, Creature("Costly", cost: "{3}{G}"));
        var held = Held(game, Creature("Held", cost: "{3}{G}"));
        Begin(game, Step.Main1);
        Assert.Equal((Zone.Exile, 18, 20), (In(game, top), Life(game, P1), Life(game)));
        Assert.False(Playable(game, top, "{1}{G}"));
        Pay(game, it, "{1}{R}", "level 3");
        Assert.True(Playable(game, top, "{1}{G}") && !Playable(game, top, "{G}") && !Playable(game, held, "{1}{G}"));
    }

    [Theory]
    [InlineData(false, 18)]
    [InlineData(true, 20)]
    public void Jeskai_Infiltrator_cant_be_blocked_while_alone_and_manifests_itself_with_the_top_card(bool company, int life)
    {
        var game = Start();
        var it = Play(game, "Jeskai Infiltrator", "{2}{U}");
        if (company)
            Mine(game);
        var foe = Foe(game, toughness: 5);
        var top = Top(game, Trick);
        Fight(game, [it], (foe, it));
        Assert.Equal((life, company ? Zone.Library : Zone.Battlefield), (Life(game, P1), In(game, top)));
        if (company)
            return;
        Assert.All([it, top], x => Assert.Equal((true, "2/2 Colorless Creature", P0, false), (game.State.Object(x).FaceDown, Looks(game, x), Controller(game, x), Tapped(game, x))));
        Assert.DoesNotContain(TurnsUp(game), x => x == top);
        FaceUp(game, it, "{2}{U}");
        Assert.Equal("2/3 Blue Creature Human Monk", Looks(game, it));
    }

    static List<ObjectId> TurnsUp(Game game)
    {
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        return [.. game.LegalActions(P0).OfType<TurnFaceUp>().Select(x => x.Permanent)];
    }

    [Fact]
    public void Jeskai_Infiltrator_gone_when_its_trigger_resolves_manifests_the_top_card_alone()
    {
        var game = Start();
        var (it, top) = (Put(game, "Jeskai Infiltrator"), Top(game, Bear));
        game.DealDamage(it, TargetRef.Of(P1), 2, true);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, true), (In(game, it), In(game, top), game.State.Object(top).FaceDown));
        FaceUp(game, top, "{1}{G}");
        Assert.Equal("2/2 Green Creature Bear", Looks(game, top));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Etali_casts_the_top_card_of_each_library_for_free_or_never(bool yes)
    {
        var game = Start(new Do("P1", yes: yes));
        var it = Play(game, "Etali, Primal Storm", "{4}{R}{R}");
        var (bear, bolt) = (Top(game, Bear), Top(game, "Lightning Bolt", P1));
        Fight(game, [it]);
        Assert.Equal(yes ? "Battlefield,Graveyard" : "Exile,Exile", Zones(game, bear, bolt));
        Assert.Equal((yes ? 11 : 14, P0), (Life(game, P1), Controller(game, bear)));
        Begin(game, Step.Main2);
        Assert.False(Playable(game, bear, "{1}{G}") || Playable(game, bolt, "{R}"));
    }

    [Fact]
    public void Etali_leaves_lands_in_exile()
    {
        var game = Start();
        var it = Put(game, "Etali, Primal Storm");
        Fight(game, [it]);
        Assert.Equal((39, 39, 1, 1), (Library(game), Library(game, P1), game.P0().Exile.Count, game.P1().Exile.Count));
        Begin(game, Step.Main2);
        Assert.False(Playable(game, game.P0().Exile[0]));
    }

    [Fact]
    public void Mezzio_Mugger_lets_both_top_cards_be_played_this_turn_with_any_mana()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Mezzio Mugger", "{4}{R}");
        var (mine, theirs) = (Top(game, "Shock"), Top(game, "Shock", P1));
        Fight(game, [it]);
        Assert.Equal((Zones(game, mine, theirs), 17), ("Exile,Exile", Life(game, P1)));
        Assert.True(Playable(game, mine, "{W}") && Playable(game, theirs, "{G}") && !Playable(game, theirs, "") && !Playable(game, theirs, "{R}", P1));
        PlayIt(game, theirs, "{G}");
        Assert.Equal((Zone.Graveyard, 15), (In(game, theirs), Life(game, P1)));
        Assert.Equal(ThisTurn, Span(game, mine, "{R}"));
    }

    [Fact]
    public void Mezzio_Mugger_plays_a_land_of_theirs_and_with_blitz_leaves_at_the_end()
    {
        var game = Start();
        var it = As(game, Put(game, "Mezzio Mugger", zone: Zone.Hand), "with blitz", "{2}{R}");
        Assert.True(Has(game, it, "Haste"));
        Fight(game, [it]);
        Begin(game, Step.Main2);
        var theirs = Assert.Single(game.P1().Exile);
        PlayIt(game, theirs, "");
        Assert.Equal((Zone.Battlefield, P0, 0), (In(game, theirs), Controller(game, theirs), Hand(game)));
        Begin(game, Step.End);
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Daxos_of_Meletis_passes_the_strong_and_gains_life_for_a_card_that_can_be_cast_this_turn()
    {
        var game = Start();
        var it = Play(game, "Daxos of Meletis", "{1}{W}{U}");
        var top = Top(game, Thing("Charm", "{2}{R}", "Instant"), P1);
        Fight(game, [it], (Foe(game, "Giant", 3, 3), it));
        Assert.Equal((Zone.Exile, 23, 18), (In(game, top), Life(game), Life(game, P1)));
        Assert.True(Playable(game, top, "{W}{W}{W}") && !Playable(game, top, "{W}{W}"));
        Assert.Equal(ThisTurn, Span(game, top, "{2}{R}"));
        Turn(game, P0);
        Fight(game, [it], (Foe(game, "Dwarf", 2, 1), it));
        Assert.Equal((23, 18), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Daxos_of_Meletis_gains_nothing_for_a_land_and_cant_play_it()
    {
        var game = Start();
        Fight(game, [Put(game, "Daxos of Meletis")]);
        Begin(game, Step.Main2);
        Assert.Equal(20, Life(game));
        Assert.False(Playable(game, Assert.Single(game.P1().Exile)));
    }

    [Fact]
    public void Ramirez_DePietro_steals_one_card_for_all_pirates_that_hit()
    {
        var game = Start();
        var it = Play(game, "Ramirez DePietro, Pillager", "{2}{U}{B}");
        Assert.Equal((18, 2), (Life(game), Kind(game, "Treasure")));
        var (crew, bear) = (Mine(game, "Crew", type: "Pirate"), Mine(game));
        var (second, first) = (Top(game, Bear, P1), Top(game, "Shock", P1));
        Fight(game, [bear]);
        Assert.Equal(Zone.Library, In(game, first));
        Fight(game, [it, crew]);
        Assert.Equal("Exile,Library", Zones(game, first, second));
        foreach (var treasure in Tokens(game))
            Dies(game, treasure.Id);
        Assert.False(Playable(game, first, "{W}"));
        Assert.Equal(AsLongAsExiled, Span(game, first, "{R}"));
    }

    [Fact]
    public void Ramirez_DePietro_cant_play_a_land_he_exiled()
    {
        var game = Start();
        Fight(game, [Put(game, "Ramirez DePietro, Pillager")]);
        Begin(game, Step.Main2);
        Assert.False(Playable(game, Assert.Single(game.P1().Exile)));
    }

    [Fact]
    public void Stick_teaches_once_a_turn_when_your_own_source_hurts_you()
    {
        var game = Start(new Do("P0"), new Do("P0"));
        var it = Play(game, "Stick, Fearless Mentor", "{1}{R}");
        Assert.True(Has(game, it, "FirstStrike"));
        var (third, second, first) = (Top(game, Trick), Top(game, Trick), Top(game, Trick));
        Cast(game, "Shock", P1);
        Assert.Equal((18, Zone.Library), (Life(game), In(game, first)));
        Cast(game, "Shock");
        Cast(game, "Shock");
        Assert.Equal((14, "Exile,Library"), (Life(game), Zones(game, first, second)));
        Assert.Equal(UntilTheEndOfYourNextTurn, Span(game, first));
        Cast(game, "Shock");
        Assert.Equal("Exile,Library", Zones(game, second, third));
    }

    [Fact]
    public void Muerra_adds_mana_for_raccoons_in_the_first_main_phase()
    {
        var game = Start();
        Put(game, "Muerra, Trash Tactician");
        Mine(game, "Ringtail", type: "Raccoon");
        Mine(game);
        Foe(game, type: "Raccoon");
        Pool(game, "");
        Begin(game, Step.Main1);
        Assert.Equal((2, 2), (game.P0().Pool.Total, game.P0().Pool.Of(Color.Red) + game.P0().Pool.Of(Color.Green)));
        Pool(game, "");
        Begin(game, Step.Main2);
        Begin(game, Step.Main1, P1);
        Assert.Equal(0, game.P0().Pool.Total);
    }

    [Fact]
    public void Muerra_gains_life_for_the_fourth_mana_and_two_cards_for_the_eighth()
    {
        var game = Start();
        Play(game, "Muerra, Trash Tactician", "{1}{R}{G}");
        var (third, second, first) = (Top(game, Trick), Top(game, Trick), Top(game, Trick));
        PlayIt(game, Held(game, Trick));
        Assert.Equal((23, Zone.Library), (Life(game), In(game, first)));
        PlayIt(game, Held(game, Creature("Three", cost: "{3}")), "{3}");
        Assert.Equal((23, Zone.Library), (Life(game), In(game, first)));
        PlayIt(game, Held(game, Creature("Four", cost: "{4}")), "{4}");
        Assert.Equal((23, "Exile,Exile,Library"), (Life(game), Zones(game, first, second, third)));
        PlayIt(game, second);
        Assert.Equal(Zone.Graveyard, In(game, second));
        Assert.Equal(UntilTheEndOfYourNextTurn, Span(game, first));
        PlayIt(game, Held(game, Trick with { ManaCost = ManaCost.Parse("{4}") }), "{4}");
        Assert.Equal(26, Life(game));
    }

    [Fact]
    public void Gila_Courser_finds_a_card_when_it_attacks_saddled()
    {
        var game = Start();
        var rider = Mine(game, power: 1);
        var it = Play(game, "Gila Courser", "{2}{R}");
        var top = Top(game, Trick);
        Fight(game, [it]);
        Assert.Equal((Zone.Library, 16), (In(game, top), Life(game, P1)));
        Turn(game, P1);
        Turn(game, P0);
        Pay(game, it, "", "saddle");
        Assert.True(Tapped(game, rider));
        Fight(game, [it]);
        Assert.Equal((Zone.Exile, 12), (In(game, top), Life(game, P1)));
        Assert.Equal(UntilTheEndOfYourNextTurn, Span(game, top));
    }

    [Theory]
    [InlineData("Sizzling Changeling", "{2}{R}")]
    [InlineData("Equilibrium Adept", "{3}{R}")]
    public void Dying_or_entering_it_gives_the_top_card_until_the_end_of_your_next_turn(string card, string cost)
    {
        var game = Start();
        var top = Top(game, Trick);
        var it = Play(game, card, cost);
        if (card == "Sizzling Changeling")
        {
            Assert.Equal((Zone.Library, true), (In(game, top), Has(game, it, "Changeling")));
            Cast(game, "Murder", P1);
        }
        Assert.Equal(Zone.Exile, In(game, top));
        Assert.Equal(UntilTheEndOfYourNextTurn, Span(game, top));
    }

    [Fact]
    public void Equilibrium_Adept_strikes_twice_after_your_second_spell_of_the_turn()
    {
        var game = Start();
        var it = Play(game, "Equilibrium Adept", "{3}{R}");
        Cast(game, Trick, P1);
        Cast(game, Trick, P1);
        Assert.False(Has(game, it, "DoubleStrike"));
        Cast(game, Trick);
        Assert.True(Has(game, it, "DoubleStrike"));
        Turn(game, P1);
        Assert.False(Has(game, it, "DoubleStrike"));
    }

    [Theory]
    [InlineData("{3}", 18)]
    [InlineData("{3}{R}", 20)]
    public void Captive_Weird_becomes_the_Conjurer_and_gives_the_top_card(string mana, int life)
    {
        var game = Start();
        var it = Play(game, "Captive Weird // Compleated Conjurer", "{U}");
        var top = Top(game, Trick);
        Assert.Equal(("1/3 Blue Creature Weird", true), (Looks(game, it), Has(game, it, "Defender")));
        Assert.False(Offered(game, it, "{2}"));
        OnlyAsASorcery(game, it, mana);
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((life, 0, "Compleated Conjurer", "3/3", Zone.Exile), (Life(game), game.P0().Pool.Total, Name(game, it), PT(game, it), In(game, top)));
        Assert.False(Has(game, it, "Defender"));
        Assert.Equal(UntilTheEndOfYourNextTurn, Span(game, top));
    }

    [Fact]
    public void Stella_Lee_finds_a_card_with_the_second_spell_and_copies_the_third()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Stella Lee, Wild Card", "{1}{U}{R}");
        var (second, top) = (Top(game, Trick), Top(game, Trick));
        Cast(game, Trick, P1);
        Assert.Equal(Zone.Library, In(game, top));
        Cast(game, "Lightning Bolt", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal("Exile,Library", Zones(game, top, second));
        Assert.False(Offered(game, it));
        Settle(game);
        var bolt = Cast(game, "Lightning Bolt", settle: false);
        Pay(game, it, "{T}");
        Assert.Equal((11, "Graveyard", Zone.Library), (Life(game, P1), Zones(game, bolt), In(game, second)));
        Assert.Equal(UntilTheEndOfYourNextTurn, Span(game, top));
    }

    [Theory]
    [InlineData("Aura", true)]
    [InlineData("Equipment", true)]
    [InlineData("Clue", false)]
    public void Armory_Paladin_finds_a_card_with_an_aura_or_equipment(string type, bool finds)
    {
        var game = Start();
        var it = Play(game, "Armory Paladin", "{1}{R}{W}");
        var top = Top(game, Trick);
        Assert.True(Has(game, it, "Trample"));
        if (type == "Aura")
            Cast(game, "Holy Strength");
        else
            Cast(game, Relic with { Subtypes = [type] });
        Assert.Equal(finds ? Zone.Exile : Zone.Library, In(game, top));
        if (finds)
            Assert.Equal(UntilTheEndOfYourNextTurn, Span(game, top));
    }

    [Fact]
    public void Unlucky_Witness_leaves_two_cards_one_of_which_may_be_played()
    {
        var game = Start();
        var it = Play(game, "Unlucky Witness", "{R}");
        var (second, first) = (Top(game, Trick), Top(game, Trick));
        Turn(game, P1);
        Cast(game, "Murder", P1);
        Assert.Equal("Graveyard,Exile,Exile", Zones(game, it, first, second));
        Assert.True(Playable(game, first) && Playable(game, second));
        Turn(game, P0);
        Assert.True(Playable(game, first) && Playable(game, second));
        PlayIt(game, second);
        Assert.False(Playable(game, first));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Unlucky_Witness_lets_them_be_played_until_your_next_end_step(bool myTurn)
    {
        var game = Start();
        var it = Put(game, "Unlucky Witness");
        var top = Top(game, Trick);
        if (!myTurn)
            Turn(game, P1);
        Dies(game, it);
        Assert.True(Playable(game, top));
        if (!myTurn)
        {
            Begin(game, Step.End, P1);
            Assert.True(Playable(game, top));
            Turn(game, P0);
            Assert.True(Playable(game, top));
        }
        Begin(game, Step.End);
        Assert.False(Playable(game, top));
    }

    [Fact]
    public void Narset_casts_noncreature_spells_from_the_top_four_for_free_this_turn()
    {
        var game = Start();
        var it = Play(game, "Narset, Enlightened Master", "{3}{U}{R}{W}");
        Assert.True(Has(game, it, "FirstStrike") && Has(game, it, "Hexproof"));
        var (fifth, land, bear, relic, trick) = (Top(game, Trick), Top(game, "Plains"), Top(game, Bear), Top(game, Relic), Top(game, Thing("Dear", "{7}{U}{U}", "Instant")));
        Fight(game, [it]);
        Assert.Equal(("Exile,Exile,Exile,Exile,Library", 17), (Zones(game, land, bear, relic, trick, fifth), Life(game, P1)));
        Assert.True(Playable(game, trick, "") && !Playable(game, relic, ""));
        Begin(game, Step.Main2);
        Assert.True(Playable(game, trick, "") && Playable(game, relic, "") && !Playable(game, bear, "{1}{G}") && !Playable(game, land, ""));
        PlayIt(game, relic, "");
        Assert.Equal(Zone.Battlefield, In(game, relic));
        Assert.Equal(ThisTurn, Span(game, trick, ""));
    }

    [Theory]
    [InlineData("Stromkirk Occultist", "{2}{R}", "Trample", 1)]
    [InlineData("Prophetic Flamespeaker", "{1}{R}{R}", "Trample|DoubleStrike", 2)]
    [InlineData("Grotag Night-Runner", "{2}{R}", "", 1)]
    [InlineData("Moria Marauder", "{R}{R}", "DoubleStrike", 2)]
    public void It_gives_the_top_card_this_turn_for_each_time_it_hits_the_player(string card, string cost, string keywords, int cards)
    {
        var game = Start();
        var it = Play(game, card, cost);
        Assert.All(keywords.Split('|').Where(x => x != ""), x => Assert.True(Has(game, it, x)));
        ObjectId[] top = [Top(game, Trick), Top(game, Trick), Top(game, Trick)];
        Fight(game, [it], (Foe(game, "Wall", 0, 9), it));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(Zone.Library, In(game, top[2]));
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Equal(cards, top.Count(x => In(game, x) == Zone.Exile));
        Assert.Equal(ThisTurn, Span(game, top[2]));
    }

    [Fact]
    public void Stromkirk_Occultist_can_be_cast_with_madness()
    {
        var game = Start();
        var it = Put(game, "Stromkirk Occultist", zone: Zone.Hand);
        var mongrel = Put(game, "Wild Mongrel");
        Pool(game, "{1}{R}");
        game.Take(Abilities(game, mongrel)[0], P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), game.P0().Pool.Total));
    }

    [Fact]
    public void Moria_Marauder_counts_the_hits_of_goblins_and_orcs_only()
    {
        var game = Start();
        Put(game, "Moria Marauder");
        var (second, first) = (Top(game, Trick), Top(game, Trick));
        Fight(game, [Mine(game)]);
        Hit(game, Foe(game, type: "Orc"), P0, 1);
        Assert.Equal(Zone.Library, In(game, first));
        Fight(game, [Mine(game, "Orc", type: "Orc")]);
        Assert.Equal("Exile,Library", Zones(game, first, second));
        Fight(game, [Mine(game, "Goblin", type: "Goblin")]);
        Assert.Equal(Zone.Exile, In(game, second));
    }

    [Fact]
    public void Experimental_Synthesizer_gives_a_card_as_it_enters_and_as_it_leaves()
    {
        var game = Start();
        var (second, first) = (Top(game, Trick), Top(game, Trick));
        var it = Play(game, "Experimental Synthesizer", "{R}");
        Assert.Equal("Exile,Library", Zones(game, first, second));
        OnlyAsASorcery(game, it, "{2}{R}");
        Pay(game, it, "{2}{R}");
        Assert.Equal(("Graveyard,Exile", "2/2 White Creature Samurai"), (Zones(game, it, second), Made(game)));
        Assert.True(Has(game, Tokens(game)[0].Id, "Vigilance") && Playable(game, first));
        Assert.Equal(ThisTurn, Span(game, second));
    }

    [Fact]
    public void Experimental_Synthesizer_returned_to_the_hand_gives_a_card_as_well()
    {
        var game = Start();
        var it = Enter(game, "Experimental Synthesizer");
        var top = Top(game, Trick);
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, top));
        Assert.Equal(ThisTurn, Span(game, top));
    }

    [Fact]
    public void Ire_Shaman_turned_up_grows_and_gives_the_top_card()
    {
        var game = Start();
        var top = Top(game, Trick);
        var it = As(game, Put(game, "Ire Shaman", zone: Zone.Hand), "face down", "{3}");
        Assert.Equal(("2/2 Colorless Creature", false), (Looks(game, it), Has(game, it, "Menace")));
        FaceUp(game, it, "{R}");
        Assert.Equal(("3/2", 1, true, Zone.Exile), (PT(game, it), Counters(game, it), Has(game, it, "Menace"), In(game, top)));
        Assert.Equal(ThisTurn, Span(game, top));
        top = Top(game, Trick);
        Turn(game, P0);
        Play(game, "Ire Shaman", "{1}{R}");
        Assert.Equal(Zone.Library, In(game, top));
    }

    [Fact]
    public void Sword_of_Forge_and_Frontier_gives_two_cards_and_a_land_more()
    {
        var game = Start();
        var (mine, sword) = (Mine(game), Play(game, "Sword of Forge and Frontier", "{3}"));
        Pay(game, sword, "{2}");
        Assert.Equal(("4/4", true, true), (PT(game, mine), Has(game, mine, "ProtectionFromRed"), Has(game, mine, "ProtectionFromGreen")));
        var lands = game.P0().Library.Take(3).ToList();
        PlayLand(game, "Island");
        Fight(game, [mine]);
        Assert.Equal(("Exile,Exile,Library", 16), (Zones(game, [.. lands]), Life(game, P1)));
        Begin(game, Step.Main2);
        PlayIt(game, lands[0], "");
        Assert.Equal((Zone.Battlefield, false), (In(game, lands[0]), Playable(game, lands[1], "")));
        Turn(game, P0);
        Assert.False(Playable(game, lands[1], ""));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Kami_of_Celebration_gives_a_card_when_a_modified_creature_attacks_and_a_counter_when_it_is_cast(bool modified)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Kami of Celebration", "{4}{R}");
        var mine = Mine(game);
        if (modified)
            Count(game, mine, "flying", 1);
        var top = Top(game, Trick);
        Fight(game, [mine, it]);
        Assert.Equal(modified ? Zone.Exile : Zone.Library, In(game, top));
        Cast(game, Trick);
        Assert.Equal(0, Counters(game, mine));
        if (!modified)
            return;
        Assert.True(Playable(game, top));
        PlayIt(game, top);
        Assert.Equal((Zone.Graveyard, 1, 0), (In(game, top), Counters(game, mine), Counters(game, it)));
    }

    [Fact]
    public void Kami_of_Celebration_lets_the_card_be_played_this_turn()
    {
        var game = Start();
        Put(game, "Kami of Celebration");
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 1);
        var top = Top(game, Trick);
        Fight(game, [mine]);
        Assert.Equal(ThisTurn, Span(game, top));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Kirk_finds_a_card_with_eight_power_in_all(int power, bool finds)
    {
        var game = Start();
        var it = Play(game, "Kirk, Enterprising Captain", "{3}{R}");
        Assert.True(Has(game, it, "Menace"));
        var other = Mine(game, power: power);
        Foe(game, power: 8);
        var top = Top(game, Trick);
        Fight(game, [other]);
        Assert.Equal(Zone.Library, In(game, top));
        Fight(game, [it]);
        Assert.Equal(finds ? Zone.Exile : Zone.Library, In(game, top));
        if (finds)
            Assert.Equal(ThisTurn, Span(game, top));
    }

    [Fact]
    public void Arana_strengthens_an_attacker_and_finds_a_card_when_the_modified_hit()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Araña, Heart of the Spider", "{1}{R}{W}");
        var mine = Mine(game);
        var (second, first) = (Top(game, Trick), Top(game, Trick));
        Hit(game, it, P1, 1);
        Assert.Equal(Zone.Library, In(game, first));
        Fight(game, [mine, it]);
        Assert.Equal((1, 0, "Exile,Library", 13), (Counters(game, mine), Counters(game, it), Zones(game, first, second), Life(game, P1)));
        Assert.Equal(ThisTurn, Span(game, first));
    }

    [Fact]
    public void Neyali_finds_a_card_when_tokens_attack_and_it_may_be_played_in_turns_a_token_attacked()
    {
        var game = Start();
        var it = Play(game, "Neyali, Suns' Vanguard", "{2}{R}{W}");
        var (token, other) = (ATokenOf(game, Bear), ATokenOf(game, Bear));
        var (second, top) = (Top(game, Trick), Top(game, Trick));
        Fight(game, [it]);
        Assert.Equal((Zone.Library, 17, false), (In(game, top), Life(game, P1), Has(game, token, "DoubleStrike")));
        Fight(game, [token, other]);
        Assert.Equal(("Exile,Library", 9), (Zones(game, top, second), Life(game, P1)));
        Assert.True(Playable(game, top));
        Turn(game, P1);
        Assert.False(Playable(game, top));
        Dies(game, it);
        Turn(game, P0);
        Assert.False(Playable(game, top));
        Fight(game, [token]);
        Assert.True(Playable(game, top) && In(game, second) == Zone.Library);
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Playable(game, top));
    }

    [Fact]
    public void Neyali_finds_nothing_when_a_token_attacks_a_planeswalker()
    {
        var raids = new Raids();
        var game = Start(raids);
        Put(game, "Neyali, Suns' Vanguard");
        raids.What = Put(game, "Jace Beleren", P1);
        ATokenOf(game, Bear);
        var top = Top(game, Trick);
        Fight(game, []);
        Assert.Equal((Zone.Library, 20), (In(game, top), Life(game, P1)));
        Assert.NotEqual(Zone.Battlefield, In(game, raids.What.Value));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gollum_takes_a_card_of_the_opponents_graveyard_only_and_two_life(bool theirs)
    {
        var game = Start();
        var card = Buried(game, Trick, theirs ? P1 : P0);
        var it = Play(game, "Gollum the Abandoned", "{1}{B}");
        Assert.Equal((theirs ? Zone.Exile : Zone.Graveyard, (20, 18)), (In(game, card), Lives(game)));
        Turn(game, P1);
        var foe = Foe(game);
        Fight(game, [foe], (it, foe));
        Assert.Equal((18, 18), Lives(game));
    }

    [Fact]
    public void Gollum_comes_back_to_the_hand_for_an_artifact_or_creature()
    {
        var game = Start();
        var it = Put(game, "Gollum the Abandoned", zone: Zone.Graveyard);
        Put(game, Idol, P0);
        Foe(game);
        Assert.False(Offered(game, it, "{2}"));
        var relic = Put(game, Relic, P0);
        OnlyAsASorcery(game, it, "{2}");
        Pay(game, it, "{2}");
        Assert.Equal("Hand,Graveyard", Zones(game, it, relic));
    }

    [Fact]
    public void Wreck_Remover_exiles_a_card_and_gains_a_life_as_it_enters_and_as_it_attacks()
    {
        var game = Start();
        var (mine, theirs) = (Buried(game, Trick), Buried(game, Trick, P1));
        var it = Play(game, "Wreck Remover", "{4}");
        Assert.Equal(("Graveyard,Exile", 21), (Zones(game, mine, theirs), Life(game)));
        Fight(game, [it]);
        Assert.Equal((Zone.Exile, 22), (In(game, mine), Life(game)));
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Equal((23, 14), Lives(game));
        var other = Put(game, "Wreck Remover", zone: Zone.Hand);
        Pay(game, other, "{2}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, other), Hand(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mechanical_Mobster_exiles_a_card_and_makes_your_creature_connive(bool nonland)
    {
        var game = Start(new Do("Dead|Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        var (dead, other) = (Buried(game, Creature("Dead"), P1), Buried(game, Bear, P1));
        var top = nonland ? Top(game, Trick) : Top(game, "Island");
        var it = Play(game, "Mechanical Mobster", "{3}");
        Assert.Equal("Exile,Graveyard,Graveyard", Zones(game, dead, other, top));
        Assert.Equal((nonland ? 1 : 0, 0, 0, 0, 40), (Counters(game, mine), Counters(game, it), Counters(game, foe), Hand(game), Library(game)));
    }

    [Fact]
    public void Immersturm_Predator_feeds_on_a_graveyard_whenever_it_is_tapped()
    {
        var game = Start();
        var (mine, theirs) = (Buried(game, Trick), Buried(game, Trick, P1));
        var food = Mine(game);
        var it = Play(game, "Immersturm Predator", "{2}{B}{R}");
        Assert.True(Has(game, it, "Flying"));
        Fight(game, [it]);
        Assert.Equal(("Graveyard,Exile", 1, 16), (Zones(game, mine, theirs), Counters(game, it), Life(game, P1)));
        Turn(game, P0);
        Assert.False(Tapped(game, it));
        Pay(game, it);
        Assert.Equal(("Exile,Graveyard", 2, true, true), (Zones(game, mine, food), Counters(game, it), Tapped(game, it), Has(game, it, "Indestructible")));
        Assert.False(Offered(game, it));
        Mine(game);
        Pay(game, it);
        Assert.Equal(2, Counters(game, it));
        game.Emit(new Untapped(it));
        game.Emit(new Tapped(it));
        Settle(game);
        Assert.Equal(3, Counters(game, it));
        Turn(game, P1);
        Assert.False(Has(game, it, "Indestructible"));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    public void Rooftop_Percher_exiles_up_to_two_cards_of_any_graveyards_and_gains_three(bool none, int exiled)
    {
        var game = Start(new Do(few: none));
        ObjectId[] cards = [Buried(game, Trick), Buried(game, Bear, P1), Buried(game, Trick, P1)];
        var it = Play(game, "Rooftop Percher", "{5}");
        Assert.Equal((exiled, 23), (cards.Count(x => In(game, x) == Zone.Exile), Life(game)));
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Changeling"));
    }

    [Theory]
    [InlineData(false, 5)]
    [InlineData(true, 3)]
    public void Fire_Giants_Fury_exiles_as_many_cards_as_the_giant_deals_damage(bool blocked, int cards)
    {
        var game = Start();
        var fury = Put(game, "Fire Giant's Fury", zone: Zone.Hand);
        var bear = Mine(game);
        var giant = Mine(game, "Giant", 3, 3, "Giant");
        var top = Top(game, Trick);
        PlayIt(game, fury, "{1}{R}");
        Assert.Equal(("5/5", true), (PT(game, giant), Has(game, giant, "Trample")));
        Hit(game, giant, P1, 1, combat: false);
        Assert.Equal(41, Library(game));
        if (blocked)
            Fight(game, [giant, bear], (Foe(game), giant));
        else
            Fight(game, [giant, bear]);
        Assert.Equal((41 - cards, Zone.Exile, cards), (Library(game), In(game, top), game.P0().Exile.Count));
        Assert.Equal(UntilTheEndOfYourNextTurn, Span(game, top));
        Turn(game, P0);
        Fight(game, [giant]);
        Assert.Equal(("3/3", 41 - cards), (PT(game, giant), Library(game)));
    }

    [Fact]
    public void Fire_Giants_Fury_cannot_be_cast_on_a_giant_of_the_opponent()
    {
        var game = Start();
        Foe(game, type: "Giant");
        Assert.False(Castable(game, Put(game, "Fire Giant's Fury", zone: Zone.Hand), "{1}{R}"));
    }

    [Theory]
    [InlineData(0, "Exile,Exile,Exile,Exile,Graveyard", 2, 22)]
    [InlineData(3, "Exile,Graveyard,Graveyard,Graveyard,Graveyard", 1, 20)]
    public void Froghemoth_swallows_as_many_cards_as_it_deals_damage(int blocker, string zones, int counters, int life)
    {
        var game = Start(new Do("Fly|Trick"));
        var it = Play(game, "Froghemoth", "{3}{G}{G}");
        Assert.True(Has(game, it, "Trample") && Has(game, it, "Haste"));
        var mine = Buried(game, Creature("Fly"));
        ObjectId[] theirs = [Buried(game, Creature("Fly"), P1), Buried(game, Creature("Fly"), P1), Buried(game, Trick, P1), Buried(game, Trick, P1), Buried(game, Trick, P1)];
        if (blocker > 0)
            Fight(game, [it], (Foe(game, "Wall", 0, blocker), it));
        else
            Fight(game, [it]);
        Assert.Equal((Zone.Graveyard, counters, life, 16 + blocker), (In(game, mine), Counters(game, it), Life(game), Life(game, P1)));
        Assert.Equal(zones.Split(',').Count(x => x == "Exile"), theirs.Count(x => In(game, x) == Zone.Exile));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    public void Hugs_lets_x_cards_be_played_and_two_lands_a_turn(int x)
    {
        var game = Start(new Do(number: x));
        ObjectId[] top = [Top(game, Trick), Top(game, Trick), Top(game, Trick)];
        var it = Put(game, "Hugs, Grisly Guardian", zone: Zone.Hand);
        Assert.False(Playable(game, it, "{2}{R}{G}{G}"));
        PlayIt(game, it, $"{{{x}}}{{R}}{{R}}{{G}}{{G}}");
        Assert.Equal((Zone.Battlefield, 0, x, true), (In(game, it), game.P0().Pool.Total, top.Count(c => In(game, c) == Zone.Exile), Has(game, it, "Trample")));
        PlayLand(game, "Island");
        PlayLand(game, "Island");
        Assert.False(Playable(game, Put(game, "Island", zone: Zone.Hand)));
        if (x > 0)
            Assert.Equal(UntilTheEndOfYourNextTurn, Span(game, top[2]));
    }

    [Theory]
    [InlineData("Makeshift Binding", "{2}{W}", true, false, 22, 0)]
    [InlineData("Static Prison", "{W}", true, true, 20, 2)]
    [InlineData("Liminal Hold", "{3}{W}", true, true, 22, 0)]
    public void It_holds_a_permanent_of_the_opponent_until_it_leaves(string card, string cost, bool creature, bool relic, int life, int energy)
    {
        foreach (var what in new[] { "Foe", "Relic", "Plains" })
        {
            var game = Start(new Do("Mine|" + what));
            var mine = Mine(game);
            var foe = what == "Plains" ? Put(game, what, P1) : Put(game, what == "Foe" ? Creature("Foe") : Relic, P1);
            var it = Play(game, card, cost);
            var held = what == "Foe" ? creature : what == "Relic" && relic;
            Assert.Equal((held ? Zone.Exile : Zone.Battlefield, Zone.Battlefield), (In(game, foe), In(game, mine)));
            if (!held)
                continue;
            Assert.Equal((life, energy), (Life(game), Energy(game)));
            Dies(game, it);
            Assert.Equal((Zone.Battlefield, P1), (In(game, foe), Controller(game, foe)));
        }
    }

    [Theory]
    [InlineData("Makeshift Binding", 22, 0)]
    [InlineData("Static Prison", 20, 2)]
    [InlineData("Liminal Hold", 22, 0)]
    public void Gone_before_its_trigger_resolves_it_holds_nothing_but_does_the_rest(string card, int life, int energy)
    {
        var game = Start();
        var foe = Foe(game);
        var it = Put(game, card);
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((Zone.Battlefield, life, energy), (In(game, foe), Life(game), Energy(game)));
    }

    [Fact]
    public void Liminal_Hold_without_a_target_gains_two_life()
    {
        var game = Start();
        Cast(game, "Liminal Hold");
        Assert.Equal(22, Life(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Static_Prison_is_kept_for_an_energy_a_turn(bool pays)
    {
        var game = Start(new Do("Foe", no: pays ? null : "{e}"));
        var foe = Foe(game);
        var it = Cast(game, "Static Prison");
        Turn(game, P1);
        Assert.Equal((2, Zone.Battlefield), (Energy(game), In(game, it)));
        Turn(game, P0);
        Assert.Equal(pays ? (1, Zone.Battlefield, Zone.Exile) : (2, Zone.Graveyard, Zone.Battlefield), (Energy(game), In(game, it), In(game, foe)));
        if (!pays)
            return;
        Turn(game, P0);
        Assert.Equal((0, Zone.Battlefield), (Energy(game), In(game, it)));
        Turn(game, P0);
        Assert.Equal((0, "Graveyard,Battlefield"), (Energy(game), Zones(game, it, foe)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Rotfeaster_Maggot_gains_the_toughness_of_a_creature_card_of_any_graveyard(bool mine)
    {
        var game = Start(new Do("Trick|Dead"));
        var (dead, trick) = (Buried(game, Creature("Dead", 1, 6), mine ? P0 : P1), Buried(game, Trick, P1));
        Play(game, "Rotfeaster Maggot", "{4}{B}");
        Assert.Equal(("Exile,Graveyard", 26), (Zones(game, dead, trick), Life(game)));
    }

    [Fact]
    public void Savvy_Trader_lets_a_permanent_card_of_the_graveyard_be_played_for_one_less()
    {
        var game = Start(new Do("Trick|Ambush Viper"));
        var (trick, viper) = (Buried(game, Trick), Put(game, "Ambush Viper", zone: Zone.Graveyard));
        var it = Play(game, "Savvy Trader", "{3}{G}");
        Assert.Equal("Graveyard,Exile", Zones(game, trick, viper));
        Assert.False(Playable(game, viper, "") || Playable(game, Held(game, Bear), "{G}"));
        Assert.Equal(AsLongAsExiled, Span(game, viper, "{G}"));
        Dies(game, it);
        Assert.True(Playable(game, viper, "{1}{G}") && !Playable(game, viper, "{G}"));
    }

    [Fact]
    public void Savvy_Trader_lets_a_land_be_played_and_takes_none_of_theirs()
    {
        var game = Start();
        var theirs = Buried(game, Bear, P1);
        Cast(game, "Savvy Trader");
        Assert.Equal(Zone.Graveyard, In(game, theirs));
        var land = Put(game, "Island", zone: Zone.Graveyard);
        Cast(game, "Savvy Trader");
        PlayIt(game, land, "");
        Assert.Equal(Zone.Battlefield, In(game, land));
    }

    [Theory]
    [InlineData("Renewed Faith", "{2}{W}")]
    [InlineData("Ash Barrens", "")]
    public void Rooting_Moloch_digs_up_a_card_that_cycles(string card, string cost)
    {
        var game = Start(new Do($"Trick|{card}"));
        var (trick, dug) = (Buried(game, Trick), Put(game, card, zone: Zone.Graveyard));
        Play(game, "Rooting Moloch", "{4}{R}");
        Assert.Equal("Graveyard,Exile", Zones(game, trick, dug));
        Assert.True(Playable(game, dug, cost));
        Assert.False(Offered(game, dug, "{1}{W}"));
        if (cost != "")
            Assert.Equal(UntilTheEndOfYourNextTurn, Span(game, dug, cost));
        var other = Put(game, "Rooting Moloch", zone: Zone.Hand);
        Pay(game, other, "{2}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, other), Hand(game)));
    }

    [Theory]
    [InlineData("Instant", true)]
    [InlineData("Sorcery", true)]
    [InlineData("Equipment", true)]
    [InlineData("Artifact", false)]
    public void Thor_lets_an_equipment_instant_or_sorcery_card_be_played_again(string type, bool dug)
    {
        var game = Start();
        var card = Buried(game, type == "Equipment" ? Relic with { Subtypes = [type] } : Thing("Card", "{1}", type));
        var it = Play(game, "Thor, God of Thunder", "{3}{R}{R}");
        Assert.Equal((dug ? Zone.Exile : Zone.Graveyard, true, dug), (In(game, card), Has(game, it, "Flying"), Playable(game, card)));
        if (type == "Instant")
            Assert.Equal(UntilTheEndOfYourNextTurn, Span(game, card));
    }

    [Fact]
    public void Thor_strikes_for_the_mana_value_of_noncreature_spells()
    {
        var game = Start(new Do("P1"));
        Put(game, "Thor, God of Thunder");
        Cast(game, Bear);
        Cast(game, Trick, P1);
        Assert.Equal((20, 20), Lives(game));
        Cast(game, Thing("Idol", "{2}{G}", "Enchantment"));
        Assert.Equal((20, 17), Lives(game));
        game = Start(new Do("Foe"));
        Put(game, "Thor, God of Thunder");
        var foe = Foe(game, toughness: 9);
        Cast(game, Thing("Idol", "{2}{G}", "Enchantment"));
        Assert.Equal((3, 20), (Damage(game, foe), Life(game, P1)));
    }

    [Theory]
    [InlineData("P1", 2)]
    [InlineData("P0", 1)]
    public void Grey_Host_Reinforcements_grow_with_the_creature_cards_of_a_graveyard(string whose, int counters)
    {
        var game = Start(new Do(whose));
        ObjectId[] theirs = [Buried(game, Bear, P1), Buried(game, Bear, P1), Buried(game, Trick, P1)];
        ObjectId[] mine = [Buried(game, Bear), Buried(game, Trick)];
        var it = Play(game, "Grey Host Reinforcements", "{3}{W}");
        Assert.Equal(counters, Counters(game, it));
        Assert.All(theirs, x => Assert.Equal(whose == "P1" ? Zone.Exile : Zone.Graveyard, In(game, x)));
        Assert.All(mine, x => Assert.Equal(whose == "P0" ? Zone.Exile : Zone.Graveyard, In(game, x)));
        Assert.True(Has(game, it, "Flying"));
        var murder = Put(game, "Murder", P1, Zone.Hand);
        Pool(game, "{3}{B}{B}", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == murder), P1);
        Settle(game);
        Assert.Equal("Battlefield,Graveyard", Zones(game, it, murder));
    }

    [Fact]
    public void Victor_Mancha_lets_a_card_be_played_as_long_as_you_control_him()
    {
        var game = Start();
        var (theirs, card) = (Buried(game, Trick, P1), Buried(game, Trick));
        var it = Play(game, "Victor Mancha, Runaway", "{5}");
        Assert.Equal("Graveyard,Exile", Zones(game, theirs, card));
        Assert.Equal(AsLongAsExiled, Span(game, card));
        Dies(game, it);
        Assert.Equal((Zone.Exile, false), (In(game, card), Playable(game, card)));
    }

    [Fact]
    public void Biting_Palm_Ninja_trades_its_menace_counter_for_a_card_of_the_hand()
    {
        var game = Start(new Do("Trick"));
        var attacker = Mine(game);
        var it = Put(game, "Biting-Palm Ninja", zone: Zone.Hand);
        var (land, trick, bear) = (Put(game, "Plains", P1, Zone.Hand), Held(game, Trick, P1), Held(game, Bear, P1));
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [attacker]);
        Pay(game, it, "{2}{B}");
        Assert.Equal(("Battlefield,Hand", true, 1, true), (Zones(game, it, attacker), Tapped(game, it), Counters(game, it, "menace"), Has(game, it, "Menace")));
        Combat(game, Step.CombatDamage, [attacker]);
        Assert.Equal(("Exile,Hand,Hand", 17, 0, false), (Zones(game, trick, bear, land), Life(game, P1), Counters(game, it, "menace"), Has(game, it, "Menace")));
        game.Emit(new CombatEnded());
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Equal((14, 2), (Life(game, P1), Hand(game, P1)));
    }

    [Fact]
    public void Biting_Palm_Ninja_may_keep_its_counter_and_finds_no_land()
    {
        var game = Start(new Do(yes: false));
        var it = Play(game, "Biting-Palm Ninja", "{2}{B}");
        Held(game, Trick, P1);
        Fight(game, [it]);
        Assert.Equal((1, 1), (Counters(game, it, "menace"), Hand(game, P1)));
        game = Start();
        it = Enter(game, "Biting-Palm Ninja");
        Put(game, "Plains", P1, Zone.Hand);
        Fight(game, [it]);
        Assert.Equal((0, 1), (Counters(game, it, "menace"), Hand(game, P1)));
    }

    [Fact]
    public void Patron_of_the_Vein_exiles_their_dead_and_strengthens_vampires()
    {
        var game = Start(new Do("Foe"));
        var (vampire, bear, foe, theirs) = (Mine(game, "Blood", type: "Vampire"), Mine(game), Foe(game), Foe(game, "Theirs", type: "Vampire"));
        var it = Play(game, "Patron of the Vein", "{4}{B}{B}");
        Assert.Equal((Zone.Exile, 1, 1, 0, 0), (In(game, foe), Counters(game, vampire), Counters(game, it), Counters(game, bear), Counters(game, theirs)));
        Assert.True(Has(game, it, "Flying"));
        Dies(game, bear);
        Assert.Equal((Zone.Graveyard, 1), (In(game, bear), Counters(game, it)));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(2, 3)]
    public void Moorland_Rescuer_brings_back_creatures_of_no_more_power_than_its_own(int counters, int back)
    {
        var game = Start();
        var it = Play(game, "Moorland Rescuer", "{5}{W}");
        if (counters > 0)
            Count(game, it, "+1/+1", counters);
        ObjectId[] dead = [Buried(game, Bear), Buried(game, Bear), Buried(game, Bear)];
        var (big, theirs, trick) = (Buried(game, Creature("Big", 7, 7)), Buried(game, Bear, P1), Buried(game, Trick));
        Cast(game, "Murder", P1);
        Assert.Equal((Zone.Exile, back), (In(game, it), dead.Count(x => In(game, x) == Zone.Battlefield)));
        Assert.Equal("Graveyard,Graveyard,Graveyard", Zones(game, big, theirs, trick));
    }

    [Theory]
    [InlineData(2, 14)]
    [InlineData(3, 20)]
    public void Underworld_Cerberus_is_blocked_by_three_or_not_at_all(int blockers, int life)
    {
        var game = Start();
        var it = Play(game, "Underworld Cerberus", "{3}{B}{R}");
        var foes = Enumerable.Range(0, blockers).Select(x => Foe(game, "Foe " + x)).ToList();
        Fight(game, [it], [.. foes.Select(x => (x, it))]);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Underworld_Cerberus_guards_the_graveyards_and_gives_all_creatures_back_as_it_dies()
    {
        var game = Start();
        var (mine, trick, theirs) = (Buried(game, Bear), Buried(game, Trick), Buried(game, Bear, P1));
        var it = Put(game, "Underworld Cerberus");
        Assert.False(Castable(game, Put(game, "Raise Dead", zone: Zone.Hand), "{B}"));
        Cast(game, "Murder", P1);
        Assert.Equal("Exile,Hand,Graveyard,Hand", Zones(game, it, mine, trick, theirs));
    }

    [Theory]
    [InlineData(2, 23)]
    [InlineData(5, 20)]
    public void Time_to_Feed_fights_and_gains_life_if_the_creature_dies(int toughness, int life)
    {
        var game = Start();
        var (mine, foe) = (Mine(game, toughness: 9), Foe(game, power: 1, toughness: toughness));
        Play(game, "Time to Feed", "{2}{G}");
        Assert.Equal((life, 1, toughness == 2 ? Zone.Graveyard : Zone.Battlefield), (Life(game), Damage(game, mine), In(game, foe)));
        if (toughness == 2)
            return;
        Dies(game, mine);
        Assert.Equal(20, Life(game));
        Dies(game, foe);
        Assert.Equal(23, Life(game));
    }

    [Theory]
    [InlineData(true, 23)]
    [InlineData(false, 20)]
    public void Time_to_Feed_waits_this_turn_only_even_if_there_was_no_fight(bool thisTurn, int life)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Cast(game, "Time to Feed", settle: false);
        Dies(game, mine);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 0), (In(game, foe), Damage(game, foe)));
        if (!thisTurn)
            Turn(game, P1);
        Dies(game, foe);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Tolsimir_brings_Voja_who_fights_and_feeds_him()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, power: 1, toughness: 9);
        var it = Play(game, "Tolsimir, Friend to Wolves", "{2}{G}{G}{W}");
        var voja = Assert.Single(Tokens(game));
        Assert.Equal(("3/3 White Green Creature Wolf", "Voja, Friend to Elves", true), (Looks(game, voja.Id), voja.Card.Name, Now(game, voja.Id).Supertypes.Contains("Legendary")));
        Assert.Equal((23, 3, 1, 0), (Life(game), Damage(game, foe), Damage(game, voja.Id), Damage(game, it)));
        Cast(game, Creature("Wolf", 2, 2, "Wolf"));
        Assert.Equal((26, 5), (Life(game), Damage(game, foe)));
        Cast(game, Bear);
        Foe(game, "Wolf", type: "Wolf");
        Settle(game);
        Assert.Equal((26, 5), (Life(game), Damage(game, foe)));
    }

    [Fact]
    public void Tolsimir_gains_life_when_nothing_is_fought()
    {
        var game = Start();
        Cast(game, "Tolsimir, Friend to Wolves");
        Assert.Equal(23, Life(game));
    }

    [Fact]
    public void Observed_Stasis_takes_an_attacker_out_of_combat_and_draws_for_the_tapped()
    {
        var game = Start(new Do("Mine|Foe"));
        var mine = Mine(game);
        var (foe, other) = (Foe(game, power: 3), Foe(game, "Other"));
        var idle = Foe(game, "Idle");
        game.Emit(new Tapped(Put(game, Relic, P1)));
        Turn(game, P1);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, [foe, other]);
        var it = Play(game, "Observed Stasis", "{3}{U}");
        Assert.Equal((2, foe, false, true), (Hand(game), game.State.Object(it).AttachedTo.Value, game.State.Object(foe).Attacking, Tapped(game, foe)));
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage })
            Combat(game, step, [foe, other]);
        Assert.Equal((18, Zone.Battlefield, false), (Life(game), In(game, idle), Tapped(game, mine)));
    }

    [Fact]
    public void Observed_Stasis_takes_all_abilities_and_attacks_and_blocks()
    {
        var game = Start();
        var foe = Put(game, "Serra Angel", P1);
        Cast(game, "Observed Stasis");
        Assert.Equal((0, "4/4", false, false), (Hand(game), PT(game, foe), Has(game, foe, "Flying"), Has(game, foe, "Vigilance")));
        var mine = Mine(game);
        Fight(game, [mine], (foe, mine));
        Assert.Equal(18, Life(game, P1));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal(20, Life(game));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(1)]
    [InlineData(0)]
    public void Tribune_of_Rot_makes_a_saproling_for_each_creature_card_milled(int creatures)
    {
        var game = Start();
        Buried(game, Bear);
        var it = Play(game, "Tribune of Rot", "{1}{B}{G}");
        Top(game, creatures > 1 ? Bear : Trick);
        Top(game, creatures > 0 ? Bear : Trick);
        Fight(game, [it]);
        Assert.Equal((3, creatures), (game.P0().Graveyard.Count, Tokens(game).Count));
        Assert.All(Tokens(game), x => Assert.Equal("1/1 Green Creature Saproling", Looks(game, x.Id)));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    public void Minas_Tirith_Garrison_draws_for_humans_tapped_and_is_as_strong_as_the_hand(bool none, int drawn)
    {
        var game = Start(new Do(few: none));
        var it = Play(game, "Minas Tirith Garrison", "{3}{U}");
        Assert.Equal("0/5", PT(game, it));
        Held(game, Trick);
        Assert.Equal("1/5", PT(game, it));
        var (first, second, weary, bear, foe) = (Mine(game, type: "Human"), Mine(game, type: "Human"), Mine(game, type: "Human"), Mine(game), Foe(game, type: "Human"));
        game.Emit(new Tapped(weary));
        Fight(game, [it]);
        Assert.Equal((1 + drawn, 19 - drawn, false, false), (Hand(game), Life(game, P1), Tapped(game, bear), Tapped(game, foe)));
        Assert.Equal((!none, !none), (Tapped(game, first), Tapped(game, second)));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    public void Guild_Summit_draws_for_gates_tapped_and_gates_that_enter(bool none, int drawn)
    {
        var game = Start(new Do(few: none));
        var gate = Cards.Basic("Forest") with { Name = "Gate", Supertypes = [], Subtypes = ["Gate"] };
        var (first, second, weary, forest, theirs) = (Put(game, gate, P0), Put(game, gate, P0), Put(game, gate, P0), Put(game, "Forest"), Put(game, gate, P1));
        game.Emit(new Tapped(weary));
        game.Emit(new Tapped(forest));
        Play(game, "Guild Summit", "{2}{U}");
        Assert.Equal((drawn, !none, !none, false), (Hand(game), Tapped(game, first), Tapped(game, second), Tapped(game, theirs)));
        game.Emit(new Untapped(forest));
        PlayLand(game, "Azorius Guildgate");
        Assert.Equal(drawn + 1, Hand(game));
        Put(game, gate, P1);
        Enter(game, "Forest");
        Assert.Equal(drawn + 1, Hand(game));
    }

    [Fact]
    public void Show_of_Confidence_is_copied_for_each_other_instant_and_sorcery_you_cast_this_turn()
    {
        var game = Start(new InTurn("First", "Second", "Third"));
        var (first, second, third) = (Mine(game, "First"), Mine(game, "Second"), Mine(game, "Third"));
        Cast(game, Trick);
        Cast(game, Thing("Rite", "{1}", "Sorcery"));
        Cast(game, Bear);
        Cast(game, Trick, P1);
        Play(game, "Show of Confidence", "{1}{W}");
        Assert.Equal((1, 1, 1), (Counters(game, first), Counters(game, second), Counters(game, third)));
        Assert.True(Has(game, first, "Vigilance") && Has(game, third, "Vigilance"));
        Turn(game, P1);
        Assert.Equal((1, false), (Counters(game, first), Has(game, first, "Vigilance")));
        Cast(game, "Show of Confidence");
        Assert.Equal(4, Counters(game, first) + Counters(game, second) + Counters(game, third));
    }

    [Fact]
    public void The_Magic_Mirror_costs_less_and_draws_more_each_turn()
    {
        var game = Start();
        Buried(game, Trick);
        Buried(game, Thing("Rite", "{1}", "Sorcery"));
        Buried(game, Bear);
        Buried(game, Trick, P1);
        var it = Play(game, "The Magic Mirror", "{4}{U}{U}{U}");
        for (var turn = 1; turn < 4; turn++)
        {
            Turn(game, P1, Step.Upkeep);
            Turn(game, P0, Step.Upkeep);
            Assert.Equal((turn, turn * (turn + 1) / 2), (Counters(game, it, "knowledge"), Hand(game)));
        }
        for (var i = 0; i < 4; i++)
            Held(game, Trick);
        Next(game, P1);
        Assert.Equal(10, Hand(game));
    }

    [Fact]
    public void Mind_Unbound_draws_more_each_turn()
    {
        var game = Start();
        var it = Play(game, "Mind Unbound", "{4}{U}{U}");
        for (var turn = 1; turn < 4; turn++)
        {
            Turn(game, P1, Step.Upkeep);
            Turn(game, P0, Step.Upkeep);
            Assert.Equal((turn, turn * (turn + 1) / 2, 0), (Counters(game, it, "lore"), Hand(game), Hand(game, P1)));
        }
    }

    [Fact]
    public void Rottenmouth_Viper_costs_less_for_each_nonland_permanent_sacrificed()
    {
        var game = Start(new Do("Relic|Idol"));
        var viper = Put(game, "Rottenmouth Viper", zone: Zone.Hand);
        game.Emit(new Tapped(Put(game, "Forest")));
        Assert.False(Playable(game, viper, "{4}{B}"));
        var (relic, idol, bear) = (Put(game, Relic, P0), Put(game, Idol, P0), Mine(game));
        PlayIt(game, viper, "{3}{B}");
        Assert.Equal("Battlefield,Graveyard,Graveyard,Battlefield", Zones(game, viper, relic, idol, bear));
        Assert.Equal((0, 1, 1), (game.P0().Pool.Total, On(game, "Forest"), Counters(game, viper, "blight")));
    }

    [Fact]
    public void Rottenmouth_Viper_takes_four_life_for_each_blight_counter_as_it_enters_and_attacks()
    {
        var game = Start(new Do(few: true));
        var it = Play(game, "Rottenmouth Viper", "{5}{B}");
        Assert.Equal((1, 16), (Counters(game, it, "blight"), Life(game, P1)));
        Fight(game, [it]);
        Assert.Equal((2, 2, 20), (Counters(game, it, "blight"), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Rottenmouth_Viper_spares_who_sacrifices_or_discards()
    {
        var game = Start();
        var (land, foe, card) = (Put(game, "Plains", P1), Foe(game), Held(game, Trick, P1));
        var it = Enter(game, "Rottenmouth Viper");
        Assert.Equal((20, 1, Zone.Battlefield), (Life(game, P1), new[] { foe, card }.Count(x => In(game, x) == Zone.Graveyard), In(game, land)));
        game.CheckStateAndTriggers();
        Attack(game, it);
        Assert.Equal((16, "Graveyard,Graveyard,Battlefield"), (Life(game, P1), Zones(game, foe, card, land)));
        game = Start(null, new Do(yes: false));
        (foe, card) = (Foe(game), Held(game, Trick, P1));
        Enter(game, "Rottenmouth Viper");
        Assert.Equal((16, "Battlefield,Hand"), (Life(game, P1), Zones(game, foe, card)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Tempting_Contract_makes_you_a_treasure_if_the_opponent_makes_one(bool yes, int treasures)
    {
        var game = Start(null, new Do(yes: yes));
        Play(game, "Tempting Contract", "{4}");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((0, 0), (Kind(game, "Treasure"), Kind(game, "Treasure", P1)));
        Begin(game, Step.Upkeep);
        Assert.Equal((treasures, treasures), (Kind(game, "Treasure"), Kind(game, "Treasure", P1)));
    }

    [Theory]
    [InlineData("Moldgraf Millipede", "{4}{G}", 3, 3)]
    [InlineData("Ceti Eel", "{3}{B}", 2, 3)]
    public void It_mills_and_grows_with_the_graveyard(string card, string cost, int milled, int counters)
    {
        var game = Start();
        Buried(game, Bear);
        Buried(game, Relic);
        Buried(game, Trick);
        Buried(game, Bear, P1);
        Top(game, Bear);
        Top(game, card == "Ceti Eel" ? Trick : Bear);
        if (card != "Ceti Eel")
            Top(game, Trick);
        var it = Play(game, card, cost);
        Assert.Equal((3 + milled, counters), (game.P0().Graveyard.Count, Counters(game, it)));
    }

    [Theory]
    [InlineData(3, 1, 2)]
    [InlineData(1, 3, 0)]
    public void Descendant_of_Masumaro_grows_with_your_hand_and_shrinks_with_theirs(int mine, int theirs, int counters)
    {
        var game = Start();
        var it = Play(game, "Descendant of Masumaro", "{2}{G}");
        for (var i = 0; i < mine; i++)
            Held(game, Trick);
        for (var i = 0; i < theirs; i++)
            Held(game, Trick, P1);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(0, Counters(game, it));
        Begin(game, Step.Upkeep);
        Assert.Equal((counters, Zone.Battlefield), (Counters(game, it), In(game, it)));
        if (counters == 0)
            return;
        Begin(game, Step.Upkeep);
        Assert.Equal(4, Counters(game, it));
    }

    [Theory]
    [InlineData("Enthralling Victor", "{3}{R}", "Bear", 2, true)]
    [InlineData("Enthralling Victor", "{3}{R}", "Bear", 3, false)]
    [InlineData("Loki's Scepter", "{2}{R}", "Bear", 5, true, "Villain")]
    [InlineData("Coercive Recruiter", "{4}{R}", "Bear", 5, true, "Pirate")]
    [InlineData("Eriette's Tempting Apple", "{4}", "Bear", 5, true)]
    [InlineData("Goatnapper", "{2}{R}", "Goat", 5, true)]
    [InlineData("Goatnapper", "{2}{R}", "Bear", 5, false)]
    [InlineData("Dominating Vampire", "{1}{R}{R}", "Bear", 5, false)]
    public void It_borrows_a_creature_untapped_and_hasty_until_the_end_of_the_turn(string card, string cost, string type, int power, bool taken, string becomes = null)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, power: power, type: type);
        game.Emit(new Tapped(foe));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Play(game, card, cost);
        Assert.Equal((taken ? P0 : P1, !taken, taken), (Controller(game, foe), Tapped(game, foe), Has(game, foe, "Haste")));
        if (!taken)
            return;
        Assert.True(Now(game, foe).Subtypes.SetEquals(becomes is null ? [type] : [type, becomes]));
        Fight(game, [foe]);
        Assert.Equal(20 - power, Life(game, P1));
        Turn(game, P1);
        Assert.Equal((P1, false, true), (Controller(game, foe), Has(game, foe, "Haste"), Now(game, foe).Subtypes.SetEquals([type])));
    }

    [Fact]
    public void Dominating_Vampire_takes_up_to_the_number_of_your_vampires_in_mana_value()
    {
        var game = Start(new Do("Foe"));
        var (vampire, foe) = (Mine(game, "Blood", type: "Vampire"), Foe(game, power: 5));
        game.Emit(new Tapped(foe));
        Cast(game, "Dominating Vampire");
        Assert.Equal((P0, false, true), (Controller(game, foe), Tapped(game, foe), Has(game, foe, "Haste")));
        Dies(game, vampire);
        Assert.Equal(P0, Controller(game, foe));
        Turn(game, P1);
        Assert.Equal((P1, false), (Controller(game, foe), Has(game, foe, "Haste")));
    }

    [Fact]
    public void Lokis_Scepter_taps_for_any_color()
    {
        var game = Start();
        Assert.Equal("BGRUW", TapsFor(game, Put(game, "Loki's Scepter")));
    }

    [Fact]
    public void Eriettes_Tempting_Apple_is_eaten_for_life_or_poisons()
    {
        var game = Start();
        var it = Put(game, "Eriette's Tempting Apple");
        Pay(game, it, "{2}{T}", "you gain 3");
        Assert.Equal((Zone.Graveyard, (23, 20)), (In(game, it), Lives(game)));
        it = Put(game, "Eriette's Tempting Apple");
        Pay(game, it, "{2}{T}", "opponent loses 3");
        Assert.Equal((Zone.Graveyard, (23, 17)), (In(game, it), Lives(game)));
    }

    [Fact]
    public void Coercive_Recruiter_recruits_again_with_another_pirate()
    {
        var game = Start(new InTurn("Mine", "Foe"));
        var foe = Foe(game);
        var mine = Mine(game);
        Cast(game, "Coercive Recruiter");
        Assert.Equal(P1, Controller(game, foe));
        Cast(game, Bear);
        Put(game, Creature("Theirs", type: "Pirate"), P1);
        Settle(game);
        Assert.Equal((P1, true), (Controller(game, foe), Now(game, mine).Subtypes.Contains("Pirate")));
        Cast(game, Creature("Sailor", type: "Pirate"));
        Assert.Equal((P0, true), (Controller(game, foe), Now(game, foe).Subtypes.Contains("Pirate")));
    }

    [Fact]
    public void Flayer_of_Loyalties_makes_what_it_takes_a_flayer_as_it_is_cast()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        ObjectId[] theirs = [Put(game, Relic, P1), Put(game, Idol, P1), Put(game, "Plains", P1)];
        game.Emit(new Tapped(foe));
        var it = Put(game, "Flayer of Loyalties", zone: Zone.Hand);
        Assert.False(Playable(game, it, "{G}{G}{G}{G}{G}{G}{G}{G}{G}{1}"));
        Pool(game, "");
        game.Emit(new ManaAdded(P0, null, 10));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((Zone.Stack, P0, false, "10/10"), (In(game, it), Controller(game, foe), Tapped(game, foe), PT(game, foe)));
        Assert.True(Has(game, foe, "Trample") && Has(game, foe, "Haste"));
        Settle(game);
        Assert.Equal(("10/10", true), (PT(game, it), Has(game, it, "Trample")));
        Fight(game, [foe]);
        Assert.Equal((2, 10), (theirs.Count(x => In(game, x) == Zone.Graveyard), Life(game, P1)));
        Turn(game, P1);
        Assert.Equal((P1, "2/2", false), (Controller(game, foe), PT(game, foe), Has(game, foe, "Trample")));
        Put(game, Relic, P1);
        Turn(game, P0);
        Fight(game, [it], (foe, it));
        Assert.Equal(1, game.State.Battlefield.Count(x => x.Controller == P1));
    }

    [Theory]
    [InlineData("Foe", true)]
    [InlineData("Relic", true)]
    [InlineData("Relic", false)]
    public void Infernal_Captor_exploits_a_creature_and_borrows_an_artifact_or_creature(string what, bool exploits)
    {
        var game = Start(new Do("Fodder|" + what, yes: exploits, few: !exploits));
        var (fodder, idol, foe) = (Mine(game, "Fodder"), Put(game, Idol, P1), Put(game, what == "Relic" ? Relic : Creature("Foe"), P1));
        game.Emit(new Tapped(foe));
        Play(game, "Infernal Captor", "{3}{R}");
        Assert.Equal((exploits ? Zone.Graveyard : Zone.Battlefield, exploits ? P0 : P1, !exploits, exploits), (In(game, fodder), Controller(game, foe), Tapped(game, foe), Has(game, foe, "Haste")));
        Turn(game, P1);
        Assert.Equal((P1, false, P1), (Controller(game, foe), Has(game, foe, "Haste"), Controller(game, idol)));
    }

    [Fact]
    public void Frenzied_Fugue_borrows_the_enchanted_permanent_each_of_your_turns()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        game.Emit(new Tapped(foe));
        var it = Play(game, "Frenzied Fugue", "{3}{R}");
        for (var turn = 0; turn < 2; turn++)
        {
            Assert.Equal((P0, false, true, foe), (Controller(game, foe), Tapped(game, foe), Has(game, foe, "Haste"), game.State.Object(it).AttachedTo.Value));
            Fight(game, [foe]);
            Assert.Equal((18 - 2 * turn, true), (Life(game, P1), Tapped(game, foe)));
            Turn(game, P1, Step.Upkeep);
            Assert.Equal((P1, false, false), (Controller(game, foe), Tapped(game, foe), Has(game, foe, "Haste")));
            game.Emit(new Tapped(foe));
            Turn(game, P0, Step.Upkeep);
        }
    }

    [Fact]
    public void Frenzied_Fugue_can_enchant_a_land()
    {
        var game = Start(new Do("Island"));
        var land = Put(game, "Island", P1);
        Cast(game, "Frenzied Fugue");
        Assert.Equal(P0, Controller(game, land));
    }

    [Fact]
    public void Wellspring_borrows_the_enchanted_land_and_untaps_it_in_your_upkeep()
    {
        var game = Start(new Do("Foe|Island"));
        var land = Put(game, "Island", P1);
        Foe(game);
        game.Emit(new Tapped(land));
        Play(game, "Wellspring", "{1}{G}{W}");
        Assert.Equal((P0, true), (Controller(game, land), Tapped(game, land)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((P1, false), (Controller(game, land), Tapped(game, land)));
        game.Emit(new Tapped(land));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((P0, false, "U"), (Controller(game, land), Tapped(game, land), TapsFor(game, land)));
        Turn(game, P1);
        Assert.Equal(P1, Controller(game, land));
    }

    [Fact]
    public void Yuffie_steals_an_artifact_for_as_long_as_you_control_her_and_wears_a_blade()
    {
        var game = Start(new Do("Robot|Blade"));
        var (robot, blade) = (Put(game, Thing("Robot", "{1}", "Artifact", "Creature"), P1), Put(game, "Short Sword", P1));
        var it = Play(game, "Yuffie, Materia Hunter", "{2}{R}");
        Assert.Equal((P1, P0, (ObjectId?)it, "4/4"), (Controller(game, robot), Controller(game, blade), game.State.Object(blade).AttachedTo, PT(game, it)));
        Turn(game, P1);
        Assert.Equal(P0, Controller(game, blade));
        Dies(game, it);
        Assert.Equal((P1, Zone.Battlefield), (Controller(game, blade), In(game, blade)));
    }

    [Fact]
    public void Yuffie_comes_by_ninjutsu_and_may_wear_what_was_yours()
    {
        var game = Start(new Do("Relic|Short Sword"));
        var (attacker, blade, relic) = (Mine(game), Put(game, "Short Sword"), Put(game, Relic, P1));
        var it = Put(game, "Yuffie, Materia Hunter", zone: Zone.Hand);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [attacker]);
        Pay(game, it, "{1}{R}");
        Assert.Equal(("Battlefield,Hand", P0, (ObjectId?)it), (Zones(game, it, attacker), Controller(game, relic), game.State.Object(blade).AttachedTo));
        Combat(game, Step.CombatDamage, [attacker]);
        Assert.Equal(16, Life(game, P1));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void Rangers_of_Ithilien_take_a_weaker_creature_and_are_tempted_by_the_ring(int power, bool taken)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, power: power);
        var it = Play(game, "Rangers of Ithilien", "{2}{U}{U}");
        Assert.Equal((taken ? P0 : P1, 1, true), (Controller(game, foe), game.P0().RingTempted, Has(game, it, "Vigilance")));
        Count(game, foe, "+1/+1", 3);
        Turn(game, P1);
        Assert.Equal(taken ? P0 : P1, Controller(game, foe));
        Dies(game, it);
        Assert.Equal(P1, Controller(game, foe));
    }

    [Fact]
    public void Karrthus_takes_all_dragons_for_good_untaps_them_and_makes_them_hasty()
    {
        var game = Start();
        var (mine, foe, bear) = (Mine(game, "Dragon", type: "Dragon"), Foe(game, "Wyrm", type: "Dragon"), Foe(game));
        foreach (var x in new[] { mine, foe, bear })
            game.Emit(new Tapped(x));
        var it = Play(game, "Karrthus, Tyrant of Jund", "{4}{B}{R}{G}");
        Assert.Equal((P0, P1, false, false, true), (Controller(game, foe), Controller(game, bear), Tapped(game, mine), Tapped(game, foe), Tapped(game, bear)));
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Haste") && Has(game, foe, "Haste") && Has(game, mine, "Haste") && !Has(game, bear, "Haste"));
        Dies(game, it);
        Turn(game, P1);
        Assert.Equal((P0, false), (Controller(game, foe), Has(game, foe, "Haste")));
    }

    [Fact]
    public void Karona_changes_sides_each_upkeep_and_strengthens_a_creature_type()
    {
        var game = Start(new Do(says: "Goblin"), new Do(says: "Goblin"));
        var it = Play(game, "Karona, False God", "{1}{W}{U}{B}{R}{G}");
        Assert.True(Has(game, it, "Haste"));
        var (goblin, foe, bear) = (Mine(game, type: "Goblin"), Foe(game, type: "Goblin"), Mine(game));
        Fight(game, [it]);
        Assert.Equal((15, "5/5", "2/2"), (Life(game, P1), PT(game, goblin), PT(game, bear)));
        Assert.Equal(("5/5", "5/5"), (PT(game, foe), PT(game, it)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((P1, false, "2/2"), (Controller(game, it), Tapped(game, it), PT(game, goblin)));
        Begin(game, Step.Main1, P1);
        Fight(game, [it]);
        Assert.Equal((15, true), (Life(game), Tapped(game, it)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((P0, false), (Controller(game, it), Tapped(game, it)));
    }

    /// <summary>One creature attacks, and the combat goes on to its end.</summary>
    static void Strike(Game game, params ObjectId[] attackers)
    {
        foreach (var attacker in attackers)
            game.Emit(new Untapped(attacker));
        Fight(game, attackers);
    }

    /// <summary>What <paramref name="happens"/> does to the life totals, "+1/-1" for a life drained by player 0.</summary>
    static string Change(Game game, Action happens)
    {
        var (mine, theirs) = Lives(game);
        happens();
        Settle(game);
        return $"{Life(game) - mine:+0;-0;0}/{Life(game, P1) - theirs:+0;-0;0}";
    }

    [Theory]
    [InlineData(false, 24, 16)]
    [InlineData(true, 20, 20)]
    public void Gray_Merchant_drains_for_the_devotion_to_black(bool unmoved, int mine, int theirs)
    {
        var game = Start();
        Put(game, Creature("Rat", cost: "{1}{B}"), P0);
        Put(game, Creature("Toad", cost: "{B/G}{2}"), P0);
        Put(game, Bear, P0);
        Put(game, Creature("Theirs", cost: "{B}{B}"), P1);
        game.Emit(new Tapped(Put(game, "Swamp")));
        if (unmoved)
            Put(game, "Platinum Emperion", P1);
        Play(game, "Gray Merchant of Asphodel", "{3}{B}{B}");
        Assert.Equal((mine, theirs), Lives(game));
    }

    [Theory]
    [InlineData(false, 22, 18)]
    [InlineData(true, 20, 20)]
    public void Malakir_Bloodwitch_drains_for_your_vampires(bool unmoved, int mine, int theirs)
    {
        var game = Start();
        Mine(game, type: "Vampire");
        Mine(game);
        Foe(game, type: "Vampire");
        if (unmoved)
            Put(game, "Platinum Emperion", P1);
        var it = Play(game, "Malakir Bloodwitch", "{3}{B}{B}");
        Assert.Equal((mine, theirs), Lives(game));
        Assert.True(Has(game, it, "Flying") && Has(game, it, "ProtectionFromWhite"));
    }

    [Fact]
    public void Sifter_Wurm_scries_and_gains_the_mana_value_of_the_top_card()
    {
        var game = Start(new Do(few: true));
        var top = Top(game, Creature("Costly", cost: "{4}{G}{G}"));
        var it = Play(game, "Sifter Wurm", "{5}{G}{G}");
        Assert.Equal((26, 3, Zone.Library, true), (Life(game), Scried(game), In(game, top), Has(game, it, "Trample")));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Contains(top));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Death_Watch_takes_the_power_and_gives_the_toughness_of_the_dead(bool dies)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, power: 3, toughness: 5);
        var it = Play(game, "Death Watch", "{B}");
        Count(game, foe, "+1/+1", 1);
        game.MoveToZone(foe, dies ? Zone.Graveyard : Zone.Hand);
        Settle(game);
        Assert.Equal((dies ? (26, 16) : (20, 20), Zone.Graveyard), (Lives(game), In(game, it)));
    }

    [Theory]
    [InlineData("Mine", 27)]
    [InlineData("Doomgape", 30)]
    public void Doomgape_eats_a_creature_each_upkeep_for_its_toughness(string eaten, int life)
    {
        var game = Start(new Do(eaten));
        var it = Play(game, "Doomgape", "{4}{B}{G}{B}");
        var mine = Mine(game, toughness: 7);
        Assert.True(Has(game, it, "Trample"));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(20, Life(game));
        Begin(game, Step.Upkeep);
        Assert.Equal((life, Zone.Graveyard, 1), (Life(game), In(game, eaten == "Mine" ? mine : it), game.State.Battlefield.Count()));
    }

    [Fact]
    public void Shadowgrange_Archfiend_takes_the_strongest_creature_and_its_power_in_life()
    {
        var game = Start(null, new Do("Weak|Second"));
        var (mine, weak, first, second) = (Mine(game, power: 9), Foe(game, "Weak", 1), Foe(game, "First", 5), Foe(game, "Second", 5));
        Play(game, "Shadowgrange Archfiend", "{6}{B}");
        Assert.Equal(("Battlefield,Battlefield,Battlefield,Graveyard", 25), (Zones(game, mine, weak, first, second), Life(game)));
        Cast(game, "Shadowgrange Archfiend");
        Cast(game, "Shadowgrange Archfiend");
        Assert.Equal(("Graveyard,Graveyard", 31), (Zones(game, weak, first), Life(game)));
        Cast(game, "Shadowgrange Archfiend");
        Assert.Equal(31, Life(game));
    }

    [Theory]
    [InlineData("{2}{B}", 20, true)]
    [InlineData("{1}{B}", 20, false)]
    [InlineData("{2}{B}", 7, false)]
    public void Shadowgrange_Archfiend_can_be_cast_with_madness_for_eight_life(string mana, int life, bool cast)
    {
        var game = Start();
        var it = Put(game, "Shadowgrange Archfiend", zone: Zone.Hand);
        var mongrel = Put(game, "Wild Mongrel");
        game.Emit(new LifeChanged(P0, life - 20, "test"));
        Pool(game, mana);
        game.Take(Abilities(game, mongrel)[0], P0);
        Settle(game);
        Assert.Equal((cast ? Zone.Battlefield : Zone.Graveyard, cast ? life - 8 : life), (In(game, it), Life(game)));
    }

    [Fact]
    public void Corroding_Dragonstorm_drains_two_surveils_and_returns_with_a_dragon()
    {
        var game = Start();
        var it = Play(game, "Corroding Dragonstorm", "{1}{B}");
        Assert.Equal(((22, 18), 2), (Lives(game), Scried(game, surveil: true)));
        Cast(game, Bear);
        Enter(game, "Shivan Dragon", P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Cast(game, Creature("Wyrm", type: "Dragon"));
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void Fleshtaker_grows_and_gains_life_for_another_creature_sacrificed()
    {
        var game = Start();
        var it = Play(game, "Fleshtaker", "{W}{B}");
        Assert.False(Offered(game, it, "{1}"));
        var (mine, relic) = (Mine(game), Put(game, Relic, P0));
        Pay(game, it, "{1}");
        Assert.Equal((Zone.Graveyard, "4/4", 21, 1), (In(game, mine), PT(game, it), Life(game), Scried(game)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, it));
        Assert.Equal("0/0", Change(game, () => Dies(game, Mine(game))));
        game.Sacrifice(P0, relic);
        game.Sacrifice(P1, Foe(game));
        Settle(game);
        Assert.Equal((21, 1), (Life(game), Scried(game)));
        game.Sacrifice(P0, it);
        Settle(game);
        Assert.Equal(21, Life(game));
    }

    [Fact]
    public void Compassionate_Healer_gains_life_and_scries_when_it_is_tapped()
    {
        var game = Start();
        var it = Play(game, "Compassionate Healer", "{1}{W}");
        var mine = Mine(game);
        Strike(game, mine);
        Assert.Equal((20, 0), (Life(game), Scried(game)));
        Strike(game, it);
        Assert.Equal((21, 1), (Life(game), Scried(game)));
    }

    [Fact]
    public void Basilica_Stalker_gains_life_and_surveils_when_it_hits()
    {
        var game = Start();
        var it = Play(game, "Basilica Stalker", "{5}{B}");
        Assert.True(Has(game, it, "Flying"));
        Hit(game, it, P1, 3, combat: false);
        Assert.Equal((20, 0), (Life(game), Scried(game, true)));
        Strike(game, it);
        Assert.Equal((21, 1, 14), (Life(game), Scried(game, true), Life(game, P1)));
        Begin(game, Step.Main2);
        var other = As(game, Put(game, "Basilica Stalker", zone: Zone.Hand), "face down", "{3}");
        Assert.Equal("2/2 Colorless Creature", Looks(game, other));
        FaceUp(game, other, "{4}{B}");
        Assert.Equal("3/4 Black Creature Detective Vampire", Looks(game, other));
    }

    [Fact]
    public void Blossoming_Bogbeast_makes_all_grow_by_the_life_gained_this_turn()
    {
        var game = Start();
        var it = Play(game, "Blossoming Bogbeast", "{4}{G}");
        var (mine, foe) = (Mine(game), Foe(game));
        game.Emit(new LifeChanged(P0, 3, "test"));
        game.Emit(new LifeChanged(P0, -4, "test"));
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal((21, "8/8", "7/7", "2/2"), (Life(game), PT(game, it), PT(game, mine), PT(game, foe)));
        Assert.True(Has(game, it, "Trample") && Has(game, mine, "Trample") && !Has(game, foe, "Trample"));
        Turn(game, P1);
        Assert.Equal(("3/3", "2/2", false), (PT(game, it), PT(game, mine), Has(game, mine, "Trample")));
    }

    [Fact]
    public void Revenge_of_Ravens_punishes_each_creature_that_attacks_you()
    {
        var game = Start();
        Play(game, "Revenge of Ravens", "{3}{B}");
        var (mine, first, second) = (Mine(game), Foe(game, power: 0), Foe(game, power: 0));
        Assert.Equal("0/-2", Change(game, () => Strike(game, mine)));
        Turn(game, P1);
        Assert.Equal("+2/-2", Change(game, () => Strike(game, first, second)));
    }

    [Fact]
    public void Revenge_of_Ravens_punishes_who_attacks_your_planeswalker()
    {
        var raids = new Raids();
        var game = Start(null, raids);
        Put(game, "Revenge of Ravens");
        raids.What = Put(game, "Jace Beleren");
        Foe(game, power: 0);
        Turn(game, P1);
        Assert.Equal("+1/-1", Change(game, () => Fight(game, [])));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Parasitic_Impetus_goads_and_drains_the_controller_of_the_creature(bool theirs)
    {
        var game = Start(new Do("Host"));
        var host = theirs ? Foe(game, "Host") : Mine(game, "Host");
        Play(game, "Parasitic Impetus", "{2}{B}");
        Assert.Equal("4/4", PT(game, host));
        if (theirs)
            Turn(game, P1);
        Assert.Equal(theirs ? "-2/-2" : "0/-4", Change(game, () => Fight(game, [])));
    }

    [Fact]
    public void Reapers_Talisman_makes_deadly_and_drains_for_who_attacks_alone()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        var it = Play(game, "Reaper's Talisman", "{B}");
        Pay(game, it, "{2}");
        var foe = Foe(game, power: 0, toughness: 9);
        Assert.False(Has(game, mine, "Deathtouch"));
        Assert.Equal("0/-2", Change(game, () => Fight(game, [mine, other], (foe, mine))));
        Assert.Equal((Zone.Graveyard, true, false), (In(game, foe), Has(game, mine, "Deathtouch"), Has(game, other, "Deathtouch")));
        Assert.Equal("+2/-4", Change(game, () => Strike(game, mine)));
        Assert.Equal("0/-2", Change(game, () => Strike(game, other)));
        Turn(game, P1);
        Assert.False(Has(game, mine, "Deathtouch"));
    }

    [Fact]
    public void Scheming_Aspirant_drains_two_when_you_proliferate()
    {
        var game = Start();
        Play(game, "Scheming Aspirant", "{1}{B}");
        Assert.Equal("0/0", Change(game, () => Cast(game, "Steady Progress", P1)));
        Assert.Equal("+2/-2", Change(game, () => Cast(game, "Steady Progress")));
    }

    [Fact]
    public void Obelisk_Spider_withers_what_it_fights_and_drains_for_it()
    {
        var game = Start(new Do("Foe"), new Do("Foe"));
        var it = Play(game, "Obelisk Spider", "{1}{B}{G}");
        var foe = Foe(game, power: 1, toughness: 9);
        Assert.True(Has(game, it, "Reach"));
        Assert.Equal("+1/-1", Change(game, () => Fight(game, [it], (foe, it))));
        Assert.Equal((1, 0), (Counters(game, foe, "-1/-1"), Counters(game, it, "-1/-1")));
        Assert.Equal("+1/-1", Change(game, () => Cast(game, "Scar")));
        Assert.Equal("0/0", Change(game, () => Cast(game, "Scar", P1)));
        Assert.Equal("0/0", Change(game, () => Hit(game, it, foe, 1)));
        Assert.Equal((3, "0/-1"), (Counters(game, foe, "-1/-1"), Change(game, () => Strike(game, it))));
    }

    [Fact]
    public void Knights_Charge_drains_for_each_knight_and_brings_them_all_back()
    {
        var game = Start();
        var it = Play(game, "Knights' Charge", "{1}{W}{B}");
        var (first, second, bear) = (Mine(game, type: "Knight"), Mine(game, type: "Knight"), Mine(game));
        Assert.Equal("+2/-8", Change(game, () => Strike(game, first, second, bear)));
        foreach (var x in new[] { first, second, bear })
            Dies(game, x);
        var theirs = Buried(game, Creature("Theirs", type: "Knight"), P1);
        Pay(game, it, "{6}{W}{B}");
        Assert.Equal("Graveyard,Battlefield,Battlefield,Graveyard,Graveyard", Zones(game, it, first, second, bear, theirs));
    }

    [Fact]
    public void Hooded_Blightfang_drains_for_deadly_attackers_and_kills_planeswalkers()
    {
        var raids = new Raids();
        var game = Start(raids);
        var it = Play(game, "Hooded Blightfang", "{2}{B}");
        Assert.True(Has(game, it, "Deathtouch"));
        raids.What = Put(game, "Karn Liberated", P1);
        Assert.Equal("+1/-1", Change(game, () => Fight(game, [])));
        Assert.Equal(Zone.Graveyard, In(game, raids.What.Value));
        game = Start();
        Put(game, "Hooded Blightfang");
        var (mine, asp) = (Mine(game), Put(game, "Typhoid Rats"));
        var karn = Put(game, "Karn Liberated", P1);
        Hit(game, mine, karn, 1);
        Assert.Equal((Zone.Battlefield, 5), (In(game, karn), Counters(game, karn, "loyalty")));
        Assert.Equal("+1/-4", Change(game, () => Strike(game, mine, asp)));
        Hit(game, asp, karn, 1);
        Assert.Equal(Zone.Graveyard, In(game, karn));
    }

    [Fact]
    public void Tenured_Inkcaster_drains_for_attackers_with_a_counter()
    {
        var game = Start(new Do("Mine"));
        var (mine, bear) = (Mine(game), Mine(game, "Bear"));
        var it = Play(game, "Tenured Inkcaster", "{4}{B}");
        Assert.Equal((1, 0), (Counters(game, mine), Counters(game, it)));
        Assert.Equal("+1/-6", Change(game, () => Strike(game, mine, bear)));
    }

    [Fact]
    public void Badgey_drains_a_life_whenever_it_is_tapped()
    {
        var game = Start();
        var it = Play(game, "Badgey, Malicious Glitch", "{3}{B}");
        var mine = Mine(game);
        Assert.Equal("0/-2", Change(game, () => Strike(game, mine)));
        Assert.Equal("+1/-5", Change(game, () => Strike(game, it)));
        Assert.Equal("0/0", Change(game, () => game.Emit(new Untapped(it))));
    }

    [Fact]
    public void Vraan_drains_two_once_a_turn_when_other_creatures_of_yours_die()
    {
        var game = Start();
        var it = Play(game, "Vraan, Executioner Thane", "{1}{B}");
        var (foe, first, second, third) = (Foe(game), Mine(game), Mine(game), Mine(game));
        Assert.Equal("0/0", Change(game, () => Dies(game, foe)));
        Assert.Equal("+2/-2", Change(game, () => Cast(game, "Damnation")));
        Assert.Equal("Graveyard,Graveyard,Graveyard,Graveyard", Zones(game, it, first, second, third));
        game = Start();
        it = Put(game, "Vraan, Executioner Thane");
        Assert.Equal("+2/-2", Change(game, () => Dies(game, Mine(game))));
        Assert.Equal("0/0", Change(game, () => Dies(game, Mine(game))));
        Turn(game, P1);
        Assert.Equal("+2/-2", Change(game, () => Dies(game, Mine(game))));
        Turn(game, P0);
        Assert.Equal("0/0", Change(game, () => Dies(game, it)));
    }

    [Fact]
    public void Kheru_Bloodsucker_drains_two_when_the_tough_die()
    {
        var game = Start();
        var it = Play(game, "Kheru Bloodsucker", "{2}{B}");
        Assert.False(Offered(game, it, "{2}{B}"));
        var (tough, weak) = (Mine(game, toughness: 4), Mine(game, toughness: 3));
        Assert.Equal("0/0", Change(game, () => Dies(game, weak)));
        Assert.Equal("0/0", Change(game, () => Dies(game, Foe(game, toughness: 4))));
        Assert.Equal("+2/-2", Change(game, () => Pay(game, it, "{2}{B}")));
        Assert.Equal((Zone.Graveyard, 1), (In(game, tough), Counters(game, it)));
        Count(game, it, "+1/+1", 1);
        Assert.Equal("+2/-2", Change(game, () => Dies(game, it)));
    }

    [Fact]
    public void Brotherhood_Patriarch_drains_two_as_it_dies()
    {
        var game = Start();
        var it = Play(game, "Brotherhood Patriarch", "{3}{B}");
        Assert.Equal("0/0", Change(game, () => Dies(game, Mine(game))));
        Assert.Equal("+2/-2", Change(game, () => Cast(game, "Murder", P1)));
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Kambal_copies_their_tokens_once_a_turn_and_drains_for_his_own()
    {
        var game = Start();
        Play(game, "Kambal, Profiteering Mayor", "{1}{W}{B}");
        Assert.Equal("+1/-1", Change(game, () => Cast(game, "Raise the Alarm", P1)));
        Assert.Equal("1/1 White Creature Soldier; 1/1 White Creature Soldier", Made(game));
        Assert.Equal((Made(game), true, false), (Made(game, P1), Tokens(game).All(x => x.Tapped), Tokens(game, P1).Any(x => x.Tapped)));
        Assert.Equal("0/0", Change(game, () => Cast(game, "Raise the Alarm", P1)));
        Assert.Equal((2, 4), (Tokens(game).Count, Tokens(game, P1).Count));
        Assert.Equal("+1/-1", Change(game, () => Cast(game, "Raise the Alarm")));
        Assert.Equal((4, 4), (Tokens(game).Count, Tokens(game, P1).Count));
        Turn(game, P1);
        Assert.Equal("+1/-1", Change(game, () => Cast(game, "Raise the Alarm", P1)));
        Assert.Equal((6, 6), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Wispdrinker_Vampire_drains_for_the_small_and_makes_them_deadly()
    {
        var game = Start();
        var it = Play(game, "Wispdrinker Vampire", "{2}{W}{B}");
        Assert.Equal(((20, 20), true), (Lives(game), Has(game, it, "Flying")));
        Assert.Equal("+1/-1", Change(game, () => Cast(game, Creature("Small", 2, 5))));
        Assert.Equal("0/0", Change(game, () => Cast(game, Creature("Big", 3, 1))));
        var foe = Foe(game);
        Settle(game);
        Assert.Equal((21, 19), Lives(game));
        Pay(game, it, "{5}{W}{B}");
        var late = Mine(game, "Late");
        Settle(game);
        foreach (var (name, gains) in new[] { ("Small", true), ("Wispdrinker Vampire", true), ("Big", false), ("Late", false), ("Foe", false) })
        {
            var id = game.Find(name, Zone.Battlefield).Id;
            Assert.Equal((name, gains, gains), (name, Has(game, id, "Deathtouch"), Has(game, id, "Lifelink")));
        }
        Turn(game, P1);
        Assert.False(Has(game, it, "Lifelink") || Has(game, it, "Deathtouch"));
    }

    [Fact]
    public void Pactdoll_Terror_drains_for_itself_and_each_artifact()
    {
        var game = Start();
        Assert.Equal("+1/-1", Change(game, () => Play(game, "Pactdoll Terror", "{3}{B}")));
        Assert.Equal("+1/-1", Change(game, () => Cast(game, Relic)));
        Assert.Equal("0/0", Change(game, () => Cast(game, Bear)));
        Assert.Equal("0/0", Change(game, () => Put(game, Relic, P1)));
    }

    [Fact]
    public void Ayara_drains_for_herself_and_black_creatures_and_eats_them()
    {
        var game = Start(new Do("Rat"));
        var it = Put(game, "Ayara, First of Locthwain", zone: Zone.Hand);
        Assert.False(Playable(game, it, "{B}{B}{1}"));
        Assert.Equal("+1/-1", Change(game, () => PlayIt(game, it, "{B}{B}{B}")));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("0/0", Change(game, () => Cast(game, Bear)));
        Assert.Equal("0/0", Change(game, () => Put(game, Creature("Theirs", cost: "{B}") with { Colors = [Color.Black] }, P1)));
        Assert.False(Offered(game, it));
        Assert.Equal("+1/-1", Change(game, () => Cast(game, Creature("Rat", cost: "{1}{B}"))));
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, 1), (game.Find("Rat").Zone, Hand(game)));
    }

    [Fact]
    public void Soul_Enervation_weakens_a_creature_and_drains_once_for_creature_cards_that_leave()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, power: 5, toughness: 5);
        Turn(game, P1);
        Play(game, "Soul Enervation", "{3}{B}");
        Assert.Equal("1/1", PT(game, foe));
        Turn(game, P0);
        Assert.Equal("5/5", PT(game, foe));
        Buried(game, Bear);
        Buried(game, Bear);
        var (trick, theirs) = (Buried(game, Trick), Buried(game, Bear, P1));
        Assert.Equal("0/0", Change(game, () => game.MoveToZone(trick, Zone.Exile)));
        Assert.Equal("0/0", Change(game, () => game.MoveToZone(theirs, Zone.Exile)));
        Assert.Equal("+1/-1", Change(game, () => Cast(game, "Rest in Peace")));
        Assert.Empty(game.P0().Graveyard);
    }

    [Fact]
    public void Nadiers_Nightblade_drains_when_a_token_of_yours_leaves()
    {
        var game = Start();
        Play(game, "Nadier's Nightblade", "{2}{B}");
        var (first, second, theirs) = (ATokenOf(game, Bear), ATokenOf(game, Relic), ATokenOf(game, Bear, P1));
        Assert.Equal("0/0", Change(game, () => Dies(game, theirs)));
        Assert.Equal("0/0", Change(game, () => Dies(game, Mine(game))));
        Assert.Equal("+1/-1", Change(game, () => Dies(game, first)));
        Assert.Equal("+1/-1", Change(game, () => game.MoveToZone(second, Zone.Hand)));
    }

    [Theory]
    [InlineData("Dogged Pursuit", "{3}{B}", Step.End)]
    [InlineData("Drana's Emissary", "{1}{W}{B}", Step.Upkeep)]
    public void It_drains_a_life_each_turn(string card, string cost, Step step)
    {
        var game = Start();
        var it = Play(game, card, cost);
        Assert.Equal("+1/-1", Change(game, () => Begin(game, step)));
        Assert.Equal("0/0", Change(game, () => Begin(game, step, P1)));
        Assert.Equal("0/0", Change(game, () => Begin(game, step == Step.End ? Step.Upkeep : Step.End)));
        Assert.Equal(card == "Drana's Emissary", Has(game, it, "Flying"));
    }

    [Fact]
    public void Raven_of_Fell_Omens_drains_for_the_first_crime_of_a_turn()
    {
        var game = Start(new Do("Mine|Foe"), new Do("Foe"));
        var it = Play(game, "Raven of Fell Omens", "{1}{B}");
        var (mine, foe) = (Mine(game, toughness: 9), Foe(game, toughness: 9));
        Assert.True(Has(game, it, "Flying"));
        Assert.Equal("0/0", Change(game, () => Cast(game, "Shock")));
        Assert.Equal("0/0", Change(game, () => Cast(game, "Shock", P1)));
        Dies(game, mine);
        Assert.Equal("+1/-1", Change(game, () => Cast(game, "Shock")));
        Assert.Equal("0/0", Change(game, () => Cast(game, "Shock")));
        Assert.Equal(6, Damage(game, foe));
        Turn(game, P1);
        Assert.Equal("+1/-1", Change(game, () => Cast(game, "Shock")));
    }

    [Fact]
    public void Bontus_Monument_makes_black_creatures_cheaper_and_drains_for_creature_spells()
    {
        var game = Start();
        Play(game, "Bontu's Monument", "{3}");
        var (rat, bear, dark) = (Held(game, Creature("Rat", cost: "{1}{B}")), Held(game, Bear), Held(game, Thing("Dark", "{1}{B}", "Artifact")));
        Assert.True(Playable(game, rat, "{B}") && !Playable(game, bear, "{G}") && !Playable(game, dark, "{B}"));
        Assert.Equal("+1/-1", Change(game, () => PlayIt(game, rat, "{B}")));
        Assert.Equal("+1/-1", Change(game, () => PlayIt(game, bear, "{1}{G}")));
        Assert.Equal("0/0", Change(game, () => PlayIt(game, dark, "{1}{B}")));
        Assert.Equal("0/0", Change(game, () => Cast(game, "Ambush Viper", P1)));
    }

    [Fact]
    public void Queza_drains_for_each_card_drawn()
    {
        var game = Start();
        Play(game, "Queza, Augur of Agonies", "{1}{W}{U}{B}");
        Assert.Equal("+2/-2", Change(game, () => Cast(game, "Divination")));
        Assert.Equal("0/0", Change(game, () => game.Draw(P1, 1)));
    }

    [Fact]
    public void HYDRA_Infiltration_makes_discard_two_and_drains_for_who_attacks_alone()
    {
        var game = Start();
        for (var i = 0; i < 3; i++)
            Held(game, Trick, P1);
        Play(game, "HYDRA Infiltration", "{3}{B}");
        Assert.Equal(1, Hand(game, P1));
        var (first, second) = (Mine(game, power: 1), Mine(game, power: 1));
        Assert.Equal("0/-2", Change(game, () => Strike(game, first, second)));
        Assert.Equal("+1/-2", Change(game, () => Strike(game, first)));
    }

    [Theory]
    [InlineData(1, 5, true)]
    [InlineData(5, 1, true)]
    [InlineData(2, 2, false)]
    public void Arnyn_drains_two_when_the_small_die(int power, int toughness, bool drains)
    {
        var game = Start();
        var it = Play(game, "Arnyn, Deathbloom Botanist", "{2}{B}");
        Assert.True(Has(game, it, "Deathtouch"));
        Assert.Equal("0/0", Change(game, () => Dies(game, Foe(game, power: 1, toughness: 1))));
        Assert.Equal(drains ? "+2/-2" : "0/0", Change(game, () => Dies(game, Mine(game, power: power, toughness: toughness))));
        Assert.Equal("+2/-2", Change(game, () => Count(game, Mine(game), "-1/-1", 2)));
    }

    [Fact]
    public void Pious_Evangel_blesses_who_enters_and_then_curses_for_who_dies()
    {
        var game = Start();
        Assert.Equal("0/0", Change(game, () => Put(game, Bear, P1)));
        var it = Play(game, "Pious Evangel // Wayward Disciple", "{2}{W}");
        Assert.Equal((21, 20), Lives(game));
        Assert.False(Offered(game, it, "{2}{T}"));
        Assert.Equal("+1/0", Change(game, () => Cast(game, Bear)));
        Assert.Equal("0/0", Change(game, () => Put(game, Bear, P1)));
        Assert.Equal("0/0", Change(game, () => Dies(game, game.State.Battlefield.First(x => x.Controller == P0 && x.Id != it).Id)));
        var land = Put(game, "Forest");
        game.Emit(new Tapped(land));
        Pay(game, it, "{2}{T}");
        Assert.Equal((Zone.Graveyard, "Wayward Disciple", "2/4"), (In(game, land), Name(game, it), PT(game, it)));
        Assert.Equal("0/0", Change(game, () => Cast(game, Bear)));
        Assert.Equal("0/0", Change(game, () => Dies(game, Foe(game))));
        Assert.Equal("+1/-1", Change(game, () => Dies(game, Mine(game))));
        Assert.Equal("+1/-1", Change(game, () => Dies(game, it)));
    }

    [Fact]
    public void Thrasher_Brute_drains_for_itself_and_each_warrior()
    {
        var game = Start();
        Assert.Equal("+1/-1", Change(game, () => Play(game, "Thrasher Brute", "{3}{B}")));
        Assert.Equal("+1/-1", Change(game, () => Cast(game, Creature("Mate", type: "Warrior"))));
        Assert.Equal("0/0", Change(game, () => Cast(game, Bear)));
        Assert.Equal("0/0", Change(game, () => Put(game, Creature("Theirs", type: "Warrior"), P1)));
    }

    [Theory]
    [InlineData("Electrozoa", true, 1, "Battlefield", false)]
    [InlineData("Electrozoa", false, 2, "Battlefield", true)]
    [InlineData("Lathnu Hellion", true, 0, "Battlefield", false)]
    [InlineData("Lathnu Hellion", false, 2, "Graveyard", false)]
    public void Unless_you_pay_energy_takes_the_energy(string card, bool pays, int energy, string zone, bool tapped)
    {
        var game = Start(new Do(yes: pays));
        var it = Cast(game, card);
        Assert.Equal(2, Energy(game));
        Begin(game, card == "Electrozoa" ? Step.Main1 : Step.End);
        Assert.Equal((energy, zone, tapped), (Energy(game), In(game, it).ToString(), Tapped(game, it)));
        if (!pays || card == "Electrozoa")
            return;
        Begin(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Haste_Magic_lets_the_card_be_played_until_the_end_step_begins()
    {
        var game = Start();
        var (mine, top) = (Mine(game), Top(game, Trick));
        Cast(game, "Haste Magic");
        Assert.Equal(("5/3", Zone.Exile, true), (PT(game, mine), In(game, top), Playable(game, top)));
        Begin(game, Step.Main2);
        Assert.True(Playable(game, top));
        Begin(game, Step.End);
        Assert.False(Playable(game, top));
    }

    [Fact]
    public void Rocco_lets_each_play_their_card_until_his_controllers_next_end_step()
    {
        var game = Start();
        var it = Enter(game, "Rocco, Street Chef");
        var (mine, theirs) = (Top(game, Trick), Top(game, Trick, P1));
        Begin(game, Step.End);
        Assert.Equal("Exile,Exile", Zones(game, mine, theirs));
        Assert.True(Playable(game, mine) && Playable(game, theirs, by: P1) && !Playable(game, theirs));
        Turn(game, P1);
        Begin(game, Step.End, P1);
        Assert.True(Playable(game, mine) && Playable(game, theirs, by: P1));
        Turn(game, P0);
        Assert.True(Playable(game, mine) && Playable(game, theirs, by: P1));
        game.MoveToZone(it, Zone.Hand);
        Begin(game, Step.End);
        Assert.False(Playable(game, mine) || Playable(game, theirs, by: P1));
    }

    [Fact]
    public void Storm_of_Forms_aims_each_copy_anew()
    {
        var game = Start(new InTurn("First", "Second", "Third"));
        ObjectId[] foes = [Foe(game, "First"), Foe(game, "Second"), Foe(game, "Third"), Foe(game, "Fourth")];
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 1);
        Count(game, mine, "charge", 2);
        Cast(game, "Storm of Forms");
        Assert.Equal("Hand,Hand,Hand,Battlefield", Zones(game, foes));
    }

    [Fact]
    public void Landcycling_is_a_cycling_ability_to_Zenith_Flare_and_Vile_Manifestation()
    {
        var game = Start(new Do("P1"));
        Put(game, "Ash Barrens", zone: Zone.Graveyard);
        Put(game, "Renewed Faith", zone: Zone.Graveyard);
        Buried(game, Trick);
        var it = Put(game, "Vile Manifestation");
        Assert.Equal("2/4", PT(game, it));
        Cast(game, "Zenith Flare");
        Assert.Equal((22, 18), Lives(game));
    }
}
