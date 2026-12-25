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
    static Game Board(IEnumerable<string> mine, IEnumerable<string> theirs, IDecisionMaker first = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 40));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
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
}
