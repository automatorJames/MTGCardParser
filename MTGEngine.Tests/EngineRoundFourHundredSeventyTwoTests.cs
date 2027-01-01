using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and seventy-two (override batch 361): Hama, the Bloodbender - the opponent mills three, a noncreature nonland
/// card of theirs is exiled, and you may cast it during your turn for {X} (its mana value) while you control Hama.
/// </summary>
public sealed class EngineRoundFourHundredSeventyTwoTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(Func<YesNo, bool> yesNo = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo q when yesNo is not null => new DecisionResponse(Yes: yesNo(q)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked when pickNumber is not null => new DecisionResponse(Number: pickNumber(asked)),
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

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], power, toughness, null, [], [], [.. mana.Colored.Keys]);
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(_ => false), 0);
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

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static (int Power, int Toughness) Stats(Game game, ObjectId id)
    {
        var traits = Characteristics.Of(game.State, game.State.Object(id));
        return (traits.Power, traits.Toughness);
    }

    static List<GameObject> Tokens(Game game, PlayerId player, string subtype) =>
        game.State.Battlefield.Where(x => x.Controller == player && x.IsToken && x.Card.Subtypes.Contains(subtype)).ToList();

    sealed class Bender : IDecisionMaker
    {
        public ObjectId Want;
        public bool OfferedOnTheirTurn, AskedOnTheirTurn;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseAction offer && state.ActivePlayer == P1)
            {
                AskedOnTheirTurn = true;
                OfferedOnTheirTurn |= offer.Options.Any(x => x is CastSpell cast && cast.Card == Want);
            }
            return Respond(decision);
        }

        DecisionResponse Respond(Decision decision) => decision switch
        {
            ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(Want)) => DecisionResponse.Of([TargetRef.Of(Want)]),
            ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(P1)) => DecisionResponse.Of([TargetRef.Of(P1)]),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static (Game Game, ObjectId Hama, ObjectId Helix) Bend(int islands) => Bend(islands, new Bender());

    static (Game Game, ObjectId Hama, ObjectId Helix) Bend(int islands, Bender you)
    {
        var game = Started(you, new PassiveAgent());
        for (var i = 0; i < islands; i++)
            Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Basic("Forest"), 1, Zone.Library);
        Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1, Zone.Library);
        you.Want = Put(game, Cards.Named("Lightning Helix"), 1, Zone.Library);
        Settle(game);
        var hama = Put(game, Cards.Named("Hama, the Bloodbender"), 0);
        Settle(game);
        return (game, hama, you.Want);
    }

    static bool Castable(Game game, ObjectId card) => game.LegalActions(P0).Any(x => x is CastSpell cast && cast.Card == card);

    [Fact]
    public void TheirExiledSpellIsCastForItsManaValueInAnyMana()
    {
        var (game, _, helix) = Bend(islands: 2);

        Assert.Equal(Zone.Exile, game.State.Object(helix).Zone);
        Assert.True(Castable(game, helix));
    }

    [Fact]
    public void XIsItsManaValueNotZero()
    {
        var (game, hama, helix) = Bend(islands: 1);

        // (Waterbending: Hama, untapped, can be tapped for one of the two.)
        Assert.Equal(Zone.Exile, game.State.Object(helix).Zone);
        Assert.True(Castable(game, helix));
        game.Emit(new Tapped(hama));
        Assert.False(Castable(game, helix));
    }

    [Fact]
    public void NotOnceHamaIsGone()
    {
        var (game, hama, helix) = Bend(islands: 2);

        game.MoveToZone(hama, Zone.Graveyard);
        Settle(game);

        Assert.False(Castable(game, helix));
    }

    [Fact]
    public void NotDuringTheirTurn()
    {
        var you = new Bender();
        var (game, _, helix) = Bend(2, you);

        game.PlayTurn(P1);

        Assert.True(you.AskedOnTheirTurn);
        Assert.False(you.OfferedOnTheirTurn);
        Assert.Equal(Zone.Exile, game.State.Object(helix).Zone);
    }
}
