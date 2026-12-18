namespace MTGEngine.Tests;

public sealed class EngineRoundNineHundredEightyThreeTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Start(IDecisionMaker agent = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, agent ?? new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    sealed class Answering(Func<Decision, DecisionResponse> answer) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => answer(decision) ?? new DecisionResponse();
    }

    [Fact]
    public void Archangel_of_Wrath_kicker_triggers_keep_lifelink_after_it_leaves_the_battlefield()
    {
        // Kicked twice, then killed in response to both triggers: they deal their damage with lifelink all the same (608.2h).
        var agent = new Answering(d => d switch
        {
            YesNo => new DecisionResponse(Yes: true),
            ChooseTargets t when t.Candidates.Contains(TargetRef.Of(P1)) => DecisionResponse.Of([TargetRef.Of(P1)]),
            _ => null,
        });
        var game = Start(agent);
        var angel = Put(game, Cards.Named("Archangel of Wrath"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 2));
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        game.Emit(new ManaAdded(P0, Color.Black, 1));
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), a => a.Card == angel), P0);
        game.ResolveStack(1);
        game.CheckStateAndTriggers();
        Assert.Equal(2, game.State.Stack.Count);
        game.MoveToZone(angel, Zone.Graveyard);
        game.ResolveStack();
        Assert.Equal(16, game.State.Player(P1).Life);
        Assert.Equal(24, game.State.Player(P0).Life);

        // Negative case: the card in the graveyard dealing damage outside its own abilities has no lifelink of its past.
        game.DealDamage(angel, TargetRef.Of(P1), 2, false);
        Assert.Equal(14, game.State.Player(P1).Life);
        Assert.Equal(24, game.State.Player(P0).Life);
    }

    [Fact]
    public void Atraxa_asks_once_per_revealed_card_type_naming_the_type()
    {
        var asked = new List<string>();
        var agent = new Answering(d =>
        {
            if (d is YesNo yes)
            {
                asked.Add(yes.Prompt);
                return new DecisionResponse(Yes: true);
            }
            return null;
        });
        var game = Start(agent);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P0, Zone.Hand);
        game.MoveToZone(bear, Zone.Library, P0, position: 0);
        Put(game, Cards.Named("Atraxa, Grand Unifier"), P0, Zone.Battlefield);
        game.ResolveStack();

        // Only creature and land were revealed: no question about artifacts, instants, planeswalkers or battles.
        Assert.Equal(2, asked.Count);
        Assert.Contains("You may put a creature card from among the revealed cards into your hand?", asked);
        Assert.Contains("You may put a land card from among the revealed cards into your hand?", asked);
        Assert.Equal(Zone.Hand, game.State.Object(bear).Zone);
    }

    [Fact]
    public void A_looked_at_card_is_named_to_its_chooser_but_not_in_the_public_choice_log()
    {
        // Delver of Secrets (as Azcanta, the Sunken Ruin): the chooser's question names the card looked at; the logged choice,
        // which every player reads, doesn't.
        var asked = new List<string>();
        var agent = new Answering(d =>
        {
            if (d is YesNo yes)
            {
                asked.Add(yes.Prompt);
                return new DecisionResponse(Yes: false);
            }
            return null;
        });
        var game = Start(agent);
        Put(game, Cards.Named("Delver of Secrets // Insectile Aberration"), P0, Zone.Battlefield);
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        game.ResolveStack();

        Assert.Contains(asked, x => x.Contains("(Forest)"));
        var logged = Assert.Single(game.Log.OfType<MTGEngine.Core.ChoiceMade>(), x => x.Prompt == "may");
        Assert.DoesNotContain("Forest", logged.Question);
    }
}
