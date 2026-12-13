using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and eighty (override batch 567): Serum Powder - any time its owner could mulligan with it in hand, they may
/// exile their hand and draw that many cards, which isn't a mulligan (ExileHandWhenYouCouldMulligan).
/// </summary>
public sealed class EngineRoundSixHundredEightyTests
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

    // Answers the Serum Powder offer as told and keeps; records the prompts.
    sealed class Opener(bool powder) : IDecisionMaker
    {
        public List<string> Prompts { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case YesNo keep when keep.Prompt.StartsWith(Game.KeepPrompt):
                    Prompts.Add(keep.Prompt);
                    return new DecisionResponse(Yes: true);
                case YesNo offer:
                    Prompts.Add(offer.Prompt);
                    return new DecisionResponse(Yes: powder);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static (Game Game, Opener Opener) Open(bool powder)
    {
        var opener = new Opener(powder);
        var deck = Cards.DeckOf("A", (Cards.Named("Serum Powder"), 1), (Cards.Basic("Plains"), 29));
        var game = Game.Start([deck, Cards.DeckOf("B", (Cards.Basic("Forest"), 30))], [opener, new PassiveAgent()], seed: 1, handSize: 7, shuffle: false, mulligans: true);
        return (game, opener);
    }

    [Fact]
    public void ItExilesTheHandAndDrawsAsManyWithoutAMulligan()
    {
        var (game, opener) = Open(powder: true);

        Assert.Equal(Zone.Exile, game.Find("Serum Powder").Zone);
        Assert.Equal(7, game.P0().Hand.Count);
        Assert.Equal(7, game.State.Objects.Values.Count(x => x.Owner == P0 && x.Zone == Zone.Exile));
        Assert.Equal(16, game.P0().Library.Count);
        Assert.Single(opener.Prompts, x => x.StartsWith(Game.KeepPrompt));
        Assert.Single(opener.Prompts, x => x.Contains("Serum Powder"));
    }

    [Fact]
    public void DeclinedTheHandIsKept()
    {
        var (game, opener) = Open(powder: false);

        Assert.Equal(Zone.Hand, game.Find("Serum Powder").Zone);
        Assert.Equal(7, game.P0().Hand.Count);
        Assert.Equal(23, game.P0().Library.Count);
        Assert.Single(opener.Prompts, x => x.StartsWith(Game.KeepPrompt));
    }
}
