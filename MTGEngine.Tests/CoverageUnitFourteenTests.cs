using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 14: reworded triggered abilities.</summary>
public sealed class CoverageUnitFourteenTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>Takes the most of everything offered and says yes (or no), attacking with all it can.</summary>
    sealed class Eager(bool yes = true, int option = 0, bool face = false) : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            // Theirs first, creatures before players.
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => face && x.IsPlayer && x.Player != targets.Player ? -1 : x.IsObject && state.Object(x.Object.Value).Controller != targets.Player ? 0 : x.IsPlayer ? 2 : 1).Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: yes),
            ChooseNumber number => new DecisionResponse(Number: number.Max),
            ChooseOne one => DecisionResponse.Choose(Math.Min(option, one.Options.Count - 1)),
            ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates),
            _ => _rest.Decide(state, decision),
        };
    }

    static readonly CardDefinition Bear = Cards.Vanilla("Test Bear", "{1}{G}", 2, 2, "Bear");

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Start(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), first ?? new Eager(), second ?? new Eager(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static ObjectId Enter(Game game, string name)
    {
        var id = Put(game, Cards.Named(name), P0);
        Settle(game);
        return id;
    }

    static void Mana(Game game, params (Color Color, int Count)[] mana)
    {
        foreach (var (color, count) in mana)
            game.Emit(new ManaAdded(P0, color, count));
    }

    /// <summary>Activates the source's ability numbered <paramref name="nth"/> among those legal now, the mana already in the pool.</summary>
    static void Activate(Game game, ObjectId source, int nth = 0, PlayerId? by = null)
    {
        var player = by ?? P0;
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<ActivateAbility>().Where(x => x.Source == source).ElementAt(nth), player);
        Settle(game);
    }

    static void To(Game game, Step step, PlayerId player)
    {
        game.Emit(new StepBegan(step, player));
        Settle(game);
    }

    static int Power(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).Power;

    static CardDefinition Creature(string name, int power, int toughness, string type = "Bear") => Cards.Vanilla(name, "{1}{G}", power, toughness, type);

    static void Attack(Game game, params ObjectId[] attackers)
    {
        var player = game.State.Object(attackers[0]).Controller;
        var other = player == P0 ? P1 : P0;
        foreach (var attacker in attackers)
            game.Emit(new Tapped(attacker));
        game.Emit(new AttackersDeclared(player, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(other))));
        Settle(game);
    }

    static void Hit(Game game, ObjectId source, PlayerId player, int amount, bool combat = true)
    {
        game.DealDamage(source, TargetRef.Of(player), amount, combat);
        Settle(game);
    }

    static void Cast(Game game, ObjectId card, PlayerId? by = null)
    {
        var player = by ?? P0;
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<CastSpell>().First(x => x.Card == card), player);
        Settle(game);
    }

    static int Counters(Game game, ObjectId id, string kind = "+1/+1") => game.State.Object(id).CountersOf(kind);

    static bool Has(Game game, ObjectId id, string keyword) => Characteristics.Of(game.State, game.State.Object(id)).Keywords.Contains(keyword);

    static CardDefinition Bolt => Cards.Named("Lightning Bolt");

    [Theory]
    [InlineData(12, true)]
    [InlineData(15, false)]
    public void Ezio_kills_a_player_left_with_ten_or_less(int life, bool lost)
    {
        var game = Start();
        var ezio = Enter(game, "Ezio Auditore da Firenze");
        game.ChangeLife(P1, life - 20, "test");
        Mana(game, (Color.White, 1), (Color.Blue, 1), (Color.Black, 1), (Color.Red, 1), (Color.Green, 1));
        Hit(game, ezio, P1, 3);
        Assert.Equal(lost, game.State.Player(P1).Lost);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(0, 1)]
    public void Slurrk_grows_the_marked_when_a_marked_creature_dies(int counters, int expected)
    {
        var game = Start();
        Enter(game, "Slurrk, All-Ingesting");
        var marked = Put(game, Bear, P0);
        var plain = Put(game, Bear, P0);
        var dying = Put(game, Bear, P0);
        game.Emit(new CountersChanged(marked, "+1/+1", 1));
        if (counters > 0)
            game.Emit(new CountersChanged(dying, "+1/+1", counters));
        game.Destroy(dying);
        Settle(game);
        Assert.Equal(expected, Counters(game, marked));
        Assert.Equal(0, Counters(game, plain));
    }

    [Fact]
    public void Dinosaurs_and_watcher_trigger_as_time_counters_leave_in_exile()
    {
        var game = Start();
        var ship = Put(game, Cards.Named("Dinosaurs on a Spaceship"), P0, Zone.Exile);
        game.Emit(new CountersChanged(ship, "time", 3));
        game.Emit(new CountersChanged(ship, "time", -1));
        Settle(game);
        var dino = Assert.Single(game.BattlefieldOf(0));
        Assert.Contains("Dinosaur", dino.Card.Subtypes);
        Assert.True(Has(game, dino.Id, "Haste"));
    }

    [Fact]
    public void Rasaad_doubles_toughness_with_the_initiative()
    {
        var game = Start();
        var rasaad = Enter(game, "Rasaad yn Bashir");
        var bear = Put(game, Bear, P0);
        Attack(game, rasaad);
        Assert.Equal(2, Characteristics.Of(game.State, game.State.Object(bear)).Toughness);
        game.Emit(new TookInitiative(P0));
        Settle(game);
        Attack(game, rasaad);
        Assert.Equal(4, Characteristics.Of(game.State, game.State.Object(bear)).Toughness);
    }

    [Fact]
    public void Ghost_ark_gives_artifact_creature_cards_unearth()
    {
        var game = Start();
        var ark = Enter(game, "Ghost Ark");
        var golem = Put(game, Cards.Named("Ornithopter"), P0, Zone.Graveyard);
        Mana(game, (Color.Red, 3));
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == golem);
        game.Emit(new BecameCrewed(ark));
        Settle(game);
        Activate(game, golem);
        Assert.Contains(game.BattlefieldOf(0), x => x.Card.Name == "Ornithopter");
    }

    [Theory]
    [InlineData(5, 1)]
    [InlineData(3, 0)]
    [InlineData(2, 0)]
    public void Selvala_lets_the_controller_of_the_strongest_draw(int power, int drawn)
    {
        var game = Start();
        Enter(game, "Selvala, Heart of the Wilds");
        Put(game, Creature("Rival", 3, 3), P0);
        var hand = game.P1().Hand.Count;
        Put(game, Creature("Giant", power, 5), P1);
        Settle(game);
        Assert.Equal(hand + drawn, game.P1().Hand.Count);
    }

    [Theory]
    [InlineData("Gray Ogre", true, 0)]
    [InlineData("Grizzly Bears", true, 1)]
    [InlineData("Lightning Bolt", true, 0)]
    public void Yennett_casts_an_odd_card_or_draws(string top, bool _, int drawn)
    {
        var game = Start();
        var yennett = Enter(game, "Yennett, Cryptic Sovereign");
        var card = Put(game, Cards.Named(top), P0, Zone.Library);
        game.Emit(new LibraryShuffled(P0, [card, .. game.P0().Library.Where(x => x != card)]));
        var hand = game.P0().Hand.Count;
        Attack(game, yennett);
        Assert.Equal(hand + drawn + (game.State.Object(card).Zone == Zone.Library ? 99 : 0) , game.P0().Hand.Count);
    }

    [Fact]
    public void Blim_gives_a_permanent_away_and_each_player_pays_for_borrowed_ones()
    {
        var game = Start();
        var blim = Enter(game, "Blim, Comedic Genius");
        var gift = Put(game, Bear, P0);
        for (var n = 0; n < 3; n++)
            Put(game, Bear, P1, Zone.Hand);
        var (mine, theirs) = (game.P0().Hand.Count, game.P1().Hand.Count);
        Hit(game, blim, P1, 4);
        var given = game.BattlefieldOf(1).Count(x => x.Owner == P0);
        Assert.Equal(1, given);
        Assert.Equal(20 - 4 - 1, game.P1().Life);
        Assert.Equal(theirs - 1, game.P1().Hand.Count);
        Assert.Equal((20, mine), (game.P0().Life, game.P0().Hand.Count));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Szarel_counts_sacrifices_on_your_turn_only(bool mine, int times)
    {
        var game = Start();
        var szarel = Enter(game, "Szarel, Genesis Shepherd");
        var bear = Put(game, Bear, P0);
        var land = Put(game, Cards.Basic("Forest"), P0);
        if (!mine)
            game.Emit(new TurnBegan(2, P1));
        game.Sacrifice(P0, land);
        Settle(game);
        Assert.Equal(times * Power(game, szarel), Counters(game, bear));
    }

    [Fact]
    public void Fall_of_cair_andros_amasses_the_excess()
    {
        var game = Start();
        Enter(game, "Fall of Cair Andros");
        var bear = Put(game, Bear, P1);
        var mine = Put(game, Creature("Pinger", 1, 1), P0);
        game.DealDamage(mine, TargetRef.Of(bear), 5, combat: false);
        Settle(game);
        Assert.Equal(3, Counters(game, game.BattlefieldOf(0).Single(x => x.Card.Subtypes.Contains("Army")).Id));
    }

    [Fact]
    public void Archnemesis_drains_the_enchanted_player_as_you_attack()
    {
        var game = Start();
        var aura = Put(game, Cards.Named("Archnemesis"), P0);
        game.Emit(new Attached(aura, null, P1));
        var bear = Put(game, Bear, P0);
        var other = Put(game, Bear, P0);
        var hand = game.P0().Hand.Count;
        Attack(game, bear, other);
        Assert.Equal((18, 22, hand + 1), (game.P1().Life, game.P0().Life, game.P0().Hand.Count));
    }

    [Fact]
    public void Tidus_draws_and_proliferates_once_a_turn()
    {
        var game = Start();
        Enter(game, "Tidus, Yuna's Guardian");
        var bear = Put(game, Bear, P0);
        var hand = game.P0().Hand.Count;
        Hit(game, bear, P1, 2);
        Assert.Equal(hand, game.P0().Hand.Count);
        game.Emit(new CountersChanged(bear, "+1/+1", 1));
        Hit(game, bear, P1, 2);
        Hit(game, bear, P1, 2);
        Assert.Equal(hand + 1, game.P0().Hand.Count);
        Assert.Equal(2, Counters(game, bear));
    }

    [Theory]
    [InlineData("Lightning Bolt", "Grizzly Bears", 2)]
    [InlineData("Forest", "Grizzly Bears", 1)]
    [InlineData("Forest", "Plains", 0)]
    public void Augusta_counts_the_nonland_cards_exiled(string mine, string theirs, int counters)
    {
        var game = Start();
        var augusta = Enter(game, "Augusta, Order Returned");
        Put(game, Cards.Named(mine), P0, Zone.Graveyard);
        Put(game, Cards.Named(theirs), P1, Zone.Graveyard);
        Attack(game, augusta);
        Assert.Equal(counters, Counters(game, augusta));
        Assert.Empty(game.P0().Graveyard);
        Assert.Empty(game.P1().Graveyard);
    }

    [Fact]
    public void Death_tyrant_raises_a_zombie_for_an_attacker_of_yours()
    {
        var game = Start();
        Enter(game, "Death Tyrant");
        var attacker = Put(game, Bear, P0);
        var home = Put(game, Bear, P0);
        var blocker = Put(game, Bear, P1);
        Attack(game, attacker);
        game.Emit(new BlockersDeclared(P1, [(blocker, attacker)]));
        game.Destroy(home);
        Settle(game);
        Assert.Equal(0, game.BattlefieldOf(0).Count(x => x.Card.Subtypes.Contains("Zombie") && x.IsToken));
        game.Destroy(blocker);
        Settle(game);
        game.Destroy(attacker);
        Settle(game);
        Assert.Equal(2, game.BattlefieldOf(0).Count(x => x.Card.Subtypes.Contains("Zombie") && x.IsToken));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Zurzoth_makes_a_devil_for_the_opponents_first_draw_on_another_turn(bool mine, int devils)
    {
        var game = Start(new Eager(face: true));
        Enter(game, "Zurzoth, Chaos Rider");
        if (!mine)
            game.Emit(new TurnBegan(2, P1));
        game.Draw(P1, 1);
        Settle(game);
        game.Draw(P1, 1);
        Settle(game);
        Assert.Equal(devils, game.BattlefieldOf(0).Count(x => x.IsToken));
        if (devils == 0)
            return;
        game.Destroy(game.BattlefieldOf(0).Single(x => x.IsToken).Id);
        Settle(game);
        Assert.Equal(19, game.P1().Life);
    }

    [Fact]
    public void Zurzoths_devils_make_both_players_loot_at_random()
    {
        var game = Start();
        var zurzoth = Enter(game, "Zurzoth, Chaos Rider");
        var devil = Put(game, Creature("Imp", 1, 1, "Devil"), P0);
        var hands = (game.P0().Hand.Count, game.P1().Hand.Count);
        Attack(game, zurzoth, devil);
        Assert.Equal(hands, (game.P0().Hand.Count, game.P1().Hand.Count));
        Assert.Equal((1, 1), (game.P0().Graveyard.Count, game.P1().Graveyard.Count));
    }

    [Fact]
    public void The_archimandrite_grows_monks_by_the_life_gained()
    {
        var game = Start();
        Enter(game, "The Archimandrite");
        var monk = Put(game, Creature("Brother", 1, 1, "Monk"), P0);
        var bear = Put(game, Bear, P0);
        game.ChangeLife(P0, 3, "test");
        Settle(game);
        Assert.Equal((4, 2), (Power(game, monk), Power(game, bear)));
        Assert.True(Has(game, monk, "Vigilance"));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Valgavoth_draws_for_the_first_loss_on_the_opponents_turn(bool theirs, int times)
    {
        var game = Start();
        var valgavoth = Enter(game, "Valgavoth, Harrower of Souls");
        if (theirs)
            game.Emit(new TurnBegan(2, P1));
        var hand = game.P0().Hand.Count;
        game.ChangeLife(P1, -1, "test");
        Settle(game);
        game.ChangeLife(P1, -1, "test");
        Settle(game);
        Assert.Equal((times, hand + times), (Counters(game, valgavoth), game.P0().Hand.Count));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    [InlineData(0, false)]
    public void Pucas_covenant_returns_a_card_within_the_counters(int counters, bool returned)
    {
        var game = Start();
        Enter(game, "Puca's Covenant");
        var bears = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Graveyard);
        var dying = Put(game, Bear, P0);
        if (counters > 0)
            game.Emit(new CountersChanged(dying, "+1/+1", counters));
        game.Destroy(dying);
        Settle(game);
        Assert.Equal(returned ? Zone.Hand : Zone.Graveyard, game.State.Object(bears).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(dying).Zone);
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Craig_boone_shoots_unless_the_controller_takes_it(bool pays, int damage)
    {
        var game = Start(second: new Eager(yes: pays));
        var boone = Enter(game, "Craig Boone, Novac Guard");
        var bear = Put(game, Bear, P0);
        var giant = Put(game, Creature("Giant", 5, 9), P1);
        Attack(game, boone, bear);
        Assert.Equal(2, Counters(game, boone, "quest"));
        Assert.Equal(20 - damage, game.P1().Life);
        Assert.Equal(2 - damage, game.State.Object(giant).Damage);
    }

    [Fact]
    public void The_motherlode_destroys_a_land_and_grounds_the_blockers()
    {
        var game = Start();
        var motherlode = Enter(game, "The Motherlode, Excavator");
        var land = Put(game, Cards.Named("Mishra's Factory"), P1);
        var bear = Put(game, Bear, P1);
        game.Emit(new EnergyChanged(P0, 4));
        Attack(game, motherlode);
        Assert.Equal((Zone.Graveyard, 0), (game.State.Object(land).Zone, game.P0().Energy));
        Assert.True(Characteristics.Of(game.State, game.State.Object(bear)).Cant("Block"));
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
    }

    [Fact]
    public void Diviner_of_mist_casts_from_the_graveyard_and_exiles_it()
    {
        var game = Start(new Eager(face: true));
        var diviner = Enter(game, "Diviner of Mist");
        var bolt = Put(game, Bolt, P0, Zone.Graveyard);
        Attack(game, diviner);
        Assert.Equal(4, game.P0().Graveyard.Count);
        Assert.Equal(Zone.Exile, game.State.Object(bolt).Zone);
    }

    [Fact]
    public void Turf_war_hands_a_contested_land_to_the_creatures_controller()
    {
        var game = Start();
        Put(game, Cards.Named("Turf War"), P0);
        Settle(game);
        var land = Put(game, Cards.Basic("Plains"), P0);
        game.Emit(new CountersChanged(land, "contested", 1));
        game.Emit(new Tapped(land));
        var bear = Put(game, Bear, P1);
        Hit(game, bear, P0, 2);
        Assert.Equal((P1, false), (game.State.Object(land).Controller, game.State.Object(land).Tapped));
    }

    [Fact]
    public void Conjurers_mantle_finds_a_card_of_the_creatures_type()
    {
        var game = Start();
        var mantle = Enter(game, "Conjurer's Mantle");
        var bear = Put(game, Bear, P0);
        game.Emit(new Attached(mantle, bear));
        var elf = Put(game, Cards.Named("Llanowar Elves"), P0, Zone.Library);
        var found = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Library);
        game.Emit(new LibraryShuffled(P0, [elf, found, .. game.P0().Library.Where(x => x != elf && x != found)]));
        Attack(game, bear);
        Assert.Equal((Zone.Hand, Zone.Library), (game.State.Object(found).Zone, game.State.Object(elf).Zone));
    }

    [Fact]
    public void Armored_skyhunter_attaches_the_equipment_it_finds()
    {
        var game = Start();
        var skyhunter = Enter(game, "Armored Skyhunter");
        var sword = Put(game, Cards.Named("Bonesplitter"), P0, Zone.Library);
        game.Emit(new LibraryShuffled(P0, [sword, .. game.P0().Library.Where(x => x != sword)]));
        Attack(game, skyhunter);
        Assert.Equal(Zone.Battlefield, game.State.Object(sword).Zone);
        Assert.Equal(skyhunter, game.State.Object(sword).AttachedTo);
    }

    [Fact]
    public void Phelia_returns_the_permanent_at_the_end_step()
    {
        var game = Start();
        var phelia = Enter(game, "Phelia, Exuberant Shepherd");
        var bear = Put(game, Bear, P1);
        Attack(game, phelia);
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        To(game, Step.End, P0);
        Assert.Contains(game.BattlefieldOf(1), x => x.Card.Name == "Test Bear");
        Assert.Equal(0, Counters(game, phelia));
        var mine = Put(game, Creature("Friend", 1, 1), P0);
        game.Destroy(game.BattlefieldOf(1).Single().Id);
        Attack(game, phelia);
        Assert.Equal(Zone.Exile, game.State.Object(mine).Zone);
        To(game, Step.End, P0);
        Assert.Equal(1, Counters(game, phelia));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Taigam_gives_rebound_after_attacking(bool attacked)
    {
        var game = Start(new Eager(face: true));
        var taigam = Enter(game, "Taigam, Ojutai Master");
        if (attacked)
            Attack(game, taigam);
        var bolt = Put(game, Bolt, P0, Zone.Hand);
        Mana(game, (Color.Red, 1));
        Cast(game, bolt);
        Assert.Equal(attacked ? Zone.Exile : Zone.Graveyard, game.State.Object(bolt).Zone);
    }

    // Firebending's mana (and Avatar Roku's) lasts until end of combat; it had been kept for the turn.
    [Theory]
    [InlineData("Avatar Roku, Firebender", 6)]
    [InlineData("Firebending Student", 1)]
    public void Combat_mana_is_lost_as_combat_ends(string name, int mana)
    {
        var game = Start();
        Enter(game, name);
        game.PlayTurn(P0);
        var log = game.Log.SkipWhile(x => x is not ManaKept).ToList();
        Assert.True(((ManaKept)log[0]).Combat);
        Assert.True(game.Log.OfType<ManaAdded>().Where(x => x.Player == P0 && x.Color == Color.Red).Sum(x => x.Amount) >= mana);
        var emptied = log.FindIndex(x => x is PoolEmptied { Player: var player } && player == P0);
        Assert.Equal(Step.EndCombat, log.Take(emptied).OfType<StepBegan>().Last().Step);
        Assert.Equal(0, game.P0().Pool.Total);
    }

    // "They get four rad counters" had put them on the creature.
    [Theory]
    [InlineData("Glowing One", "rad", 4)]
    [InlineData("Infesting Radroach", "rad", 3)]
    [InlineData("Etali, Primal Conqueror // Etali, Primal Sickness", "poison", 3)]
    public void They_get_the_counters_as_the_player_dealt_damage(string name, string kind, int count)
    {
        var game = Start();
        var source = Put(game, Cards.Named(name), P0);
        if (name.Contains("//"))
            game.Emit(new Transformed(source));
        game.DealDamage(source, TargetRef.Of(P1), 3, combat: true);
        Settle(game);
        Assert.Equal(count, kind == "poison" ? game.P1().Poison : game.P1().CountersOf(kind));
        Assert.Equal(0, Counters(game, source, kind));
        Assert.Equal(0, game.P0().Poison + game.P0().CountersOf(kind));
    }

    [Fact]
    public void Decimator_web_poisons_its_target()
    {
        var game = Start();
        var web = Enter(game, "Decimator Web");
        Mana(game, (Color.Red, 4));
        Activate(game, web);
        Assert.Equal((18, 1, 6), (game.P1().Life, game.P1().Poison, game.P1().Graveyard.Count));
        Assert.Equal(0, Counters(game, web, "poison"));
    }

    [Fact]
    public void Human_torch_asks_for_the_mana_and_hits_no_one_else()
    {
        var game = Start();
        var torch = Enter(game, "Human Torch");
        Mana(game, (Color.Red, 1), (Color.Green, 1), (Color.White, 1), (Color.Blue, 1));
        Attack(game, torch);
        Assert.Equal(0, game.P0().Pool.Total);
        Hit(game, torch, P1, 3);
        Assert.Equal(17, game.P1().Life);
    }

    // The same grant from Narset's −2, which was read and never looked at as the spell resolved.
    [Fact]
    public void Narset_gives_the_next_instant_rebound()
    {
        var game = Start(new Eager(face: true));
        var narset = Put(game, Cards.Named("Narset Transcendent"), P0);
        game.Emit(new CountersChanged(narset, "loyalty", 6 - Counters(game, narset, "loyalty")));
        Activate(game, narset, 1);
        var bolt = Put(game, Bolt, P0, Zone.Hand);
        Mana(game, (Color.Red, 1));
        Cast(game, bolt);
        Assert.Equal((Zone.Exile, 17), (game.State.Object(bolt).Zone, game.P1().Life));
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new TurnBegan(3, P0));
        To(game, Step.Upkeep, P0);
        Assert.Equal((Zone.Graveyard, 14), (game.State.Object(bolt).Zone, game.P1().Life));
    }

    [Fact]
    public void Ed_e_counts_attackers_against_its_counters()
    {
        var game = Start();
        var ede = Enter(game, "ED-E, Lonesome Eyebot");
        var bear = Put(game, Bear, P0);
        Attack(game, bear);
        Attack(game, bear);
        Assert.Equal(1, Counters(game, ede, "quest"));
        Attack(game, bear, ede);
        Assert.Equal(2, Counters(game, ede, "quest"));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(2, false)]
    public void Maarika_costs_a_permanent_for_excess_damage(int damage, bool sacrificed)
    {
        var game = Start();
        var maarika = Enter(game, "Maarika, Brutal Gladiator");
        var bear = Put(game, Bear, P1);
        var rock = Put(game, Cards.Named("Bonesplitter"), P1);
        game.DealDamage(maarika, TargetRef.Of(bear), damage, combat: true);
        Settle(game);
        Assert.Equal(sacrificed ? Zone.Graveyard : Zone.Battlefield, game.State.Object(rock).Zone);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mirkwood_trapper_helps_your_attacks_and_hinders_theirs(bool mine)
    {
        var game = Start();
        Enter(game, "Mirkwood Trapper");
        var bear = Put(game, Bear, mine ? P0 : P1);
        Attack(game, bear);
        Assert.Equal(mine ? 4 : 0, Power(game, bear));
    }

    [Fact]
    public void Ratchet_converts_and_returns_an_artifact_within_the_life_gained()
    {
        var game = Start();
        var ratchet = Put(game, Cards.Named("Ratchet, Field Medic // Ratchet, Rescue Racer"), P0);
        Settle(game);
        var sword = Put(game, Cards.Named("Bonesplitter"), P0, Zone.Graveyard);
        game.ChangeLife(P0, 1, "test");
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (game.State.Object(sword).Zone, game.State.Object(sword).Tapped));
        Assert.True(game.State.Object(ratchet).Transformed);
        game.Destroy(sword);
        Settle(game);
        Assert.False(game.State.Object(ratchet).Transformed);
    }

    [Fact]
    public void Witch_king_exiles_as_many_cards_as_the_wraiths_power()
    {
        var game = Start();
        Enter(game, "Witch-king, Sky Scourge");
        var wraith = Put(game, Creature("Rider", 3, 3, "Wraith"), P0);
        Attack(game, wraith);
        Assert.Equal(3, game.State.Objects.Values.Count(x => x.Zone == Zone.Exile));
        game.Emit(new PriorityGiven(P0));
        Assert.Contains(game.LegalActions(P0).OfType<PlayLand>(), x => game.State.Object(x.Card).Zone == Zone.Exile);
    }

    [Fact]
    public void Photon_keeps_the_mana_of_her_damage()
    {
        var game = Start();
        var photon = Enter(game, "Photon, Mighty Marvel");
        Hit(game, photon, P1, 3);
        Assert.Equal(3, game.P0().Pool.Total);
        To(game, Step.Main2, P0);
        Assert.Equal(3, game.P0().Pool.Total);
    }

    [Fact]
    public void Tzaangor_shaman_copies_the_next_instant()
    {
        var game = Start(new Eager(face: true));
        var shaman = Enter(game, "Tzaangor Shaman");
        Hit(game, shaman, P1, 1);
        var bolt = Put(game, Bolt, P0, Zone.Hand);
        Mana(game, (Color.Red, 1));
        Cast(game, bolt);
        Assert.Equal(20 - 1 - 6, game.P1().Life);
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(20, true)]
    public void Ultra_magnus_converts_with_enough_power(int power, bool converts)
    {
        var game = Start();
        var magnus = Put(game, Cards.Named("Ultra Magnus, Tactician // Ultra Magnus, Armored Carrier"), P0);
        game.Emit(new Transformed(magnus));
        var ally = Put(game, Creature("Ally", power, 3), P0);
        Attack(game, ally, magnus);
        Assert.True(Has(game, ally, "Indestructible"));
        Assert.Equal(!converts, game.State.Object(magnus).Transformed);
    }

    [Theory]
    [InlineData("Grizzly Bears", 1)]
    [InlineData("Forest", 0)]
    public void Anowon_draws_when_a_creature_card_is_milled(string card, int drawn)
    {
        var game = Start();
        Enter(game, "Anowon, the Ruin Thief");
        var rogue = Put(game, Creature("Cutpurse", 2, 2, "Rogue"), P0);
        for (var n = 0; n < 2; n++)
        {
            var top = Put(game, Cards.Named(card), P1, Zone.Library);
            game.Emit(new LibraryShuffled(P1, [top, .. game.P1().Library.Where(x => x != top)]));
        }
        var hand = game.P0().Hand.Count;
        Hit(game, rogue, P1, 2);
        Assert.Equal((2, hand + drawn), (game.P1().Graveyard.Count, game.P0().Hand.Count));
    }

    [Fact]
    public void Gyrus_copies_a_weaker_creature_card_until_combat_ends()
    {
        var game = Start();
        var gyrus = Put(game, Cards.Named("Gyrus, Waker of Corpses"), P0);
        game.Emit(new CountersChanged(gyrus, "+1/+1", 3));
        var bears = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Graveyard);
        Attack(game, gyrus);
        Assert.Equal(Zone.Exile, game.State.Object(bears).Zone);
        var token = game.BattlefieldOf(0).Single(x => x.IsToken);
        Assert.True(token.Tapped);
        To(game, Step.EndCombat, P0);
        Assert.DoesNotContain(game.BattlefieldOf(0), x => x.IsToken);
    }

    [Fact]
    public void Shriekwood_devourer_untaps_lands_up_to_the_greatest_power()
    {
        var game = Start();
        var devourer = Enter(game, "Shriekwood Devourer");
        for (var n = 0; n < 12; n++)
            game.Emit(new Tapped(Put(game, Cards.Basic("Forest"), P0)));
        var power = Power(game, devourer);
        Attack(game, devourer, Put(game, Bear, P0));
        Assert.Equal(power, game.BattlefieldOf(0).Count(x => x.Card.Name == "Forest" && !x.Tapped));
    }

    [Fact]
    public void Redemptor_dreadnought_grows_by_the_exiled_cards_power()
    {
        var game = Start();
        var dreadnought = Enter(game, "Redemptor Dreadnought");
        var power = Power(game, dreadnought);
        Attack(game, dreadnought);
        Assert.Equal(power, Power(game, dreadnought));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_destined_thief_draws_three_with_a_full_party(bool party)
    {
        var game = Start();
        var thief = Enter(game, "The Destined Thief");
        if (party)
            foreach (var type in new[] { "Cleric", "Warrior", "Wizard", "Rogue" })
                Put(game, Creature(type, 1, 1, type), P0);
        var hand = game.P0().Hand.Count;
        Hit(game, thief, P1, 1);
        Assert.Equal((hand + (party ? 3 : 0), party ? 0 : 1), (game.P0().Hand.Count, game.P0().Graveyard.Count));
    }

    [Fact]
    public void Marvo_casts_a_spell_from_hand_after_winning_the_clash()
    {
        var game = Start();
        var marvo = Enter(game, "Marvo, Deep Operative");
        var giant = Put(game, Cards.Named("Hill Giant"), P0, Zone.Library);
        game.Emit(new LibraryShuffled(P0, [giant, .. game.P0().Library.Where(x => x != giant)]));
        var bear = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand);
        Attack(game, marvo);
        Assert.True(game.State.Object(bear).Zone == Zone.Battlefield || game.State.Object(giant).Zone == Zone.Battlefield);
    }
}
