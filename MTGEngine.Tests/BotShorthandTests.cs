using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using MTGRulesIR.Lowering;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// The bots' own shorthand for the rules, where it had parted from the engine's answer (ConsoleUtility shorthand puts the two side by side over played games):
/// who can attack, who can block whom, who dies, what comes through, what the mana pays for and what a spell is for.
/// </summary>
public sealed class BotShorthandTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    /// <summary>The first player's third turn, hands empty, its creatures able to attack; two of a name are told apart by their order.</summary>
    static Game Board(IEnumerable<string> mine, IEnumerable<string> theirs, IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 40));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), second ?? new PassiveAgent(), 0);
        foreach (var player in new[] { P0, P1 })
            foreach (var card in game.State.Player(player).Hand.ToList())
                game.MoveToZone(card, Zone.Library);
        foreach (var (name, owner) in mine.Select(x => (x, P0)).Concat(theirs.Select(x => (x, P1))))
            Put(game, name == "Beast" ? Beast() : Cards.Named(name), owner);
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        return game;
    }

    static CardDefinition Beast() => CardDefinition.FromToken((TokenSpec)Cards.Named("Toby, Beastie Befriender").Abilities.SelectMany(NodeWalker.Nodes).OfType<CreateTokens>().First().Token);

    static GameObject The(Game game, string name) => game.State.Battlefield.First(x => x.Card.Name.StartsWith(name, StringComparison.Ordinal));

    static string Fight(Game game, string attacker, string blocker) =>
        CombatPlans.Foresee(game.State, The(game, attacker), The(game, blocker)) is var x && !x.Blocks ? "no block"
            : (x.AttackerDies, x.BlockerDies) switch { (true, true) => "both", (true, false) => "the attacker", (false, true) => "the blocker", _ => "neither" };

    static List<string> Sent(Game game) => CombatPlans.SensibleAttack(game.State, P0, CombatPlans.AbleToAttack(game.State, P0).ToList()).Select(x => game.State.Object(x).Card.Name).Order(StringComparer.Ordinal).ToList();

    // Three in four of the fights the shorthand had wrong: "whenever you attack, target attacking creature gets +1/+0 and gains first strike" and its like.
    [Fact]
    public void An_attacker_is_what_its_attack_makes_it()
    {
        var game = Board(["Most Valuable Slayer"], ["Hill Giant"]);
        Assert.Equal("the blocker", Fight(game, "Most Valuable Slayer", "Hill Giant"));
        Assert.Equal(3, CombatPlans.Foresee(game.State, The(game, "Most Valuable Slayer"), null).Through);

        // (It isn't the blocker's: Slayer blocks as a 2/4.)
        Assert.Equal("neither", Fight(Board(["Hill Giant"], ["Most Valuable Slayer"]), "Hill Giant", "Most Valuable Slayer"));

        // One attacker is given it, not each of them (Slayer itself, a 2/4, needs nothing against a 3/3).
        Assert.Empty(Sent(Board(["Grizzly Bears"], ["Hill Giant", "Hill Giant"])));
        Assert.Equal(["Grizzly Bears", "Most Valuable Slayer"], Sent(Board(["Most Valuable Slayer", "Grizzly Bears", "Grizzly Bears"], ["Hill Giant", "Hill Giant"])));
    }

    // And it is the one it's given to: the attack the simple player makes for it.
    [Fact]
    public void The_first_strike_goes_to_the_attacker_that_needs_it()
    {
        for (var seed = 0; seed < 8; seed++)
        {
            var game = Board(["Most Valuable Slayer", "Grizzly Bears"], ["Hill Giant", "Hill Giant"], new HeuristicAgent(seed));
            game.PlayTurn(P0);
            Assert.Contains(game.Log.OfType<AttackersDeclared>(), x => x.Attackers.Count == 2);
            Assert.Equal(["Grizzly Bears"], game.Log.OfType<Triggered>().SelectMany(x => x.Item.Targets).Select(x => game.State.Object(x.Object.Value).Card.Name));
        }
    }

    // Delirium's +2/+0 and menace, only while there is delirium.
    [Fact]
    public void Hand_That_Feeds_attacks_as_a_4_2_with_menace_under_delirium()
    {
        var game = Board(["Hand That Feeds"], ["Hill Giant"]);
        Assert.Equal("the attacker", Fight(game, "Hand That Feeds", "Hill Giant"));
        Assert.Empty(Sent(game));
        foreach (var card in new[] { "Hill Giant", "Murder", "Baseball Bat", "Midnight Mayhem" })
            Put(game, Cards.Named(card), P0, Zone.Graveyard);
        Assert.Equal("no block", Fight(game, "Hand That Feeds", "Hill Giant"));
        Assert.Equal(4, CombatPlans.Foresee(game.State, The(game, "Hand That Feeds"), null).Through);
        Assert.Equal(["Hand That Feeds"], Sent(game));
    }

    [Fact]
    public void Damage_already_dealt_counts()
    {
        var game = Board(["Hill Giant"], ["Grizzly Bears"]);
        Assert.Equal("the blocker", Fight(game, "Hill Giant", "Grizzly Bears"));
        Assert.Equal(["Hill Giant"], Sent(game));
        game.Emit(new DamageDealt(null, TargetRef.Of(The(game, "Hill Giant").Id), 2, false));
        Assert.Equal("both", Fight(game, "Hill Giant", "Grizzly Bears"));
        Assert.Empty(Sent(game));
    }

    [Theory]
    [InlineData("Cynical Loner", "Inquisitive Glimmer", false), InlineData("Cynical Loner", "Hill Giant", true)]
    [InlineData("Hill Giant", "Patchwork Beastie", false), InlineData("Hill Giant", "Fear of Infinity", false)]
    [InlineData("Hill Giant", "Beast", false)]
    public void Who_can_block_whom_is_the_rules_to_say(string attacker, string blocker, bool may)
    {
        var game = Board([attacker], [blocker]);
        Assert.Equal(may, CombatPlans.Foresee(game.State, The(game, attacker), The(game, blocker)).Blocks);
    }

    // Toby's Beast can't attack or block alone: not sent by itself, nor taken for a blocker by itself.
    [Fact]
    public void A_creature_that_cant_attack_alone_has_company()
    {
        Assert.DoesNotContain(CombatPlans.Attacks(Board(["Beast"], []).State, P0), x => x.Count > 0);
        Assert.Contains(CombatPlans.Attacks(Board(["Beast", "Grizzly Bears"], []).State, P0), x => x.Count == 2);
        Assert.Equal(["Grizzly Bears"], Sent(Board(["Grizzly Bears"], ["Beast"])));
        Assert.Empty(Sent(Board(["Grizzly Bears"], ["Beast", "Hill Giant"])));
    }

    [Fact]
    public void Patchwork_Beastie_attacks_only_under_delirium()
    {
        var game = Board(["Patchwork Beastie"], []);
        Assert.Empty(CombatPlans.Attacks(game.State, P0));
        foreach (var card in new[] { "Hill Giant", "Murder", "Baseball Bat", "Midnight Mayhem" })
            Put(game, Cards.Named(card), P0, Zone.Graveyard);
        Assert.Contains(CombatPlans.Attacks(game.State, P0), x => x.Count == 1);
    }

    // Slavering Branchsnapper (7/6, trample) with Dissection Tools (+2/+2, deathtouch): one damage is lethal to a 6/4.
    [Fact]
    public void Deathtouch_tramples_over_all_but_one()
    {
        var game = Board(["Slavering Branchsnapper", "Dissection Tools"], ["Craw Wurm"]);
        Assert.Equal(3, CombatPlans.Foresee(game.State, The(game, "Slavering"), The(game, "Craw")).Through);
        game.Emit(new Attached(The(game, "Dissection").Id, The(game, "Slavering").Id));
        Assert.Equal(8, CombatPlans.Foresee(game.State, The(game, "Slavering"), The(game, "Craw")).Through);
    }

    // A flier that can block the flier and dies to it, and a big creature on the ground that can't block it at all.
    [Fact]
    public void Only_what_could_block_keeps_an_attacker_home() =>
        Assert.Equal(["Serra Angel"], Sent(Board(["Serra Angel"], ["Storm Crow", "Craw Wurm"])));

    [Fact]
    public void The_mana_pays_in_its_colours()
    {
        var game = Board(["Bashful Beastie"], ["Slavering Branchsnapper"]);
        Put(game, Cards.Named("Scorching Dragonfire"), P0, Zone.Hand);
        bool Trick() => CombatPlans.Fed(game.State, P0, [The(game, "Bashful").Id]).Count == 0;
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Basic("Swamp"), P0);
        Assert.False(Trick());
        Put(game, Cards.Basic("Mountain"), P0);
        Assert.True(Trick());
    }

    [Theory]
    [InlineData("Vanish from Sight", Role.Removal, int.MaxValue), InlineData("Beastie Beatdown", Role.Removal, int.MaxValue)]
    [InlineData("Scorching Dragonfire", Role.Removal, 3), InlineData("Betrayer's Bargain", Role.Removal, 5), InlineData("Impossible Inferno", Role.Removal, 6)]
    [InlineData("Murder", Role.Removal, int.MaxValue), InlineData("Turn Inside Out", Role.Trick, int.MaxValue), InlineData("Berserk", Role.Trick, int.MaxValue)]
    [InlineData("Raise Dead", Role.Other, int.MaxValue)]
    public void What_a_spell_is_for(string card, Role role, int reach) =>
        Assert.Equal((role, reach), (CardRoles.Of(Cards.Named(card)), CardRoles.Reach(Cards.Named(card))));

    // The two side by side over whole games: whoever attacks, and what it deals unblocked, is as the engine has it.
    [Fact]
    public void Over_whole_games_attacks_are_as_the_engine_has_them()
    {
        Deck Deck(string land, params string[] cards) => Cards.DeckOf(land, [(Cards.Basic(land), 17), .. cards.Select(x => (Cards.Named(x), 4))]);
        var (red, black) = (Deck("Mountain", "Most Valuable Slayer", "Ragged Playmate", "Clockwork Percussionist", "Hill Giant", "Midnight Mayhem"), Deck("Swamp", "Hand That Feeds", "Fanatic of the Harrowing", "Fear of Lost Teeth", "Cynical Loner", "Murder"));
        var check = new ShorthandCheck();
        Parallel.For(0, 6, new ParallelOptions { MaxDegreeOfParallelism = 2 }, seed => Game.Start([red, black], [check.Watch(new HeuristicAgent(seed), $"{seed}"), check.Watch(new HeuristicAgent(seed + 100), $"{seed}")], seed, mulligans: true).Run(30));
        var told = check.Report().Where(x => !x.StartsWith(' ')).ToDictionary(x => x.Split(':')[0], x => x.Split(' '));
        Assert.All(new[] { "attack", "unblocked" }, x => Assert.True(told[x][1] == "0" && int.Parse(told[x][3]) > 20, string.Join(' ', told[x])));
    }

    /// <summary>The duel service's bot, with fewer rollouts.</summary>
    static SearchAgent Bot(int seed) => new(new HeuristicAgent(seed, restrain: true), new SearchOptions(Rollouts: 8, Horizon: 1, Seed: seed, Parallelism: 1, RolloutPolicy: s => new HeuristicAgent(s), HoldTricks: true, HoldInstants: true));

    /// <summary>
    /// What the bot weighs casting once blockers are declared, with the card in hand and three lands for it: its first creature attacks (or the opponent's, with
    /// <paramref name="defends"/>) and is blocked by the other's first.
    /// </summary>
    static List<string> Weighed(string card, string land, string mine, string theirs, bool defends = false, params string[] graveyard)
    {
        var bot = new InFight(Bot(1));
        var game = Board([mine], [theirs], bot, new InFight(null));
        game.Emit(new SummoningSicknessCleared(P1));
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Basic(land), P0);
        Put(game, Cards.Named(card), P0, Zone.Hand);
        foreach (var dead in graveyard)
            Put(game, Cards.Named(dead), P0, Zone.Graveyard);
        game.PlayTurn(defends ? P1 : P0);
        Assert.Contains(game.Log.OfType<BlockersDeclared>(), x => x.Blocks.Count == 1);
        Assert.True(bot.Asked);
        return bot.Weighed;
    }

    /// <summary>Attacks and blocks with its first creature, and asks the bot, if there is one, what to do once blockers are declared.</summary>
    sealed class InFight(SearchAgent bot) : IGameDecisionMaker
    {
        readonly PassiveAgent _otherwise = new();
        public List<string> Weighed { get; } = [];
        public bool Asked { get; private set; }
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseAttackers attackers => DecisionResponse.Of([attackers.Candidates[0]]),
            ChooseBlockers { LegalBlocks: [var first, ..] } => new DecisionResponse(Blocks: [first]),
            _ => _otherwise.Decide(state, decision),
        };
        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (bot is null || game.State.Step != Step.DeclareBlockers || !game.State.StackIsEmpty || decision is not ChooseAction { Paying: null } choice || !choice.Options.Any(x => x is CastSpell))
                return Decide(game.State, decision);
            Asked = true;
            bot.Decide(game, decision);
            Weighed.AddRange(bot.LastSearch.Select(x => x.Plan).Where(x => x.StartsWith("cast")));
            return DecisionResponse.Pass;
        }
    }

    // Jump Scare (+2/+2, flying) on Arabella, a 1/3 blocked by a 5/4, or on a Glimmer blocking a 6/5: it dies all the same and kills nothing. On a creature it saves or
    // that kills for it, it's weighed; and where the card and what dies make the graveyard delirious (an instant, and Arabella an artifact creature).
    [Fact]
    public void A_trick_that_changes_nothing_is_no_candidate()
    {
        Assert.Empty(Weighed("Jump Scare", "Plains", "Arabella, Abandoned Doll", "Bashful Beastie"));
        Assert.Empty(Weighed("Jump Scare", "Plains", "Raging Goblin", "Spectral Snatcher", defends: true));
        Assert.Empty(Weighed("Horrid Vigor", "Forest", "Craw Wurm", "Grizzly Bears"));
        Assert.NotEmpty(Weighed("Jump Scare", "Plains", "Hill Giant", "Bashful Beastie"));
        Assert.NotEmpty(Weighed("Horrid Vigor", "Forest", "Grizzly Bears", "Craw Wurm"));
        Assert.NotEmpty(Weighed("Jump Scare", "Plains", "Arabella, Abandoned Doll", "Bashful Beastie", defends: false, "Rip, Spawn Hunter", "Pacifism"));
    }

    // Llanowar Elves, a Forest and another in hand, and Grizzly Bears: the land is played first, and the Elves can attack. Rancor, which the Forest pays for, is weighed.
    [Fact]
    public void A_land_is_played_before_an_attacker_is_tapped_for_mana()
    {
        List<string> Offered(string spell)
        {
            var bot = new First(Bot(1));
            var game = Board(["Llanowar Elves"], [], bot);
            game.Emit(new SummoningSicknessCleared(P0));
            Put(game, Cards.Basic("Forest"), P0);
            Put(game, Cards.Basic("Forest"), P0, Zone.Hand);
            Put(game, Cards.Named(spell), P0, Zone.Hand);
            game.PlayTurn(P0);
            return bot.Plans;
        }
        Assert.DoesNotContain("cast Grizzly Bears", Offered("Grizzly Bears"));
        Assert.Contains("cast Rancor", Offered("Rancor"));
    }

    [Fact]
    public void An_equipment_moved_this_turn_stays_till_combat()
    {
        List<string> Offered(bool tapped)
        {
            var bot = new First(Bot(1), equip: true, tapped);
            var game = Board(["Grizzly Bears", "Hill Giant", "Glimmerlight"], [], bot);
            game.Emit(new SummoningSicknessCleared(P0));
            foreach (var _ in Enumerable.Range(0, 6))
                Put(game, Cards.Basic("Forest"), P0);
            game.PlayTurn(P0);
            return bot.Plans;
        }
        Assert.DoesNotContain(Offered(tapped: false), x => x.StartsWith("activate Glimmerlight"));
        // (Its bearer tapped, another may still have it.)
        Assert.Contains(Offered(tapped: true), x => x.StartsWith("activate Glimmerlight"));
    }

    /// <summary>Notes what the bot weighs at its first choice of an action in the first main phase, and does nothing. (Or, with <paramref name="equip"/>, once an equipment is on a creature, tapped or not.)</summary>
    sealed class First(SearchAgent bot, bool equip = false, bool tapped = false) : IGameDecisionMaker
    {
        readonly PassiveAgent _otherwise = new();
        public List<string> Plans { get; private set; }
        public DecisionResponse Decide(GameState state, Decision decision) => _otherwise.Decide(state, decision);
        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (Plans is null && game.State.Step == Step.Main1 && decision is ChooseAction { Paying: null } choose)
            {
                if (equip && game.State.Battlefield.FirstOrDefault(x => x.AttachedTo is not null) is var held)
                {
                    if (held is null)
                        return new DecisionResponse { Index = game.State.StackIsEmpty ? choose.Options.FindIndex(x => x is ActivateAbility a && game.State.Object(a.Source).Card.IsEquipment) : choose.Options.FindIndex(x => x is PassPriority) };
                    if (tapped)
                        game.Emit(new Tapped(held.AttachedTo.Value));
                }
                bot.Decide(game, decision);
                Plans = [.. bot.LastSearch.Select(x => x.Plan), bot.LastTaken];
            }
            return _otherwise.Decide(game.State, decision);
        }
    }

    /// <summary>
    /// The opponent attacks with its creatures, and the simple player, with one spell in hand and three lands, has its first creature (if any) block the first of them:
    /// over some seeds, how often the spell is cast, and at what.
    /// </summary>
    static List<string> Answered(string card, string land, string[] mine, params string[] attackers) => [.. Enumerable.Range(0, 12).Select(seed =>
    {
        var game = Board(mine, attackers, new Simple(seed), new AllIn());
        game.Emit(new SummoningSicknessCleared(P1));
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Basic(land), P0);
        Put(game, Cards.Named(card), P0, Zone.Hand);
        game.PlayTurn(P1);
        return game.Log.OfType<SpellCast>().FirstOrDefault() is { Item.Targets: [var at, ..] } ? at.IsPlayer ? "player" : game.State.Object(at.Object.Value).Card.Name : "kept";
    }).Distinct().Order()];

    /// <summary>The rollouts' player, but for its blocks: its first creature blocks the first attacker it can.</summary>
    sealed class Simple(int seed) : IDecisionMaker
    {
        readonly HeuristicAgent _bot = new(seed);
        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseBlockers { LegalBlocks: [var first, ..] } ? new DecisionResponse(Blocks: [first]) : _bot.Decide(state, decision);
    }

    sealed class AllIn : IDecisionMaker
    {
        readonly PassiveAgent _otherwise = new();
        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseAttackers attackers ? DecisionResponse.Of(attackers.Candidates) : _otherwise.Decide(state, decision);
    }

    // Facing a lethal attack the simple player blocked the biggest attackers with its weakest creatures: two Insects with deathtouch went on the small ones, and only those died.
    [Theory]
    [InlineData(5, "Flesh Burrower blocks Craw Wurm")]
    [InlineData(2, "Flesh Burrower blocks Craw Wurm, Llanowar Elves blocks Grizzly Bears")]
    public void It_chumps_only_beside_its_good_blocks_and_as_far_as_it_must(int life, string blocks)
    {
        var game = Board(["Flesh Burrower", "Llanowar Elves"], ["Craw Wurm", "Grizzly Bears"], new HeuristicAgent(1), new AllIn());
        game.Emit(new LifeChanged(P0, life - 20, "test"));
        game.PlayTurn(P1);
        string Name(ObjectId id) => game.Log.OfType<ObjectCreated>().First(x => x.Object.Id == id).Object.Card.Name;
        Assert.Equal(blocks, string.Join(", ", game.Log.OfType<BlockersDeclared>().Last().Blocks.Select(x => $"{Name(x.Blocker)} blocks {Name(x.Attacker)}").Order()));
    }

    // Of a 3/3 and a 2/2 attacking, the simple player's one 3/3 blocked the other 3/3 for a trade, never the 2/2 it kills for nothing.
    [Fact]
    public void It_kills_for_nothing_rather_than_trade()
    {
        var game = Board(["Hill Giant"], ["Hill Giant", "Grizzly Bears"], new HeuristicAgent(1), new AllIn());
        game.PlayTurn(P1);
        Assert.Equal(["Hill Giant", "Hill Giant"], game.State.Battlefield.Where(x => !x.Card.IsLand).Select(x => x.Card.Name));
    }

    // The user's game: five creatures went into five 2/2s and a 3/4, the user at 3 life, and all five died, a won game thrown away: the rollouts had the user block the biggest with the least of its creatures.
    [Fact]
    public void It_does_not_run_its_creatures_into_as_many_blockers()
    {
        string[] mine = ["Grizzly Bears", "Grizzly Bears", "Hill Giant", "Raging Goblin", "Raging Goblin"];
        Assert.All(Enumerable.Range(1, 3), seed =>
        {
            var game = Board(mine, ["Rootwise Survivor", .. Enumerable.Repeat("Grizzly Bears", 5)], Bot(seed), new HeuristicAgent(seed));
            foreach (var player in new[] { P0, P1 })
                foreach (var land in Enumerable.Repeat("Island", 6))
                    Put(game, Cards.Basic(land), player);
            game.Emit(new LifeChanged(P1, -17, "test"));
            game.PlayTurn(P0);
            Assert.DoesNotContain(game.Log.OfType<AttackersDeclared>(), x => x.Attackers.Count >= 4);
        });
    }

    // Winter's Intervention (2 damage) was cast at an attacking Arabella, a 1/3, every time, and nothing died.
    [Fact]
    public void Removal_waits_for_a_creature_it_kills()
    {
        Assert.Equal(["kept"], Answered("Winter's Intervention", "Swamp", [], "Arabella, Abandoned Doll"));
        Assert.Equal(["Grizzly Bears"], Answered("Winter's Intervention", "Swamp", [], "Arabella, Abandoned Doll", "Grizzly Bears"));
        // With the damage of the fight it does: blocked by a 1/1, 1 and 2 are 3.
        Assert.Equal(["Arabella, Abandoned Doll"], Answered("Winter's Intervention", "Swamp", ["Raging Goblin"], "Arabella, Abandoned Doll"));
        // Toughness taken is told alike: -2/-2 at the 2/2, not at the bigger creature it doesn't kill.
        Assert.Equal(["Grizzly Bears"], Answered("Disfigure", "Swamp", [], "Hill Giant", "Grizzly Bears"));
        Assert.Equal(["kept"], Answered("Disfigure", "Swamp", [], "Hill Giant"));
        // What can go to a player still does.
        Assert.Equal(["player"], Answered("Lightning Bolt", "Mountain", [], "Craw Wurm"));
    }

    // A creature that dies in the fight it's in, and takes no one with it, is let die there.
    [Fact]
    public void Removal_isnt_spent_on_what_dies_anyway()
    {
        // (At the declaring of attackers there's no telling: so with a creature it can kill only then.)
        Assert.Equal(["kept"], Answered("Winter's Intervention", "Swamp", ["Craw Wurm"], "Hill Giant"));
        Assert.True(CombatPlans.DiesAnyway(Fought("Craw Wurm", "Hill Giant", out var giant), giant, Characteristics.Of(Fought("Craw Wurm", "Hill Giant", out _), giant)));
        Assert.False(CombatPlans.DiesAnyway(Fought("Grizzly Bears", "Hill Giant", out giant), giant, Characteristics.Of(Fought("Grizzly Bears", "Hill Giant", out _), giant)));
        Assert.False(CombatPlans.DiesAnyway(Fought("Hill Giant", "Hill Giant", out giant), giant, Characteristics.Of(Fought("Hill Giant", "Hill Giant", out _), giant)));
    }

    /// <summary>The position with the attacker blocked, before damage.</summary>
    static GameState Fought(string mine, string attacker, out GameObject fighting)
    {
        var stop = new Stopping();
        var game = Board([mine], [attacker], stop, new AllIn());
        game.Emit(new SummoningSicknessCleared(P1));
        game.PlayTurn(P1);
        fighting = stop.State.Battlefield.Single(x => x.Attacking);
        return stop.State;
    }

    sealed class Stopping : IDecisionMaker
    {
        readonly Simple _bot = new(0);
        public GameState State { get; private set; }
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (state.Step == Step.DeclareBlockers && decision is ChooseAction)
                State ??= state;
            return _bot.Decide(state, decision);
        }
    }

    // Any castable trick or removal in hand let every creature attack: Murmuring Mystic, a 1/5, went into an indestructible 9/9 with Ephemerate in hand. Now only a card that helps
    // against that blocker does.
    [Theory]
    [InlineData("Winter's Intervention", "Swamp", "Grizzly Bears", "Craw Wurm", true)] // 2 and 2 are 4
    [InlineData("Winter's Intervention", "Swamp", "Grizzly Bears", "Slavering Branchsnapper", false)] // a 7/6
    [InlineData("Murder", "Swamp", "Grizzly Bears", "Slavering Branchsnapper", true)]
    [InlineData("Murder", "Swamp", "Hill Giant", "Darksteel Colossus", false)] // indestructible
    [InlineData("Cloudshift", "Plains", "Hill Giant", "Darksteel Colossus", false)] // exiles its own creature only
    [InlineData("Giant Growth", "Forest", "Grizzly Bears", "Craw Wurm", true)] // a 5/5 kills it
    [InlineData("Giant Growth", "Forest", "Grizzly Bears", "Slavering Branchsnapper", false)]
    [InlineData("Giant Growth", "Swamp", "Grizzly Bears", "Craw Wurm", false)] // not to be paid for
    [InlineData("Gods Willing", "Plains", "Grizzly Bears", "Craw Wurm", true)] // protection from a colour: not told, so it counts
    public void A_card_in_hand_counts_where_it_helps(string card, string land, string attacker, string blocker, bool attacks)
    {
        var game = Board([attacker], [blocker]);
        game.Emit(new SummoningSicknessCleared(P0));
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Basic(land), P0);
        Put(game, Cards.Named(card), P0, Zone.Hand);
        var id = game.State.Battlefield.Single(x => x.Card.Name == attacker).Id;
        Assert.Equal(attacks, CombatPlans.Attacks(game.State, P0).Any(x => x.Contains(id)));
        Assert.Equal(attacks, CombatPlans.Fed(game.State, P0, [id]).Count == 0);
    }

    // One card helps one attacker: of two that need it, the better goes, or either, never both; with two cards and the mana for them, both.
    [Theory]
    [InlineData(1, 3, 1)]
    [InlineData(2, 3, 2)]
    [InlineData(2, 1, 1)]
    public void A_card_in_hand_helps_one_attacker(int cards, int forests, int together)
    {
        var game = Board(["Grizzly Bears", "Elvish Warrior"], ["Craw Wurm", "Craw Wurm"]);
        game.Emit(new SummoningSicknessCleared(P0));
        for (var i = 0; i < forests; i++)
            Put(game, Cards.Basic("Forest"), P0);
        for (var i = 0; i < cards; i++)
            Put(game, Cards.Named("Giant Growth"), P0, Zone.Hand);
        Assert.Equal(together, CombatPlans.Attacks(game.State, P0).Max(x => x.Count));
        var both = game.State.Battlefield.Where(x => x.Controller == P0 && x.Card.IsCreature).Select(x => x.Id).ToList();
        Assert.Equal(2 - together, CombatPlans.Fed(game.State, P0, both).Count);
        Assert.All(both, x => Assert.Empty(CombatPlans.Fed(game.State, P0, [x])));
    }
}
