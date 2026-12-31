using System.Collections.Immutable;

namespace MTGEngine.CardTests.Parcels;

public sealed class Parcel083Tests : CardPlay
{
    static CardDefinition Relic => Thing("Relic", "{1}", "Artifact");

    static CardDefinition Idol => Thing("Idol", "{1}", "Enchantment");

    static CardDefinition Trick => Thing("Trick", "{1}", "Instant");

    static CardDefinition Legend(string name, string type, int power = 2, int toughness = 2) => Creature(name, power, toughness, type) with { Supertypes = ["Legendary"] };

    static CardDefinition Flier(string name, int power = 2, int toughness = 2, string type = "Bird") =>
        Named("Wind Drake") with { Name = name, Power = power, Toughness = toughness, Subtypes = [type] };

    static ObjectId Held(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    static ObjectId Buried(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear") => Put(game, Creature(name, power, toughness, type), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear") => Put(game, Creature(name, power, toughness, type), P1);

    /// <summary>What each token of a player is, "2/2 Black Creature Zombie", in order.</summary>
    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static ObjectId Token(Game game, string subtype, PlayerId? of = null) => Tokens(game, of).First(x => Now(game, x.Id).Subtypes.Contains(subtype)).Id;

    static int Kind(Game game, string subtype, PlayerId? of = null) => Tokens(game, of).Count(x => Now(game, x.Id).Subtypes.Contains(subtype));

    static bool Attacking(Game game, ObjectId id) => game.State.Object(id) is { Attacking: true, Tapped: true };

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static PlayerId Controller(Game game, ObjectId id) => game.State.Object(id).Controller;

    static int Pool(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Pool.Total;

    static int Energy(Game game) => game.State.Player(P0).Energy;

    static List<string> HandNames(Game game, PlayerId? of = null) => [.. game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order()];

    static int Scried(Game game) => game.Log.OfType<Scryed>().Where(x => !x.Surveil && x.Player == P0).Sum(x => x.Top.Count + x.Bottom.Count);

    /// <summary>The other's or one's own next turn, from its untap step on.</summary>
    static void Turn(Game game, PlayerId player)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        Combat(game, Step.Untap, []);
        Begin(game, Step.Main1, player);
    }

    /// <summary>Takes the mana an ability or a tap of <paramref name="source"/> makes, without letting anything resolve: how much, or -1 if there is none.</summary>
    static int Makes(Game game, ObjectId source, Color? color = null)
    {
        Pool(game, "");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        var actions = game.LegalActions(P0);
        var action = (LegalAction)actions.OfType<TapForMana>().FirstOrDefault(x => x.Source == source && (color is null || x.Color == color))
            ?? actions.OfType<ActivateAbility>().FirstOrDefault(x => x.Source == source && x.Text.Contains("add", StringComparison.OrdinalIgnoreCase));
        if (action is not null)
            game.Take(action, P0);
        game.TapsForManaByHand = [];
        return action is null ? -1 : color is { } c ? game.P0().Pool.Of(c) : Pool(game);
    }

    /// <summary>Answers each choice of targets with the next of <paramref name="wants"/>, and the rest like <see cref="CardPlay.Do"/>.</summary>
    sealed class InTurn(params string[] wants) : IDecisionMaker
    {
        int _asked;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            new Do(decision is ChooseTargets && _asked < wants.Length ? wants[_asked++] : "").Decide(state, decision);
    }

    static CastSpell Way(Game game, ObjectId card, string how)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card && Game.AlternativeName(x.Alternative) == how);
    }

    /// <summary>Casts a card another way ("with mutate") for exactly what that costs.</summary>
    static ObjectId As(Game game, ObjectId card, string how, string mana, bool settle = true)
    {
        foreach (var less in TooLittle(mana))
        {
            Pool(game, less);
            Assert.Null(Way(game, card, how));
        }
        Pool(game, mana);
        Assert.NotNull(Way(game, card, how));
        game.Take(Way(game, card, how), P0);
        Assert.Equal(0, Pool(game));
        if (settle)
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cavalier_of_Dawn_trades_a_permanent_for_a_golem_and_brings_one_back(bool mine)
    {
        var game = Start(new Do("Relic|Idol"));
        var (relic, idol, bear) = (Put(game, Relic, mine ? P0 : P1), Buried(game, Idol), Buried(game, Bear));
        var cavalier = Play(game, "Cavalier of Dawn", "{2}{W}{W}{W}");
        Assert.Equal(Zone.Graveyard, In(game, relic));
        Assert.Equal(("3/3 Colorless Artifact Creature Golem", ""), (Made(game, mine ? P0 : P1), Made(game, mine ? P1 : P0)));
        Assert.True(Has(game, cavalier, "Vigilance"));
        Dies(game, cavalier);
        Assert.Equal(mine ? "Hand,Graveyard,Graveyard" : "Graveyard,Hand,Graveyard", Zones(game, relic, idol, bear));
    }

    [Fact]
    public void Cavalier_of_Dawn_may_destroy_nothing_and_takes_no_land()
    {
        var game = Start(new Do(few: true));
        var land = Put(game, "Plains", P1);
        Cast(game, "Cavalier of Dawn");
        Assert.Equal((Zone.Battlefield, "", ""), (In(game, land), Made(game), Made(game, P1)));
    }

    [Theory]
    [InlineData("Darksteel Relic", Zone.Battlefield)]
    [InlineData("Plains", Zone.Graveyard)]
    public void Sawtusk_Demolisher_mutates_and_trades_a_noncreature_for_a_beast(string what, Zone zone)
    {
        var game = Start(new Do($"Test Bear|{what}"));
        var bear = Put(game, Bear, P0);
        Foe(game);
        var it = Put(game, what, P1);
        As(game, Put(game, "Sawtusk Demolisher", zone: Zone.Hand), "with mutate", "{3}{G}");
        Assert.Equal((zone, "3/3 Green Creature Beast", ""), (In(game, it), Made(game, P1), Made(game)));
        Assert.Equal((1, "6/6", true), (game.State.Battlefield.Count(x => x.Controller == P0), PT(game, bear), Has(game, bear, "Trample")));
    }

    [Fact]
    public void Sawtusk_Demolisher_cast_for_its_cost_destroys_nothing()
    {
        var game = Start();
        var it = Put(game, "Plains", P1);
        Play(game, "Sawtusk Demolisher", "{4}{G}{G}");
        Assert.Equal((Zone.Battlefield, ""), (In(game, it), Made(game, P1)));
    }

    [Fact]
    public void Rasputin_the_Oneiromancer_dreams_of_mana_and_of_knights()
    {
        var game = Start(new Do(number: 2));
        var it = Play(game, "Rasputin, the Oneiromancer", "{1}{W}{U}");
        Assert.Equal((1, "1/1 Red Creature Goblin", ""), (Counters(game, it, "dream"), Made(game, P1), Made(game)));
        Pay(game, it, "{T}", "create");
        Assert.Equal((0, "2/2 White Creature Knight"), (Counters(game, it, "dream"), Made(game)));
        var knight = Token(game, "Knight");
        Cast(game, "Shock", P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.Equal((Zone.Battlefield, true), (In(game, knight), Has(game, knight, "ProtectionFromRed")));
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(3, 1)]
    public void Rasputin_adds_a_colorless_mana_for_each_dream_counter_removed(int removed, int left)
    {
        var game = Start(new Do(number: removed));
        var it = Enter(game, "Rasputin, the Oneiromancer");
        Count(game, it, "dream", 3);
        Assert.Equal(removed, Makes(game, it));
        Assert.Equal(left, Counters(game, it, "dream"));
        Assert.All(Colors.All, x => Assert.Equal(0, game.P0().Pool.Of(x)));
        game.Emit(new Untapped(it));
        Count(game, it, "dream", -left);
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Haunted_Angel_leaves_the_other_player_an_angel()
    {
        var game = Start();
        var it = Play(game, "Haunted Angel", "{2}{W}");
        Assert.True(Has(game, it, "Flying"));
        Cast(game, "Murder", P1);
        Assert.Equal((Zone.Exile, "", "3/3 Black Creature Angel"), (In(game, it), Made(game), Made(game, P1)));
        Assert.True(Has(game, Token(game, "Angel", P1), "Flying"));
    }

    [Fact]
    public void Ox_Drover_gives_oxen_that_cant_block_it_and_draws()
    {
        var game = Start();
        var it = Play(game, "Ox Drover", "{3}{W}");
        Assert.Equal(("2/4 White Creature Ox", "", 1), (Made(game, P1), Made(game), Hand(game)));
        Assert.True(Has(game, it, "Vigilance"));
        Fight(game, [it], (Token(game, "Ox", P1), it));
        Assert.Equal((2, 2, 16, 0), (Tokens(game, P1).Count, Hand(game), Life(game, P1), Damage(game, it)));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [it], (Foe(game), it));
        Assert.Equal((16, 2), (Life(game, P1), Damage(game, it)));
    }

    [Fact]
    public void Nettling_Nuisance_gives_one_pirate_for_all_faeries_and_it_must_attack_ever_after()
    {
        var game = Start();
        var it = Play(game, "Nettling Nuisance", "{2}{B}");
        var (sprite, bear) = (Mine(game, "Sprite", 1, 1, "Faerie"), Mine(game));
        Assert.True(Has(game, it, "Flying"));
        Fight(game, [bear]);
        Assert.Equal("", Made(game, P1));
        game.Emit(new Untapped(bear));
        Fight(game, [it, sprite]);
        Assert.Equal(("4/2 Red Creature Pirate", "", 14), (Made(game, P1), Made(game), Life(game, P1)));
        var pirate = Token(game, "Pirate", P1);
        for (var turn = 1; turn < 3; turn++)
        {
            Turn(game, P1);
            Fight(game, []);
            Assert.Equal(20 - 4 * turn, Life(game));
            Turn(game, P0);
            Fight(game, [bear], (pirate, bear));
            Assert.Equal((14 - 2 * turn, Zone.Battlefield), (Life(game, P1), In(game, pirate)));
        }
    }

    [Fact]
    public void Loki_brings_an_illusion_of_another_villain_and_draws_once()
    {
        var game = Start(new Do("Loki, the Deceiver|Hero|Crook"));
        var it = Play(game, "Loki, the Deceiver", "{1}{U}{B}{R}");
        var (hero, crook) = (Mine(game, "Hero"), Put(game, Legend("Crook", "Villain", 3, 3), P0));
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("Crook", true, 1), (token.Card.Name, Attacking(game, token.Id), On(game, "Crook") - 1));
        Assert.Equal(("3/3 Green Creature Illusion Villain", false, true), (Looks(game, token.Id), Now(game, token.Id).Supertypes.Contains("Legendary"), Now(game, crook).Supertypes.Contains("Legendary")));
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
            Combat(game, step, [it]);
        game.Emit(new CombatEnded());
        Assert.Equal((13, 1, 1), (Life(game, P1), Hand(game), Tokens(game).Count));
        Begin(game, Step.End);
        Assert.Equal(("", Zone.Battlefield), (Made(game), In(game, crook)));
    }

    [Fact]
    public void Phantom_Steed_attacks_beside_an_illusion_of_what_it_holds()
    {
        var game = Start(new Do("Foe|Mine"));
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Phantom Steed", "{3}{U}");
        Assert.Equal((Zone.Battlefield, Zone.Exile, true), (In(game, foe), In(game, mine), Has(game, it, "Flash")));
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(("2/2 Green Creature Bear Illusion", true), (Made(game), Attacking(game, Tokens(game)[0].Id)));
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage })
            Combat(game, step, [it]);
        Assert.Equal((14, 1), (Life(game, P1), Tokens(game).Count));
        Combat(game, Step.EndCombat, [it]);
        Assert.Equal((0, Zone.Exile), (Tokens(game).Count, In(game, mine)));
        Dies(game, it);
        Assert.Equal(Zone.Battlefield, In(game, mine));
    }

    [Fact]
    public void Phantom_Steed_can_be_cast_in_their_turn_and_an_exiled_token_gives_none()
    {
        var game = Start();
        Turn(game, P1);
        Put(game, Bear with { IsToken = true }, P0);
        var it = Cast(game, "Phantom Steed");
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Tokens(game).Count));
        Turn(game, P0);
        Fight(game, [it]);
        Assert.Equal((16, 0), (Life(game, P1), Tokens(game).Count));
    }

    [Theory]
    [InlineData("{1}{G}", true, true, 0)]
    [InlineData("{1}{G}", false, false, 2)]
    [InlineData("{2}{G}", true, false, 2)]
    public void Satya_keeps_the_copy_for_its_mana_value_in_energy(string cost, bool yes, bool stays, int energy)
    {
        var game = Start(new Do("Mine", yes: yes));
        var it = Play(game, "Satya, Aetherflux Genius", "{1}{U}{R}{W}");
        Assert.True(Has(game, it, "Menace") && Has(game, it, "Haste"));
        Put(game, Creature("Mine", cost: cost), P0);
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(("2/2 Green Creature Bear", true, 2), (Made(game), Attacking(game, Tokens(game)[0].Id), Energy(game)));
        Begin(game, Step.End);
        Assert.Equal((stays ? 1 : 0, energy, 1), (Tokens(game).Count, Energy(game), On(game, "Mine") - Tokens(game).Count));
    }

    [Fact]
    public void Satya_gets_energy_with_nothing_to_copy_but_a_token()
    {
        var game = Start();
        var it = Enter(game, "Satya, Aetherflux Genius");
        Put(game, Bear with { IsToken = true }, P0);
        Fight(game, [it]);
        Assert.Equal((1, 2, 17), (Tokens(game).Count, Energy(game), Life(game, P1)));
    }

    const string Guardian = "Sun-Blessed Guardian // Furnace-Blessed Conqueror";

    [Theory]
    [InlineData("{5}{R}", 20)]
    [InlineData("{5}", 18)]
    public void Sun_Blessed_Guardian_becomes_a_conqueror_whose_copy_has_its_counters(string mana, int life)
    {
        var game = Start();
        var it = Play(game, Guardian, "{1}{W}");
        Count(game, it, "+1/+1", 2);
        Assert.False(Offered(game, it, "{4}"));
        OnlyAsASorcery(game, it, mana);
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal(("5/5", life, "Furnace-Blessed Conqueror", 0), (PT(game, it), Life(game), game.State.Object(it).Card.Name, Pool(game)));
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        var token = Assert.Single(Tokens(game));
        Assert.Equal((Looks(game, it), "Furnace-Blessed Conqueror", 2, true), (Looks(game, token.Id), token.Card.Name, Counters(game, token.Id), Attacking(game, token.Id)));
        Combat(game, Step.EndCombat, [it]);
        Assert.Single(Tokens(game));
        Begin(game, Step.End);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game).Count, In(game, it)));
    }

    [Fact]
    public void Offsprings_Revenge_brings_back_a_small_copy_with_haste()
    {
        var game = Start(new Do("Green One|Red One"));
        var it = Play(game, "Offspring's Revenge", "{2}{R}{W}{B}");
        var (green, red) = (Buried(game, Creature("Green One")), Buried(game, Creature("Red One", 5, 5, "Giant", "{R}")));
        Begin(game, Step.BeginCombat);
        Assert.Equal((Zone.Graveyard, Zone.Exile, "1/1 Red Creature Giant"), (In(game, green), In(game, red), Made(game)));
        var token = Tokens(game)[0].Id;
        Assert.True(Has(game, token, "Haste"));
        Turn(game, P1);
        Assert.True(Has(game, token, "Haste"));
        Begin(game, Step.BeginCombat, P1);
        Turn(game, P0);
        Assert.Equal((false, 1), (Has(game, token, "Haste"), Tokens(game).Count));
        Assert.Equal("1/1", PT(game, token));
    }

    [Fact]
    public void Molten_Echoes_copies_nontoken_creatures_of_the_chosen_type_for_a_turn()
    {
        var game = Start(new Do(says: "Bear"));
        Held(game, Bear);
        Play(game, "Molten Echoes", "{2}{R}{R}");
        Cast(game, Creature("Elf", type: "Elf"));
        Put(game, Creature("Other", type: "Bear"), P1);
        Settle(game);
        Assert.Equal(("", ""), (Made(game), Made(game, P1)));
        var bear = Cast(game, Creature("Cub"));
        Assert.Equal(("2/2 Green Creature Bear", true, false), (Made(game), Has(game, Tokens(game)[0].Id, "Haste"), Has(game, bear, "Haste")));
        var token = Tokens(game)[0].Id;
        Begin(game, Step.End);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game).Count, In(game, bear)));
    }

    [Fact]
    public void Stormsplitter_splits_for_each_instant_or_sorcery_and_its_copies_do_too()
    {
        var game = Start();
        var it = Cast(game, "Stormsplitter");
        Assert.True(Has(game, it, "Haste"));
        Cast(game, Relic);
        Assert.Empty(Tokens(game));
        Cast(game, Trick);
        Assert.Equal(("1/4 Red Creature Otter Wizard", true), (Made(game), Has(game, Tokens(game)[0].Id, "Haste")));
        Cast(game, Trick, P1);
        Assert.Single(Tokens(game));
        Cast(game, Thing("Rite", "{1}", "Sorcery"));
        Assert.Equal(3, Tokens(game).Count);
        Begin(game, Step.End);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game).Count, In(game, it)));
    }

    [Fact]
    public void Sleep_with_the_Fishes_taps_for_good_and_makes_a_fish_that_cant_be_blocked()
    {
        var game = Start();
        var (foe, wall) = (Foe(game), Foe(game, "Wall", 0, 4));
        game.Emit(new Tapped(wall));
        Cast(game, "Sleep with the Fishes");
        Assert.Equal((true, "1/1 Blue Creature Fish", ""), (Tapped(game, foe), Made(game), Made(game, P1)));
        Turn(game, P1);
        Assert.Equal((true, false), (Tapped(game, foe), Tapped(game, wall)));
        Turn(game, P0);
        Fight(game, [Token(game, "Fish")], (wall, Token(game, "Fish")));
        Assert.Equal(19, Life(game, P1));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Skrelvs_Hive_makes_mites_with_lifelink_when_corrupted(int poison, bool lifelink)
    {
        var game = Start();
        Play(game, "Skrelv's Hive", "{1}{W}");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(20, Life(game));
        Begin(game, Step.Upkeep);
        Assert.Equal((19, "1/1 Colorless Artifact Creature Mite Phyrexian"), (Life(game), Made(game)));
        var (mite, bear, foe) = (Token(game, "Mite"), Mine(game), Foe(game));
        game.Emit(new PoisonChanged(P1, poison));
        Assert.Equal((lifelink, false), (Has(game, mite, "Lifelink"), Has(game, bear, "Lifelink")));
        Turn(game, P1);
        Fight(game, [foe], (mite, foe));
        Assert.Equal((17, Zone.Battlefield), (Life(game), In(game, mite)));
        Turn(game, P0);
        Fight(game, [mite]);
        Assert.Equal((poison + 1, 19, lifelink ? 18 : 17), (game.State.Player(P1).Poison, Life(game, P1), Life(game)));
    }

    [Fact]
    public void Gutter_Grime_makes_an_ooze_as_large_as_its_slime()
    {
        var game = Start();
        var it = Play(game, "Gutter Grime", "{4}{G}");
        Dies(game, Foe(game));
        Assert.Equal(("", 0), (Made(game), Counters(game, it, "slime")));
        Dies(game, Mine(game));
        Assert.Equal("1/1 Green Creature Ooze", Made(game));
        Dies(game, Mine(game));
        Assert.Equal(("2/2 Green Creature Ooze; 2/2 Green Creature Ooze", 2), (Made(game), Counters(game, it, "slime")));
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal(("2/2 Green Creature Ooze", 2), (Made(game), Counters(game, it, "slime")));
        Put(game, "Gutter Grime");
        Assert.Equal("2/2 Green Creature Ooze", Made(game));
        Dies(game, it);
        Assert.Equal("", Made(game));
    }

    [Theory]
    [InlineData("Fire Navy Trebuchet", "0/4", "Bear", true)]
    [InlineData("Mordor Trebuchet", "1/4", "Bear", false)]
    [InlineData("Mordor Trebuchet", "1/4", "Goblin", true)]
    [InlineData("Mordor Trebuchet", "1/4", "Orc", true)]
    public void A_trebuchet_throws_a_ballistic_boulder(string card, string size, string attacker, bool throws)
    {
        var game = Start();
        var it = Play(game, card, "{2}{B}");
        var (first, second) = (Mine(game, type: attacker), Mine(game, type: attacker));
        Assert.Equal((size, true, card[0] == 'F'), (PT(game, it), Has(game, it, "Defender"), Has(game, it, "Reach")));
        Combat(game, Step.BeginCombat, [first, second, it]);
        Combat(game, Step.DeclareAttackers, [first, second, it]);
        Assert.False(game.State.Object(it).Attacking);
        Assert.Equal(throws ? "2/1 Colorless Artifact Creature Construct" : "", Made(game));
        if (!throws)
            return;
        var boulder = Tokens(game)[0];
        Assert.Equal(("Ballistic Boulder", true, true), (boulder.Card.Name, Has(game, boulder.Id, "Flying"), Attacking(game, boulder.Id)));
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
            Combat(game, step, [first, second]);
        Assert.Equal((14, card[0] == 'F' ? 1 : 0), (Life(game, P1), Tokens(game).Count));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Geist_of_Saint_Traft_attacks_with_an_angel_until_end_of_combat()
    {
        var game = Start();
        var it = Play(game, "Geist of Saint Traft", "{1}{W}{U}");
        Assert.False(CanCast(game, Put(game, "Murder", P1, Zone.Hand), P1));
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(("4/4 White Creature Angel", true, true), (Made(game), Has(game, Tokens(game)[0].Id, "Flying"), Attacking(game, Tokens(game)[0].Id)));
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage })
            Combat(game, step, [it]);
        Assert.Equal((14, 1), (Life(game, P1), Tokens(game).Count));
        Combat(game, Step.EndCombat, [it]);
        Assert.Empty(Tokens(game));
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void War_Effort_sends_a_warrior_along_with_whoever_attacks()
    {
        var game = Start();
        Play(game, "War Effort", "{3}{R}");
        var (one, two, foe) = (Mine(game), Mine(game), Foe(game));
        Assert.Equal(("3/2", "2/2"), (PT(game, one), PT(game, foe)));
        Fight(game, [one, two]);
        Assert.Equal((12, "2/1 Red Creature Warrior", true), (Life(game, P1), Made(game), Tapped(game, Tokens(game)[0].Id)));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal(("", ""), (Made(game), Made(game, P1)));
    }

    [Theory]
    [InlineData("Harried Dronesmith", "{3}{R}", "1/1 Colorless Artifact Creature Thopter", "Flying", false)]
    [InlineData("Daring Piracy", "{2}{R}", "1/1 Red Creature Pirate", "Menace", true)]
    [InlineData("Lagomos, Hand of Hatred", "{1}{B}{R}", "2/1 Red Creature Elemental", "Trample", true)]
    public void A_hasty_token_each_combat_until_the_end_step(string card, string mana, string token, string keyword, bool ownHaste)
    {
        var game = Start();
        Play(game, card, mana);
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal("", Made(game));
        Begin(game, Step.BeginCombat);
        Assert.Equal(token, Made(game));
        var it = Tokens(game)[0].Id;
        Assert.True(Has(game, it, keyword) && Has(game, it, "Haste"));
        Assert.Equal(ownHaste, Tokens(game)[0].Card.Keywords.Contains("Haste"));
        Fight(game, [it]);
        Assert.True(Life(game, P1) < 20);
        Begin(game, Step.End);
        Assert.DoesNotContain(Tokens(game), x => x.Id == it);
    }

    [Fact]
    public void Harried_Dronesmiths_thopter_outlives_the_opponents_end_step()
    {
        var game = Start();
        Enter(game, "Harried Dronesmith");
        Begin(game, Step.BeginCombat);
        var it = Tokens(game)[0].Id;
        Turn(game, P1);
        Assert.False(Has(game, it, "Haste"));
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P0);
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    public void Lagomos_finds_any_card_once_five_creatures_have_died(int dead)
    {
        var game = Start(new Do("Shock"));
        Top(game, "Shock");
        Top(game, "Opt");
        var it = Enter(game, "Lagomos, Hand of Hatred");
        for (var i = 0; i < dead; i++)
            Dies(game, i % 2 == 0 ? Foe(game) : Mine(game));
        Assert.Equal(dead == 5, Offered(game, it, "{T}"));
        if (dead < 5)
            return;
        Pay(game, it, "{T}");
        Assert.Equal(["Shock"], HandNames(game));
    }

    [Fact]
    public void Triplicate_Titan_falls_into_three_golems()
    {
        var game = Start();
        var it = Play(game, "Triplicate Titan", "{9}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Vigilance") && Has(game, it, "Trample"));
        Cast(game, "Murder", P1);
        Assert.Equal(string.Join("; ", Enumerable.Repeat("3/3 Colorless Artifact Creature Golem", 3)), Made(game));
        Assert.Equal(["Flying", "Trample", "Vigilance"], Tokens(game).Select(x => string.Join(",", Now(game, x.Id).Keywords)).Order());
    }

    [Fact]
    public void Seize_the_Soul_haunts_a_creature_and_strikes_again_when_it_dies()
    {
        var game = Start(new Do("White One|Black One|First|Haunted|Second"));
        var (white, black) = (Put(game, Creature("White One", cost: "{W}"), P1), Put(game, Creature("Black One", cost: "{B}{G}"), P1));
        var (first, second, haunted) = (Foe(game, "First"), Foe(game, "Second"), Put(game, Creature("Haunted", cost: "{W}"), P0));
        var it = Play(game, "Seize the Soul", "{2}{B}{B}");
        Assert.Equal((Zone.Graveyard, Zone.Exile, "1/1 White Creature Spirit"), (In(game, first), In(game, it), Made(game)));
        Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
        Dies(game, haunted);
        Assert.Equal((Zone.Battlefield, 1), (In(game, second), Tokens(game).Count));
        Dies(game, white);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, 2), (In(game, second), In(game, black), Tokens(game).Count));
    }

    [Fact]
    public void Teysa_Envoy_of_Ghosts_destroys_what_hits_you()
    {
        var game = Start();
        var it = Play(game, "Teysa, Envoy of Ghosts", "{5}{W}{B}");
        Assert.True(Has(game, it, "Vigilance"));
        var (foe, idle) = (Foe(game), Foe(game, "Idle"));
        Hit(game, idle, P0, 1, combat: false);
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal((17, "Graveyard,Battlefield", "1/1 White Black Creature Spirit", ""), (Life(game), Zones(game, foe, idle), Made(game), Made(game, P1)));
        Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
        Hit(game, idle, it, 3);
        Assert.Equal(0, Damage(game, it));
        Turn(game, P0);
        Fight(game, [it], (idle, it));
        Assert.Equal((16, Zone.Battlefield), (Life(game, P1), In(game, idle)));
    }

    [Fact]
    public void Rammas_Echor_builds_a_wall_for_the_second_spell_and_gives_defenders_exalted()
    {
        var game = Start();
        var it = Play(game, "Rammas Echor, Ancient Shield", "{3}{W}");
        Assert.Equal((0, ""), (Hand(game), Made(game)));
        Cast(game, Trick);
        Assert.Equal((1, "0/3 White Creature Wall", true), (Hand(game), Made(game), Has(game, Tokens(game)[0].Id, "Defender")));
        Cast(game, Trick);
        Assert.Equal((1, 1), (Hand(game), Tokens(game).Count));
        Put(game, "Wall of Wood");
        Put(game, "Wall of Wood", P1);
        var bear = Mine(game);
        Fight(game, [bear]);
        Assert.Equal(("4/4", 16), (PT(game, bear), Life(game, P1)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, bear));
        Turn(game, P0);
        Fight(game, [bear, Mine(game, "Second")]);
        Assert.Equal((12, "2/2"), (Life(game, P1), PT(game, bear)));
    }

    [Fact]
    public void Wall_Crawl_makes_a_spider_and_walls_cant_block_spiders()
    {
        var game = Start();
        var (mine, theirs) = (Mine(game, "Spidey", 1, 1, "Spider"), Foe(game, "Theirs", type: "Spider"));
        var wall = Put(game, "Wall of Wood", P1);
        Play(game, "Wall Crawl", "{3}{G}");
        Assert.Equal((22, "3/2 Green Creature Spider", "2/2", "2/2"), (Life(game), Made(game), PT(game, mine), PT(game, theirs)));
        Assert.True(Has(game, Tokens(game)[0].Id, "Reach"));
        Fight(game, [mine], (wall, mine));
        Assert.Equal(18, Life(game, P1));
        game.Emit(new Untapped(mine));
        Fight(game, [mine], (theirs, mine));
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Printlifter_Ooze_turned_up_makes_an_ooze_as_large_as_the_rest()
    {
        var game = Start();
        Mine(game);
        Foe(game);
        var it = As(game, Put(game, "Printlifter Ooze", zone: Zone.Hand), "face down", "{3}");
        Assert.Equal(("2/2", false), (PT(game, it), Has(game, it, "Deathtouch")));
        FaceUp(game, it, "{3}{G}");
        Assert.Equal(("2/2 Green Creature Ooze", true, true), (Made(game), Has(game, Tokens(game)[0].Id, "Trample"), Has(game, it, "Deathtouch")));
        var other = As(game, Put(game, "Printlifter Ooze", zone: Zone.Hand), "face down", "{3}");
        Dies(game, it);
        FaceUp(game, other, "{3}{G}");
        Assert.Equal("2/2 Green Creature Ooze; 3/3 Green Creature Ooze", Made(game));
    }

    [Fact]
    public void Printlifter_Ooze_sees_another_creature_turned_up()
    {
        var game = Start();
        Play(game, "Printlifter Ooze", "{1}{G}");
        var other = As(game, Put(game, "Willbender", zone: Zone.Hand), "face down", "{3}");
        FaceUp(game, other, "{1}{U}");
        Assert.Equal("2/2 Green Creature Ooze", Made(game));
    }

    [Fact]
    public void Bitterbloom_Bearer_pays_a_life_for_a_faerie_each_upkeep()
    {
        var game = Start();
        var it = Play(game, "Bitterbloom Bearer", "{B}{B}");
        Assert.True(Has(game, it, "Flash") && Has(game, it, "Flying"));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((20, ""), (Life(game), Made(game)));
        Begin(game, Step.Upkeep);
        Assert.Equal((19, 20, "1/1 Blue Black Creature Faerie", true), (Life(game), Life(game, P1), Made(game), Has(game, Tokens(game)[0].Id, "Flying")));
    }

    [Theory]
    [InlineData("Rancor", "4/1")]
    [InlineData("Short Sword", "3/2")]
    [InlineData("Darksteel Relic", "2/1")]
    public void Forum_Filibuster_arms_its_inkling_from_the_graveyard(string card, string size)
    {
        var game = Start(new Do());
        Play(game, "Forum Filibuster", "{3}{W}{W}");
        Mine(game);
        var (it, theirs) = (Put(game, card, zone: Zone.Graveyard), Put(game, "Rancor", P1, Zone.Graveyard));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("", Made(game));
        Begin(game, Step.Upkeep);
        Assert.Equal(($"{size} White Black Creature Inkling", Zone.Graveyard), (Made(game), In(game, theirs)));
        Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
        Assert.Equal(size == "2/1" ? null : Tokens(game)[0].Id, game.State.Object(it).AttachedTo);
    }

    [Fact]
    public void Diregraf_Horde_brings_two_decayed_zombies_and_exiles_two_cards()
    {
        var game = Start(new Do("One|Two"));
        var ids = new[] { Buried(game, Creature("One")), Buried(game, Creature("Two"), P1), Buried(game, Creature("Three"), P1) };
        Play(game, "Diregraf Horde", "{4}{B}");
        Assert.Equal(("2/2 Black Creature Zombie; 2/2 Black Creature Zombie", "Exile,Exile,Graveyard"), (Made(game), Zones(game, ids)));
        var (zombie, foe) = (Tokens(game)[0].Id, Foe(game));
        Turn(game, P1);
        Fight(game, [foe], (zombie, foe));
        Assert.Equal(18, Life(game));
        Turn(game, P0);
        Fight(game, [zombie]);
        Assert.Equal((18, 1), (Life(game, P1), Tokens(game).Count));
    }

    [Fact]
    public void Voldaren_Epicure_bleeds_the_opponent_for_a_blood_token()
    {
        var game = Start();
        Play(game, "Voldaren Epicure", "{R}");
        Assert.Equal((19, 20, "Colorless Artifact Blood"), (Life(game, P1), Life(game), Made(game)));
        Held(game, Bear);
        Pay(game, Token(game, "Blood"), "{1}{T}", left: 0);
        Assert.Equal((1, 0), (Hand(game), Tokens(game).Count));
    }

    [Fact]
    public void Callous_Inspector_dies_for_a_life_and_a_clue()
    {
        var game = Start();
        var it = Play(game, "Callous Inspector", "{B}");
        Assert.True(Has(game, it, "Menace"));
        Cast(game, "Shock", P1);
        Assert.Equal((Zone.Graveyard, 19, 20, "Colorless Artifact Clue", ""), (In(game, it), Life(game), Life(game, P1), Made(game), Made(game, P1)));
    }

    [Fact]
    public void Kav_Landseekers_lander_lasts_until_the_end_of_your_next_turn()
    {
        var game = Start();
        var it = Play(game, "Kav Landseeker", "{3}{R}");
        Assert.Equal(("Colorless Artifact Lander", true), (Made(game), Has(game, it, "Menace")));
        Begin(game, Step.End);
        Turn(game, P1);
        Begin(game, Step.End, P1);
        Turn(game, P0);
        Assert.Single(Tokens(game));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
        Assert.Equal(0, game.State.Battlefield.Count(x => x.Card.Types.Contains("Land")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ultimate_Green_Goblin_trades_a_card_for_a_treasure_and_comes_back_by_mayhem(bool discarded)
    {
        var game = Start(new Do("Ultimate Green Goblin"));
        var it = Cast(game, "Ultimate Green Goblin");
        Assert.Equal("5/4", PT(game, it));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("", Made(game));
        var second = Put(game, "Ultimate Green Goblin", zone: discarded ? Zone.Hand : Zone.Graveyard);
        Begin(game, Step.Upkeep);
        Assert.Equal(("Colorless Artifact Treasure", Zone.Graveyard), (Made(game), In(game, second)));
        Begin(game, Step.Main1);
        Dies(game, it);
        Dies(game, Token(game, "Treasure"));
        Pool(game, "{2}{R}");
        Assert.Equal(discarded, Way(game, second, "with mayhem") is not null);
        if (!discarded)
            return;
        As(game, second, "with mayhem", "{2}{B}");
        Assert.Equal(Zone.Battlefield, In(game, second));
    }

    [Fact]
    public void Rev_Tithe_Extractor_steals_the_top_card_and_you_may_cast_it_while_it_lies_there()
    {
        var game = Start(new Do("Partner"));
        Top(game, "Opt", P1);
        var shock = Top(game, "Shock", P1);
        var it = Play(game, "Rev, Tithe Extractor", "{3}{B}");
        var partner = Mine(game, "Partner");
        Combat(game, Step.BeginCombat, [it, partner]);
        Combat(game, Step.DeclareAttackers, [it, partner]);
        Assert.Equal((true, false), (Has(game, partner, "Deathtouch"), Has(game, it, "Deathtouch")));
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
            Combat(game, step, [it, partner]);
        game.Emit(new CombatEnded());
        Assert.Equal(("Colorless Artifact Treasure", Zone.Exile, true, 41), (Made(game), In(game, shock), game.State.Object(shock).FaceDown, Library(game, P1)));
        Assert.True(game.State.Object(shock).IsKnownTo(P0) && !game.State.Object(shock).IsKnownTo(P1));
        Dies(game, it);
        Turn(game, P1);
        Assert.False(Has(game, partner, "Deathtouch"));
        Assert.False(CanCast(game, shock, P1));
        Dies(game, Token(game, "Treasure"));
        Assert.False(Castable(game, shock, "{B}"));
        Assert.True(Castable(game, shock, "{R}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == shock), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, P1), (In(game, shock), game.State.Object(shock).Owner));
    }

    [Fact]
    public void Hazels_Brewmaster_brews_the_abilities_of_exiled_creatures_into_food()
    {
        var game = Start(new Do("Prodigal Sorcerer|Relic|P1"));
        var (tim, relic) = (Put(game, "Prodigal Sorcerer", P1, Zone.Graveyard), Buried(game, Relic));
        var it = Play(game, "Hazel's Brewmaster", "{3}{B}");
        Assert.Equal((Zone.Exile, Zone.Graveyard, "Colorless Artifact Food", true), (In(game, tim), In(game, relic), Made(game), Has(game, it, "Menace")));
        var food = Token(game, "Food");
        Pay(game, food, "{T}", "1 damage");
        Assert.Equal(19, Life(game, P1));
        Fight(game, [it]);
        Assert.Equal((Zone.Exile, 2, 16), (In(game, relic), Kind(game, "Food"), Life(game, P1)));
        var fresh = Tokens(game).Last().Id;
        Assert.True(Offered(game, fresh, "", "1 damage"));
        Dies(game, it);
        Assert.False(Offered(game, fresh, "", "1 damage"));
        Assert.True(Offered(game, fresh, "{2}"));
    }

    [Fact]
    public void Restless_Cottage_wakes_and_eats_a_graveyard()
    {
        var game = Start(new Do("Dead"));
        var dead = Buried(game, Creature("Dead"), P1);
        var it = PlayLand(game, "Restless Cottage");
        Assert.True(Tapped(game, it));
        Pay(game, it, "{2}{B}{G}");
        Assert.Equal("4/4 Black Green Creature Land Horror", Looks(game, it));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("BG", TapsFor(game, it));
        Fight(game, [it]);
        Assert.Equal((16, "Colorless Artifact Food", Zone.Exile), (Life(game, P1), Made(game), In(game, dead)));
        Turn(game, P1);
        Assert.Equal("Colorless Land", Looks(game, it));
    }

    [Fact]
    public void Food_Coma_holds_a_creature_and_leaves_food()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Food Coma", "{3}{W}");
        Assert.Equal(("Battlefield,Exile", "Colorless Artifact Food", ""), (Zones(game, mine, foe), Made(game), Made(game, P1)));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), Controller(game, foe)));
        Pay(game, Token(game, "Food"), "{2}{T}");
        Assert.Equal((23, 0), (Life(game), Tokens(game).Count));
    }

    [Fact]
    public void Dauntless_Scrapbot_exiles_their_graveyard_and_makes_a_lander()
    {
        var game = Start();
        var (mine, one, two) = (Buried(game, Bear), Buried(game, Bear, P1), Buried(game, Relic, P1));
        Play(game, "Dauntless Scrapbot", "{3}");
        Assert.Equal(("Graveyard,Exile,Exile", "Colorless Artifact Lander"), (Zones(game, mine, one, two), Made(game)));
        Pay(game, Token(game, "Lander"), "{2}{T}");
        var land = Assert.Single(game.State.Battlefield, x => x.Card.Types.Contains("Land"));
        Assert.Equal(("Forest", true, 39), (land.Card.Name, land.Tapped, Library(game)));
    }

    [Fact]
    public void Kamber_fetches_Laurine_and_drinks_when_their_creatures_die()
    {
        var game = Start(new Do("P0"));
        Top(game, "Opt");
        Top(game, "Laurine, the Diversion");
        Top(game, "Shock");
        var it = Play(game, "Kamber, the Plunderer", "{3}{B}");
        Assert.Equal(["Laurine, the Diversion"], HandNames(game));
        Assert.True(Has(game, it, "Lifelink"));
        Dies(game, Mine(game));
        Assert.Equal((20, ""), (Life(game), Made(game)));
        Dies(game, Foe(game));
        Assert.Equal((21, "Colorless Artifact Blood", ""), (Life(game), Made(game), Made(game, P1)));
    }

    [Fact]
    public void Greedy_Freebooter_dies_for_a_scry_and_a_treasure()
    {
        var game = Start();
        var it = Play(game, "Greedy Freebooter", "{B}");
        Cast(game, "Shock", P1);
        Assert.Equal((Zone.Graveyard, 1, "Colorless Artifact Treasure"), (In(game, it), Scried(game), Made(game)));
        Assert.True(Castable(game, Held(game, Creature("Blue One", cost: "{U}")), ""));
    }

    [Fact]
    public void Orochi_Soul_Reaver_sneaks_in_and_manifests_from_their_library()
    {
        var game = Start();
        var top = Top(game, "Serra Angel", P1);
        var (bear, blocked, wall) = (Mine(game), Mine(game, "Blocked"), Foe(game, "Wall", 0, 4));
        var it = Put(game, "Orochi Soul-Reaver", zone: Zone.Hand);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
        {
            Assert.False(Offered(game, it, "{3}{B}"));
            Combat(game, step, [bear, blocked], (wall, blocked));
        }
        Pay(game, it, "{3}{B}");
        Assert.Equal(("Hand,Battlefield", true), (Zones(game, bear, blocked), Attacking(game, it)));
        Combat(game, Step.CombatDamage, [bear, blocked], (wall, blocked));
        Assert.Equal((15, "Colorless Artifact Treasure"), (Life(game, P1), Made(game)));
        Assert.Equal((Zone.Battlefield, P0, P1, true, "2/2"), (In(game, top), Controller(game, top), game.State.Object(top).Owner, game.State.Object(top).FaceDown, PT(game, top)));
        FaceUp(game, top, "{3}{W}{W}");
        Assert.Equal("4/4", PT(game, top));
    }

    [Fact]
    public void Orochi_Soul_Reaver_can_be_cast_and_hits_of_others_count()
    {
        var game = Start();
        Play(game, "Orochi Soul-Reaver", "{5}{B}");
        Fight(game, [Mine(game), Mine(game)]);
        Assert.Equal((1, 1, 39), (Tokens(game).Count, game.State.Battlefield.Count(x => x.FaceDown), Library(game, P1)));
    }

    [Theory]
    [InlineData(true, 21, 19)]
    [InlineData(false, 20, 20)]
    public void Life_Insurance_extorts_and_pays_out_a_treasure_for_each_death(bool pays, int life, int theirs)
    {
        var game = Start(new Do(yes: pays));
        Play(game, "Life Insurance", "{3}{W}{B}");
        Cast(game, Trick);
        Assert.Equal((life, theirs), (Life(game), Life(game, P1)));
        Dies(game, Foe(game));
        Assert.Equal((life - 1, "Colorless Artifact Treasure"), (Life(game), Made(game)));
        Dies(game, Put(game, Bear with { IsToken = true }, P1));
        Dies(game, Token(game, "Treasure"));
        Assert.Equal((life - 1, ""), (Life(game), Made(game)));
        Dies(game, Mine(game));
        Assert.Equal((life - 2, theirs, 1), (Life(game), Life(game, P1), Tokens(game).Count));
    }

    [Fact]
    public void Lotho_profits_from_each_players_second_spell()
    {
        var game = Start();
        Play(game, "Lotho, Corrupt Shirriff", "{W}{B}");
        Cast(game, Trick, P1);
        Assert.Equal(("", 20), (Made(game), Life(game)));
        Cast(game, Trick);
        Assert.Equal(("Colorless Artifact Treasure", 19), (Made(game), Life(game)));
        Cast(game, Trick);
        Assert.Equal(1, Kind(game, "Treasure"));
        Cast(game, Trick, P1);
        Assert.Equal((2, "", 18, 20), (Kind(game, "Treasure"), Made(game, P1), Life(game), Life(game, P1)));
    }

    [Fact]
    public void Exsanguinator_Cavalry_rewards_each_knight_that_hits_a_player()
    {
        var game = Start();
        var it = Play(game, "Exsanguinator Cavalry", "{2}{B}");
        var (knight, bear, foe) = (Mine(game, type: "Knight"), Mine(game), Foe(game, type: "Knight"));
        Assert.True(Has(game, it, "Menace") && Has(game, it, "Lifelink"));
        Fight(game, [it, knight, bear]);
        Assert.Equal((1, 1, 0, 2, 14, 22), (Counters(game, it), Counters(game, knight), Counters(game, bear), Kind(game, "Blood"), Life(game, P1), Life(game)));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal((0, 2, ""), (Counters(game, foe), Tokens(game).Count, Made(game, P1)));
    }

    [Fact]
    public void Killmonger_grows_with_their_artifacts_and_takes_one()
    {
        var game = Start(second: new Do("Junk"));
        var it = Play(game, "Killmonger, Ruthless Usurper", "{2}{R}");
        Put(game, Relic, P0);
        var (relic, junk, foe) = (Put(game, Relic, P1), Put(game, Thing("Junk", "{1}", "Artifact"), P1), Foe(game));
        Assert.True(Has(game, it, "Trample"));
        Fight(game, [it]);
        Assert.Equal((15, "Battlefield,Graveyard,Battlefield", "Colorless Artifact Treasure", "5/3"), (Life(game, P1), Zones(game, relic, junk, foe), Made(game), PT(game, it)));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, it));
        Dies(game, relic);
        Turn(game, P0);
        Fight(game, [it]);
        Assert.Equal((12, 2), (Life(game, P1), Kind(game, "Treasure")));
    }

    [Theory]
    [InlineData(0, "3/3")]
    [InlineData(2, "5/5")]
    public void Eastfarthing_Farmer_feeds_a_creature_with_every_food(int foods, string size)
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        for (var i = 0; i < foods; i++)
            Put(game, Thing("Pie", "{1}", "Artifact") with { Subtypes = ["Food"] }, P0);
        Put(game, Thing("Pie", "{1}", "Artifact") with { Subtypes = ["Food"] }, P1);
        Play(game, "Eastfarthing Farmer", "{2}{W}");
        Assert.Equal(("Colorless Artifact Food", size, "2/2"), (Made(game), PT(game, mine), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Madame_Vastra_fetches_Jenny_must_be_blocked_and_eats_what_she_hurt()
    {
        var game = Start(new Do("P0"));
        Top(game, "Jenny Flint");
        var it = Play(game, "Madame Vastra", "{2}{G}{U}");
        Assert.Equal(["Jenny Flint"], HandNames(game));
        var (foe, big, unhurt) = (Foe(game), Foe(game, "Big", 1, 9), Foe(game, "Unhurt", 0, 1));
        game.Emit(new Tapped(big));
        game.Emit(new Tapped(unhurt));
        Fight(game, [it]);
        Assert.Equal((20, Zone.Graveyard, "Colorless Artifact Clue; Colorless Artifact Food"), (Life(game, P1), In(game, foe), Made(game)));
        Dies(game, unhurt);
        Assert.Equal(2, Tokens(game).Count);
        Hit(game, it, big, 1);
        Dies(game, big);
        Assert.Equal(4, Tokens(game).Count);
        Hit(game, it, Foe(game, "Next", 1, 9), 1);
        Turn(game, P1);
        Dies(game, game.State.Battlefield.Single(x => x.Card.Name == "Next").Id);
        Assert.Equal(4, Tokens(game).Count);
    }

    [Fact]
    public void Static_Net_holds_a_permanent_and_leaves_a_powerstone()
    {
        var game = Start(new Do("Plains|Relic"));
        var (land, relic) = (Put(game, "Plains", P1), Put(game, Relic, P1));
        var it = Play(game, "Static Net", "{3}{W}");
        Assert.Equal(("Battlefield,Exile", 22, "Colorless Artifact Powerstone"), (Zones(game, land, relic), Life(game), Made(game)));
        var stone = Token(game, "Powerstone");
        Assert.True(Tapped(game, stone));
        Assert.Equal("C", TapsFor(game, stone));
        Assert.Equal((true, false), (Castable(game, Held(game, Relic), ""), Castable(game, Held(game, Idol), "")));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P1), (In(game, relic), Controller(game, relic)));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(0, 0)]
    public void Lilianas_Reaver_takes_a_card_and_raises_a_zombie(int held, int left)
    {
        var game = Start();
        var it = Play(game, "Liliana's Reaver", "{2}{B}{B}");
        Held(game, Bear);
        for (var i = 0; i < held; i++)
            Held(game, Bear, P1);
        Assert.True(Has(game, it, "Deathtouch"));
        Fight(game, [it]);
        Assert.Equal((left, 1, "2/2 Black Creature Zombie", ""), (Hand(game, P1), Hand(game), Made(game), Made(game, P1)));
        Assert.True(Tapped(game, Tokens(game)[0].Id));
    }

    [Fact]
    public void Baloth_Prime_wakes_a_step_for_each_land_sacrificed()
    {
        var game = Start();
        var it = Play(game, "Baloth Prime", "{3}{G}");
        Assert.Equal((true, 6, "10/10"), (Tapped(game, it), Counters(game, it, "stun"), PT(game, it)));
        for (var i = 0; i < 2; i++)
            game.Emit(new Tapped(Put(game, "Forest")));
        Pay(game, it, "{4}");
        Assert.Equal((true, 5, 22, "4/4 Green Creature Beast", true), (Tapped(game, it), Counters(game, it, "stun"), Life(game), Made(game), Tapped(game, Tokens(game)[0].Id)));
        Count(game, it, "stun", -5);
        Pay(game, it, "{4}");
        Assert.Equal((false, 24, 2, 0), (Tapped(game, it), Life(game), Tokens(game).Count, game.State.Battlefield.Count(x => x.Card.Name == "Forest")));
        Dies(game, Put(game, "Forest"));
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Gimbal_builds_a_gremlin_as_large_as_its_artifact_tokens_are_many()
    {
        var game = Start();
        Play(game, "Gimbal, Gremlin Prodigy", "{2}{G}{U}{R}");
        foreach (var name in new[] { "Clue", "Clue", "Food" })
            Put(game, Thing(name, "", "Artifact") with { IsToken = true }, P0);
        Put(game, Thing("Blood", "", "Artifact") with { IsToken = true }, P1);
        Put(game, Bear with { IsToken = true }, P0);
        var (golem, bear) = (Put(game, "Darksteel Myr"), Mine(game));
        Assert.Equal((true, false), (Has(game, golem, "Trample"), Has(game, bear, "Trample")));
        Begin(game, Step.End, P1);
        Assert.Equal(0, Kind(game, "Gremlin"));
        Begin(game, Step.End);
        var it = Token(game, "Gremlin");
        Assert.Equal(("3/3 Red Artifact Creature Gremlin", 3, true), (Looks(game, it), Counters(game, it), Has(game, it, "Trample")));
        Begin(game, Step.End);
        Assert.Equal(["3/3", "3/3"], Tokens(game).Where(x => x.Card.Subtypes.Contains("Gremlin")).Select(x => PT(game, x.Id)));
    }

    [Fact]
    public void Biotransference_makes_every_creature_an_artifact_and_a_necron_for_each_cast()
    {
        var game = Start();
        var (mine, foe, held, buried) = (Mine(game), Foe(game), Held(game, Bear), Buried(game, Bear));
        Play(game, "Biotransference", "{2}{B}{B}");
        Assert.Equal([true, false, true, true], new[] { mine, foe, held, buried }.Select(x => Now(game, x).Types.Contains("Artifact")));
        Cast(game, Trick);
        Assert.Equal((20, ""), (Life(game), Made(game)));
        Cast(game, Bear);
        Assert.Equal((19, "2/2 Black Artifact Creature Necron Warrior"), (Life(game), Made(game)));
        Cast(game, Relic);
        Assert.Equal((18, 2), (Life(game), Tokens(game).Count));
        Cast(game, Thing("Theirs", "{1}", "Artifact") with { Keywords = ["Flash"] }, P1);
        Assert.Equal((18, 2, 0), (Life(game), Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Parasitic_Implant_eats_its_host_in_your_upkeep()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Parasitic Implant", "{3}{B}");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Begin(game, Step.Upkeep);
        Assert.Equal(("Graveyard,Graveyard", "1/1 Colorless Artifact Creature Myr Phyrexian", ""), (Zones(game, foe, it), Made(game), Made(game, P1)));
        Assert.Contains(game.Log, x => x is Sacrificed sacrificed && sacrificed.Player == P1 && sacrificed.Object == foe);
    }

    [Fact]
    public void Omen_of_the_Sun_brings_two_soldiers_and_two_life_and_scries()
    {
        var game = Start();
        Turn(game, P1);
        var it = Play(game, "Omen of the Sun", "{2}{W}");
        Assert.Equal(("1/1 White Creature Human Soldier; 1/1 White Creature Human Soldier", 22), (Made(game), Life(game)));
        Pay(game, it, "{2}{W}");
        Assert.Equal((2, Zone.Graveyard, 2), (Scried(game), In(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Sporeweb_Weaver_breeds_a_saproling_each_time_it_is_hurt()
    {
        var game = Start();
        var it = Play(game, "Sporeweb Weaver", "{2}{G}");
        Assert.Equal((false, true, true), (CanCast(game, Put(game, "Unsummon", P1, Zone.Hand), P1), CanCast(game, Put(game, "Shock", P1, Zone.Hand), P1), Has(game, it, "Reach")));
        Hit(game, it, P1, 1);
        Assert.Equal("", Made(game));
        var foes = new[] { Foe(game, "One", 1, 1), Foe(game, "Two", 4, 4) };
        Fight(game, [it], (foes[0], it), (foes[1], it));
        Assert.Equal((Zone.Graveyard, 21, "1/1 Green Creature Saproling"), (In(game, it), Life(game), Made(game)));
    }

    [Fact]
    public void Carrot_Cake_brings_a_rabbit_and_another_when_eaten()
    {
        var game = Start();
        var it = Play(game, "Carrot Cake", "{1}{W}");
        Assert.Equal(("1/1 White Creature Rabbit", 1), (Made(game), Scried(game)));
        Pay(game, it, "{2}{T}");
        Assert.Equal((2, 2, 23, Zone.Graveyard), (Kind(game, "Rabbit"), Scried(game), Life(game), In(game, it)));
        Dies(game, Enter(game, "Carrot Cake"));
        Assert.Equal((3, 3), (Kind(game, "Rabbit"), Scried(game)));
    }

    [Fact]
    public void Chalk_Outline_investigates_once_for_all_the_creature_cards_that_leave()
    {
        var game = Start(new Do("Dead"), new Do("P0"));
        Play(game, "Chalk Outline", "{3}{G}");
        var relic = Buried(game, Relic);
        game.MoveToZone(relic, Zone.Exile);
        game.MoveToZone(Buried(game, Bear, P1), Zone.Exile);
        Settle(game);
        Assert.Equal("", Made(game));
        Buried(game, Creature("Dead"));
        Buried(game, Creature("Dead"));
        Use(game, Put(game, "Tormod's Crypt", P1), by: P1);
        Assert.Equal((0, "2/2 White Blue Creature Detective; Colorless Artifact Clue"), (game.P0().Graveyard.Count, Made(game)));
        Buried(game, Creature("Dead"));
        Cast(game, "Raise Dead");
        Assert.Equal((2, 2), (Kind(game, "Detective"), Kind(game, "Clue")));
    }

    [Fact]
    public void Person_of_Interest_is_suspected_beside_a_detective()
    {
        var game = Start();
        var it = Play(game, "Person of Interest", "{3}{R}");
        Assert.Equal(("2/2 White Blue Creature Detective", true, false), (Made(game), Has(game, it, "Menace"), Has(game, Tokens(game)[0].Id, "Menace")));
        var foe = Foe(game);
        Turn(game, P1);
        Fight(game, [foe], (it, foe));
        Assert.Equal((18, Zone.Battlefield), (Life(game), In(game, it)));
        Turn(game, P0);
        Fight(game, [it], (foe, it));
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Rolling_Hamsphere_rolls_with_a_hamster_more_each_time()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Rolling Hamsphere", "{7}");
        Assert.False(Offered(game, it, "", "crew"));
        Mine(game, "Driver", 3, 3);
        Mine(game, "Hammy", 1, 1, "Hamster");
        Foe(game, "Theirs", 1, 1, "Hamster");
        Assert.Equal("5/5", PT(game, it));
        Pay(game, it, "", "crew");
        Fight(game, [it]);
        Assert.Equal(("1/1 Red Creature Hamster; 1/1 Red Creature Hamster; 1/1 Red Creature Hamster", "8/8", 8), (Made(game), PT(game, it), Life(game, P1)));
    }

    [Fact]
    public void Eyeblight_Cullers_die_for_three_elves_and_mill_three()
    {
        var game = Start();
        var it = Play(game, "Eyeblight Cullers", "{4}{B}");
        Cast(game, "Murder", P1);
        Assert.Equal(("1/1 Green Creature Elf Warrior; 1/1 Green Creature Elf Warrior; 1/1 Green Creature Elf Warrior", 37, 40, 4), (Made(game), Library(game), Library(game, P1), game.P0().Graveyard.Count));
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Sword_of_Body_and_Mind_brings_a_wolf_and_mills_ten()
    {
        var game = Start(new Do("Mine"));
        var (bear, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Sword of Body and Mind", "{3}");
        OnlyAsASorcery(game, it, "{2}");
        Pay(game, it, "{2}");
        Assert.Equal(("4/4", true, true, false), (PT(game, bear), Has(game, bear, "ProtectionFromGreen"), Has(game, bear, "ProtectionFromBlue"), Has(game, bear, "ProtectionFromRed")));
        Fight(game, [bear], (foe, bear));
        Assert.Equal(("2/2 Green Creature Wolf", "", 30, 40, 16), (Made(game), Made(game, P1), Library(game, P1), Library(game), Life(game, P1)));
    }

    [Fact]
    public void Howlsquad_Heavy_sends_a_goblin_each_combat_and_makes_mana_at_max_speed()
    {
        var game = Start();
        var it = Play(game, "Howlsquad Heavy", "{2}{R}");
        Assert.Equal((1, false), (game.P0().Speed, Has(game, it, "Haste")));
        var bear = Mine(game);
        Fight(game, []);
        Assert.Equal(("1/1 Red Creature Goblin", 19, true, false), (Made(game), Life(game, P1), Has(game, Tokens(game)[0].Id, "Haste"), Has(game, bear, "Haste")));
        Begin(game, Step.Main2);
        Foe(game, type: "Goblin");
        game.Emit(new SpeedChanged(P0, 3, game.State.Turn));
        Assert.Equal(-1, Makes(game, it, Color.Red));
        game.Emit(new SpeedChanged(P0, 4, game.State.Turn));
        Assert.Equal((2, true), (Makes(game, it, Color.Red), Tapped(game, it)));
    }

    [Fact]
    public void Scampering_Scorcher_and_all_elementals_have_haste_for_the_turn()
    {
        var game = Start();
        var (old, bear, foe) = (Mine(game, "Old", type: "Elemental"), Mine(game), Foe(game, type: "Elemental"));
        var it = Cast(game, "Scampering Scorcher");
        Assert.Equal("1/1 Red Creature Elemental; 1/1 Red Creature Elemental", Made(game));
        Assert.Equal([true, true, true, true, false, false], new[] { it, old, Tokens(game)[0].Id, Tokens(game)[1].Id, bear, foe }.Select(x => Has(game, x, "Haste")));
        Fight(game, [it, Tokens(game)[0].Id]);
        Assert.Equal((18, false), (Life(game, P1), Has(game, Mine(game, "Late", type: "Elemental"), "Haste")));
        Turn(game, P1);
        Assert.False(Has(game, old, "Haste"));
    }

    [Fact]
    public void Biomathematician_grows_every_fractal_of_yours()
    {
        var game = Start();
        var (old, foe, bear) = (Mine(game, "Old", 1, 1, "Fractal"), Foe(game, "Theirs", 1, 1, "Fractal"), Mine(game));
        var it = Play(game, "Biomathematician", "{1}{G}{U}");
        Assert.Equal(("1/1 Blue Green Creature Fractal", "2/2", "1/1", "2/2", "2/2"), (Made(game), PT(game, old), PT(game, foe), PT(game, bear), PT(game, it)));
    }

    [Fact]
    public void Insidious_Roots_grows_a_plant_and_its_tokens_give_mana()
    {
        var game = Start(second: new Do("P0"));
        Play(game, "Insidious Roots", "{B}{G}");
        var bear = Mine(game);
        game.MoveToZone(Buried(game, Relic), Zone.Exile);
        Settle(game);
        Assert.Equal("", Made(game));
        Buried(game, Bear);
        Buried(game, Bear);
        Use(game, Put(game, "Tormod's Crypt", P1), by: P1);
        Assert.Equal("1/2 Green Creature Plant", Made(game));
        Buried(game, Bear);
        Cast(game, "Raise Dead");
        Assert.Equal("1/2 Green Creature Plant; 2/3 Green Creature Plant", Made(game));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("BGRUW", ""), (TapsFor(game, Tokens(game)[0].Id), TapsFor(game, bear)));
        Assert.Equal("", TapsFor(game, Put(game, Bear with { IsToken = true }, P1)));
    }

    [Theory]
    [InlineData("Blaze", 2, "2/2 Green Creature Hydra")]
    [InlineData("Blaze", 0, "")]
    [InlineData("Walking Ballista", 2, "2/2 Green Creature Hydra")]
    [InlineData("Shock", 2, "")]
    public void Zaxara_grows_a_hydra_from_the_x_of_a_spell(string spell, int x, string hydra)
    {
        var game = Start(new Do("P1", number: x));
        var it = Play(game, "Zaxara, the Exemplary", "{1}{B}{G}{U}");
        Assert.True(Has(game, it, "Deathtouch"));
        Cast(game, spell);
        Assert.Equal(hydra, Made(game));
        if (hydra != "")
            Assert.Equal(2, Counters(game, Tokens(game)[0].Id));
        Assert.Equal(2, Makes(game, it, Color.White));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Archdemon_of_Unx_wants_a_creature_that_is_no_zombie(bool other)
    {
        var game = Start(new Do("Undead|Mine"));
        var it = Play(game, "Archdemon of Unx", "{5}{B}{B}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Trample"));
        var (undead, foe) = (Mine(game, "Undead", type: "Zombie"), Foe(game));
        var mine = other ? Mine(game) : it;
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("", Made(game));
        Begin(game, Step.Upkeep);
        Assert.Equal(("Graveyard,Battlefield,Battlefield", "2/2 Black Creature Zombie", other), (Zones(game, mine, undead, foe), Made(game), In(game, it) == Zone.Battlefield));
    }

    [Fact]
    public void Kathari_Bomber_drops_two_goblins_and_once_more_by_unearth()
    {
        var game = Start();
        var it = Play(game, "Kathari Bomber", "{1}{B}{R}");
        Assert.True(Has(game, it, "Flying"));
        Fight(game, [it]);
        Assert.Equal((18, Zone.Graveyard, "1/1 Red Creature Goblin; 1/1 Red Creature Goblin"), (Life(game, P1), In(game, it), Made(game)));
        Begin(game, Step.Main2);
        Pay(game, it, "{3}{B}{R}");
        Assert.True(Has(game, it, "Haste"));
        Fight(game, [it]);
        Assert.Equal((16, Zone.Exile, 4), (Life(game, P1), In(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Legion_Warboss_drives_a_goblin_into_battle_and_mentors_it()
    {
        var game = Start();
        var it = Play(game, "Legion Warboss", "{2}{R}");
        Fight(game, [it]);
        Assert.Equal((16, "2/2 Red Creature Goblin", 1), (Life(game, P1), Made(game), Counters(game, Tokens(game)[0].Id)));
        Assert.True(Has(game, Tokens(game)[0].Id, "Haste"));
        Turn(game, P1);
        Assert.False(Has(game, Tokens(game)[0].Id, "Haste"));
    }

    [Fact]
    public void Ancient_Gold_Dragon_hatches_as_many_dragons_as_it_rolls()
    {
        var game = Start();
        var it = Play(game, "Ancient Gold Dragon", "{5}{W}{W}");
        Assert.True(Has(game, it, "Flying"));
        Fight(game, [it]);
        var rolled = Assert.Single(game.LastDice);
        Assert.Equal(string.Join("; ", Enumerable.Repeat("1/1 Blue Creature Dragon Faerie", rolled)), Made(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
    }

    [Fact]
    public void Falcon_and_Redwing_bring_a_bird_for_each_damage()
    {
        var game = Start();
        var it = Play(game, "Falcon and Redwing", "{2}{W}");
        Assert.True(Has(game, it, "Flying"));
        Fight(game, [it]);
        Assert.Equal(("1/1 White Creature Bird", "2/3"), (Made(game), PT(game, it)));
        Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Equal((3, "3/4", 17), (Tokens(game).Count, PT(game, it), Life(game, P1)));
    }

    [Fact]
    public void RMS_Titanic_goes_down_in_treasure()
    {
        var game = Start();
        var it = Play(game, "RMS Titanic", "{3}{R}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Trample"));
        Mine(game, "Captain", 3, 3);
        Pay(game, it, "", "crew");
        Fight(game, [it]);
        Assert.Equal((13, Zone.Graveyard, 7, 7), (Life(game, P1), In(game, it), Kind(game, "Treasure"), Tokens(game).Count));
    }

    [Fact]
    public void Pyrewood_Gearhulk_rouses_the_others_past_any_fog()
    {
        var game = Start();
        var (bear, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Pyrewood Gearhulk", "{2}{R}{R}{G}{G}");
        Assert.Equal(("7/7", "4/4", "2/2"), (PT(game, it), PT(game, bear), PT(game, foe)));
        Assert.True(Has(game, bear, "Vigilance") && Has(game, bear, "Menace") && Has(game, it, "Vigilance") && Has(game, it, "Menace"));
        Cast(game, "Fog", P1);
        Fight(game, [bear], (foe, bear));
        Assert.Equal(16, Life(game, P1));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, bear), Has(game, bear, "Menace")));
        Turn(game, P0);
        Cast(game, "Fog", P1);
        Fight(game, [bear]);
        Assert.Equal(16, Life(game, P1));
    }

    [Theory]
    [InlineData(4, 1, "9/9", 5)]
    [InlineData(20, 0, "9/9", 11)]
    public void Ravenous_Tyrannosaurus_devours_and_its_excess_damage_goes_to_the_controller(int toughness, int hurt, string size, int life)
    {
        var game = Start(new Do("Food|Foe"));
        Mine(game, "Food");
        var foe = Foe(game, toughness: toughness);
        var it = Play(game, "Ravenous Tyrannosaurus", "{4}{R}{G}");
        Assert.Equal((size, 3, 0), (PT(game, it), Counters(game, it), On(game, "Food")));
        Hit(game, it, foe, hurt);
        Fight(game, [it]);
        Assert.Equal((life, toughness == 20 ? 9 : 0, 20), (Life(game, P1), In(game, foe) == Zone.Battlefield ? Damage(game, foe) : 0, Life(game)));
    }

    [Theory]
    [InlineData(4, 17, Zone.Battlefield, 12)]
    [InlineData(-15, 15, Zone.Graveyard, 12)]
    public void Form_of_the_Dinosaur_makes_your_life_fifteen_and_fights(int gained, int toughness, Zone zone, int life)
    {
        var game = Start();
        game.Emit(new LifeChanged(P0, gained, "test"));
        var it = Play(game, "Form of the Dinosaur", "{4}{R}{R}");
        Assert.Equal((15, 20), (Life(game), Life(game, P1)));
        var (mine, foe) = (Mine(game), Foe(game, power: 3, toughness: toughness));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(0, Damage(game, foe));
        Begin(game, Step.Upkeep);
        Assert.Equal((zone, life, Zone.Battlefield, Zone.Battlefield), (In(game, foe), Life(game), In(game, mine), In(game, it)));
        Assert.Contains(game.Log, x => x is DamageDealt { Amount: 15 } dealt && dealt.Source == it && dealt.Target == TargetRef.Of(foe));
        Assert.Contains(game.Log, x => x is DamageDealt { Amount: 3 } dealt && dealt.Source == foe && dealt.Target == TargetRef.Of(P0));
    }

    [Fact]
    public void Bind_the_Monster_taps_it_for_its_power_in_damage()
    {
        var game = Start(new Do("Big"));
        var (foe, big) = (Foe(game), Foe(game, "Big", 5, 5));
        Play(game, "Bind the Monster", "{U}");
        Assert.Equal((true, false, 15, 20), (Tapped(game, big), Tapped(game, foe), Life(game), Life(game, P1)));
        Assert.Contains(game.Log, x => x is DamageDealt { Amount: 5 } dealt && dealt.Source == big);
        Turn(game, P1);
        Assert.True(Tapped(game, big));
    }

    [Theory]
    [InlineData(0, "P0", "2/2", 18)]
    [InlineData(2, "P1", "4/4", 16)]
    public void Eomer_grows_with_his_humans_and_crowns_a_monarch(int humans, string monarch, string size, int life)
    {
        var game = Start(new InTurn(monarch, "P1"));
        for (var i = 0; i < humans; i++)
            Mine(game, type: "Human");
        Mine(game);
        Foe(game, type: "Human");
        var it = Play(game, "Éomer, King of Rohan", "{3}{R}{W}");
        Assert.Equal((size, monarch == "P0" ? P0 : P1, life, 20), (PT(game, it), game.State.Monarch, Life(game, P1), Life(game)));
        Assert.True(Has(game, it, "DoubleStrike"));
        game.Emit(new Untapped(it));
    }

    [Fact]
    public void Captain_Ripley_Vance_fires_at_the_third_spell()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Captain Ripley Vance", "{2}{R}");
        var foe = Foe(game, toughness: 9);
        Cast(game, Trick);
        Assert.Equal((0, "3/2"), (Damage(game, foe), PT(game, it)));
        Cast(game, Trick);
        Assert.Equal((4, "4/3"), (Damage(game, foe), PT(game, it)));
        Cast(game, Trick);
        Assert.Equal((4, "4/3"), (Damage(game, foe), PT(game, it)));
    }

    [Fact]
    public void Caldera_Pyremaw_burns_the_opponent_harder_with_each_spell()
    {
        var game = Start();
        var it = Play(game, "Caldera Pyremaw", "{3}{R}{R}");
        Assert.True(Has(game, it, "Flying"));
        Cast(game, Relic);
        Assert.Equal(20, Life(game, P1));
        Cast(game, Trick);
        Assert.Equal((16, "4/4"), (Life(game, P1), PT(game, it)));
        Cast(game, Thing("Rite", "{1}", "Sorcery"));
        Assert.Equal((11, "5/5", 20), (Life(game, P1), PT(game, it), Life(game)));
    }

    [Fact]
    public void Aria_of_Flame_gives_ten_life_and_burns_a_verse_more_each_time()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Aria of Flame", "{2}{R}");
        Assert.Equal((30, 20), (Life(game, P1), Life(game)));
        Cast(game, Relic);
        Cast(game, Trick);
        Assert.Equal((29, 1), (Life(game, P1), Counters(game, it, "verse")));
        Cast(game, Trick);
        Assert.Equal((27, 2), (Life(game, P1), Counters(game, it, "verse")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Snapdax_strikes_when_it_mutates(bool mutates)
    {
        var game = Start(new InTurn("Mine", "Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game, toughness: 9));
        if (mutates)
            As(game, Put(game, "Snapdax, Apex of the Hunt", zone: Zone.Hand), "with mutate", "{2}{R}{W}{W}");
        else
            Play(game, "Snapdax, Apex of the Hunt", "{1}{R}{W}{B}");
        Assert.Equal(mutates ? (4, 24, "3/5", true) : (0, 20, "2/2", false), (Damage(game, foe), Life(game), PT(game, mine), Has(game, mine, "DoubleStrike")));
    }

    [Fact]
    public void Thundermaw_Hellkite_grounds_their_fliers()
    {
        var game = Start();
        var (small, large, foe, mine) = (Put(game, Flier("Small", 1, 1), P1), Put(game, Flier("Large"), P1), Foe(game), Put(game, Flier("Mine"), P0));
        var it = Play(game, "Thundermaw Hellkite", "{3}{R}{R}");
        Assert.Equal((Zone.Graveyard, 1, true, false, 0, 0, false), (In(game, small), Damage(game, large), Tapped(game, large), Tapped(game, foe), Damage(game, foe), Damage(game, mine), Tapped(game, mine)));
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Haste"));
    }

    [Fact]
    public void Extinguisher_Battleship_blasts_a_permanent_and_every_creature()
    {
        var game = Start(new Do("Foe|Plains|Pilot"));
        var (pilot, foe, small, land) = (Mine(game, "Pilot", 5, 5), Foe(game, toughness: 5), Foe(game, "Small", 4, 4), Put(game, "Plains", P1));
        var it = Play(game, "Extinguisher Battleship", "{8}");
        Assert.Equal(("Battlefield,Battlefield,Graveyard,Graveyard,Battlefield", 4, 4), (Zones(game, pilot, foe, small, land, it), Damage(game, pilot), Damage(game, foe)));
        Assert.False(Now(game, it).IsCreature || Has(game, it, "Flying"));
        Pay(game, it, "", "station");
        Assert.Equal((5, true, "10/10", true), (Counters(game, it, "charge"), Tapped(game, pilot), PT(game, it), Now(game, it).IsCreature));
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Trample"));
    }

    [Fact]
    public void Sword_of_Fire_and_Ice_shoots_and_draws()
    {
        var game = Start(new Do("Mine|Foe"));
        var (bear, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Sword of Fire and Ice", "{3}");
        Pay(game, it, "{2}");
        Assert.Equal(("4/4", true, true, false), (PT(game, bear), Has(game, bear, "ProtectionFromRed"), Has(game, bear, "ProtectionFromBlue"), Has(game, bear, "ProtectionFromGreen")));
        // (The sword is colorless, so that it may shoot even its bearer.)
        Fight(game, [bear]);
        Assert.Equal((16, 1, 2, Zone.Battlefield), (Life(game, P1), Hand(game), Damage(game, bear), In(game, foe)));
    }

    [Fact]
    public void Phlage_burns_and_goes_unless_it_escaped()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Phlage, Titan of Fire's Fury", "{1}{R}{W}");
        Assert.Equal((17, 23, Zone.Graveyard), (Life(game, P1), Life(game), In(game, it)));
        for (var i = 0; i < 4; i++)
            Buried(game, Bear);
        Pool(game, "{R}{R}{W}{W}");
        Assert.Null(Way(game, it, "with escape"));
        Buried(game, Bear);
        As(game, it, "with escape", "{R}{R}{W}{W}");
        Assert.Equal((14, 26, Zone.Battlefield, 0, 5), (Life(game, P1), Life(game), In(game, it), game.P0().Graveyard.Count, game.P0().Exile.Count));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [it]);
        Assert.Equal((5, 29), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Axelrod_Gunnarson_profits_from_the_death_of_what_he_hurt()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Axelrod Gunnarson", "{4}{B}{B}{R}{R}");
        Assert.True(Has(game, it, "Trample"));
        var (foe, other, mine) = (Foe(game, toughness: 9), Foe(game), Mine(game, toughness: 9));
        Dies(game, other);
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        Hit(game, it, foe, 1);
        Hit(game, it, mine, 1);
        Dies(game, foe);
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
        Turn(game, P1);
        Dies(game, mine);
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
        Turn(game, P0);
        Fight(game, [it], (Foe(game, "Chump", 9, 1), it));
        Assert.Equal((Zone.Graveyard, 22, 14), (In(game, it), Life(game), Life(game, P1)));
    }

    [Fact]
    public void Feast_of_Sanity_feeds_on_each_card_discarded()
    {
        var game = Start(new Do("P1"));
        Play(game, "Feast of Sanity", "{3}{B}");
        Cast(game, "Faithless Looting");
        Assert.Equal((18, 22, 0), (Life(game, P1), Life(game), Hand(game)));
        Dies(game, Held(game, Bear));
        Assert.Equal((18, 22), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Manticore_of_the_Gauntlet_weakens_one_of_yours_and_burns()
    {
        var game = Start(new Do("Foe|Mine|P1"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Manticore of the Gauntlet", "{4}{R}");
        Assert.Equal((1, 0, "1/1", "5/4", 17, 20), (Counters(game, mine, "-1/-1"), Counters(game, foe, "-1/-1"), PT(game, mine), PT(game, it), Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mogg_Bombers_blow_up_as_another_creature_enters(bool gone)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Mogg Bombers", "{3}{R}");
        Enter(game, "Darksteel Relic");
        Assert.Equal((Zone.Battlefield, 20), (In(game, it), Life(game, P1)));
        Foe(game);
        game.CheckStateAndTriggers();
        if (gone)
            game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal((gone ? Zone.Hand : Zone.Graveyard, 17, 20), (In(game, it), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Bomb_Squad_lights_a_fuse_that_burns_down_in_your_upkeeps()
    {
        var game = Start(new Do("Foe"));
        var (foe, idle) = (Foe(game, toughness: 9), Foe(game, "Idle"));
        var it = Play(game, "Bomb Squad", "{3}{R}");
        Pay(game, it, "{T}");
        Assert.Equal(1, Counters(game, foe, "fuse"));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(1, Counters(game, foe, "fuse"));
        Begin(game, Step.Upkeep);
        Begin(game, Step.Upkeep);
        Assert.Equal((3, 0, 20), (Counters(game, foe, "fuse"), Counters(game, idle, "fuse"), Life(game, P1)));
        Begin(game, Step.Upkeep);
        Assert.Equal(("Graveyard,Battlefield", 16, 20), (Zones(game, foe, idle), Life(game, P1), Life(game)));
        Assert.Contains(game.Log, x => x is DamageDealt { Amount: 4 } dealt && dealt.Source == foe);
    }

    [Fact]
    public void Bomb_Squads_counters_come_off_what_cant_be_destroyed()
    {
        var game = Start();
        Enter(game, "Bomb Squad");
        var it = Put(game, "Darksteel Myr", P1);
        Count(game, it, "fuse", 5);
        Assert.Equal((Zone.Battlefield, 0, 16), (In(game, it), Counters(game, it, "fuse"), Life(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Resolute_Survivors_profit_from_every_exertion(bool exerts)
    {
        var game = Start(new Do(yes: exerts));
        var it = Play(game, "Resolute Survivors", "{1}{R}{W}");
        var walker = Put(game, "Gust Walker");
        Fight(game, [it]);
        Assert.Equal(exerts ? (16, 21) : (17, 20), (Life(game, P1), Life(game)));
        game.Emit(new Tapped(walker));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((exerts, false), (Tapped(game, it), Tapped(game, walker)));
        Fight(game, [walker]);
        Assert.Equal(exerts ? (12, 22) : (15, 20), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Boomerang_drains_one_as_he_attacks()
    {
        var game = Start();
        var it = Play(game, "Boomerang, Blade Flinger", "{1}{B}");
        Combat(game, Step.BeginCombat, [it, Mine(game)]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal((19, 21), (Life(game, P1), Life(game)));
        Combat(game, Step.DeclareAttackers, [Mine(game, "Other")]);
        Assert.Equal((19, 21), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Vindictive_Vampire_drains_for_each_other_creature_of_yours_that_dies()
    {
        var game = Start();
        var it = Play(game, "Vindictive Vampire", "{3}{B}");
        Dies(game, Foe(game));
        Assert.Equal((20, 20), (Life(game, P1), Life(game)));
        Dies(game, Mine(game));
        Assert.Equal((19, 21), (Life(game, P1), Life(game)));
        var other = Mine(game);
        game.Emit(new DamageDealt(null, TargetRef.Of(it), 9, false));
        game.Emit(new DamageDealt(null, TargetRef.Of(other), 9, false));
        Settle(game);
        Assert.Equal(("Graveyard,Graveyard", 18, 22), (Zones(game, it, other), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Criminal_Enterprise_hires_a_villain_and_profits_from_its_death()
    {
        var game = Start();
        Play(game, "Criminal Enterprise", "{2}{B}");
        Assert.Equal("2/1 Black Creature Villain", Made(game));
        Assert.True(Has(game, Tokens(game)[0].Id, "Menace"));
        Dies(game, Mine(game));
        Dies(game, Foe(game, type: "Villain"));
        Assert.Equal((20, 20), (Life(game, P1), Life(game)));
        Dies(game, Tokens(game)[0].Id);
        Dies(game, Mine(game, type: "Villain"));
        Assert.Equal((18, 22), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Serrated_Scorpion_stings_as_it_dies()
    {
        var game = Start();
        var it = Play(game, "Serrated Scorpion", "{B}");
        Assert.Equal(20, Life(game, P1));
        Cast(game, "Shock", P1);
        Assert.Equal((Zone.Graveyard, 18, 22), (In(game, it), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Arbaaz_Mir_drains_for_himself_and_every_historic_nontoken_permanent()
    {
        var game = Start();
        Play(game, "Arbaaz Mir", "{R}{W}");
        Assert.Equal((19, 21), (Life(game, P1), Life(game)));
        Cast(game, Relic);
        Cast(game, Legend("Lord", "Human"));
        Put(game, Thing("Tale", "{1}", "Enchantment") with { Subtypes = ["Saga"] }, P0);
        Settle(game);
        Assert.Equal((16, 24), (Life(game, P1), Life(game)));
        Cast(game, Bear);
        Cast(game, Idol);
        Put(game, Relic with { IsToken = true }, P0);
        Put(game, Relic, P1);
        Settle(game);
        Assert.Equal((16, 24), (Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(2, 0, false)]
    [InlineData(3, 1, false)]
    [InlineData(5, 1, true)]
    public void Aurelia_the_Law_Above_draws_for_three_attackers_and_burns_for_five(int attackers, int cards, bool burns)
    {
        var game = Start();
        var it = Play(game, "Aurelia, the Law Above", "{3}{R}{W}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Vigilance") && Has(game, it, "Haste"));
        var mine = Enumerable.Range(0, attackers).Select(x => Mine(game, $"M{x}")).ToArray();
        Combat(game, Step.BeginCombat, mine);
        Combat(game, Step.DeclareAttackers, mine);
        Assert.Equal((cards, burns ? 17 : 20, burns ? 23 : 20), (Hand(game), Life(game, P1), Life(game)));
        Turn(game, P1);
        var theirs = Enumerable.Range(0, attackers).Select(x => Foe(game, $"F{x}")).ToArray();
        Combat(game, Step.BeginCombat, theirs);
        Combat(game, Step.DeclareAttackers, theirs);
        Assert.Equal((2 * cards, burns ? 14 : 20, burns ? 26 : 20), (Hand(game), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Glamorous_Outlaw_burns_scries_and_colors_a_land_until_it_is_cast()
    {
        var game = Start(new Do("Plains"));
        var land = Put(game, "Plains");
        game.Emit(new Tapped(land));
        var it = Put(game, "Glamorous Outlaw", zone: Zone.Hand);
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Exile, "BRUW", 20), (In(game, it), TapsFor(game, land), Life(game, P1)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("BRUW", TapsFor(game, land));
        game.Emit(new Tapped(land));
        Assert.True(Castable(game, it, "{3}{U}{B}{R}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, "W", 18, 2), (In(game, it), TapsFor(game, land), Life(game, P1), Scried(game)));
    }

    [Fact]
    public void Glamorous_Outlaw_costs_six()
    {
        var game = Start();
        Play(game, "Glamorous Outlaw", "{3}{U}{B}{R}");
        Assert.Equal((18, 20, 2), (Life(game, P1), Life(game), Scried(game)));
    }

    [Fact]
    public void Mischievous_Chimera_stings_at_your_first_spell_in_their_turn()
    {
        var game = Start();
        var it = Play(game, "Mischievous Chimera", "{U}{R}");
        Assert.True(Has(game, it, "Flying"));
        Cast(game, Trick);
        Assert.Equal((20, 0), (Life(game, P1), Scried(game)));
        Turn(game, P1);
        Cast(game, Trick, P1);
        Assert.Equal((20, 0), (Life(game, P1), Scried(game)));
        Cast(game, Trick);
        Assert.Equal((19, 1), (Life(game, P1), Scried(game)));
        Cast(game, Trick);
        Assert.Equal((19, 1), (Life(game, P1), Scried(game)));
    }

    [Fact]
    public void The_Howling_Abomination_howls_at_each_spell_aimed_at_it()
    {
        var game = Start(new Do("The Howling Abomination"));
        var it = Play(game, "The Howling Abomination", "{3}{R}{G}");
        Assert.True(Has(game, it, "Haste"));
        Cast(game, "Giant Growth");
        Assert.Equal(("10/10", 18, false), (PT(game, it), Life(game, P1), Has(game, it, "Trample")));
        Cast(game, Trick);
        Assert.Equal(("10/10", 18, true), (PT(game, it), Life(game, P1), Has(game, it, "Trample")));
        Cast(game, "Shock", P1);
        Assert.Equal(("12/12", 16, 20), (PT(game, it), Life(game, P1), Life(game)));
        Turn(game, P1);
        Assert.Equal(("5/5", false), (PT(game, it), Has(game, it, "Trample")));
        Use(game, Put(game, "Prodigal Pyromancer", P1), by: P1);
        Assert.Equal(("5/5", 16), (PT(game, it), Life(game, P1)));
    }

    [Fact]
    public void Crossbones_strikes_once_a_turn_as_villains_gather()
    {
        var game = Start();
        var it = Play(game, "Crossbones, Malicious Mercenary", "{3}{B}");
        Assert.Equal((20, true), (Life(game, P1), Has(game, it, "Deathtouch")));
        Cast(game, Bear);
        Foe(game, type: "Villain");
        Settle(game);
        Assert.Equal((20, "3/3"), (Life(game, P1), PT(game, it)));
        Cast(game, Creature("Crook", type: "Villain"));
        Cast(game, Creature("Thug", type: "Villain"));
        Assert.Equal((18, "4/4"), (Life(game, P1), PT(game, it)));
        Turn(game, P1);
        Mine(game, type: "Villain");
        Settle(game);
        Assert.Equal((16, "5/5", 20), (Life(game, P1), PT(game, it), Life(game)));
    }

    [Fact]
    public void Vivi_Ornitier_grows_with_noncreature_spells_and_makes_her_power_in_mana_once_a_turn()
    {
        var game = Start();
        var it = Cast(game, "Vivi Ornitier");
        Assert.Equal("0/3", PT(game, it));
        Cast(game, Bear);
        Assert.Equal((20, "0/3"), (Life(game, P1), PT(game, it)));
        Cast(game, Trick);
        Cast(game, Relic);
        Assert.Equal((18, "2/5"), (Life(game, P1), PT(game, it)));
        Assert.Equal(2, Makes(game, it));
        Assert.Equal((2, 0, false), (game.P0().Pool.Of(Color.Blue) + game.P0().Pool.Of(Color.Red), game.State.Stack.Count, Tapped(game, it)));
        Assert.Equal(-1, Makes(game, it));
        Turn(game, P1);
        Assert.Equal(-1, Makes(game, it));
        Turn(game, P0);
        Assert.Equal(2, Makes(game, it));
    }

    [Fact]
    public void Massacre_Girl_Most_Wanted_shoots_for_the_dead_and_grows_with_noncombat_damage()
    {
        var game = Start();
        var it = Play(game, "Massacre Girl, Most Wanted", "{4}{B}");
        Dies(game, Foe(game));
        Assert.Equal((20, "4/4"), (Life(game, P1), PT(game, it)));
        Dies(game, Mine(game));
        Assert.Equal((19, 21, "5/5"), (Life(game, P1), Life(game), PT(game, it)));
        Put(game, Thing("Walker", "{3}", "Planeswalker") with { Loyalty = 3 }, P0);
        Dies(game, game.State.Battlefield.First(x => x.Card.Name == "Walker").Id);
        Assert.Equal((18, 22, "6/6"), (Life(game, P1), Life(game), PT(game, it)));
        Fight(game, [it]);
        Hit(game, it, P0, 1, combat: false);
        Assert.Equal((12, "6/6"), (Life(game, P1), PT(game, it)));
    }

    [Fact]
    public void Gastal_Thrillseeker_starts_the_engines_and_is_swift_and_deadly_at_max_speed()
    {
        var game = Start();
        var it = Play(game, "Gastal Thrillseeker", "{B}{R}");
        Assert.Equal((19, 21, false, false), (Life(game, P1), Life(game), Has(game, it, "Haste"), Has(game, it, "Deathtouch")));
        Assert.InRange(game.P0().Speed, 1, 2);
        game.Emit(new SpeedChanged(P0, 4, game.State.Turn));
        Assert.True(Has(game, it, "Haste") && Has(game, it, "Deathtouch"));
    }

    [Fact]
    public void Iron_Fist_Pulverizer_strikes_and_scries_at_the_second_spell()
    {
        var game = Start();
        var it = Play(game, "Iron-Fist Pulverizer", "{4}{R}");
        Assert.True(Has(game, it, "Reach"));
        Assert.Equal((20, 0), (Life(game, P1), Scried(game)));
        Cast(game, Trick);
        Assert.Equal((18, 1), (Life(game, P1), Scried(game)));
        Cast(game, Trick);
        Assert.Equal((18, 1, 20), (Life(game, P1), Scried(game), Life(game)));
    }

    [Fact]
    public void Midnight_Reaper_draws_for_a_life_as_your_nontoken_creatures_die()
    {
        var game = Start();
        var it = Play(game, "Midnight Reaper", "{2}{B}");
        Dies(game, Foe(game));
        Dies(game, Put(game, Bear with { IsToken = true }, P0));
        Assert.Equal((20, 0), (Life(game), Hand(game)));
        Dies(game, Mine(game));
        Assert.Equal((19, 1), (Life(game), Hand(game)));
        Dies(game, it);
        Assert.Equal((18, 2, 20), (Life(game), Hand(game), Life(game, P1)));
    }

    [Fact]
    public void Blade_Juggler_comes_cheaper_after_blood_was_drawn()
    {
        var game = Start();
        Play(game, "Blade Juggler", "{4}{B}");
        Assert.Equal((19, 1), (Life(game), Hand(game)));
        var it = Put(game, "Blade Juggler", zone: Zone.Hand);
        Pool(game, "{2}{B}");
        Assert.Null(Way(game, it, "with spectacle"));
        Hit(game, Mine(game), P1, 1);
        As(game, it, "with spectacle", "{2}{B}");
        Assert.Equal((18, 2, Zone.Battlefield), (Life(game), Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData(2, Zone.Graveyard)]
    [InlineData(1, Zone.Hand)]
    [InlineData(0, Zone.Exile)]
    public void Phyrexian_War_Beast_takes_a_land_and_a_life_when_it_leaves(int lands, Zone to)
    {
        var game = Start();
        var it = Play(game, "Phyrexian War Beast", "{3}");
        for (var i = 0; i < lands; i++)
            Put(game, "Forest");
        Put(game, "Forest", P1);
        game.MoveToZone(it, to);
        Settle(game);
        Assert.Equal((19, Math.Max(0, lands - 1), 1), (Life(game), On(game, "Forest"), On(game, "Forest", P1)));
    }

    [Fact]
    public void Imminent_Doom_counts_up_with_spells_of_its_own_number()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Imminent Doom", "{2}{R}");
        Assert.Equal(1, Counters(game, it, "doom"));
        Cast(game, Bear);
        Assert.Equal((20, 1), (Life(game, P1), Counters(game, it, "doom")));
        Cast(game, Trick);
        Assert.Equal((19, 2), (Life(game, P1), Counters(game, it, "doom")));
        Cast(game, Trick);
        Assert.Equal((19, 2), (Life(game, P1), Counters(game, it, "doom")));
        Cast(game, Bear);
        Assert.Equal((17, 3), (Life(game, P1), Counters(game, it, "doom")));
    }

    [Fact]
    public void Imminent_Doom_deals_what_it_had_as_it_triggered()
    {
        var game = Start(new Do("P1"));
        var it = Enter(game, "Imminent Doom");
        Cast(game, Trick, settle: false);
        game.CheckStateAndTriggers();
        Cast(game, Trick);
        Assert.Equal((18, 3), (Life(game, P1), Counters(game, it, "doom")));
    }

    [Theory]
    [InlineData("S.H.I.E.L.D. Flying Car", "{2}{U}")]
    [InlineData("Guardian of Ghirapur", "{2}{W}")]
    public void What_blinks_one_of_yours_until_the_end_step(string card, string mana)
    {
        var game = Start(new Do($"Foe|{card}|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        Count(game, mine, "+1/+1", 1);
        var it = Play(game, card, mana);
        Assert.Equal(("Exile,Battlefield,Battlefield", true), (Zones(game, mine, foe, it), Has(game, it, "Flying")));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, "2/2", P0), (In(game, mine), PT(game, mine), Controller(game, mine)));
    }

    [Fact]
    public void SHIELD_Flying_Car_has_flash_and_is_crewed_by_one()
    {
        var game = Start(new Do(few: true));
        Turn(game, P1);
        var it = Play(game, "S.H.I.E.L.D. Flying Car", "{2}{U}");
        Turn(game, P0);
        Assert.False(Now(game, it).IsCreature);
        var driver = Mine(game, "Driver", 1, 1);
        Pay(game, it, "", "crew");
        Fight(game, [it]);
        Assert.Equal((true, 17), (Tapped(game, driver), Life(game, P1)));
    }

    [Fact]
    public void Guardian_of_Ghirapur_blinks_an_artifact_too()
    {
        var game = Start(new Do("Idol|Relic"));
        var (idol, relic) = (Put(game, Idol, P0), Put(game, Relic, P0));
        Cast(game, "Guardian of Ghirapur");
        Assert.Equal("Battlefield,Exile", Zones(game, idol, relic));
        Begin(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, relic));
    }

    [Fact]
    public void Galepowder_Mage_blows_a_blocker_away_for_the_turn()
    {
        var game = Start(new Do("Galepowder Mage|Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        var it = Play(game, "Galepowder Mage", "{3}{W}");
        Assert.True(Has(game, it, "Flying"));
        game.Emit(new ControlChanged(foe, P0));
        Fight(game, [it]);
        Assert.Equal((Zone.Exile, Zone.Battlefield, 17), (In(game, foe), In(game, it), Life(game, P1)));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), Controller(game, foe)));
    }

    [Fact]
    public void Wiccan_sends_a_permanent_away_for_the_turn_with_each_noncreature_spell()
    {
        var game = Start(new Do("Wiccan, Rising Magician|Plains|Sprout|Relic"));
        var it = Play(game, "Wiccan, Rising Magician", "{4}{U}");
        var (land, relic, token) = (Put(game, "Plains", P1), Put(game, Relic, P1), Put(game, Creature("Sprout") with { IsToken = true }, P1));
        Assert.True(Has(game, it, "Flying"));
        Cast(game, Bear);
        Assert.Equal(Zone.Battlefield, In(game, relic));
        Cast(game, Trick);
        Assert.Equal("Battlefield,Battlefield,Exile,Battlefield", Zones(game, it, land, relic, token));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, P1), (In(game, relic), Controller(game, relic)));
    }

    [Fact]
    public void Nahiris_Resolve_hides_what_you_like_until_your_next_upkeep()
    {
        var game = Start(new Do("Relic|Mine|Sprout|Idol|Foe"));
        Play(game, "Nahiri's Resolve", "{3}{R}{W}");
        var ids = new[] { Put(game, Relic, P0), Mine(game), Put(game, Creature("Sprout") with { IsToken = true }, P0), Put(game, Idol, P0), Foe(game), Mine(game, "Stays") };
        Assert.Equal(("3/2", true, "2/2", false), (PT(game, ids[1]), Has(game, ids[1], "Haste"), PT(game, ids[4]), Has(game, ids[4], "Haste")));
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Battlefield, In(game, ids[0]));
        Begin(game, Step.End);
        Assert.Equal("Exile,Exile,Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, ids));
        Turn(game, P1);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("Exile,Exile", Zones(game, ids[0], ids[1]));
        Turn(game, P0);
        Begin(game, Step.Upkeep);
        Assert.Equal("Battlefield,Battlefield", Zones(game, ids[0], ids[1]));
    }

    [Fact]
    public void Scrappy_Bruiser_hurls_an_attacker_and_it_goes_home_after_combat()
    {
        var game = Start(new Do("Home|Foe|Mine"));
        var it = Play(game, "Scrappy Bruiser", "{3}{R}");
        var (home, mine, foe) = (Mine(game, "Home"), Mine(game), Foe(game));
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [it, mine], (foe, mine));
        Assert.Equal(("4/2", true, "2/2", "3/4"), (PT(game, mine), Has(game, mine, "Trample"), PT(game, home), PT(game, it)));
        Combat(game, Step.CombatDamage, [it, mine], (foe, mine));
        Assert.Equal(15, Life(game, P1));
        game.Emit(new Regenerated(foe));
        Combat(game, Step.EndCombat, [it, mine]);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, mine), In(game, it)));
        Turn(game, P1);
        Turn(game, P0);
        var next = Mine(game, "Mine", 1, 1);
        game.Emit(new Tapped(home));
        Fight(game, [it, next]);
        Assert.Equal(("Hand,Battlefield,Battlefield", 9), (Zones(game, next, it, home), Life(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ilharg_brings_a_creature_along_and_goes_third_from_the_top(bool exiled)
    {
        var game = Start(new Do("Rider"));
        var it = Play(game, "Ilharg, the Raze-Boar", "{3}{R}{R}");
        Assert.True(Has(game, it, "Trample"));
        var rider = Held(game, Creature("Rider", 4, 4));
        Held(game, Relic);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, [it]);
        Assert.True(Attacking(game, rider));
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
            Combat(game, step, [it]);
        Assert.Equal((10, Zone.Battlefield), (Life(game, P1), In(game, rider)));
        Begin(game, Step.End);
        Assert.Equal(Zone.Hand, In(game, rider));
        game.MoveToZone(it, exiled ? Zone.Exile : Zone.Graveyard);
        Settle(game);
        Assert.Equal(2, game.P0().Library.IndexOf(it));
    }

    [Fact]
    public void Ilharg_may_come_alone_and_stay_dead()
    {
        var game = Start(new Do(yes: false));
        var (it, bear) = (Enter(game, "Ilharg, the Raze-Boar"), Held(game, Bear));
        Fight(game, [it]);
        Assert.Equal((Zone.Hand, 14), (In(game, bear), Life(game, P1)));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Salvation_Swan_teaches_a_creature_to_fly()
    {
        var game = Start(new Do("Foe|Gull|Mine"));
        Turn(game, P1);
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Salvation Swan", "{3}{W}");
        Assert.Equal(("Exile,Battlefield", true), (Zones(game, mine, foe), Has(game, it, "Flying")));
        Begin(game, Step.End, P1);
        Assert.Equal((Zone.Battlefield, 1, true), (In(game, mine), Counters(game, mine, "flying"), Has(game, mine, "Flying")));
        var other = Mine(game, "Mine", 3, 3);
        Turn(game, P0);
        Cast(game, Flier("Gull"));
        Assert.Equal("Battlefield,Exile", Zones(game, mine, other));
        Begin(game, Step.End);
        Assert.Equal((true, "3/3"), (Has(game, other, "Flying"), PT(game, other)));
        var third = Mine(game, "Mine", 5, 5);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, third));
    }

    [Fact]
    public void Saltskitter_hides_from_every_newcomer_until_the_end_step()
    {
        var game = Start();
        var it = Play(game, "Saltskitter", "{3}{W}");
        Cast(game, Relic);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Foe(game);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, it));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, P0), (In(game, it), Controller(game, it)));
        Mine(game);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Ivory_Gargoyle_comes_back_for_a_draw_step_and_can_be_exiled_for_good()
    {
        var game = Start();
        var it = Play(game, "Ivory Gargoyle", "{4}{W}");
        Assert.True(Has(game, it, "Flying"));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, P0), (In(game, it), Controller(game, it)));
        Turn(game, P1);
        Combat(game, Step.Draw, []);
        Assert.Equal((1, 0), (Hand(game, P1), Hand(game)));
        for (var drawn = 0; drawn < 2; drawn++)
        {
            Turn(game, P0);
            Combat(game, Step.Draw, []);
            Assert.Equal(drawn, Hand(game));
        }
        Begin(game, Step.Main1);
        Pay(game, it, "{4}{W}");
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Casey_Jones_draws_three_and_loses_three_at_the_next_upkeep()
    {
        var game = Start();
        Play(game, "Casey Jones, Vigilante", "{1}{R}{R}");
        Assert.Equal(3, Hand(game));
        Held(game, Bear);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(4, Hand(game));
        Begin(game, Step.Upkeep);
        Assert.Equal((1, 3), (Hand(game), game.P0().Graveyard.Count));
        Held(game, Bear);
        Begin(game, Step.Upkeep);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Manaform_Hellkite_forms_an_illusion_of_the_mana_spent()
    {
        var game = Start(new Do("P1", number: 3));
        var it = Play(game, "Manaform Hellkite", "{2}{R}{R}");
        Assert.True(Has(game, it, "Flying"));
        Cast(game, Bear);
        Cast(game, Thing("Gift", "{0}", "Artifact"));
        Assert.Equal("", Made(game));
        Cast(game, "Blaze");
        Assert.Equal("4/4 Red Creature Dragon Illusion", Made(game));
        Assert.True(Has(game, Tokens(game)[0].Id, "Flying") && Has(game, Tokens(game)[0].Id, "Haste"));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mirror_Mockery_mirrors_an_attacker_until_end_of_combat(bool yes)
    {
        var game = Start(new Do("Foe", yes: yes));
        var (foe, other) = (Foe(game, power: 3, toughness: 3), Foe(game, "Other"));
        Play(game, "Mirror Mockery", "{1}{U}");
        Turn(game, P1);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, [foe, other]);
        Assert.Equal((yes ? "3/3 Green Creature Bear" : "", ""), (Made(game), Made(game, P1)));
        if (yes)
            Assert.False(game.State.Object(Tokens(game)[0].Id).Attacking || Tapped(game, Tokens(game)[0].Id));
        var mirror = yes ? Tokens(game)[0].Id : foe;
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
            Combat(game, step, [foe, other], (mirror, other));
        Assert.Equal((yes ? 17 : 15, 0, yes ? Zone.Graveyard : Zone.Battlefield), (Life(game), Tokens(game).Count, In(game, other)));
        game.Emit(new CombatEnded());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dawn_of_the_Dead_raises_a_creature_for_the_turn(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var (bear, relic, theirs) = (Buried(game, Bear), Buried(game, Relic), Buried(game, Bear, P1));
        Play(game, "Dawn of the Dead", "{2}{B}{B}{B}");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((20, Zone.Graveyard), (Life(game), In(game, bear)));
        Begin(game, Step.Upkeep);
        Assert.Equal((19, yes ? "Battlefield,Graveyard,Graveyard" : "Graveyard,Graveyard,Graveyard"), (Life(game), Zones(game, bear, relic, theirs)));
        if (!yes)
            return;
        Assert.True(Has(game, bear, "Haste"));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, bear));
    }

    [Fact]
    public void Meandering_Towershell_returns_in_the_combat_of_the_next_turn_not_a_second_one_of_this()
    {
        var game = Start();
        var it = Play(game, "Meandering Towershell", "{3}{G}{G}");
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(Zone.Exile, In(game, it));
        Combat(game, Step.EndCombat, []);
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal(Zone.Exile, In(game, it));
        Turn(game, P1);
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal(Zone.Exile, In(game, it));
        Turn(game, P0);
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.True(Attacking(game, it));
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
            Combat(game, step, []);
        Assert.Equal((Zone.Battlefield, 15), (In(game, it), Life(game, P1)));
    }

    [Fact]
    public void Galvanizing_Sawship_is_stationed_by_name_until_it_flies()
    {
        var game = Start(new Do("Pilot"));
        var (it, pilot) = (Put(game, "Galvanizing Sawship"), Mine(game, "Pilot", 3, 1));
        Assert.Equal("Station", Assert.Single(Abilities(game, it)).Text);
        Assert.False(Now(game, it).IsCreature);
        Pay(game, it, "", "Station");
        Assert.Equal((3, true, true), (Counters(game, it, "charge"), Tapped(game, pilot), Now(game, it).IsCreature));
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Haste"));
    }

    [Fact]
    public void Saproling_Bursts_tokens_shrink_with_its_fading()
    {
        var game = Start();
        var it = Play(game, "Saproling Burst", "{4}{G}");
        Pay(game, it, "", "Saproling");
        Assert.Equal(("6/6 Green Creature Saproling", 6), (Made(game), Counters(game, it, "fade")));
        Pay(game, it, "", "Saproling");
        Assert.Equal("5/5 Green Creature Saproling; 5/5 Green Creature Saproling", Made(game));
        Dies(game, it);
        Assert.Equal("", Made(game));
    }

    [Fact]
    public void Arcee_Sharpshooter_fires_as_many_counters_as_you_like()
    {
        var game = Start(new Do("Foe", number: 2));
        var (it, foe) = (Enter(game, "Arcee, Sharpshooter // Arcee, Acrobatic Coupe"), Foe(game, toughness: 5));
        Assert.False(Offered(game, it, "{1}"));
        Count(game, it, "+1/+1", 3);
        Pay(game, it, "{1}");
        Assert.Equal((2, 1, true), (Damage(game, foe), Counters(game, it), game.State.Object(it).Transformed));
    }
}
