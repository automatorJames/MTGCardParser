using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and fifty-four, from Sonnet subagent playtests: Karn, Silver Golem's animated artifact was a
/// 0/0; Polukranos, Unchained escaped with six counters, not twelve; Herd Migration cast as a spell gained its discard
/// ability's 3 life; Conflagrate divided x damage among more than x targets; explore didn't reveal the card or name it.
/// </summary>
public sealed class EngineRoundNineHundredFiftyFourTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public List<string> Questions { get; } = [];
        public int X { get; set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case YesNo yes:
                    Questions.Add(yes.Prompt);
                    return new DecisionResponse(Yes: true);
                case ChooseTargets targets:
                    Questions.Add($"targets {targets.Min}-{targets.Max} of {targets.Candidates.Count}: {targets.Prompt}");
                    return DecisionResponse.Of(targets.Candidates.Take(targets.Max));
                case ChooseNumber:
                    return new DecisionResponse(Number: X);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static (Game Game, Agent Agent) Started()
    {
        var agent = new Agent();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), agent, new Agent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return (game, agent);
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield, int player = 0)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    [Theory]
    [InlineData("Sphere of Resistance", 2)]
    [InlineData("Mox Sapphire", 0)]
    public void Karn_animates_an_artifact_as_big_as_its_mana_value(string artifact, int size)
    {
        // "{1}: target noncreature artifact becomes an artifact creature with power and toughness each equal to its mana value
        // until end of turn."
        var (game, _) = Started();
        var karn = Put(game, Cards.Named("Karn, Silver Golem"));
        Put(game, Cards.Basic("Forest"));
        var target = Put(game, Cards.Named(artifact));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == karn), P0);
        game.ResolveStack();
        Settle(game);
        if (size == 0)
            Assert.Equal(Zone.Graveyard, game.State.Object(target).Zone);
        else
        {
            var traits = Characteristics.Of(game.State, game.State.Object(target));
            Assert.True(traits.IsCreature);
            Assert.Equal((size, size), (traits.Power, traits.Toughness));
        }
    }

    [Theory]
    [InlineData(false, 6)]
    [InlineData(true, 12)]
    public void Polukranos_escapes_with_twelve_counters(bool escaped, int counters)
    {
        // "Polukranos enters with six +1/+1 counters on it. It escapes with twelve +1/+1 counters on it instead."
        var (game, _) = Started();
        var polukranos = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(polukranos, Cards.Named("Polukranos, Unchained"), P0, P0, Zone.Stack, CastWith: escaped ? ["Escaped"] : null)));
        game.MoveToZone(polukranos, Zone.Battlefield, P0);
        Assert.Equal(counters, game.State.Object(polukranos).CountersOf("+1/+1"));
    }

    [Fact]
    public void Herd_migration_cast_makes_beasts_without_gaining_life()
    {
        var (game, _) = Started();
        foreach (var basic in new[] { "Forest", "Plains", "Island", "Swamp", "Mountain", "Forest", "Forest" })
            Put(game, Cards.Basic(basic));
        var herd = Put(game, Cards.Named("Herd Migration"), Zone.Hand);
        var life = game.P0().Life;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == herd), P0);
        game.ResolveStack();
        Assert.Equal(5, game.State.Battlefield.Count(x => x.IsToken));
        Assert.Equal(life, game.P0().Life);
    }

    [Fact]
    public void Herd_migration_discarded_finds_a_land_and_gains_life()
    {
        var (game, _) = Started();
        Put(game, Cards.Basic("Forest"));
        Put(game, Cards.Basic("Forest"));
        var herd = Put(game, Cards.Named("Herd Migration"), Zone.Hand);
        var life = game.P0().Life;
        var hand = game.P0().Hand.Count;
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == herd), P0);
        game.ResolveStack();
        Assert.Equal(life + 3, game.P0().Life);
        Assert.Equal(hand, game.P0().Hand.Count);
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(5, 4)]
    public void Conflagrate_divides_x_damage_among_no_more_than_x_targets(int x, int targets)
    {
        // "Deals x damage divided as you choose among any number of targets": each target at least 1 (601.2d).
        var (game, agent) = Started();
        agent.X = x;
        for (var i = 0; i < 2 * x + 1; i++)
            Put(game, Cards.Basic("Mountain"));
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), player: 1);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), player: 1);
        var fire = Put(game, Cards.Named("Conflagrate"), Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == fire), P0);
        Assert.True(targets == game.State.Stack.Single().Targets.Count, string.Join(" / ", agent.Questions) + " -> " + game.State.Stack.Single().Targets.Count);
    }

    [Fact]
    public void Explore_reveals_the_card_and_names_it()
    {
        var (game, agent) = Started();
        var scout = Put(game, Cards.Vanilla("Scout", "{1}{G}", 1, 1));
        var ogre = Put(game, Cards.Vanilla("Ogre", "{4}{R}", 4, 4), Zone.Library);
        game.MoveToZone(ogre, Zone.Library, P0, position: 0);
        Interpreter.Execute(new KeywordAction([new KeywordInstance("Explore")], Objects: new Self()), new EffectContext(game, P0, scout, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Contains(ogre));
        Assert.Contains("Explore: put Ogre into your graveyard?", agent.Questions);
        Assert.Equal(Zone.Graveyard, game.State.Object(ogre).Zone);
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Plaguecrafter_makes_only_the_player_without_a_creature_discard(bool opponentHasCreature)
    {
        // "Each player sacrifices a creature or planeswalker of their choice. Each player who can't discards a card."
        var (game, _) = Started();
        if (opponentHasCreature)
            Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), player: 1);
        Put(game, Cards.Basic("Plains"), Zone.Hand, player: 1);
        Put(game, Cards.Basic("Forest"), Zone.Hand);
        var (mine, theirs) = (game.P0().Hand.Count, game.P1().Hand.Count);
        var crafter = Put(game, Cards.Named("Plaguecrafter"));
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(crafter).Zone);
        Assert.Equal(mine, game.P0().Hand.Count);
        Assert.Equal(opponentHasCreature ? theirs : theirs - 1, game.P1().Hand.Count);
        Assert.Equal(0, game.State.Battlefield.Count(x => Characteristics.Of(game.State, x).IsCreature));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_bot_doesnt_pay_for_valkis_copy_with_nothing_exiled(bool exiled)
    {
        var (game, _) = Started();
        var valki = Put(game, Cards.Named("Valki, God of Lies // Tibalt, Cosmic Impostor"));
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Forest"));
        if (exiled)
        {
            var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), Zone.Exile, player: 1);
            game.Emit(new ExiledWith(new ExileLink(valki, game.State.Object(valki).ZoneChangeCount, bear, game.State.Object(bear).ZoneChangeCount)));
        }
        var copy = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == valki);
        Assert.Equal(!exiled, Restraint.Pointless(game.State, P0, copy));
    }
}
