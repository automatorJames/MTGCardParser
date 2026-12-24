using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of the events, times, limits and conditions the card records use, in the places the engine might pass one over. What must happen is from the card, its rulings and the rules.</summary>
public sealed class EngineWordsTests2
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>
    /// Picks the first of <paramref name="wants"/> ("A|B", card names or "P0", "P1") that's offered, says no to prompts
    /// with <paramref name="no"/>, chooses <paramref name="number"/> and the option with <paramref name="says"/>; else takes the most, theirs first.
    /// </summary>
    sealed class Do(string wants = "", string no = null, int? number = null, string says = null, bool yes = true, bool few = false) : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        static string NameOf(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : state.Object(x.Object.Value)?.Card.Name;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets targets:
                    var names = wants.Split('|').ToList();
                    var named = targets.Candidates.Where(x => names.Contains(NameOf(state, x))).OrderBy(x => names.IndexOf(NameOf(state, x))).ToList();
                    if (named.Count > 0 || few && targets.Min == 0)
                        return DecisionResponse.Of(named.Take(targets.Max));
                    return DecisionResponse.Of(targets.Candidates.OrderBy(x => x.IsObject && state.Object(x.Object.Value).Controller != targets.Player ? 0 : x.IsPlayer ? 2 : 1).Take(few ? Math.Max(targets.Min, 1) : targets.Max));
                case YesNo asked:
                    return new DecisionResponse(Yes: yes && (no is null || !asked.Prompt.Contains(no, StringComparison.OrdinalIgnoreCase)));
                case ChooseNumber n:
                    return new DecisionResponse(Number: Math.Clamp(number ?? n.Max, n.Min, n.Max));
                case ChooseOne one:
                    return DecisionResponse.Choose(Math.Max(0, says is null ? 0 : one.Options.FindIndex(x => x.Contains(says, StringComparison.OrdinalIgnoreCase))));
                case ChooseAttackers attackers:
                    return DecisionResponse.Of(few ? [] : attackers.Candidates);
                default:
                    return _rest.Decide(state, decision);
            }
        }
    }

    static CardDefinition Creature(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Cards.Vanilla(name, cost, power, toughness, type);

    static CardDefinition Thing(string name, string cost, params string[] types) => Cards.Vanilla(name, cost, 2, 2) with { Types = [.. types], Subtypes = [] };

    static CardDefinition Bear => Creature("Test Bear");

    static CardDefinition Named(string name) => name is "Forest" or "Plains" or "Island" or "Swamp" or "Mountain" ? Cards.Basic(name) : Cards.Named(name);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static ObjectId Put(Game game, string name, PlayerId? owner = null, Zone zone = Zone.Battlefield) => Put(game, Named(name), owner ?? P0, zone);

    static ObjectId Enter(Game game, string name, PlayerId? owner = null)
    {
        var id = Put(game, name, owner);
        Settle(game);
        return id;
    }

    static Game Start(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), first ?? new Do(), second ?? new Do(), 0);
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

    static void Mana(Game game, int each = 4, PlayerId? who = null)
    {
        foreach (var color in Colors.All)
            game.Emit(new ManaAdded(who ?? P0, color, each));
    }

    static List<ActivateAbility> Abilities(Game game, ObjectId source, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<ActivateAbility>().Where(x => x.Source == source).ToList();
    }

    static void Use(Game game, ObjectId source, string text = "", PlayerId? by = null)
    {
        Mana(game, 4, by);
        game.Take(Abilities(game, source, by).First(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase)), by ?? P0);
        Settle(game);
    }

    /// <summary>Casts a card from the hand, with 20 mana (4 of each color) unless told how much.</summary>
    static ObjectId Cast(Game game, CardDefinition card, PlayerId? by = null, int each = 4, bool settle = true)
    {
        var player = by ?? P0;
        var id = Put(game, card, player, Zone.Hand);
        Mana(game, each, player);
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<CastSpell>().First(x => x.Card == id), player);
        if (settle)
            Settle(game);
        return id;
    }

    static ObjectId Cast(Game game, string card, PlayerId? by = null, int each = 4, bool settle = true) => Cast(game, Named(card), by, each, settle);

    static ObjectId Top(Game game, CardDefinition card, PlayerId? of = null)
    {
        var id = Put(game, card, of ?? P0, Zone.Library);
        game.Emit(new LibraryShuffled(of ?? P0, game.State.Player(of ?? P0).Library.Remove(id).Insert(0, id)));
        return id;
    }

    static ObjectId Top(Game game, string card, PlayerId? of = null) => Top(game, Named(card), of);

    static void Begin(Game game, Step step, PlayerId? whose = null)
    {
        game.Emit(new StepBegan(step, whose ?? P0));
        Settle(game);
    }

    const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;

    /// <summary>Ends the turn as its cleanup does, and begins <paramref name="player"/>'s.</summary>
    static void Next(Game game, PlayerId player, Step step = Step.Main1)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        Begin(game, step, player);
    }

    static void Attack(Game game, params ObjectId[] attackers)
    {
        var player = game.State.Object(attackers[0]).Controller;
        game.Emit(new StepBegan(Step.DeclareAttackers, player));
        foreach (var attacker in attackers)
            game.Emit(new Tapped(attacker));
        game.Emit(new AttackersDeclared(player, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(player == P0 ? P1 : P0))));
        Settle(game);
    }

    static void Block(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        game.Emit(new StepBegan(Step.DeclareBlockers, game.State.ActivePlayer));
        game.Emit(new BlockersDeclared(game.State.ActivePlayer == P0 ? P1 : P0, [.. blocks]));
        Settle(game);
    }

    /// <summary>Combat damage dealt as the game deals it.</summary>
    static void Clash(Game game)
    {
        Begin(game, Step.CombatDamage, game.State.ActivePlayer);
        typeof(Game).GetMethod("DealCombatDamage", Hidden).Invoke(game, [false]);
        Settle(game);
    }

    static void Hit(Game game, ObjectId source, PlayerId player, int amount, bool combat = true)
    {
        game.DealDamage(source, TargetRef.Of(player), amount, combat);
        Settle(game);
    }

    static void Hit(Game game, ObjectId source, ObjectId to, int amount)
    {
        game.DealDamage(source, TargetRef.Of(to), amount, false);
        Settle(game);
    }

    static void Dies(Game game, ObjectId id)
    {
        game.MoveToZone(id, Zone.Graveyard);
        Settle(game);
    }

    static void Count(Game game, ObjectId id, string kind, int by)
    {
        game.Emit(new CountersChanged(id, kind, by));
        Settle(game);
    }

    static int Counters(Game game, ObjectId id, string kind = "+1/+1") => game.State.Object(id).CountersOf(kind);

    static Characteristics Now(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static string PT(Game game, ObjectId id) => $"{Now(game, id).Power}/{Now(game, id).Toughness}";

    static bool Has(Game game, ObjectId id, string keyword) => Now(game, id).Keywords.Contains(keyword);

    static Zone In(Game game, ObjectId id) => game.State.Object(id).Zone;

    static string Zones(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x => In(game, x)));

    static int Hand(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Hand.Count;

    static int Life(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Life;

    static int Library(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Library.Count;

    static List<GameObject> Tokens(Game game, PlayerId? of = null) => game.State.Battlefield.Where(x => x.IsToken && x.Controller == (of ?? P0)).ToList();

    static int On(Game game, string name, PlayerId? of = null) => game.State.Battlefield.Count(x => x.Card.Name == name && x.Controller == (of ?? P0));

    static bool CanCast(Game game, ObjectId card, PlayerId? by = null)
    {
        Mana(game, 4, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    static CardDefinition Token(string name = "Test Token", string type = "Beast") => Creature(name, type: type) with { IsToken = true };

    static CardDefinition Trinket(string subtype) => Thing("Test " + subtype, "", "Artifact") with { Subtypes = [subtype], IsToken = true };

    static void Sacrifice(Game game, ObjectId id)
    {
        game.Emit(new Sacrificed(game.State.Object(id).Controller, id));
        Dies(game, id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Skirsdag_High_Priest_counts_a_token_that_died(bool died)
    {
        var game = Start();
        var priest = Put(game, "Skirsdag High Priest");
        Put(game, Bear, P0);
        Put(game, Bear, P0);
        var token = Put(game, Token(), P1);
        if (died) Dies(game, token);
        Assert.Equal(died, Abilities(game, priest).Count > 0);
    }

    [Fact]
    public void Tragic_Slip_counts_a_token_that_died()
    {
        var game = Start(new Do("Big"));
        var big = Put(game, Creature("Big", 5, 5), P1);
        Dies(game, Put(game, Token(), P0));
        Cast(game, "Tragic Slip");
        Assert.Equal(Zone.Graveyard, In(game, big));
    }

    [Fact]
    public void Essenceknit_Scholar_counts_a_token_that_died_under_your_control()
    {
        foreach (var (whose, drawn) in new[] { (P0, 1), (P1, 0) })
        {
            var game = Start();
            Enter(game, "Essenceknit Scholar");
            Dies(game, Put(game, Token(), whose));
            var hand = Hand(game);
            Begin(game, Step.End);
            Assert.Equal(hand + drawn, Hand(game));
        }
    }

    [Fact]
    public void Body_Count_counts_tokens_and_cards_but_not_theirs()
    {
        var game = Start();
        Dies(game, Put(game, Token(), P0));
        Dies(game, Put(game, Bear, P0));
        Dies(game, Put(game, Token(), P1));
        var hand = Hand(game);
        Cast(game, "Body Count");
        Assert.Equal(hand + 2, Hand(game));
    }

    [Fact]
    public void Voidforged_Titan_counts_a_token_that_left()
    {
        var game = Start();
        Put(game, "Voidforged Titan");
        Dies(game, Put(game, Trinket("Treasure"), P1));
        var hand = Hand(game);
        Begin(game, Step.End);
        Assert.Equal((hand + 1, 19), (Hand(game), Life(game)));
    }

    [Fact]
    public void Furtive_Courier_counts_a_token_sacrificed()
    {
        var game = Start();
        var courier = Put(game, "Furtive Courier");
        var foe = Put(game, Bear, P1);
        Assert.True(MayBlock(game, foe, courier));
        Sacrifice(game, Put(game, Trinket("Treasure"), P0));
        Assert.False(MayBlock(game, foe, courier));
    }

    [Fact]
    public void Goblin_Blast_Runner_counts_a_token_sacrificed()
    {
        var game = Start();
        var goblin = Put(game, "Goblin Blast-Runner");
        var before = Now(game, goblin).Power;
        Sacrifice(game, Put(game, Trinket("Treasure"), P0));
        Assert.Equal((before + 2, true), (Now(game, goblin).Power, Has(game, goblin, "Menace")));
    }

    [Fact]
    public void Briarbridge_Patrol_counts_clue_tokens()
    {
        var game = Start();
        Put(game, "Briarbridge Patrol");
        for (var i = 0; i < 3; i++)
            Sacrifice(game, Put(game, Trinket("Clue"), P0));
        var held = Put(game, Bear, P0, Zone.Hand);
        Begin(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, held));
    }

    [Fact]
    public void Kutzils_Flanker_counts_your_creatures_that_left_not_theirs()
    {
        var game = Start(new Do(says: "for each creature that left"));
        Dies(game, Put(game, Token(), P0));
        game.MoveToZone(Put(game, Bear, P0), Zone.Hand);
        Dies(game, Put(game, Bear, P1));
        Assert.Equal(2, Counters(game, Enter(game, "Kutzil's Flanker")));
    }

    [Fact]
    public void Omenport_Vigilante_counts_a_crime_by_a_triggered_ability()
    {
        var game = Start(new Do("Victim"));
        var vigilante = Put(game, "Omenport Vigilante");
        Put(game, Creature("Victim", 5, 5), P1);
        Assert.False(Has(game, vigilante, "DoubleStrike"));
        Enter(game, "Flametongue Kavu");
        Assert.True(Has(game, vigilante, "DoubleStrike"));
    }

    [Theory]
    [InlineData(1, 17)]
    [InlineData(2, 14)]
    public void Pyromancer_Ascension_copies_only_with_two_quest_counters(int quests, int life)
    {
        var game = Start(new Do("P1"));
        Count(game, Put(game, "Pyromancer Ascension"), "quest", quests);
        Cast(game, "Lightning Bolt");
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(false, 17)]
    [InlineData(true, 14)]
    public void Fire_Lord_Azula_copies_only_while_attacking(bool attacking, int life)
    {
        var game = Start(new Do("P1"));
        var azula = Put(game, "Fire Lord Azula");
        if (attacking) Attack(game, azula);
        Cast(game, "Lightning Bolt");
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData("A|B", 2)]
    [InlineData("A|Theirs", 1)]
    public void Battle_Mammoth_draws_for_each_of_yours_targeted(string aims, int drawn)
    {
        var game = Start(null, new Do(aims));
        Put(game, "Battle Mammoth");
        Put(game, Creature("A", 5, 5), P0);
        Put(game, Creature("B", 5, 5), P0);
        Put(game, Creature("Theirs", 5, 5), P1);
        var hand = Hand(game);
        Cast(game, "Twinstrike", P1);
        Assert.Equal(hand + drawn, Hand(game));
    }

    [Fact]
    public void Battle_Mammoth_draws_for_the_copy_of_a_spell_too()
    {
        var game = Start(null, new Do("A"));
        Put(game, "Battle Mammoth");
        Put(game, Creature("A", 9, 9), P0);
        var hand = Hand(game);
        var bolt = Cast(game, "Lightning Bolt", P1, settle: false);
        game.CopySpell(bolt, P1, 1, false);
        Settle(game);
        Assert.Equal(hand + 2, Hand(game));
    }

    [Fact]
    public void Battle_Mammoth_draws_when_a_spells_target_is_changed_to_yours()
    {
        var game = Start(null, new Do("Theirs"));
        Put(game, "Battle Mammoth");
        var mine = Put(game, Creature("A", 9, 9), P0);
        Put(game, Creature("Theirs", 9, 9), P1);
        var hand = Hand(game);
        var bolt = Cast(game, "Lightning Bolt", P1, settle: false);
        game.Emit(new TargetsChanged(game.State.Stack.Last(x => x.Spell == bolt).Id, [TargetRef.Of(mine)]));
        Settle(game);
        Assert.Equal(hand + 1, Hand(game));
    }

    [Fact]
    public void Chub_Toad_becomes_blocked_by_an_effect()
    {
        var game = Start(new Do("Chub Toad"));
        var toad = Put(game, "Chub Toad");
        Attack(game, toad);
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        Assert.Equal("1/1", PT(game, toad));
        Cast(game, "Curtain of Light");
        Assert.Equal("3/3", PT(game, toad));
    }

    [Fact]
    public void Sacred_Ground_leaves_a_land_you_sacrificed()
    {
        var game = Start();
        Put(game, "Sacred Ground");
        var land = Put(game, "Forest");
        Sacrifice(game, land);
        Assert.Equal(Zone.Graveyard, In(game, land));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Desperate_Measures_draws_only_for_your_own(bool mine, int drawn)
    {
        var game = Start(new Do("Victim"));
        var victim = Put(game, Creature("Victim", 3, 3), mine ? P0 : P1);
        Cast(game, "Desperate Measures");
        var hand = Hand(game);
        Dies(game, victim);
        Assert.Equal(hand + drawn, Hand(game));
    }

    [Fact]
    public void Yuan_Shaos_Infantry_is_unblockable_for_the_one_combat()
    {
        var game = Start();
        var infantry = Put(game, "Yuan Shao's Infantry");
        Attack(game, infantry);
        Assert.Contains("BeBlocked", Now(game, infantry).Restrictions);
        game.Emit(new CombatEnded());
        game.Emit(new StepBegan(Step.Main2, P0));
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Assert.DoesNotContain("BeBlocked", Now(game, infantry).Restrictions);
    }

    // ---- times and conditions no card named in a test had ----

    static List<ObjectId> Charge(Game game, PlayerId? by = null)
    {
        game.Emit(new StepBegan(Step.DeclareAttackers, by ?? P0));
        typeof(Game).GetMethod("DeclareAttackers", Hidden).Invoke(game, null);
        Settle(game);
        return game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Id).ToList();
    }

    static void UntapStep(Game game, PlayerId player)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.Untap]);
    }

    static void Tap(Game game, ObjectId id)
    {
        game.Emit(new Tapped(id));
        Settle(game);
    }

    static bool MayBlock(Game game, ObjectId blocker, ObjectId attacker)
    {
        var (b, a) = (game.State.Object(blocker), game.State.Object(attacker));
        return (bool)typeof(Game).GetMethod("CanBlock", Hidden).Invoke(null, [Now(game, blocker), Now(game, attacker), b, a])
            && (bool)typeof(Game).GetMethod("RulesAllowBlock", Hidden).Invoke(game, [Now(game, blocker), b, Now(game, attacker), a]);
    }

    static void Bury(Game game, int many, PlayerId? of = null)
    {
        for (var i = 0; i < many; i++)
            Put(game, Creature("Dead " + i), of ?? P0, Zone.Graveyard);
    }

    static CardDefinition Relic(string cost = "{4}") => Thing("Test Relic", cost, "Artifact");

    [Fact]
    public void Skilled_Animator_animates_while_it_stays()
    {
        var game = Start(new Do("Test Relic"));
        var relic = Put(game, Relic(), P0);
        var animator = Enter(game, "Skilled Animator");
        Assert.Equal((true, "5/5"), (Now(game, relic).IsCreature, PT(game, relic)));
        Next(game, P1);
        Assert.True(Now(game, relic).IsCreature);
        Dies(game, animator);
        Assert.False(Now(game, relic).IsCreature);
    }

    [Fact]
    public void Outmaneuver_lets_a_blocked_attacker_hit_the_player()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        var wall = Put(game, Creature("Wall", 0, 5), P1);
        Attack(game, bear);
        Block(game, (wall, bear));
        Cast(game, "Outmaneuver");
        Clash(game);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Possession_Engine_holds_while_you_control_it()
    {
        var game = Start(new Do("Victim"));
        var victim = Put(game, Creature("Victim"), P1);
        var engine = Enter(game, "Possession Engine");
        Next(game, P1);
        Next(game, P0);
        Assert.Equal((P0, true, true), (game.State.Object(victim).Controller, Now(game, victim).Cant("Attack"), Now(game, victim).Cant("Block")));
        Dies(game, engine);
        Assert.Equal((P1, false, false), (game.State.Object(victim).Controller, Now(game, victim).Cant("Attack"), Now(game, victim).Cant("Block")));
    }

    [Fact]
    public void Azor_forbids_instants_in_the_opponents_next_turn_only()
    {
        var game = Start();
        Enter(game, "Azor, the Lawbringer");
        var bolt = Put(game, "Lightning Bolt", P1, Zone.Hand);
        Assert.True(CanCast(game, bolt, P1));
        Next(game, P1);
        Assert.False(CanCast(game, bolt, P1));
        Next(game, P0);
        Assert.True(CanCast(game, bolt, P1));
    }

    [Fact]
    public void Graceful_Antelope_makes_a_plains_until_it_leaves()
    {
        var game = Start(new Do("Mountain"));
        var antelope = Put(game, "Graceful Antelope");
        var land = Put(game, "Mountain", P1);
        Hit(game, antelope, P1, 1);
        Next(game, P1);
        Next(game, P0);
        Assert.Equal(["Plains"], Now(game, land).Subtypes);
        Dies(game, antelope);
        Assert.Equal(["Mountain"], Now(game, land).Subtypes);
    }

    [Fact]
    public void Combine_Guildmage_gives_counters_to_what_enters_this_turn()
    {
        var game = Start();
        Use(game, Put(game, "Combine Guildmage"), "enters");
        Assert.Equal(1, Counters(game, Cast(game, Bear)));
        Assert.Equal(0, Counters(game, Put(game, Bear, P1)));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal(0, Counters(game, Cast(game, Bear)));
    }

    [Theory]
    [InlineData("Lightning Bolt", true)]
    [InlineData("Test Bear", false)]
    public void Nivix_offers_an_instant_until_your_next_turn(string top, bool offered)
    {
        var game = Start();
        var nivix = Put(game, "Nivix, Aerie of the Firemind");
        var card = Top(game, top == "Test Bear" ? Bear : Named(top));
        Use(game, nivix, "exile");
        Assert.Equal(Zone.Exile, In(game, card));
        Assert.Equal(offered, CanCast(game, card));
        Next(game, P1);
        Assert.Equal(offered, CanCast(game, card));
        Next(game, P0);
        Assert.False(CanCast(game, card));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ogre_Jailbreaker_attacks_with_a_gate(bool gate)
    {
        var game = Start();
        var ogre = Put(game, "Ogre Jailbreaker");
        if (gate) Put(game, Thing("Test Gate", "", "Land") with { Subtypes = ["Gate"] }, P0);
        Assert.Equal(gate, Charge(game).Contains(ogre));
    }

    [Fact]
    public void Xenic_Poltergeist_animates_until_your_next_upkeep()
    {
        var game = Start(new Do("Test Relic"));
        var relic = Put(game, Relic(), P0);
        Use(game, Put(game, "Xenic Poltergeist"));
        Assert.Equal((true, "4/4"), (Now(game, relic).IsCreature, PT(game, relic)));
        Next(game, P1);
        Assert.True(Now(game, relic).IsCreature);
        Next(game, P0, Step.Upkeep);
        Assert.False(Now(game, relic).IsCreature);
    }

    [Fact]
    public void Single_Combat_bars_creatures_through_your_next_turn()
    {
        var game = Start(new Do("Keep"), new Do("Keep"));
        var kept = Put(game, Creature("Keep"), P0);
        var gone = Put(game, Bear, P0);
        Cast(game, "Single Combat");
        Assert.Equal("Battlefield,Graveyard", Zones(game, kept, gone));
        var (mine, theirs) = (Put(game, Bear, P0, Zone.Hand), Put(game, Bear, P1, Zone.Hand));
        Next(game, P1);
        Assert.False(CanCast(game, theirs, P1));
        Next(game, P0);
        Assert.False(CanCast(game, mine));
        Next(game, P1);
        Assert.True(CanCast(game, theirs, P1));
    }

    [Fact]
    public void Exponential_Growth_doubles_x_times()
    {
        var game = Start(new Do("Test Bear", number: 3));
        var bear = Put(game, Bear, P0);
        Cast(game, "Exponential Growth");
        Assert.Equal(16, Now(game, bear).Power);
        Next(game, P1);
        Assert.Equal(2, Now(game, bear).Power);
    }

    [Fact]
    public void Azure_Beastbinder_strips_until_your_next_turn()
    {
        var game = Start(new Do("Woolly Razorback"));
        var hog = Put(game, "Woolly Razorback", P1);
        Attack(game, Put(game, "Azure Beastbinder"));
        Assert.Equal(("2/2", false), (PT(game, hog), Has(game, hog, "Defender")));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, hog));
        Next(game, P0);
        Assert.Equal(("7/7", false), (PT(game, hog), false));
    }

    [Fact]
    public void Midnight_Mangler_is_a_creature_in_others_turns()
    {
        var game = Start();
        var mangler = Put(game, "Midnight Mangler");
        Assert.False(Now(game, mangler).IsCreature);
        Next(game, P1);
        Assert.True(Now(game, mangler).IsCreature);
    }

    [Fact]
    public void Ascent_of_the_Worthy_sends_damage_to_the_chosen_until_your_next_turn()
    {
        var game = Start(new Do("Shield"));
        var shield = Put(game, Creature("Shield", 1, 9), P0);
        var bear = Put(game, Bear, P0);
        Enter(game, "Ascent of the Worthy");
        var source = Put(game, Creature("Foe", 1, 1), P1);
        Next(game, P1);
        Hit(game, source, bear, 1);
        Assert.Equal((0, 1), (game.State.Object(bear).Damage, game.State.Object(shield).Damage));
        Next(game, P0);
        Hit(game, source, bear, 1);
        Assert.Equal(1, game.State.Object(bear).Damage);
    }

    [Fact]
    public void Song_of_Freyalise_gives_mana_until_your_next_turn()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        int Mine() => Characteristics.AbilitiesOf(game.State, game.State.Object(bear)).Count(x => x is ActivatedAbility);
        Enter(game, "Song of Freyalise");
        Assert.Equal(1, Mine());
        Next(game, P1);
        Assert.Equal(1, Mine());
        Next(game, P0, Step.Untap);
        Assert.Equal(0, Mine());
    }

    [Fact]
    public void Doorman_bars_small_blockers_and_walls_for_the_turn()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0);
        var (small, large, wall) = (Put(game, Bear, P1), Put(game, Creature("Large", 3, 3), P1), Put(game, Creature("Rampart", 5, 5, "Wall"), P1));
        Use(game, Put(game, "Doorman"));
        Assert.Equal((false, true, false), (MayBlock(game, small, mine), MayBlock(game, large, mine), MayBlock(game, wall, mine)));
        Next(game, P1);
        Assert.True(MayBlock(game, small, mine));
    }

    [Fact]
    public void Immovable_Rod_holds_while_tapped()
    {
        var game = Start(new Do("Woolly Razorback"));
        var hog = Put(game, "Woolly Razorback", P1);
        var rod = Put(game, "Immovable Rod");
        Use(game, rod);
        Next(game, P1);
        Assert.Equal((true, true, false), (Now(game, hog).Cant("Attack"), Now(game, hog).Cant("Block"), Has(game, hog, "Defender")));
        game.Emit(new Untapped(rod));
        Settle(game);
        Assert.Equal((false, true), (Now(game, hog).Cant("Block"), Has(game, hog, "Defender")));
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(4, 1)]
    public void Wilderland_Scrounger_needs_four_power(int power, int counters)
    {
        var game = Start();
        var other = Put(game, Creature("Other", power, power), P0);
        var scrounger = Put(game, "Wilderland Scrounger");
        if (Now(game, scrounger).Power >= 4) return;
        Attack(game, scrounger);
        Assert.Equal(counters, Counters(game, other));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Thran_Vigil_heeds_your_turn_only(bool mine, int counters)
    {
        var game = Start(new Do("Test Bear"));
        Put(game, "Thran Vigil");
        var bear = Put(game, Bear, P0);
        var dead = Put(game, Creature("Dead"), P0, Zone.Graveyard);
        if (!mine) Next(game, P1);
        game.MoveToZone(dead, Zone.Exile);
        Settle(game);
        Assert.Equal(counters, Counters(game, bear));
    }

    [Fact]
    public void Battle_Cry_strengthens_blockers_this_turn_only()
    {
        var game = Start();
        Cast(game, "Battle Cry");
        var (mine, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
        Attack(game, mine);
        Block(game, (theirs, mine));
        Assert.Equal(("2/2", "2/3"), (PT(game, mine), PT(game, theirs)));
        Next(game, P1);
        Attack(game, theirs);
        Block(game, (mine, theirs));
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Flourishing_Defenses_heeds_minus_counters_only()
    {
        var game = Start();
        Put(game, "Flourishing Defenses");
        var big = Put(game, Creature("Big", 5, 5), P1);
        Count(game, big, "+1/+1", 1);
        Assert.Empty(Tokens(game));
        Count(game, big, "-1/-1", 2);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Phantasmal_Mount_and_its_rider_fall_together(bool mountFirst)
    {
        var game = Start(new Do("Test Bear"));
        var (bear, mount) = (Put(game, Bear, P0), Put(game, "Phantasmal Mount"));
        Use(game, mount);
        Assert.Equal("3/3", PT(game, bear));
        Dies(game, mountFirst ? mount : bear);
        Assert.Equal("Graveyard,Graveyard", Zones(game, bear, mount));
    }

    [Fact]
    public void Silverfur_Partisan_heeds_each_wolf_targeted_by_an_instant()
    {
        var game = Start(new Do("Silverfur Partisan|Pup"));
        Put(game, "Silverfur Partisan");
        Put(game, Creature("Pup", 3, 9, "Wolf"), P0);
        Cast(game, "Giant Growth");
        Assert.Single(Tokens(game));
        Cast(game, "Holy Strength");
        Assert.Single(Tokens(game));
        Cast(game, "Twinstrike", P0);
        Assert.Equal(3, Tokens(game).Count);
    }

    [Fact]
    public void Tunnel_Ignus_strikes_at_the_second_land()
    {
        var game = Start();
        Put(game, "Tunnel Ignus");
        Enter(game, "Forest", P0);
        Enter(game, "Forest", P0);
        Enter(game, "Forest", P1);
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        Enter(game, "Forest", P1);
        Assert.Equal((20, 17), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 22)]
    [InlineData(false, 20)]
    public void Vigorous_Charge_gains_life_only_kicked(bool kicked, int life)
    {
        var game = Start(new Do("Test Bear", yes: kicked, number: kicked ? 1 : 0));
        var bear = Put(game, Bear, P0);
        Cast(game, "Vigorous Charge");
        Hit(game, bear, P1, 2);
        Assert.Equal(life, Life(game));
        Next(game, P1);
        Hit(game, bear, P1, 2);
        Assert.Equal(life, Life(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Furious_Forebear_returns_from_the_graveyard_only(bool buried)
    {
        var game = Start();
        var forebear = Put(game, "Furious Forebear", P0, buried ? Zone.Graveyard : Zone.Battlefield);
        Mana(game);
        Dies(game, Put(game, Bear, P0));
        Assert.Equal(buried ? Zone.Hand : Zone.Battlefield, In(game, forebear));
    }

    [Fact]
    public void Moonstone_Harbinger_heeds_life_in_your_turn_once()
    {
        var game = Start();
        var bat = Put(game, "Moonstone Harbinger");
        var power = Now(game, bat).Power;
        game.Emit(new LifeChanged(P0, -1, "test"));
        Settle(game);
        game.Emit(new LifeChanged(P0, 1, "test"));
        Settle(game);
        Assert.Equal(power + 1, Now(game, bat).Power);
        Next(game, P1);
        game.Emit(new LifeChanged(P0, 1, "test"));
        Settle(game);
        Assert.Equal(power, Now(game, bat).Power);
    }

    [Fact]
    public void Vogar_counts_deaths_in_your_turn_then_draws()
    {
        var game = Start();
        var vogar = Put(game, "Vogar, Necropolis Tyrant");
        Dies(game, Put(game, Bear, P1));
        Dies(game, Put(game, Token(), P1));
        Next(game, P1);
        Dies(game, Put(game, Bear, P1));
        Assert.Equal(2, Counters(game, vogar));
        var hand = Hand(game);
        Dies(game, vogar);
        Assert.Equal(hand + 2, Hand(game));
    }

    [Fact]
    public void Shield_Mare_gains_for_entering_and_for_their_spells()
    {
        var game = Start(new Do("Shield Mare"), new Do("Shield Mare"));
        Enter(game, "Shield Mare");
        Assert.Equal(23, Life(game));
        Cast(game, "Giant Growth");
        Assert.Equal(23, Life(game));
        Cast(game, "Giant Growth", P1);
        Assert.Equal(26, Life(game));
    }

    [Fact]
    public void Barreling_Attack_counts_the_blockers()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0);
        Cast(game, "Barreling Attack");
        var (one, two) = (Put(game, Bear, P1), Put(game, Bear, P1));
        Attack(game, mine);
        Block(game, (one, mine), (two, mine));
        Assert.Equal("4/4", PT(game, mine));
    }

    [Fact]
    public void Fugitive_Druid_draws_for_an_aura_only()
    {
        var game = Start(new Do("Fugitive Druid"));
        Put(game, "Fugitive Druid");
        var hand = Hand(game);
        Cast(game, "Giant Growth");
        Assert.Equal(hand, Hand(game));
        Cast(game, "Holy Strength");
        Assert.Equal(hand + 1, Hand(game));
    }

    [Fact]
    public void Hunters_Insight_draws_that_many_this_turn()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        Cast(game, "Hunter's Insight");
        var hand = Hand(game);
        Hit(game, bear, P1, 3);
        Assert.Equal(hand + 3, Hand(game));
        Next(game, P1);
        Hit(game, bear, P1, 3);
        Assert.Equal(hand + 3, Hand(game));
    }

    [Fact]
    public void Jovens_Ferrets_tap_what_blocked_them()
    {
        var game = Start();
        var (ferrets, bear) = (Put(game, "Joven's Ferrets"), Put(game, Bear, P0));
        var (one, two) = (Put(game, Bear, P1), Put(game, Bear, P1));
        Attack(game, ferrets, bear);
        Assert.Equal("1/3", PT(game, ferrets));
        Block(game, (one, ferrets), (two, bear));
        Begin(game, Step.EndCombat);
        Assert.Equal((true, false), (game.State.Object(one).Tapped, game.State.Object(two).Tapped));
        UntapStep(game, P1);
        Assert.True(game.State.Object(one).Tapped);
    }

    [Fact]
    public void Pure_Intentions_returns_what_their_spell_discards()
    {
        var game = Start(null, new Do("P0"));
        Next(game, P1);
        Cast(game, "Pure Intentions");
        var (one, two) = (Put(game, Bear, P0, Zone.Hand), Put(game, Bear, P0, Zone.Hand));
        foreach (var other in game.State.Player(P0).Hand.Where(x => x != one && x != two).ToList())
            game.MoveToZone(other, Zone.Library);
        Cast(game, "Mind Rot", P1);
        Assert.Equal("Hand,Hand", Zones(game, one, two));
    }

    [Fact]
    public void Midnight_Clock_strikes_at_the_twelfth_counter()
    {
        var game = Start();
        var clock = Put(game, "Midnight Clock");
        var dead = Put(game, Bear, P0, Zone.Graveyard);
        Count(game, clock, "hour", 11);
        Assert.Equal(Zone.Battlefield, In(game, clock));
        Begin(game, Step.Upkeep, P0);
        Assert.Equal((Zone.Exile, 7), (In(game, clock), Hand(game)));
        Assert.NotEqual(Zone.Graveyard, In(game, dead));
    }

    [Fact]
    public void Saffi_returns_what_dies_this_turn_to_your_graveyard()
    {
        foreach (var mine in new[] { true, false })
        {
            var game = Start(new Do("Victim"));
            var victim = Put(game, Creature("Victim"), mine ? P0 : P1);
            Use(game, Put(game, "Saffi Eriksdotter"));
            Dies(game, victim);
            Assert.Equal(mine ? Zone.Battlefield : Zone.Graveyard, In(game, victim));
        }
    }

    [Theory]
    [InlineData("Dinosaur", true)]
    [InlineData("Bear", false)]
    public void Burning_Sun_Cavalry_needs_a_dinosaur(string type, bool grows)
    {
        var game = Start();
        var cavalry = Put(game, "Burning Sun Cavalry");
        Put(game, Creature("Friend", type: type), P0);
        var power = Now(game, cavalry).Power;
        Attack(game, cavalry);
        Assert.Equal(power + (grows ? 1 : 0), Now(game, cavalry).Power);
    }

    [Fact]
    public void Encumbered_Reejerey_sheds_a_counter_while_it_has_one()
    {
        var game = Start();
        var merfolk = Enter(game, "Encumbered Reejerey");
        Assert.Equal(3, Counters(game, merfolk, "-1/-1"));
        for (var i = 0; i < 4; i++)
        {
            Tap(game, merfolk);
            game.Emit(new Untapped(merfolk));
        }
        Assert.Equal(0, Counters(game, merfolk, "-1/-1"));
    }

    [Fact]
    public void Crawling_Infestation_heeds_creature_cards_in_your_turn_once()
    {
        var game = Start();
        Put(game, "Crawling Infestation");
        Put(game, Bear, P0, Zone.Graveyard);
        Settle(game);
        Put(game, Bear, P0, Zone.Graveyard);
        Settle(game);
        Assert.Single(Tokens(game));
        Next(game, P1);
        Put(game, Bear, P0, Zone.Graveyard);
        Settle(game);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Orcish_Bowmasters_spares_the_first_draw_of_a_draw_step()
    {
        var game = Start(new Do("P1"));
        Enter(game, "Orcish Bowmasters");
        Assert.Equal(19, Life(game, P1));
        Next(game, P1, Step.Upkeep);
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.Draw]);
        Settle(game);
        Assert.Equal(19, Life(game, P1));
        game.Draw(P1, 1);
        Settle(game);
        Assert.Equal(18, Life(game, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Draw(P1, 1);
        Settle(game);
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Foe_liage_heeds_lands_in_your_turn()
    {
        var game = Start();
        var plant = Put(game, "Foe-liage");
        Enter(game, "Forest", P0);
        Enter(game, "Forest", P1);
        Next(game, P1);
        Enter(game, "Forest", P1);
        Assert.Equal(2, Counters(game, plant));
    }

    [Fact]
    public void Hercules_grows_by_the_first_damage_each_turn()
    {
        var game = Start();
        var hero = Put(game, "Hercules, Olympian Hero");
        var foe = Put(game, Bear, P1);
        Hit(game, foe, hero, 1);
        Hit(game, foe, hero, 2);
        Assert.Equal(1, Counters(game, hero));
        Next(game, P1);
        Hit(game, foe, hero, 2);
        Assert.Equal(3, Counters(game, hero));
    }

    [Fact]
    public void Illusory_Angel_needs_another_spell()
    {
        var game = Start();
        var angel = Put(game, "Illusory Angel", P0, Zone.Hand);
        Assert.False(CanCast(game, angel));
        Cast(game, Bear);
        Assert.True(CanCast(game, angel));
        Next(game, P1);
        Next(game, P0);
        Assert.False(CanCast(game, angel));
    }

    [Fact]
    public void Surveillance_Phantasm_attacks_once_you_surveiled()
    {
        var game = Start();
        var phantasm = Put(game, "Surveillance Phantasm");
        Assert.Empty(Charge(game));
        game.Emit(new StepBegan(Step.Main1, P0));
        Use(game, phantasm);
        Assert.Contains(phantasm, Charge(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Curious_Obsession_stays_if_you_attacked(bool attacked)
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        var aura = Cast(game, "Curious Obsession");
        if (attacked) Attack(game, bear);
        Begin(game, Step.End);
        Assert.Equal(attacked ? Zone.Battlefield : Zone.Graveyard, In(game, aura));
    }

    [Fact]
    public void Whirling_Dervish_counts_damage_to_an_opponent()
    {
        var game = Start();
        var (dervish, wall) = (Put(game, "Whirling Dervish"), Put(game, Creature("Wall", 0, 9), P1));
        Hit(game, dervish, wall, 1);
        Begin(game, Step.End);
        Assert.Equal(0, Counters(game, dervish));
        Hit(game, dervish, P1, 1);
        Begin(game, Step.End);
        Assert.Equal(1, Counters(game, dervish));
    }

    [Fact]
    public void First_Response_heeds_life_lost_last_turn()
    {
        var game = Start();
        Put(game, "First Response");
        game.Emit(new LifeChanged(P0, -1, "test"));
        Begin(game, Step.Upkeep);
        Assert.Empty(Tokens(game));
        Next(game, P1, Step.Upkeep);
        Assert.Single(Tokens(game));
        Next(game, P0, Step.Upkeep);
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData(true, 24)]
    [InlineData(false, 20)]
    public void Fyndhorn_Druid_heeds_being_blocked(bool blocked, int life)
    {
        var game = Start();
        var druid = Put(game, "Fyndhorn Druid");
        var wall = Put(game, Creature("Wall", 0, 9), P1);
        Attack(game, druid);
        if (blocked) Block(game, (wall, druid));
        Dies(game, druid);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Heat_Stroke_destroys_both_sides_of_a_block()
    {
        var game = Start();
        Put(game, "Heat Stroke");
        var (one, two, wall) = (Put(game, Bear, P0), Put(game, Bear, P0), Put(game, Creature("Wall", 0, 9), P1));
        Attack(game, one, two);
        Block(game, (wall, one));
        Begin(game, Step.EndCombat);
        Assert.Equal("Graveyard,Battlefield,Graveyard", Zones(game, one, two, wall));
    }

    [Fact]
    public void Ephara_draws_for_another_creature_last_turn()
    {
        var game = Start();
        Put(game, "Ephara, God of the Polis");
        Next(game, P1, Step.Upkeep);
        Next(game, P0, Step.Upkeep);
        var hand = Hand(game);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(hand, Hand(game));
        Enter(game, "Foe-liage");
        Dies(game, Put(game, Token(), P1));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(hand + 1, Hand(game));
    }

    [Fact]
    public void Ephara_counts_a_token_gone_since()
    {
        var game = Start();
        Put(game, "Ephara, God of the Polis");
        Next(game, P1, Step.Upkeep);
        Next(game, P0, Step.Upkeep);
        var hand = Hand(game);
        Dies(game, Put(game, Token(), P0));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(hand + 1, Hand(game));
    }

    [Fact]
    public void Luminarch_Ascension_counts_quiet_turns()
    {
        var game = Start();
        var ascension = Put(game, "Luminarch Ascension");
        Next(game, P1, Step.End);
        Assert.Equal(1, Counters(game, ascension, "quest"));
        Next(game, P0, Step.End);
        Assert.Equal(1, Counters(game, ascension, "quest"));
        Next(game, P1);
        game.Emit(new LifeChanged(P0, -1, "test"));
        Begin(game, Step.End, P1);
        Assert.Equal(1, Counters(game, ascension, "quest"));
    }

    [Fact]
    public void Mercadian_Atlas_draws_with_no_land_played()
    {
        foreach (var played in new[] { true, false })
        {
            var game = Start();
            Put(game, "Mercadian Atlas");
            var land = Put(game, "Forest", P0, Zone.Hand);
            game.Emit(new PriorityGiven(P0));
            if (played) game.Take(new PlayLand(land), P0);
            var hand = Hand(game);
            Begin(game, Step.End);
            Assert.Equal(hand + (played ? 0 : 1), Hand(game));
        }
    }

    [Fact]
    public void Viashino_Bey_brings_the_others_along()
    {
        var game = Start(new Do("Viashino Bey", few: true));
        var (bey, bear) = (Put(game, "Viashino Bey"), Put(game, Bear, P0));
        Assert.Empty(Charge(game));
        var second = Start(new OnlyNamed("Viashino Bey"));
        (bey, bear) = (Put(second, "Viashino Bey"), Put(second, Bear, P0));
        Assert.Equal([bey, bear], Charge(second).OrderBy(x => x.Value));
    }

    /// <summary>Attacks with the creature named and no other, if it may.</summary>
    sealed class OnlyNamed(string name) : IDecisionMaker
    {
        readonly Do _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseAttackers attackers ? DecisionResponse.Of(attackers.Candidates.Where(x => state.Object(x).Card.Name == name)) : _rest.Decide(state, decision);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Marauding_Maulhorn_must_attack_without_an_advocate(bool advocate)
    {
        var game = Start(new Do(few: true));
        var beast = Put(game, "Marauding Maulhorn");
        if (advocate) Put(game, Creature("Advocate of the Beast"), P0);
        Assert.Equal(!advocate, Charge(game).Contains(beast));
    }

    [Theory]
    [InlineData(6, false)]
    [InlineData(7, true)]
    public void Otarian_Juggernaut_must_attack_at_threshold(int dead, bool attacks)
    {
        var game = Start(new Do(few: true));
        var juggernaut = Put(game, "Otarian Juggernaut");
        Bury(game, dead);
        Assert.Equal(attacks, Charge(game).Contains(juggernaut));
    }

    [Fact]
    public void Storrev_returns_what_did_not_die_this_combat()
    {
        var game = Start(new Do("Late|Early"));
        var storrev = Put(game, "Storrev, Devkarin Lich");
        var early = Put(game, Creature("Early"), P0, Zone.Graveyard);
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Attack(game, storrev);
        var late = Put(game, Creature("Late"), P0);
        Dies(game, late);
        Hit(game, storrev, P1, 5);
        Assert.Equal("Hand,Graveyard", Zones(game, early, late));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Inferno_Hellion_goes_home_if_it_attacked(bool attacked)
    {
        var game = Start();
        var hellion = Put(game, "Inferno Hellion");
        if (attacked) Attack(game, hellion);
        Begin(game, Step.End);
        Assert.Equal(attacked ? Zone.Library : Zone.Battlefield, In(game, hellion));
    }

    [Fact]
    public void Tangle_Kelp_holds_what_attacked_last_turn()
    {
        var game = Start(new Do("Victim"));
        var victim = Put(game, Creature("Victim"), P1);
        Cast(game, "Tangle Kelp");
        Assert.True(game.State.Object(victim).Tapped);
        UntapStep(game, P1);
        Assert.False(game.State.Object(victim).Tapped);
        Attack(game, victim);
        UntapStep(game, P0);
        UntapStep(game, P1);
        Assert.True(game.State.Object(victim).Tapped);
        UntapStep(game, P0);
        UntapStep(game, P1);
        Assert.False(game.State.Object(victim).Tapped);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Walking_Dream_stays_tapped_before_two_creatures(int theirs, bool tapped)
    {
        var game = Start();
        var dream = Put(game, "Walking Dream");
        for (var i = 0; i < theirs; i++) Put(game, Bear, P1);
        Tap(game, dream);
        UntapStep(game, P0);
        Assert.Equal(tapped, game.State.Object(dream).Tapped);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Winters_Rest_needs_another_snow_permanent(bool snow)
    {
        var game = Start(new Do("Victim"));
        var victim = Put(game, Creature("Victim"), P1);
        Cast(game, "Winter's Rest");
        if (snow) Put(game, Relic() with { Supertypes = ["Snow"] }, P0);
        UntapStep(game, P1);
        Assert.Equal(snow, game.State.Object(victim).Tapped);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Stunning_Strike_holds_what_is_not_legendary(bool legendary)
    {
        var game = Start(new Do("Victim"));
        var victim = Put(game, Creature("Victim") with { Supertypes = legendary ? ["Legendary"] : [] }, P1);
        Attack(game, Put(game, Bear, P0));
        Cast(game, "Stunning Strike");
        Assert.True(game.State.Object(victim).Tapped);
        UntapStep(game, P1);
        Assert.Equal(!legendary, game.State.Object(victim).Tapped);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Veteran_Bodyguard_takes_unblocked_damage_untapped(bool tapped)
    {
        var game = Start();
        var guard = Put(game, "Veteran Bodyguard");
        if (tapped) Tap(game, guard);
        var foe = Put(game, Creature("Foe", 3, 3), P1);
        Next(game, P1);
        Attack(game, foe);
        Block(game);
        Clash(game);
        Assert.Equal(tapped ? (17, 0) : (20, 3), (Life(game), game.State.Object(guard).Damage));
    }

    [Fact]
    public void Skill_Borrower_has_the_abilities_of_the_top_card()
    {
        var game = Start(new Do("P1"));
        var borrower = Put(game, "Skill Borrower");
        Mana(game);
        Assert.Empty(Abilities(game, borrower));
        Top(game, "Combine Guildmage");
        Assert.NotEmpty(Abilities(game, borrower));
    }

    [Theory]
    [InlineData("Goblin", true)]
    [InlineData("Human", false)]
    public void Conspicuous_Snoop_has_the_abilities_of_a_goblin_on_top(string type, bool has)
    {
        var game = Start(new Do("P1"));
        var snoop = Put(game, "Conspicuous Snoop");
        Top(game, Named("Combine Guildmage") with { Subtypes = [type] });
        Mana(game);
        Assert.Equal(has, Abilities(game, snoop).Count > 0);
    }

    [Fact]
    public void Centaur_Omenreader_cheapens_creatures_while_tapped()
    {
        var game = Start();
        var centaur = Put(game, "Centaur Omenreader");
        var big = Put(game, Creature("Big", 5, 5, cost: "{8}"), P0, Zone.Hand);
        Assert.Equal((false, true), (Six(), Tapped()));
        bool Six()
        {
            game.Emit(new PoolEmptied(P0));
            for (var i = 0; i < 6; i++) game.Emit(new ManaAdded(P0, Color.Red, 1));
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == big);
        }
        bool Tapped()
        {
            Tap(game, centaur);
            return Six();
        }
    }

    [Fact]
    public void Dearly_Departed_blesses_humans_from_the_graveyard()
    {
        var game = Start();
        var spirit = Put(game, "Dearly Departed");
        Assert.Equal(0, Counters(game, Put(game, Creature("Human A", type: "Human"), P0)));
        Dies(game, spirit);
        Assert.Equal((1, 0, 0), (Counters(game, Put(game, Creature("Human B", type: "Human"), P0)), Counters(game, Put(game, Bear, P0)), Counters(game, Put(game, Creature("Human C", type: "Human"), P1))));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public void Quest_for_Renewal_untaps_in_their_untap_step(int quests)
    {
        var game = Start(new Do(yes: false));
        Count(game, Put(game, "Quest for Renewal"), "quest", quests);
        var bear = Put(game, Bear, P0);
        Tap(game, bear);
        UntapStep(game, P1);
        Assert.Equal(quests < 4, game.State.Object(bear).Tapped);
    }

    [Fact]
    public void Wardscale_Dragon_silences_the_defender_while_attacking()
    {
        var game = Start();
        var dragon = Put(game, "Wardscale Dragon");
        var bolt = Put(game, "Lightning Bolt", P1, Zone.Hand);
        Assert.True(CanCast(game, bolt, P1));
        Attack(game, dragon);
        Assert.False(CanCast(game, bolt, P1));
        Assert.True(CanCast(game, Put(game, "Lightning Bolt", P0, Zone.Hand)));
    }

    [Fact]
    public void Woolly_Razorback_deals_no_combat_damage_while_frozen()
    {
        var game = Start();
        var hog = Enter(game, "Woolly Razorback");
        Hit(game, hog, P1, 7);
        Assert.Equal((20, true), (Life(game, P1), Has(game, hog, "Defender")));
        Count(game, hog, "ice", -3);
        Hit(game, hog, P1, 7);
        Assert.Equal((13, false), (Life(game, P1), Has(game, hog, "Defender")));
    }

    [Fact]
    public void The_Tarrasque_has_haste_only_if_cast()
    {
        var game = Start();
        Assert.False(Has(game, Put(game, "The Tarrasque"), "Haste"));
        var other = Start();
        Assert.True(Has(other, Cast(other, "The Tarrasque"), "Haste"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Vampire_Socialite_blesses_vampires_after_a_loss(bool lost)
    {
        var game = Start();
        var here = Put(game, Creature("Vampire A", type: "Vampire"), P0);
        if (lost) game.Emit(new LifeChanged(P1, -1, "test"));
        Enter(game, "Vampire Socialite");
        Assert.Equal((lost ? 1 : 0, lost ? 1 : 0, 0), (Counters(game, here), Counters(game, Put(game, Creature("Vampire B", type: "Vampire"), P0)), Counters(game, Put(game, Creature("Vampire C", type: "Vampire"), P1))));
        Next(game, P1);
        Assert.Equal(0, Counters(game, Put(game, Creature("Vampire D", type: "Vampire"), P0)));
    }

    [Theory]
    [InlineData(true, 14)]
    [InlineData(false, 17)]
    public void Solid_Footing_uses_toughness_with_vigilance(bool vigilant, int life)
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine", 2, 5) with { Keywords = vigilant ? ["Vigilance"] : [] }, P0);
        Cast(game, "Solid Footing");
        Attack(game, mine);
        Block(game);
        Clash(game);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Mathas_bounty_lasts_with_the_counter()
    {
        foreach (var kept in new[] { true, false })
        {
            var game = Start(new Do("Victim"));
            var victim = Put(game, Creature("Victim", 3, 3), P1);
            Put(game, "Mathas, Fiend Seeker");
            Begin(game, Step.End);
            Assert.Equal(1, Counters(game, victim, "bounty"));
            if (!kept) Count(game, victim, "bounty", -1);
            var hand = Hand(game);
            Dies(game, victim);
            Assert.Equal(kept ? (hand + 1, 22, 20) : (hand, 20, 20), (Hand(game), Life(game), Life(game, P1)));
        }
    }

    [Fact]
    public void Minas_Morgul_makes_a_wraith_while_the_counter_stays()
    {
        var game = Start(new Do("Victim"));
        var (victim, land) = (Put(game, Creature("Victim", 3, 3), P1), Put(game, "Minas Morgul, Dark Fortress"));
        game.Emit(new Untapped(land));
        Use(game, land, "shadow");
        Next(game, P1);
        Assert.Contains("Wraith", Now(game, victim).Subtypes);
        Count(game, victim, "shadow", -1);
        Assert.DoesNotContain("Wraith", Now(game, victim).Subtypes);
    }

    [Fact]
    public void Confounding_Conundrum_returns_a_land_at_the_second()
    {
        var game = Start();
        Enter(game, "Confounding Conundrum");
        Enter(game, "Forest", P1);
        Assert.Equal(1, On(game, "Forest", P1));
        Enter(game, "Forest", P1);
        Assert.Equal(1, On(game, "Forest", P1));
    }

    [Fact]
    public void Fathom_Mage_draws_for_each_counter()
    {
        var game = Start();
        var mage = Put(game, "Fathom Mage");
        var hand = Hand(game);
        Count(game, mage, "+1/+1", 3);
        Assert.Equal(hand + 3, Hand(game));
    }

    [Fact]
    public void Conquerors_Flail_silences_them_in_your_turn_while_attached()
    {
        var game = Start();
        var (flail, bear) = (Put(game, "Conqueror's Flail"), Put(game, Bear, P0));
        var bolt = Put(game, "Lightning Bolt", P1, Zone.Hand);
        Assert.True(CanCast(game, bolt, P1));
        game.Emit(new Attached(flail, bear));
        Assert.False(CanCast(game, bolt, P1));
        Next(game, P1);
        Assert.True(CanCast(game, bolt, P1));
    }

    [Fact]
    public void Elturel_Survivors_counts_the_defenders_lands_while_attacking()
    {
        var game = Start();
        var survivors = Put(game, "Elturel Survivors");
        var power = Now(game, survivors).Power;
        for (var i = 0; i < 3; i++) Put(game, "Forest", P1);
        Put(game, "Forest", P0);
        Assert.Equal(power, Now(game, survivors).Power);
        Attack(game, survivors);
        Assert.Equal(power + 3, Now(game, survivors).Power);
    }

    [Fact]
    public void Caduceus_protects_at_thirty_life()
    {
        var game = Start();
        var (staff, bear) = (Put(game, "Caduceus, Staff of Hermes"), Put(game, Bear, P0));
        var foe = Put(game, Bear, P1);
        game.Emit(new Attached(staff, bear));
        Hit(game, foe, bear, 1);
        Assert.Equal((1, "2/2"), (game.State.Object(bear).Damage, PT(game, bear)));
        game.Emit(new LifeChanged(P0, 10, "test"));
        Hit(game, foe, bear, 1);
        Assert.Equal((1, "7/7", true), (game.State.Object(bear).Damage, PT(game, bear), Has(game, bear, "Indestructible")));
    }

    [Fact]
    public void Quicksilver_gives_flash_while_tapped()
    {
        var game = Start();
        var speedster = Put(game, "Quicksilver, Speedster");
        var bear = Put(game, Bear, P0, Zone.Hand);
        Next(game, P1);
        Assert.False(CanCast(game, bear));
        Tap(game, speedster);
        Assert.True(CanCast(game, bear));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Verge_Rangers_plays_lands_off_the_top_when_behind(int theirs, bool plays)
    {
        var game = Start();
        Put(game, "Verge Rangers");
        Put(game, "Forest", P0);
        for (var i = 0; i < theirs; i++) Put(game, "Forest", P1);
        Assert.Equal(plays, CanCast(game, Top(game, "Mountain")));
    }

    [Theory]
    [InlineData("BBB", 1)]
    [InlineData("BBR", 0)]
    public void Locthwain_Paladin_counts_the_black_mana(string mana, int counters)
    {
        var game = Start();
        var paladin = Put(game, "Locthwain Paladin", P0, Zone.Hand);
        foreach (var c in mana + "R")
            game.Emit(new ManaAdded(P0, c == 'B' ? Color.Black : Color.Red, 1));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == paladin), P0);
        Settle(game);
        Assert.Equal(counters, Counters(game, paladin));
    }

    [Fact]
    public void Force_of_Virtue_is_free_only_in_their_turn()
    {
        var game = Start();
        var force = Put(game, "Force of Virtue", P0, Zone.Hand);
        Put(game, Creature("White", cost: "{W}") , P0, Zone.Hand);
        bool Offered()
        {
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == force);
        }
        Assert.False(Offered());
        Next(game, P1);
        Assert.True(Offered());
    }

    [Fact]
    public void Overzealous_Muscle_heeds_a_crime_in_your_turn()
    {
        foreach (var mine in new[] { true, false })
        {
            var game = Start(new Do("P1"));
            var muscle = Put(game, "Overzealous Muscle");
            if (!mine) Next(game, P1);
            Cast(game, "Lightning Bolt");
            Assert.Equal(mine, Has(game, muscle, "Indestructible"));
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Grim_Repriser_returns_after_noncombat_damage(bool noncombat, bool offered)
    {
        var game = Start();
        var repriser = Put(game, "Grim Repriser", P0, Zone.Graveyard);
        Hit(game, Put(game, Bear, P0), P1, 1, combat: !noncombat);
        Mana(game);
        Assert.Equal(offered, Abilities(game, repriser).Count > 0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Archive_Trap_is_free_after_a_search(bool searched)
    {
        var game = Start();
        var trap = Put(game, "Archive Trap", P0, Zone.Hand);
        if (searched) game.Emit(new LibrarySearched(P1));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(searched, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == trap));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void Spire_Serpent_attacks_with_metalcraft(int relics)
    {
        var game = Start();
        var serpent = Put(game, "Spire Serpent");
        for (var i = 0; i < relics; i++) Put(game, Relic(), P0);
        Assert.Equal(relics == 3, Charge(game).Contains(serpent));
    }

    [Fact]
    public void Animate_Artifact_makes_a_creature_of_its_mana_value()
    {
        var game = Start(new Do("Test Relic"));
        var relic = Put(game, Relic(), P0);
        Cast(game, "Animate Artifact");
        Assert.Equal((true, "4/4"), (Now(game, relic).IsCreature, PT(game, relic)));
    }

    [Fact]
    public void Archangel_of_Tithes_taxes_attackers_untapped()
    {
        foreach (var tapped in new[] { false, true })
        {
            var game = Start(null, new Do(yes: false));
            var angel = Put(game, "Archangel of Tithes");
            if (tapped) Tap(game, angel);
            var foe = Put(game, Bear, P1);
            Next(game, P1);
            Assert.Equal(tapped, Charge(game, P1).Contains(foe));
        }
    }

    [Fact]
    public void Fall_from_Favor_frees_the_monarchs_creature()
    {
        var game = Start(new Do("Victim"));
        var victim = Put(game, Creature("Victim"), P1);
        Cast(game, "Fall from Favor");
        UntapStep(game, P1);
        Assert.True(game.State.Object(victim).Tapped);
        game.Emit(new BecameMonarch(P1));
        UntapStep(game, P0);
        UntapStep(game, P1);
        Assert.False(game.State.Object(victim).Tapped);
    }

    static void Struck(Game game, ObjectId source, ObjectId to, int amount)
    {
        game.DealDamage(source, TargetRef.Of(to), amount, true);
        Settle(game);
    }

    [Theory]
    [InlineData("Dreadwing Scavenger", "2/2", "3/3")]
    [InlineData("Possessed Aven", "3/3", "4/4")]
    public void Threshold_begins_at_seven_cards(string name, string below, string above)
    {
        var game = Start();
        var it = Put(game, name);
        Bury(game, 6);
        Assert.Equal(below, PT(game, it));
        Bury(game, 1);
        Assert.Equal(above, PT(game, it));
        if (name == "Possessed Aven")
            Assert.Equal((true, 1), (Now(game, it).Colors.SetEquals([Color.Black]), Abilities4(game, it)));
        else
            Assert.True(Has(game, it, "Deathtouch"));
    }

    static int Abilities4(Game game, ObjectId it)
    {
        Put(game, Creature("Blue One", cost: "{U}") with { Colors = [Color.Blue] }, P1);
        Mana(game);
        return Abilities(game, it).Count;
    }

    [Theory]
    [InlineData("Geist of the Lonely Vigil")]
    [InlineData("Slithering Shade")]
    [InlineData("Karsus Depthguard")]
    [InlineData("Demon Wall")]
    [InlineData("Expedition Lookout")]
    [InlineData("Platypus-Bear")]
    public void A_defender_attacks_only_under_its_condition(string name)
    {
        foreach (var met in new[] { false, true })
        {
            var game = Start();
            var it = Put(game, name);
            if (name == "Slithering Shade")
                foreach (var card in met ? game.State.Player(P0).Hand.ToList() : [])
                    game.MoveToZone(card, Zone.Library);
            if (name == "Slithering Shade" && !met) Put(game, Bear, P0, Zone.Hand);
            if (met)
                switch (name)
                {
                    case "Geist of the Lonely Vigil":
                        foreach (var type in new[] { "Creature", "Artifact", "Sorcery", "Enchantment" }) Put(game, Thing("Dead " + type, "{1}", type), P0, Zone.Graveyard);
                        break;
                    case "Karsus Depthguard": Count(game, it, "+1/+1", 5); break;
                    case "Demon Wall": Count(game, it, "charge", 1); break;
                    case "Expedition Lookout": Bury(game, 8, P1); break;
                    case "Platypus-Bear": Put(game, Thing("Dead Lesson", "{1}", "Sorcery") with { Subtypes = ["Lesson"] }, P0, Zone.Graveyard); break;
                }
            Assert.Equal(met, Charge(game).Contains(it));
            if (name == "Expedition Lookout")
                Assert.Equal(!met, MayBlock(game, Put(game, Bear, P1), it));
        }
    }

    [Fact]
    public void Defiling_Tears_blackens_and_lends_regeneration_for_the_turn()
    {
        var game = Start(new Do("Victim"));
        var victim = Put(game, Creature("Victim", 3, 3), P0);
        Cast(game, "Defiling Tears");
        Assert.Equal(("4/2", true), (PT(game, victim), Now(game, victim).Colors.SetEquals([Color.Black])));
        Mana(game);
        Assert.Single(Abilities(game, victim));
        Next(game, P1);
        Mana(game);
        Assert.Equal(("3/3", 0, false), (PT(game, victim), Abilities(game, victim).Count, Now(game, victim).Colors.Contains(Color.Black)));
    }

    [Fact]
    public void Aven_Mimeomancer_shapes_while_the_feather_stays()
    {
        var game = Start(new Do("Victim"));
        Put(game, "Aven Mimeomancer");
        var victim = Put(game, Creature("Victim", 5, 5), P1);
        Begin(game, Step.Upkeep);
        Assert.Equal(("3/1", true), (PT(game, victim), Has(game, victim, "Flying")));
        Next(game, P1);
        Assert.Equal("3/1", PT(game, victim));
        Count(game, victim, "feather", -1);
        Assert.Equal(("5/5", false), (PT(game, victim), Has(game, victim, "Flying")));
    }

    [Theory]
    [InlineData("P0", 2)]
    [InlineData("P1", 4)]
    public void Discontinuity_costs_less_only_in_your_turn(string whose, int blue)
    {
        var game = Start();
        if (whose == "P1") Next(game, P1);
        var card = Put(game, "Discontinuity", P0, Zone.Hand);
        // {3}{u}{u}{u}: {1}{u} in your turn.
        game.Emit(new ManaAdded(P0, Color.Blue, 2));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(blue == 2, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tide_Shaper_floods_only_when_kicked_and_only_while_it_stays(bool kicked)
    {
        var game = Start(new Do("Mountain", yes: kicked));
        var land = Put(game, "Mountain", P1);
        var card = Put(game, "Tide Shaper", P0, Zone.Hand);
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        var casts = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == card).ToList();
        game.Take(casts.FirstOrDefault(x => x.ToString().Contains("kick", StringComparison.OrdinalIgnoreCase) == kicked) ?? casts[0], P0);
        Settle(game);
        Assert.Equal(kicked, Now(game, land).Subtypes.Contains("Island"));
        if (!kicked) return;
        Assert.Equal("2/2", PT(game, card));
        Dies(game, card);
        Assert.Contains("Mountain", Now(game, land).Subtypes);
    }

    [Fact]
    public void Mind_Flayer_is_a_creature_only_with_three_of_theirs()
    {
        var game = Start();
        var it = Put(game, "Mind Flayer, the Shadow");
        Assert.False(Now(game, it).IsCreature);
        for (var i = 0; i < 3; i++)
        {
            Assert.False(Now(game, it).IsCreature);
            game.Emit(new ObjectCreated(new GameObject(new ObjectId(game.State.NextObjectId), Bear, P1, P0, Zone.Battlefield)));
        }
        Assert.True(Now(game, it).IsCreature);
    }

    [Fact]
    public void Electryte_burns_its_blockers()
    {
        var game = Start();
        var it = Put(game, "Electryte");
        var (blocker, idle) = (Put(game, Creature("Blocker", 1, 9), P1), Put(game, Creature("Idle", 1, 9), P1));
        Attack(game, it);
        Block(game, (blocker, it));
        Hit(game, it, P1, 3);
        Assert.Equal((3, 0), (game.State.Object(blocker).Damage, game.State.Object(idle).Damage));
    }

    [Fact]
    public void Latullas_Orders_destroys_an_artifact_of_the_player_hit()
    {
        var game = Start(new Do("Wearer"));
        var wearer = Put(game, Creature("Wearer"), P0);
        Cast(game, "Latulla's Orders");
        var (mine, theirs) = (Put(game, Relic(), P0), Put(game, Relic(), P1));
        Attack(game, wearer);
        Hit(game, wearer, P1, 2);
        Assert.Equal("Battlefield,Graveyard", Zones(game, mine, theirs));
    }

    [Fact]
    public void The_Beast_draws_when_a_creature_hits_its_owner()
    {
        var game = Start();
        Put(game, "The Beast, Deathless Prince");
        var stolen = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(stolen, Bear, P1, P0, Zone.Battlefield)));
        var hand = Hand(game);
        Hit(game, Put(game, Bear, P0), P1, 2);
        Assert.Equal(hand, Hand(game));
        Hit(game, stolen, P1, 2);
        Assert.Equal(hand + 1, Hand(game));
    }

    [Fact]
    public void Kraven_draws_only_for_their_strongest()
    {
        var game = Start();
        var kraven = Put(game, "Kraven the Hunter");
        var (small, big) = (Put(game, Creature("Small", 1, 1), P1), Put(game, Creature("Big", 4, 4), P1));
        Put(game, Creature("Mine", 9, 9), P0);
        Dies(game, small);
        Assert.Equal(0, Counters(game, kraven));
        Dies(game, big);
        Assert.Equal(1, Counters(game, kraven));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Zagras_destroys_a_planeswalker_combat_damage_touched(bool combat)
    {
        var game = Start();
        Put(game, "Zagras, Thief of Heartbeats");
        var (bear, walker) = (Put(game, Bear, P0), Put(game, "Jace Beleren", P1));
        Count(game, walker, "loyalty", 9 - Counters(game, walker, "loyalty"));
        game.DealDamage(bear, TargetRef.Of(walker), 1, combat);
        Settle(game);
        Assert.Equal(combat ? Zone.Graveyard : Zone.Battlefield, In(game, walker));
    }

    [Fact]
    public void Bristlebane_Battler_sheds_counters_until_none_are_left()
    {
        var game = Start();
        var it = Enter(game, "Bristlebane Battler");
        Assert.Equal(5, Counters(game, it, "-1/-1"));
        for (var i = 0; i < 6; i++)
        {
            Put(game, Bear, P0);
            Settle(game);
        }
        Assert.Equal(0, Counters(game, it, "-1/-1"));
        Put(game, Bear, P1);
        Count(game, it, "-1/-1", 1);
        Put(game, Bear, P1);
        Settle(game);
        Assert.Equal(1, Counters(game, it, "-1/-1"));
    }

    [Fact]
    public void Bonecache_Overseer_needs_three_cards_gone_or_a_food()
    {
        var game = Start();
        var it = Put(game, "Bonecache Overseer");
        Bury(game, 3);
        var dead = game.State.Player(P0).Graveyard.ToList();
        game.MoveToZone(dead[0], Zone.Exile);
        game.MoveToZone(dead[1], Zone.Exile);
        Assert.Empty(Abilities(game, it));
        game.MoveToZone(dead[2], Zone.Exile);
        Assert.Single(Abilities(game, it));
        Next(game, P0);
        Assert.Empty(Abilities(game, it));
        Sacrifice(game, Put(game, Trinket("Food"), P0));
        Assert.Single(Abilities(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Wilt_in_the_Heat_is_cheaper_once_a_card_left(bool left)
    {
        var game = Start(new Do("Victim"));
        var victim = Put(game, Creature("Victim", 3, 3), P1);
        Bury(game, 1);
        if (left) game.MoveToZone(game.State.Player(P0).Graveyard[0], Zone.Exile);
        var card = Put(game, "Wilt in the Heat", P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        game.Emit(new ManaAdded(P0, Color.White, 1));
        game.Emit(new PriorityGiven(P0));
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card);
        Assert.Equal(left, cast is not null);
        if (!left) return;
        game.Take(cast, P0);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, victim));
    }

    static void Walk(Game game, ObjectId walker, string text)
    {
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == walker && x.Text.Contains(text, StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
    }

    [Fact]
    public void Vraska_destroys_what_hits_her_until_your_next_turn()
    {
        var game = Start();
        var vraska = Put(game, "Vraska the Unseen");
        Count(game, vraska, "loyalty", 20);
        Walk(game, vraska, "[+1]");
        Next(game, P1);
        var (one, two, three) = (Put(game, Bear, P1), Put(game, Bear, P1), Put(game, Bear, P1));
        Hit(game, one, vraska, 1);
        Assert.Equal(Zone.Battlefield, In(game, one));
        Struck(game, two, vraska, 1);
        Assert.Equal(Zone.Graveyard, In(game, two));
        Next(game, P0);
        Struck(game, three, vraska, 1);
        Assert.Equal(Zone.Battlefield, In(game, three));
    }

    [Fact]
    public void Autarch_Mammoth_makes_one_on_attack_only_when_saddled()
    {
        var game = Start();
        var it = Enter(game, "Autarch Mammoth");
        Assert.Single(Tokens(game));
        Attack(game, it);
        Assert.Single(Tokens(game));
        Next(game, P0);
        game.Emit(new Untapped(it));
        Put(game, Creature("Rider", 5, 5), P0);
        game.Take(Abilities(game, it).First(), P0);
        Settle(game);
        Attack(game, it);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Valiant_Rescuer_makes_one_for_the_first_cycling_of_a_turn()
    {
        var game = Start();
        Put(game, "Valiant Rescuer");
        Cycle(game);
        Assert.Single(Tokens(game));
        Cycle(game);
        Assert.Single(Tokens(game));
        Next(game, P0);
        Cycle(game);
        Assert.Equal(2, Tokens(game).Count);
    }

    static void Cycle(Game game)
    {
        var card = Put(game, "Valiant Rescuer", P0, Zone.Hand);
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).First(x => x is not CastSpell && x.ToString().Contains(card.ToString())), P0);
        Settle(game);
    }

    [Fact]
    public void Whispering_Snitch_hears_the_first_surveil_of_a_turn()
    {
        var game = Start();
        Put(game, "Whispering Snitch");
        foreach (var expected in new[] { 19, 19 })
        {
            Cast(game, "Curate");
            Settle(game);
            Assert.Equal(expected, Life(game, P1));
        }
    }

    [Fact]
    public void Niko_returns_the_creature_that_dealt_damage_this_turn()
    {
        var game = Start(new Do("Victim"));
        var niko = Put(game, "Niko Aris");
        Count(game, niko, "loyalty", 5);
        var (victim, other) = (Put(game, Creature("Victim"), P0), Put(game, Bear, P0));
        Walk(game, niko, "[+1]");
        Assert.False(MayBlock(game, Put(game, Bear, P1), victim));
        Hit(game, other, P1, 1);
        Hit(game, victim, P1, 1);
        Assert.Equal("Battlefield,Hand", Zones(game, other, victim));
    }

    [Fact]
    public void Bioessence_Hydra_grows_with_the_loyalty()
    {
        var game = Start();
        var walker = Put(game, "Jace Beleren");
        var loyalty = Counters(game, walker, "loyalty");
        Assert.True(loyalty > 0);
        var hydra = Enter(game, "Bioessence Hydra");
        Assert.Equal(loyalty, Counters(game, hydra));
        Count(game, walker, "loyalty", 2);
        Count(game, walker, "loyalty", -1);
        Assert.Equal(loyalty + 2, Counters(game, hydra));
    }

    [Fact]
    public void Regenerations_Restored_ticks_down_to_an_extra_turn()
    {
        // (Vanishing's sacrifice triggers with it, and which resolves first is its controller's choice: a bot has the exile first, for the turn.)
        var asked = new List<string>();
        var game = Start(new Hearing(new MTGEngine.Agents.Heuristics.HeuristicAgent(1), asked));
        var it = Enter(game, "Regenerations Restored");
        Assert.Equal(12, Counters(game, it, "time"));
        Count(game, it, "time", -3);
        Assert.Equal((21, Zone.Battlefield), (Life(game), In(game, it)));
        Count(game, it, "time", -9);
        Assert.Equal((22, Zone.Exile), (Life(game), In(game, it)));
        Assert.Contains(game.Log, x => x is Note note && note.ToString().Contains("extra turn"));
        Assert.Contains("Regenerations Restored (Vanishing)", asked);
    }

    /// <summary>Writes down the choices among options it's given.</summary>
    sealed class Hearing(IDecisionMaker inner, List<string> asked) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseOne one)
                asked.AddRange(one.Options);
            return inner.Decide(state, decision);
        }
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 17)]
    [InlineData(-1, 17)]
    public void Starseer_Mentor_asks_if_you_gained_or_lost(int change, int theirs)
    {
        var game = Start(null, new Do(yes: false));
        Put(game, "Starseer Mentor");
        if (change != 0) game.Emit(new LifeChanged(P0, change, "Test"));
        Begin(game, Step.End);
        Assert.Equal(theirs, Life(game, P1));
    }

    [Theory]
    [InlineData(false, Zone.Hand)]
    [InlineData(true, Zone.Graveyard)]
    public void Command_the_Stage_returns_after_noncombat_damage_last_turn(bool combat, Zone where)
    {
        var game = Start();
        var card = Put(game, "Command the Stage", P0, Zone.Graveyard);
        Hit(game, Put(game, Bear, P0), P1, 1, combat);
        Begin(game, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, card));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(where, In(game, card));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void Serpent_of_the_Pass_has_flash_with_three_lessons(int lessons)
    {
        var game = Start();
        for (var i = 0; i < lessons; i++)
            Put(game, Thing("Lesson " + i, "{1}", "Sorcery") with { Subtypes = ["Lesson"] }, P0, Zone.Graveyard);
        var card = Put(game, "Serpent of the Pass", P0, Zone.Hand);
        Next(game, P1);
        Assert.Equal(lessons == 3, CanCast(game, card));
    }

    [Theory]
    [InlineData(20, false)]
    [InlineData(8, true)]
    public void Shadow_of_Mortality_costs_the_difference_less(int life, bool can)
    {
        var game = Start();
        game.Emit(new LifeChanged(P0, life - 20 + 0, "Test"));
        var card = Put(game, "Shadow of Mortality", P0, Zone.Hand);
        // {13}{b}{b}: with 8 life {1}{b}{b}.
        game.Emit(new ManaAdded(P0, Color.Black, 3));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(can, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card));
    }

    [Fact]
    public void Descendant_of_Kiyomaro_with_more_cards_than_they_have()
    {
        var game = Start();
        var it = Put(game, "Descendant of Kiyomaro");
        while (Hand(game) > Hand(game, P1)) game.MoveToZone(game.State.Player(P0).Hand[0], Zone.Library);
        while (Hand(game) < Hand(game, P1)) Put(game, Bear, P0, Zone.Hand);
        Assert.Equal("2/3", PT(game, it));
        Hit(game, it, P1, 2);
        Assert.Equal(20, Life(game));
        Put(game, Bear, P0, Zone.Hand);
        Assert.Equal("3/5", PT(game, it));
        Hit(game, it, P1, 2);
        Assert.Equal(23, Life(game));
    }

    [Fact]
    public void Bladeback_Sliver_arms_slivers_with_an_empty_hand()
    {
        var game = Start(new Do("P1"));
        Put(game, "Bladeback Sliver");
        var (sliver, bear) = (Put(game, Creature("Other Sliver", type: "Sliver"), P0), Put(game, Bear, P0));
        Put(game, Bear, P0, Zone.Hand);
        Assert.Empty(Abilities(game, sliver));
        foreach (var card in game.State.Player(P0).Hand.ToList()) game.MoveToZone(card, Zone.Library);
        Assert.Empty(Abilities(game, bear));
        Use(game, sliver);
        Assert.Equal(19, Life(game, P1));
    }

    static List<ObjectId> Blockers(Game game)
    {
        typeof(Game).GetField("_defender", Hidden).SetValue(game, game.State.ActivePlayer == P0 ? P1 : P0);
        game.Emit(new StepBegan(Step.DeclareBlockers, game.State.ActivePlayer));
        typeof(Game).GetMethod("DeclareBlockers", Hidden).Invoke(game, null);
        Settle(game);
        return game.State.Battlefield.Where(x => x.Blocking is not null).Select(x => x.Id).ToList();
    }

    [Theory]
    [InlineData(6, 0)]
    [InlineData(7, 2)]
    public void Stone_Tongue_Basilisk_is_blocked_by_all_at_threshold(int dead, int blockers)
    {
        var game = Start(null, new OnlyNamed("nobody"));
        var it = Put(game, "Stone-Tongue Basilisk");
        Put(game, Bear, P1); Put(game, Bear, P1);
        Bury(game, dead);
        Attack(game, it);
        Assert.Equal(blockers, Blockers(game).Count);
    }

    [Theory]
    [InlineData(6, 0)]
    [InlineData(7, 2)]
    public void Setons_Desire_draws_all_blockers_at_threshold(int dead, int blockers)
    {
        var game = Start(new Do("Wearer"), new OnlyNamed("nobody"));
        var wearer = Put(game, Creature("Wearer", 9, 9), P0);
        Cast(game, "Seton's Desire");
        Assert.Equal("11/11", PT(game, wearer));
        Put(game, Bear, P1); Put(game, Bear, P1);
        Bury(game, dead - game.State.Player(P0).Graveyard.Count);
        Attack(game, wearer);
        Assert.Equal(blockers, Blockers(game).Count);
    }

    [Fact]
    public void Mul_Daya_Channelers_reads_the_top_card()
    {
        var game = Start();
        var it = Put(game, "Mul Daya Channelers");
        Top(game, Bear);
        Assert.Equal(("5/5", 0), (PT(game, it), Abilities(game, it).Count));
        Top(game, "Forest");
        Assert.Equal("2/2", PT(game, it));
        Assert.Contains(Now(game, it).Abilities, x => x is ActivatedAbility { Effect: AddMana });
        Top(game, Relic());
        Assert.Equal("2/2", PT(game, it));
        Assert.DoesNotContain(Now(game, it).Abilities, x => x is ActivatedAbility { Effect: AddMana });
    }

    static void Story(Game game)
    {
        for (var i = 0; i < 3; i++) Put(game, Relic(), P0);
        Settle(game);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dain_taxes_attackers_only_with_a_story(bool story)
    {
        var game = Start();
        Put(game, "Dáin, Lord of the Iron Hills");
        if (story) Story(game);
        Next(game, P1);
        Put(game, Bear, P1);
        Assert.Equal(story ? 0 : 1, Charge(game, P1).Count);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void Bifur_doubles_dwarves_triggers_only_with_a_story(bool story, int counters)
    {
        var game = Start(new Do("Bifur, Melodic Rider"));
        if (story) Story(game);
        var it = Put(game, "Bifur, Melodic Rider");
        Settle(game);
        Assert.Equal(counters, Counters(game, it));
    }

    [Fact]
    public void Captain_Mar_Vell_gives_flash_after_their_spell()
    {
        var game = Start();
        Put(game, "Captain Mar-Vell, Space-Born");
        Next(game, P1);
        var card = Put(game, Bear, P0, Zone.Hand);
        Assert.False(CanCast(game, card));
        Cast(game, "Divination", P1);
        Assert.True(CanCast(game, card));
    }

    [Fact]
    public void Futurist_Operative_is_someone_else_while_tapped()
    {
        var game = Start();
        var (it, foe) = (Put(game, "Futurist Operative"), Put(game, Bear, P1));
        Assert.Equal(("3/4", true), (PT(game, it), MayBlock(game, foe, it)));
        Tap(game, it);
        Assert.Equal(("1/1", false, true, false), (PT(game, it), MayBlock(game, foe, it), Now(game, it).Subtypes.Contains("Citizen"), Now(game, it).Subtypes.Contains("Ninja")));
        Use(game, it);
        Assert.Equal("3/4", PT(game, it));
    }

    [Fact]
    public void Ichor_Synthesizer_at_four_counters()
    {
        var game = Start();
        var (it, foe) = (Put(game, "Ichor Synthesizer"), Put(game, Bear, P1));
        var power = Now(game, it).Power;
        Count(game, it, "oil", 3);
        Assert.Equal((power, true), (Now(game, it).Power, MayBlock(game, foe, it)));
        Cast(game, "Divination");
        Assert.Equal((power + 2, false), (Now(game, it).Power, MayBlock(game, foe, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Pact_Weapon_keeps_you_in_the_game_only_while_attached(bool attached)
    {
        var game = Start();
        var (weapon, bear) = (Put(game, "Pact Weapon"), Put(game, Bear, P0));
        if (attached) game.Emit(new Attached(weapon, bear));
        game.Emit(new LifeChanged(P0, -25, "Test"));
        Settle(game);
        Assert.Equal(!attached, game.State.Over);
    }

    [Fact]
    public void Grond_is_a_creature_in_your_turn_with_an_army()
    {
        var game = Start();
        var it = Put(game, "Grond, the Gatebreaker");
        Assert.False(Now(game, it).IsCreature);
        Put(game, Token("Army", "Army"), P0);
        Assert.True(Now(game, it).IsCreature);
        Next(game, P1);
        Assert.False(Now(game, it).IsCreature);
    }

    [Fact]
    public void Hurl_Through_Hell_lends_the_card_until_the_end_of_your_next_turn()
    {
        var game = Start(new Do("Victim"));
        var victim = Put(game, Creature("Victim", cost: "{G}{G}"), P1);
        Cast(game, "Hurl Through Hell");
        Assert.Equal(Zone.Exile, In(game, victim));
        Next(game, P1);
        Next(game, P0);
        game.Emit(new ManaAdded(P0, Color.Red, 2));
        game.Emit(new PriorityGiven(P0));
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == victim);
        Next(game, P1);
        Next(game, P0);
        Assert.False(CanCast(game, victim));
    }

    [Fact]
    public void PuPu_UFO_has_the_power_of_your_towns_for_the_turn()
    {
        var game = Start();
        var it = Put(game, "PuPu UFO");
        for (var i = 0; i < 3; i++) Put(game, Thing("Town " + i, "", "Land") with { Subtypes = ["Town"] }, P0);
        Use(game, it, "power");
        Assert.Equal("3/4", PT(game, it));
        Next(game, P1);
        Assert.Equal("0/4", PT(game, it));
    }

    [Fact]
    public void Casey_and_Raph_lend_a_free_card_until_that_players_end_step()
    {
        var game = Start(new Do("P0"));
        var top = Top(game, Bear);
        Enter(game, "Casey & Raph, Hotheads");
        Assert.Equal(Zone.Exile, In(game, top));
        game.Emit(new PriorityGiven(P0));
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == top);
        Begin(game, Step.End);
        Next(game, P1);
        Next(game, P0);
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == top);
    }

    [Fact]
    public void Rakish_Revelers_lends_mana_until_it_is_cast_from_exile()
    {
        var game = Start(new Do("Island"));
        var land = Put(game, "Island");
        var card = Put(game, "Rakish Revelers", P0, Zone.Hand);
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == card), P0);
        Settle(game);
        Assert.Equal((Zone.Exile, 2), (In(game, card), ManaKinds(game, land)));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal(2, ManaKinds(game, land));
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 1), (In(game, card), ManaKinds(game, land)));
    }

    static int ManaKinds(Game game, ObjectId land)
    {
        game.Emit(new Untapped(land));
        return Now(game, land).Abilities.OfType<ActivatedAbility>().Any(x => x.ToString().Contains("{r}") || Interpreted(x)) ? 2 : 1;
    }

    static bool Interpreted(ActivatedAbility ability) => ability.Effect is AddMana { Options.Count: > 1 };

    [Fact]
    public void Monk_Class_lends_the_card_after_another_spell()
    {
        var game = Start(new Do(few: true));
        var it = Put(game, "Monk Class");
        for (var i = 0; i < 2; i++)
            Use(game, it, "level");
        var top = Top(game, Bear);
        Begin(game, Step.Upkeep);
        Assert.Equal(Zone.Exile, In(game, top));
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.False(CanCast(game, top));
        Cast(game, "Divination");
        Assert.True(CanCast(game, top));
        Next(game, P1);
        Next(game, P0);
        Assert.False(CanCast(game, top));
        Cast(game, "Divination");
        Assert.True(CanCast(game, top));
    }
}
