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
                    return DecisionResponse.Of(attackers.Candidates);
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

    [Theory(Skip = "fault: token-looked-back")]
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

    [Fact(Skip = "fault: token-looked-back")]
    public void Tragic_Slip_counts_a_token_that_died()
    {
        var game = Start(new Do("Big"));
        var big = Put(game, Creature("Big", 5, 5), P1);
        Dies(game, Put(game, Token(), P0));
        Cast(game, "Tragic Slip");
        Assert.Equal(Zone.Graveyard, In(game, big));
    }

    [Fact(Skip = "fault: token-looked-back")]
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

    [Fact(Skip = "fault: token-looked-back")]
    public void Voidforged_Titan_counts_a_token_that_left()
    {
        var game = Start();
        Put(game, "Voidforged Titan");
        Dies(game, Put(game, Trinket("Treasure"), P1));
        var hand = Hand(game);
        Begin(game, Step.End);
        Assert.Equal((hand + 1, 19), (Hand(game), Life(game)));
    }

    [Fact(Skip = "fault: token-looked-back")]
    public void Furtive_Courier_counts_a_token_sacrificed()
    {
        var game = Start();
        var courier = Put(game, "Furtive Courier");
        Assert.DoesNotContain("BeBlocked", Now(game, courier).Restrictions);
        Sacrifice(game, Put(game, Trinket("Treasure"), P0));
        Assert.Contains("BeBlocked", Now(game, courier).Restrictions);
    }

    [Fact(Skip = "fault: token-looked-back")]
    public void Goblin_Blast_Runner_counts_a_token_sacrificed()
    {
        var game = Start();
        var goblin = Put(game, "Goblin Blast-Runner");
        var before = Now(game, goblin).Power;
        Sacrifice(game, Put(game, Trinket("Treasure"), P0));
        Assert.Equal((before + 2, true), (Now(game, goblin).Power, Has(game, goblin, "Menace")));
    }

    [Fact(Skip = "fault: token-looked-back")]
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

    [Fact(Skip = "fault: token-looked-back")]
    public void Kutzils_Flanker_counts_your_creatures_that_left_not_theirs()
    {
        var game = Start(new Do(says: "for each creature that left"));
        Dies(game, Put(game, Token(), P0));
        game.MoveToZone(Put(game, Bear, P0), Zone.Hand);
        Dies(game, Put(game, Bear, P1));
        Assert.Equal(2, Counters(game, Enter(game, "Kutzil's Flanker")));
    }

    [Fact(Skip = "fault: crime-by-trigger")]
    public void Omenport_Vigilante_counts_a_crime_by_a_triggered_ability()
    {
        var game = Start(new Do("Victim"));
        var vigilante = Put(game, "Omenport Vigilante");
        Put(game, Creature("Victim", 5, 5), P1);
        Assert.False(Has(game, vigilante, "DoubleStrike"));
        Enter(game, "Flametongue Kavu");
        Assert.True(Has(game, vigilante, "DoubleStrike"));
    }

    [Theory(Skip = "fault: cast-while")]
    [InlineData(1, 17)]
    [InlineData(2, 14)]
    public void Pyromancer_Ascension_copies_only_with_two_quest_counters(int quests, int life)
    {
        var game = Start(new Do("P1"));
        Count(game, Put(game, "Pyromancer Ascension"), "quest", quests);
        Cast(game, "Lightning Bolt");
        Assert.Equal(life, Life(game, P1));
    }

    [Theory(Skip = "fault: cast-while")]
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

    [Theory(Skip = "fault: several-targeted")]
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

    [Fact(Skip = "fault: target-by-copy")]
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

    [Fact(Skip = "fault: target-by-copy")]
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

    [Fact(Skip = "fault: blocked-by-effect")]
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

    [Fact(Skip = "fault: caused-by")]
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

    [Fact(Skip = "fault: this-combat")]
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
}
