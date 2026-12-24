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
}
