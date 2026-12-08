using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and sixty-six: override batch 75 — firebending of a counted amount and on a token, and a
/// process repeated for each permanent type.
/// </summary>
public sealed class EngineRoundOneHundredSixtySixTests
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

    static int Red(Game game) => game.State.Player(P0).Pool.Of(Color.Red);

    static void Attack(Game game, params ObjectId[] attackers)
    {
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [.. attackers]));
        Settle(game);
    }

    // --- Firebending ---------------------------------------------------------------------------------------------------

    [Fact]
    public void FirebendingStudentAddsRedManaEqualToItsPower()
    {
        var game = Started();
        var student = Put(game, Cards.Named("Firebending Student"), 0);
        game.Emit(new CountersChanged(student, "+1/+1", 2));
        var power = Characteristics.Of(game.State, game.State.Object(student)).Power;

        Attack(game, student);

        Assert.True(power >= 3);
        Assert.Equal(power, Red(game));
    }

    [Fact]
    public void SunWarriorsAddRedManaForEachCreatureYouControl()
    {
        var game = Started();
        var warriors = Put(game, Cards.Named("Sun Warriors"), 0);
        Put(game, Bear(), 0);
        Put(game, Bear("Bear Two"), 0);
        Put(game, Bear("Their Bear"), 1);

        Attack(game, warriors);

        Assert.Equal(3, Red(game));
    }

    [Fact]
    public void AvatarRokusDragonsHaveFirebending()
    {
        // "{8}: Create a 4/4 red Dragon creature token with flying and firebending 4."
        var game = Started();
        var roku = Put(game, Cards.Named("The Legend of Roku // Avatar Roku"), 0);
        game.Emit(new Transformed(roku));
        Flush(game);
        Flush(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Last(x => x.Source == roku), P0);
        Settle(game);
        var dragon = game.State.Battlefield.Single(x => x.IsToken && x.Card.Subtypes.Contains("Dragon"));
        game.Emit(new PoolEmptied(P0));
        game.Emit(new SummoningSicknessCleared(P0));

        Attack(game, dragon.Id);

        Assert.True(Characteristics.Of(game.State, game.State.Object(dragon.Id)).HasKeyword("Flying"));
        Assert.Equal(4, Red(game));
    }

    // --- A process repeated ----------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(true, 18, 1)]
    [InlineData(false, 14, 3)]
    public void InvokeDespairSacrificesOrPunishesForEachType(bool permanents, int life, int drawn)
    {
        // A creature, an enchantment and no planeswalker: two sacrifices and one "if they can't"; with nothing, three.
        var game = Started();
        if (permanents)
        {
            Put(game, Bear("Their Bear"), 1);
            Put(game, Cards.Named("Glorious Anthem"), 1);
        }
        Flush(game);
        Flush(game);
        var hand = Hand(game, P0);

        CastOnly(game, Cards.Named("Invoke Despair"));
        Settle(game);

        Assert.Equal(life, game.State.Player(P1).Life);
        Assert.Equal(hand + drawn, Hand(game, P0));
        Assert.DoesNotContain(game.State.Battlefield, x => x.Controller == P1 && !x.Card.Types.Contains("Land"));
    }
}
