using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and twenty-nine: kicked, ferocious and fateful hour "instead" lines folded in, and kickers that aren't mana (override batch 124).
/// </summary>
public sealed class EngineRoundTwoHundredTwentyNineTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the first option; passes priority.</summary>
    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    static ObjectId CastOnly(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static int OnBattlefield(Game game, string name) => game.State.Battlefield.Count(x => x.Card.Name == name || x.Card.Subtypes.Contains(name));

    static void Cast(Game game, ObjectId spell)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
    }

    static void Lands(Game game, string name, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(name), 0);
    }

    static int LandsOf(Game game, PlayerId player) => game.State.Battlefield.Count(x => x.Card.IsLand && x.Controller == player);

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 6)]
    public void PollenRemedyPreventsSixWhenKickedBySacrificingALand(bool kick, int prevented)
    {
        // Found on the way: a kicker that isn't mana ("kicker—sacrifice a land") was never offered.
        var game = Started(new EagerAgent(kick));
        Lands(game, "Plains", 2);
        var remedy = Put(game, Cards.Named("Pollen Remedy"), 0, Zone.Hand);
        Settle(game);

        Cast(game, remedy);

        Assert.Equal(kick ? 1 : 2, LandsOf(game, P0));
        Assert.Equal(prevented, game.State.ShieldList.Sum(x => x.Remaining ?? 0));
    }

    [Fact]
    public void PhyrexianScutaKickedByPayingLifeEntersWithCounters()
    {
        var game = Started();
        Lands(game, "Swamp", 4);
        var scuta = Put(game, Cards.Named("Phyrexian Scuta"), 0, Zone.Hand);
        Settle(game);

        Cast(game, scuta);

        Assert.Equal(17, game.State.Player(P0).Life);
        Assert.Equal(2, game.State.Object(scuta).CountersOf("+1/+1"));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void SeeTheUnwrittenPutsTwoCreaturesWhenFerocious(bool ferocious, int put)
    {
        var game = Started();
        Lands(game, "Forest", 6);
        if (ferocious)
            Put(game, Cards.Vanilla("Big", "{4}", 4, 4), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Bear("Found"), 0, Zone.Library);
        var see = Put(game, Cards.Named("See the Unwritten"), 0, Zone.Hand);
        Settle(game);

        Cast(game, see);

        Assert.Equal(put, game.State.Battlefield.Count(x => x.Card.Name == "Found"));
    }

    [Theory]
    [InlineData(20, false)]
    [InlineData(5, true)]
    public void FaithsShieldProtectsEverythingYouControlAtFatefulHour(int life, bool everything)
    {
        var game = Started();
        Lands(game, "Plains", 1);
        var first = Put(game, Bear("First"), 0);
        var second = Put(game, Bear("Second"), 0);
        game.Emit(new LifeChanged(P0, life - 20, "test"));
        var shield = Put(game, Cards.Named("Faith's Shield"), 0, Zone.Hand);
        Settle(game);

        Cast(game, shield);

        static bool Protected(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).Keywords.Any(k => k.StartsWith("ProtectionFrom", StringComparison.Ordinal));
        var yours = game.State.Battlefield.Where(x => x.Controller == P0).Select(x => x.Id).ToList();
        Assert.Equal(everything ? yours.Count : 1, yours.Count(x => Protected(game, x)));
        Assert.Equal(everything, Protected(game, first) && Protected(game, second));
        // At fateful hour you're protected too, from the one color chosen for everything.
        var colors = yours.SelectMany(x => Characteristics.Of(game.State, game.State.Object(x)).Keywords).Where(k => k.StartsWith("ProtectionFrom", StringComparison.Ordinal)).Distinct().ToList();
        Assert.Single(colors);
        Assert.Equal(everything, game.State.LifeGainBanList.Any(x => x.Players.Contains(P0) && x.Action == Game.PlayerKeyword + "Protection" + colors[0]["Protection".Length..]));
    }
}
