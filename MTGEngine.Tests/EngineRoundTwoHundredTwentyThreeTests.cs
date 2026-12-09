using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and twenty-three: changing the text of a spell or permanent (override batch 118).
/// </summary>
public sealed class EngineRoundTwoHundredTwentyThreeTests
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

    /// <summary>Aims each spell at the next of the given targets it can have; otherwise as the eager agent.</summary>
    sealed class AimingAgent : IDecisionMaker
    {
        readonly Queue<TargetRef> _aims = new();
        readonly EagerAgent _rest = new();

        public void Aim(params ObjectId[] targets)
        {
            foreach (var target in targets)
                _aims.Enqueue(TargetRef.Of(target));
        }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets targets && _aims.Count > 0 && targets.Candidates.Contains(_aims.Peek()))
                return DecisionResponse.Of([_aims.Dequeue()]);
            return _rest.Decide(state, decision);
        }
    }

    static void Lands(Game game, string name, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(name), 0);
    }

    static void Cast(Game game, ObjectId spell) => game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);

    static string ProtectionOf(CardDefinition card) =>
        card.Abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords).Single(x => x.Keyword == "Protection").Parameter;

    [Fact]
    public void AColorWordIsReplacedInTheTextButTheCardKeepsItsColors()
    {
        var knight = Cards.Named("White Knight");
        var changed = Game.WithTextChanged(knight, "Black", "Blue", Game.ColorWord);

        Assert.Equal("blue", ProtectionOf(changed));
        Assert.Equal(knight.Colors, changed.Colors);
        Assert.Equal(["Black"], Game.WordsIn(knight, Game.ColorWord));
    }

    [Fact]
    public void SleightOfMindChangesAPermanentsProtection()
    {
        var game = Started();
        var knight = Put(game, Cards.Named("White Knight"), 1);
        Lands(game, "Island", 1);
        var sleight = Put(game, Cards.Named("Sleight of Mind"), 0, Zone.Hand);

        Cast(game, sleight);
        Settle(game);

        var now = game.State.Object(knight).Card;
        Assert.NotEqual("black", ProtectionOf(now));
        Assert.Contains(ProtectionOf(now), new[] { "white", "blue", "red", "green" });
    }

    [Fact]
    public void SleightOfMindRewritesASpellOnTheStack()
    {
        var agent = new AimingAgent();
        var game = Started(agent);
        var bear = Put(game, Bear(), 1);
        Lands(game, "Swamp", 2);
        Lands(game, "Island", 1);
        var blade = Put(game, Cards.Named("Doom Blade"), 0, Zone.Hand);
        var sleight = Put(game, Cards.Named("Sleight of Mind"), 0, Zone.Hand);
        agent.Aim(bear, blade);

        Cast(game, blade);
        Cast(game, sleight);
        game.ResolveStack(1);

        var item = game.State.Stack.Single(x => x.Spell == blade);
        var text = System.Text.Json.JsonSerializer.Serialize(item.Effects.ToList(), MTGRulesIR.Model.IrJson.Options);
        Assert.DoesNotContain("\"Black\"", text);
        Assert.Contains("\"Negated\":true", text);
    }

    [Fact]
    public void MagicalHackChangesALandwalk()
    {
        var game = Started();
        var wraith = Put(game, Cards.Named("Bog Wraith"), 1);
        Lands(game, "Island", 1);
        var hack = Put(game, Cards.Named("Magical Hack"), 0, Zone.Hand);

        Cast(game, hack);
        Settle(game);

        var keywords = game.State.Object(wraith).Card.Keywords;
        Assert.DoesNotContain("Swampwalk", keywords);
        Assert.Contains(keywords, x => x.EndsWith("walk", StringComparison.Ordinal));
    }

    [Fact]
    public void ArtificialEvolutionChangesACreatureTypeButNotToWall()
    {
        var game = Started();
        var goblin = Put(game, Cards.Named("Raging Goblin"), 1);
        var before = game.State.Object(goblin).Card.Subtypes;
        Lands(game, "Island", 1);
        var evolution = Put(game, Cards.Named("Artificial Evolution"), 0, Zone.Hand);

        Cast(game, evolution);
        Settle(game);

        var after = game.State.Object(goblin).Card.Subtypes;
        Assert.NotEqual(before.Order(), after.Order());
        Assert.DoesNotContain("Wall", after);
    }

    [Fact]
    public void CrystalSprayLastsUntilEndOfTurn()
    {
        var game = Started();
        var knight = Put(game, Cards.Named("White Knight"), 1);
        Lands(game, "Island", 3);
        var spray = Put(game, Cards.Named("Crystal Spray"), 0, Zone.Hand);

        Cast(game, spray);
        Settle(game);
        Assert.NotEqual("black", ProtectionOf(game.State.Object(knight).Card));

        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Assert.Equal("black", ProtectionOf(game.State.Object(knight).Card));
    }
}
