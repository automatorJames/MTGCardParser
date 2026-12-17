using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>The heuristic agent aims effects where they belong: what a targeted effect does is read from the card, and harm goes to the opponent's best target, help to its own.</summary>
public sealed class HeuristicTests
{
    static readonly PlayerId Me = new(0), Them = new(1);

    /// <summary>Notes each target prompt and the agent's answer.</summary>
    sealed class Watching(IDecisionMaker inner) : IDecisionMaker
    {
        public readonly List<(ChooseTargets Decision, DecisionResponse Response, GameState State)> Targets = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            var response = inner.Decide(state, decision);
            if (decision is ChooseTargets targets && targets.Prompt == "Choose a target")
                Targets.Add((targets, response, state));
            return response;
        }
    }

    /// <summary>The spell in my hand, mana for it, and creatures on each side; my turn one is played by the heuristic agent.</summary>
    static (Game Game, Watching Me) Cast(string spell, string land, string[] mine, string[] theirs, int theirLife = 20)
    {
        var bear = Cards.Vanilla("Bear", "{1}{G}", 2, 2);
        var giant = Cards.Vanilla("Giant", "{4}{G}", 5, 5);
        var basic = Cards.Basic(land);
        // Cast on the main phase whatever the role (a trick would otherwise wait for combat): these tests are about aim, not timing.
        var watching = new Watching(new HeuristicAgent(1, instantChance: 0, abilityChance: 0, castByRole: false));
        var game = GameExtensions.Started(
            Cards.DeckOf("A", (Cards.Named(spell), 1), (bear, 3), (giant, 3), (basic, 13)),
            Cards.DeckOf("B", (bear, 3), (giant, 3), (basic, 14)), watching, new PassiveAgent());
        foreach (var card in game.State.Player(Me).Hand.Select(game.State.Object).Where(x => x.Card.Name != spell).ToList())
            game.MoveToZone(card.Id, Zone.Library);
        if (game.Find(spell, Zone.Hand) is null)
            game.MoveToZone(game.Find(spell).Id, Zone.Hand);
        void Put(PlayerId player, string name)
        {
            var card = game.State.Player(player).Hand.Concat(game.State.Player(player).Library).Select(game.State.Object).First(x => x.Card.Name == name);
            game.MoveToZone(card.Id, Zone.Battlefield, player);
        }
        for (var i = 0; i < 3; i++)
            Put(Me, land);
        foreach (var name in mine)
            Put(Me, name);
        foreach (var name in theirs)
            Put(Them, name);
        if (theirLife < 20)
            game.Emit(new LifeChanged(Them, theirLife - 20, "test"));
        game.Run(maxTurns: 1);
        return (game, watching);
    }

    static GameObject Target(Game game, Watching watching) =>
        watching.Targets.Single().Response.Targets.Single() is { IsObject: true } target ? game.State.Object(target.Object.Value) : null;

    [Fact]
    public void TheIntentOfATargetIsReadFromTheCard()
    {
        var (_, bolt) = Cast("Lightning Bolt", "Mountain", [], ["Bear"]);
        var (_, growth) = Cast("Giant Growth", "Forest", ["Bear"], ["Bear"]);
        var (_, terror) = Cast("Terror", "Swamp", [], ["Bear"]);
        TargetPurpose Purpose(Watching w) => TargetIntent.Of(w.Targets[0].State, w.Targets[0].Decision);

        Assert.Equal(new TargetPurpose(Intent.Harm, 3), Purpose(bolt));
        Assert.Equal(Intent.Help, Purpose(growth).Intent);
        Assert.Equal(Intent.Harm, Purpose(terror).Intent);
    }

    [Fact]
    public void BurnGoesAtTheBestCreatureItKills()
    {
        var (game, watching) = Cast("Lightning Bolt", "Mountain", [], ["Bear", "Giant"]);
        Assert.Equal("Bear", Target(game, watching).Card.Name);
        Assert.Equal(Them, Target(game, watching).Owner);
        Assert.NotNull(game.State.Player(Them).Graveyard.Select(game.State.Object).FirstOrDefault(x => x.Card.Name == "Bear"));
    }

    [Fact]
    public void BurnGoesAtAPlayerItKills()
    {
        var (game, _) = Cast("Lightning Bolt", "Mountain", [], ["Bear", "Giant"], theirLife: 3);
        Assert.Equal(Me, game.State.Winner);
    }

    [Fact]
    public void RemovalGoesAtTheOpponentsBestCreature()
    {
        var (game, watching) = Cast("Terror", "Swamp", ["Bear"], ["Bear", "Giant"]);
        Assert.Equal("Giant", Target(game, watching).Card.Name);
        Assert.Equal(Them, Target(game, watching).Owner);
    }

    [Fact]
    public void APumpGoesOnItsOwnCreature()
    {
        var (game, watching) = Cast("Giant Growth", "Forest", ["Bear"], ["Giant"]);
        Assert.Equal(Me, Target(game, watching).Controller);
    }

    [Theory]
    [InlineData("Counterspell", Role.Counter)]
    [InlineData("Wrath of God", Role.Sweeper)]
    [InlineData("Pyroclasm", Role.Sweeper)]
    [InlineData("Lightning Bolt", Role.Removal)]
    [InlineData("Terror", Role.Removal)]
    [InlineData("Giant Growth", Role.Trick)]
    [InlineData("Impulse", Role.CardFlow)]
    [InlineData("Divination", Role.CardFlow)]
    public void ASpellsRoleIsReadFromItsRules(string card, Role role) => Assert.Equal(role, CardRoles.Of(Cards.Named(card)));

    [Theory]
    [InlineData("Prodigal Sorcerer", Role.Removal, false)]
    [InlineData("Evolving Wilds", Role.CardFlow, true)]
    [InlineData("Shivan Dragon", Role.Trick, false)]
    public void AnAbilitysRoleIsReadFromItsRules(string card, Role role, bool searches)
    {
        var ability = Cards.Named(card).Abilities.OfType<MTGRulesIR.Model.ActivatedAbility>().Single(x => !MTGRulesIR.Lowering.NodeWalker.Nodes(x).Any(n => n is MTGRulesIR.Model.AddMana));
        Assert.Equal(role, CardRoles.OfAbility(ability));
        Assert.Equal(searches, CardRoles.Searches(ability));
    }

    [Fact]
    public void AHandWithoutLandsIsMulliganedAndTheExtraCardsGoToTheBottom()
    {
        // All lands: every seven is unkeepable (more than five lands), down to five, which are kept as they come.
        var lands = Cards.DeckOf("Lands", (Cards.Basic("Forest"), 40));
        var game = Game.Start([lands, Cards.DeckOf("B", (Cards.Basic("Forest"), 40))], [new HeuristicAgent(1), new HeuristicAgent(2)], seed: 3, mulligans: true);

        Assert.Equal(5, game.State.Player(Me).Hand.Count);
        Assert.Equal(35, game.State.Player(Me).Library.Count);
    }

    [Fact]
    public void AGoodHandIsKept()
    {
        var bear = Cards.Vanilla("Bear", "{1}{G}", 2, 2);
        // Alternate lands and bears so any seven has three or four lands and a bear.
        var cards = Enumerable.Range(0, 40).Select(i => i % 2 == 0 ? Cards.Basic("Forest") : bear).ToImmutableList();
        var deck = new Deck("Good", cards);
        var game = Game.Start([deck, deck], [new HeuristicAgent(1), new HeuristicAgent(2)], seed: 3, shuffle: false, mulligans: true);

        Assert.Equal(7, game.State.Player(Me).Hand.Count);
    }

    [Fact]
    public void AfterAMulliganTheBottomKeepsAboutThreeLandsInSeven()
    {
        var bear = Cards.Vanilla("Bear", "{1}{G}", 2, 2);
        var giant = Cards.Vanilla("Giant", "{6}{G}", 7, 7);
        var game = GameExtensions.Started(Cards.DeckOf("A", (bear, 20), (Cards.Basic("Forest"), 20)), Cards.DeckOf("B", (Cards.Basic("Forest"), 40)), new PassiveAgent(), new PassiveAgent());
        var hand = game.State.Player(Me).Hand.Select(TargetRef.Of).ToImmutableList();
        var choice = new ChooseTargets(Me, Game.BottomPrompt, hand, 1, 1);

        var bottom = Mulligans.Bottom(game.State, choice).ToList();

        Assert.Single(bottom);
        var lands = hand.Count(x => game.State.Object(x.Object.Value).Card.IsLand);
        var bottomed = game.State.Object(bottom[0].Object.Value).Card;
        // More than three lands left in the six: a land goes; otherwise the costliest spell.
        Assert.Equal(lands > 3, bottomed.IsLand);
    }

    [Fact]
    public void APermanentsRoleIsPermanent() => Assert.Equal(Role.Permanent, CardRoles.Of(Cards.Vanilla("Bear", "{1}{G}", 2, 2)));

    /// <summary>Mishra's Factory and an Island in play for me, nothing for the opponent: three turns, mine played by the heuristic agent.</summary>
    static Game FactoryGame(bool animateLands)
    {
        var island = Cards.Basic("Island");
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Named("Mishra's Factory"), 2), (island, 18)), Cards.DeckOf("B", (island, 20)),
            new HeuristicAgent(1, abilityChance: 0, animateLands: animateLands), new PassiveAgent());
        foreach (var name in new[] { "Mishra's Factory", "Island" })
            game.MoveToZone(game.State.Player(Me).Hand.Concat(game.State.Player(Me).Library).Select(game.State.Object).First(x => x.Card.Name == name).Id, Zone.Battlefield, Me);
        game.Run(maxTurns: 3);
        return game;
    }

    [Fact]
    public void ACreatureLandAttacksWhenNothingCanBlockIt()
    {
        Assert.Equal(Role.Animate, CardRoles.OfAbility(Cards.Named("Mishra's Factory").Abilities.First(a => CardRoles.Animation(a) is not null)));
        // Paid for with the Island, so the Factory stays untapped to attack.
        Assert.True(FactoryGame(animateLands: true).State.Player(Them).Life < 20);
        Assert.Equal(20, FactoryGame(animateLands: false).State.Player(Them).Life);
    }

    /// <summary>A Forest and the named mana source in play, a creature in hand that needs both; my turn played by the heuristic agent.</summary>
    static Game RampGame(string source, string[] creatures, int creatureCost, bool ramp)
    {
        var bear = Cards.Vanilla("Bear", "{1}{G}", 2, 2);
        var big = Cards.Vanilla("Big", $"{{{creatureCost - 1}}}{{G}}", 4, 4);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Named(source), 1), (bear, 3), (big, 1), (Cards.Basic("Forest"), 15)), Cards.DeckOf("B", (Cards.Basic("Island"), 20)),
            new HeuristicAgent(1, abilityChance: 0, ramp: ramp), new PassiveAgent());
        foreach (var card in game.State.Player(Me).Hand.ToList())
            game.MoveToZone(card, Zone.Library);
        void Put(string name, Zone zone) =>
            game.MoveToZone(game.State.Player(Me).Library.Select(game.State.Object).First(x => x.Card.Name == name).Id, zone, Me);
        Put(source, Zone.Battlefield);
        Put("Forest", Zone.Battlefield);
        foreach (var name in creatures)
            Put(name, Zone.Battlefield);
        Put("Big", Zone.Hand);
        // No land to play this turn: the creature is cast with the source's mana or not at all.
        foreach (var forest in game.State.Player(Me).Library.Where(id => game.State.Object(id).Card.IsLand).ToList())
            game.MoveToZone(forest, Zone.Exile);
        game.Run(maxTurns: 1);
        return game;
    }

    [Theory]
    [InlineData("Gaea's Cradle", new[] { "Bear", "Bear" }, 3)]
    public void AManaSourcePaymentDoesntUseIsActivatedForASpellInHand(string source, string[] creatures, int cost)
    {
        // Engine round 918: payment counts Gaea's Cradle's mana itself, so the spell is cast whether the agent activates it or not.
        Assert.Contains(RampGame(source, creatures, cost, ramp: true).State.Battlefield, x => x.Card.Name == "Big");
        Assert.Contains(RampGame(source, creatures, cost, ramp: false).State.Battlefield, x => x.Card.Name == "Big");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PaymentSpendsLotusPetalWhenNothingElsePays(bool ramp)
    {
        // Engine round 903: "{t}, sacrifice this artifact" is a source payment uses last, so the spell is cast without
        // the agent activating the Petal itself.
        Assert.Contains(RampGame("Lotus Petal", [], 2, ramp).State.Battlefield, x => x.Card.Name == "Big");
    }

    /// <summary>Two Swamps in play and Exhume in hand, with a Giant in my graveyard or not; my turn played by the heuristic agent.</summary>
    static Game ExhumeGame(bool giantInGraveyard)
    {
        var giant = Cards.Vanilla("Giant", "{4}{B}", 5, 5);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Named("Exhume"), 1), (giant, 1), (Cards.Basic("Swamp"), 18)), Cards.DeckOf("B", (Cards.Basic("Island"), 20)),
            new HeuristicAgent(1, abilityChance: 0), new PassiveAgent());
        foreach (var card in game.State.Player(Me).Hand.ToList())
            game.MoveToZone(card, Zone.Library);
        void Put(string name, Zone zone) =>
            game.MoveToZone(game.State.Player(Me).Library.Select(game.State.Object).First(x => x.Card.Name == name).Id, zone, Me);
        Put("Swamp", Zone.Battlefield);
        Put("Swamp", Zone.Battlefield);
        Put("Exhume", Zone.Hand);
        if (giantInGraveyard)
            Put("Giant", Zone.Graveyard);
        game.Run(maxTurns: 1);
        return game;
    }

    [Fact]
    public void ExhumeIsCastOnlyWithACreatureToReturn()
    {
        Assert.NotNull(ExhumeGame(giantInGraveyard: false).Find("Exhume", Zone.Hand));
        Assert.NotNull(ExhumeGame(giantInGraveyard: true).Find("Giant", Zone.Battlefield));
    }

    /// <summary>Gaea's Cradle and a Forest in hand, a Bear to cast, no creatures in play: which land the heuristic plays on its turn.</summary>
    static string LandPlayed(bool scaling)
    {
        var bear = Cards.Vanilla("Bear", "{1}{G}", 2, 2);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Named("Gaea's Cradle"), 1), (bear, 4), (Cards.Basic("Forest"), 15)), Cards.DeckOf("B", (Cards.Basic("Island"), 20)),
            new HeuristicAgent(1, abilityChance: 0, scalingLands: scaling), new PassiveAgent());
        foreach (var card in game.State.Player(Me).Hand.ToList())
            game.MoveToZone(card, Zone.Library);
        void Put(string name) =>
            game.MoveToZone(game.State.Player(Me).Library.Select(game.State.Object).First(x => x.Card.Name == name).Id, Zone.Hand, Me);
        Put("Gaea's Cradle");
        Put("Forest");
        Put("Bear");
        game.Run(maxTurns: 1);
        return game.State.Battlefield.Single(x => x.Controller == Me && x.Card.IsLand).Card.Name;
    }

    [Fact]
    public void ALandWhoseManaCountsCreaturesWaitsForThem()
    {
        Assert.Equal("Forest", LandPlayed(scaling: true));
        Assert.NotNull(HeuristicAgent.ScalesWith(Cards.Named("Gaea's Cradle")));
    }

    /// <summary>Four Forests in play, a three-drop and two two-drops in hand: what the heuristic casts on its turn.</summary>
    static string[] Cast(bool curve)
    {
        var (bear, ogre) = (Cards.Vanilla("Bear", "{1}{G}", 2, 2), Cards.Vanilla("Ogre", "{2}{G}", 3, 3));
        var game = GameExtensions.Started(Cards.DeckOf("A", (bear, 2), (ogre, 1), (Cards.Basic("Forest"), 17)), Cards.DeckOf("B", (Cards.Basic("Island"), 20)),
            new HeuristicAgent(1, instantChance: 0, abilityChance: 0, curve: curve), new PassiveAgent());
        foreach (var card in game.State.Player(Me).Hand.ToList())
            game.MoveToZone(card, Zone.Library);
        void Put(string name, Zone zone) =>
            game.MoveToZone(game.State.Player(Me).Library.Select(game.State.Object).First(x => x.Card.Name == name).Id, zone, Me);
        for (var i = 0; i < 4; i++)
            Put("Forest", Zone.Battlefield);
        Put("Bear", Zone.Hand);
        Put("Bear", Zone.Hand);
        Put("Ogre", Zone.Hand);
        // No land to play: the four Forests are all the mana.
        foreach (var forest in game.State.Player(Me).Library.Where(id => game.State.Object(id).Card.IsLand).ToList())
            game.MoveToZone(forest, Zone.Exile);
        game.Run(maxTurns: 1);
        return [.. game.State.Battlefield.Where(x => x.Controller == Me && !x.Card.IsLand).Select(x => x.Card.Name).Order()];
    }

    [Fact]
    public void CurveSpendsAllTheMana()
    {
        Assert.Equal(["Bear", "Bear"], Cast(curve: true));
        Assert.Equal(["Ogre"], Cast(curve: false));
    }
}
