using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and sixty-five: override batch 160 — each player chooses, then the rest: Balance's "as many
/// as the player who controls the fewest" (lands, creatures, permanents and cards in hand), Cataclysm's and Global Ruin's
/// one of each kind (each a different permanent), Planar Overlay's lands of each basic type, Liliana, Dreadhorde
/// General's −9 — and, found on the way, "each player chooses" asked in seat order rather than the active player first.
/// </summary>
public sealed class EngineRoundTwoHundredSixtyFiveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Notes each decision (in the shared log), and takes targets by the pick given, else the first offered; answers yes; passes priority.</summary>
    sealed class Scripted(List<Decision> log, Func<GameState, ChooseTargets, IEnumerable<TargetRef>> pick = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            log.Add(decision);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of((pick?.Invoke(state, targets) ?? targets.Candidates).Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker first, IDecisionMaker second, int active = 0)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first, second, 0);
        if (active != 0)
            game.Emit(new TurnBegan(game.State.Turn + 1, new PlayerId(active)));
        game.Emit(new StepBegan(Step.Main1, new PlayerId(active)));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Cast(Game game, CardDefinition card)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(P0, color, 4));
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
    }

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static List<ObjectId> Lands(Game game, int times, string name, int player) =>
        Enumerable.Range(0, times).Select(_ => Put(game, Cards.Basic(name), player)).ToList();

    static int Count(Game game, PlayerId player, Func<GameObject, bool> which) =>
        game.State.Battlefield.Count(x => x.Controller == player && which(x));

    static int LandsOf(Game game, PlayerId player) => Count(game, player, x => x.Card.IsLand);

    static int BearsOf(Game game, PlayerId player) => Count(game, player, x => x.Card.Name == "Bear");

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static List<ChooseTargets> Choices(List<Decision> log, PlayerId player) =>
        log.OfType<ChooseTargets>().Where(x => x.Player == player).ToList();

    static ImmutableList<TargetRef> Refs(params ObjectId[] ids) => ids.Select(TargetRef.Of).ToImmutableList();

    // --- Balance -------------------------------------------------------------------------------------------------------

    [Fact]
    public void BalanceLeavesEachPlayerTheFewestLandsCardsInHandAndCreatures()
    {
        List<Decision> log = [];
        // The caster keeps the latest of what it's offered.
        var game = Started(new Scripted(log, (_, t) => t.Candidates.OrderByDescending(x => x.Object.Value.Value)), new Scripted(log));
        var forests = Lands(game, 5, "Forest", 0);
        Lands(game, 2, "Plains", 1);
        Put(game, Bear(), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Bear(), 1);
        var inHand = Enumerable.Range(0, 3).Select(_ => Put(game, Bear(), 0, Zone.Hand)).ToList();
        Put(game, Bear(), 1, Zone.Hand);

        Cast(game, Cards.Named("Balance"));

        Assert.Equal(2, LandsOf(game, P0));
        Assert.Equal(2, LandsOf(game, P1));
        Assert.Equal(1, Hand(game, P0));
        Assert.Equal(1, Hand(game, P1));
        Assert.Equal(1, BearsOf(game, P0));
        Assert.Equal(1, BearsOf(game, P1));
        // The caster was offered its own five lands, to keep two; and kept the two it chose, and the card it chose.
        var landChoice = Choices(log, P0).First();
        Assert.Equal(Refs([.. forests]).OrderBy(x => x.Object.Value.Value), landChoice.Candidates.OrderBy(x => x.Object.Value.Value));
        Assert.Equal((2, 2), (landChoice.Min, landChoice.Max));
        Assert.All(forests.TakeLast(2), x => Assert.Equal(Zone.Battlefield, Where(game, x)));
        Assert.All(forests.Take(3), x => Assert.Equal(Zone.Graveyard, Where(game, x)));
        Assert.Equal(Zone.Hand, Where(game, inHand[2]));
        Assert.All(inHand.Take(2), x => Assert.Equal(Zone.Graveyard, Where(game, x)));
        // Offered its own cards in hand, to keep one; the opponent, with one, kept it.
        var handChoice = Assert.Single(Choices(log, P0), x => x.Candidates.Any(c => inHand.Contains(c.Object.Value)));
        Assert.Equal(Refs([.. inHand]), handChoice.Candidates.OrderBy(x => x.Object.Value.Value).ToImmutableList());
        Assert.Equal((1, 1), (handChoice.Min, handChoice.Max));
    }

    [Fact]
    public void BalanceWithAPlayerWithoutLandsSacrificesEveryLandWithoutAsking()
    {
        List<Decision> log = [];
        var game = Started(new Scripted(log), new Scripted(log));
        Lands(game, 3, "Forest", 0);
        Put(game, Bear(), 0);
        Put(game, Bear(), 1);

        Cast(game, Cards.Named("Balance"));

        Assert.Equal(0, LandsOf(game, P0));
        Assert.Equal(1, BearsOf(game, P0));
        Assert.Equal(1, BearsOf(game, P1));
        // Nothing to keep, nothing asked: no choice of none.
        Assert.DoesNotContain(log.OfType<ChooseTargets>(), x => x.Max == 0);
    }

    [Fact]
    public void RestoreBalanceCastFromSuspendLevelsCreaturesAndHands()
    {
        List<Decision> log = [];
        var game = Started(new Scripted(log), new Scripted(log));
        Lands(game, 4, "Forest", 0);
        Lands(game, 3, "Plains", 1);
        Put(game, Bear(), 0);
        Put(game, Bear(), 0);
        Put(game, Bear(), 1);
        Put(game, Bear(), 0, Zone.Hand);
        Put(game, Bear(), 0, Zone.Hand);
        Put(game, Bear(), 1, Zone.Hand);
        var spell = Put(game, Cards.Named("Restore Balance"), 0, Zone.Hand);

        game.CastFree(spell, P0);
        Settle(game);

        Assert.Equal(3, LandsOf(game, P0));
        Assert.Equal(3, LandsOf(game, P1));
        Assert.Equal(1, BearsOf(game, P0));
        Assert.Equal(1, BearsOf(game, P1));
        Assert.Equal(1, Hand(game, P0));
        Assert.Equal(1, Hand(game, P1));
    }

    [Fact]
    public void BalancingActCountsEveryPermanentAndThenCardsInHand()
    {
        List<Decision> log = [];
        var game = Started(new Scripted(log), new Scripted(log));
        Lands(game, 2, "Forest", 0);
        Put(game, Cards.Named("Ornithopter"), 0);
        Put(game, Bear(), 0);
        Lands(game, 1, "Plains", 1);
        Put(game, Bear(), 1);
        Put(game, Bear(), 0, Zone.Hand);
        Put(game, Bear(), 0, Zone.Hand);

        Cast(game, Cards.Named("Balancing Act"));

        Assert.Equal(2, game.State.Battlefield.Count(x => x.Controller == P0));
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Controller == P1));
        // The opponent has no cards in hand: neither does the caster now.
        Assert.Equal(0, Hand(game, P0));
    }

    // --- One of each kind ----------------------------------------------------------------------------------------------

    [Fact]
    public void CataclysmKeepsOneOfEachTypeAndAnArtifactCreatureFillsOnlyOne()
    {
        List<Decision> log = [];
        var game = Started(new Scripted(log), new Scripted(log));
        var thopter = Put(game, Cards.Named("Ornithopter"), 0);
        var bear = Put(game, Bear(), 0);
        var anthem = Put(game, Cards.Named("Glorious Anthem"), 0);
        var forests = Lands(game, 2, "Forest", 0);
        var theirBear = Put(game, Bear(), 1);
        var plains = Lands(game, 1, "Plains", 1);
        var walker = Put(game, Cards.Named("Liliana, Dreadhorde General"), 1);

        Cast(game, Cards.Named("Cataclysm"));

        Assert.All([thopter, bear, anthem, forests[0], theirBear, plains[0]], x => Assert.Equal(Zone.Battlefield, Where(game, x)));
        Assert.Equal(Zone.Graveyard, Where(game, forests[1]));
        // The planeswalker is none of the four: it's among the rest.
        Assert.Equal(Zone.Graveyard, Where(game, walker));
        // The artifact creature kept as the artifact isn't offered again as the creature.
        var mine = Choices(log, P0);
        Assert.Equal(4, mine.Count);
        Assert.Equal(Refs(thopter), mine[0].Candidates);
        Assert.Equal(Refs(bear), mine[1].Candidates);
        Assert.All(mine, x => Assert.Equal((1, 1), (x.Min, x.Max)));
        // The opponent, with no artifact and no enchantment, is asked only for a creature and a land.
        var theirs = Choices(log, P1);
        Assert.Equal(2, theirs.Count);
        Assert.Equal(Refs(theirBear), theirs[0].Candidates);
        Assert.Equal(Refs(plains[0]), theirs[1].Candidates);
    }

    [Fact]
    public void CataclysmKeepsTwoArtifactCreaturesOneAsTheArtifactAndOneAsTheCreature()
    {
        List<Decision> log = [];
        var game = Started(new Scripted(log), new Scripted(log));
        var thopter = Put(game, Cards.Named("Ornithopter"), 1);
        var other = Put(game, Cards.Named("Ornithopter"), 1);

        Cast(game, Cards.Named("Cataclysm"));

        // Two artifact creatures: one kept as the artifact, the other as the creature.
        Assert.Equal(Zone.Battlefield, Where(game, thopter));
        Assert.Equal(Zone.Battlefield, Where(game, other));
        var theirs = Choices(log, P1);
        Assert.Equal(2, theirs.Count);
        Assert.Equal(Refs(other), theirs[1].Candidates);
    }

    [Fact]
    public void CataclysmTheChoiceOfTheArtifactCanLeaveNoCreature()
    {
        List<Decision> log = [];
        // The opponent keeps the artifact creature as its artifact, though a plain artifact would have done.
        var game = Started(new Scripted(log), new Scripted(log, (state, t) => t.Candidates.OrderBy(x => state.Object(x.Object.Value).Card.Name == "Ornithopter" ? 0 : 1)));
        var relic = Put(game, Cards.Named("Sol Ring"), 1);
        var thopter = Put(game, Cards.Named("Ornithopter"), 1);
        var anthem = Put(game, Cards.Named("Glorious Anthem"), 1);
        var plains = Put(game, Cards.Basic("Plains"), 1);

        Cast(game, Cards.Named("Cataclysm"));

        Assert.All([thopter, anthem, plains], x => Assert.Equal(Zone.Battlefield, Where(game, x)));
        // The plain artifact, not chosen, is among the rest.
        Assert.Equal(Zone.Graveyard, Where(game, relic));
        // Artifact, enchantment, land: the creature was the artifact, and isn't asked for again.
        Assert.Equal(3, Choices(log, P1).Count);
    }

    [Fact]
    public void GlobalRuinKeepsALandOfEachBasicTypeAndSacrificesTheRest()
    {
        List<Decision> log = [];
        // The caster keeps the dual as its Plains and as its Island ("you can choose it for either or for both of those land types").
        var game = Started(new Scripted(log, (state, t) => t.Candidates.OrderBy(x => state.Object(x.Object.Value).Card.Name == "Tundra" ? 0 : 1)), new Scripted(log));
        var tundra = Put(game, Cards.Named("Tundra"), 0);
        var plains = Put(game, Cards.Basic("Plains"), 0);
        var island = Put(game, Cards.Basic("Island"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        var tomb = Put(game, Cards.Named("Ancient Tomb"), 0);
        var theirs = Lands(game, 2, "Plains", 1);

        Cast(game, Cards.Named("Global Ruin"));

        Assert.All([tundra, forest, theirs[0]], x => Assert.Equal(Zone.Battlefield, Where(game, x)));
        Assert.All([plains, island, tomb, theirs[1]], x => Assert.Equal(Zone.Graveyard, Where(game, x)));
        // The Island slot is offered the Tundra again.
        var mine = Choices(log, P0);
        Assert.Equal(3, mine.Count);
        Assert.Equal(Refs(tundra, plains).OrderBy(x => x.Object.Value.Value), mine[0].Candidates.OrderBy(x => x.Object.Value.Value));
        Assert.Equal(Refs(tundra, island).OrderBy(x => x.Object.Value.Value), mine[1].Candidates.OrderBy(x => x.Object.Value.Value));
    }

    [Fact]
    public void PlanarOverlayReturnsALandOfEachBasicTypeOfEachPlayer()
    {
        List<Decision> log = [];
        var game = Started(new Scripted(log, (state, t) => t.Candidates.OrderBy(x => state.Object(x.Object.Value).Card.Name == "Tundra" ? 0 : 1)), new Scripted(log));
        var tundra = Put(game, Cards.Named("Tundra"), 0);
        var plains = Put(game, Cards.Basic("Plains"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        var island = Put(game, Cards.Basic("Island"), 1);
        var swamp = Put(game, Cards.Basic("Swamp"), 1);

        Cast(game, Cards.Named("Planar Overlay"));

        Assert.All([tundra, forest, island, swamp], x => Assert.Equal(Zone.Hand, Where(game, x)));
        Assert.Equal(P1, game.State.Object(island).Owner);
        Assert.Contains(island, game.State.Player(P1).Hand);
        // The Tundra was chosen as the Plains, and there's no other Island: the Plains stays.
        Assert.Equal(Zone.Battlefield, Where(game, plains));
    }

    [Fact]
    public void LilianaDreadhordeGeneralsUltimateLeavesEachOpponentOneOfEachPermanentType()
    {
        List<Decision> log = [];
        var game = Started(new Scripted(log), new Scripted(log));
        var liliana = Put(game, Cards.Named("Liliana, Dreadhorde General"), 0);
        game.Emit(new CountersChanged(liliana, "loyalty", 9));
        var myForests = Lands(game, 2, "Forest", 0);
        var myBear = Put(game, Bear(), 0);
        var thopter = Put(game, Cards.Named("Ornithopter"), 1);
        var bear = Put(game, Bear(), 1);
        var anthem = Put(game, Cards.Named("Glorious Anthem"), 1);
        var plains = Lands(game, 2, "Plains", 1);

        var ultimate = game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == liliana && x.Text.Contains("9]"));
        game.Take(ultimate, P0);
        Settle(game);

        Assert.All([thopter, bear, anthem, plains[0], myForests[0], myForests[1], myBear], x => Assert.Equal(Zone.Battlefield, Where(game, x)));
        Assert.Equal(Zone.Graveyard, Where(game, plains[1]));
        // Only the opponent chose; the creature slot wasn't offered the artifact creature kept as the artifact.
        Assert.DoesNotContain(Choices(log, P0), x => x.Prompt.StartsWith("Choose:"));
        var theirs = Choices(log, P1);
        Assert.Equal(4, theirs.Count);
        Assert.Equal(Refs(bear), theirs[1].Candidates);
    }

    [Fact]
    public void TheBotKeepsALegalSetUnderCataclysm()
    {
        var game = Started(new HeuristicAgent(1), new HeuristicAgent(2));
        Put(game, Cards.Named("Ornithopter"), 1);
        Put(game, Cards.Named("Ornithopter"), 1);
        Put(game, Bear(), 1);
        Put(game, Cards.Named("Glorious Anthem"), 1);
        Put(game, Cards.Named("Glorious Anthem"), 1);
        Lands(game, 3, "Plains", 1);

        Cast(game, Cards.Named("Cataclysm"));

        var kept = game.State.Battlefield.Where(x => x.Controller == P1).ToList();
        // Four at most, at least one land and one enchantment, and no more than two creatures.
        Assert.InRange(kept.Count, 3, 4);
        Assert.Single(kept, x => x.Card.IsLand);
        Assert.Single(kept, x => x.Card.Name == "Glorious Anthem");
        Assert.InRange(kept.Count(x => x.Card.IsCreature), 1, 2);
    }

    // --- Starting with you, from one pool ------------------------------------------------------------------------------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheLegendOfYangchenExilesWhatEachPlayerChoseAmongTheOpponentsBiggerPermanents(bool opponentChooses)
    {
        List<Decision> log = [];
        ObjectId ogre = default, giant = default;
        var game = Started(new Scripted(log, (_, t) => t.Candidates.Where(x => x.Object == ogre)),
            new Scripted(log, (_, t) => opponentChooses ? t.Candidates.Where(x => x.Object == giant) : []));
        ogre = Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 3), 1);
        giant = Put(game, Cards.Vanilla("Giant", "{3}{R}", 4, 4), 1);
        var bear = Put(game, Bear(), 1);
        var plains = Put(game, Cards.Basic("Plains"), 1);
        var mine = Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 3), 0);

        Cast(game, Cards.Named("The Legend of Yangchen // Avatar Yangchen"));

        Assert.Equal(Zone.Exile, Where(game, ogre));
        Assert.Equal(opponentChooses ? Zone.Exile : Zone.Battlefield, Where(game, giant));
        Assert.All([bear, plains, mine], x => Assert.Equal(Zone.Battlefield, Where(game, x)));
        // You first, then the opponent; each offered the opponent's permanents with mana value 3 or greater, up to one.
        var choices = log.OfType<ChooseTargets>().Where(x => x.Prompt == "Choose").ToList();
        Assert.Equal([P0, P1], choices.Select(x => x.Player));
        Assert.All(choices, x => Assert.Equal(Refs(ogre, giant), x.Candidates.OrderBy(c => c.Object.Value.Value).ToImmutableList()));
        Assert.All(choices, x => Assert.Equal((0, 1), (x.Min, x.Max)));
    }

    // --- Turn order ----------------------------------------------------------------------------------------------------

    [Fact]
    public void EachPlayerChoosesInTurnOrderFromTheActivePlayer()
    {
        List<Decision> log = [];
        // On the opponent's turn: Limited Resources enters under the first player, and the active player chooses first.
        var game = Started(new Scripted(log), new Scripted(log), active: 1);
        Lands(game, 6, "Forest", 0);
        Lands(game, 6, "Plains", 1);

        Put(game, Cards.Named("Limited Resources"), 0);
        Settle(game);

        var choices = log.OfType<ChooseTargets>().ToList();
        Assert.Equal([P1, P0], choices.Select(x => x.Player));
        Assert.Equal(5, LandsOf(game, P0));
        Assert.Equal(5, LandsOf(game, P1));
    }
}
