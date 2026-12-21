namespace MTGEngine.Tests;

/// <summary>
/// Copies that keep the ability that made them: "irma becomes a copy of up to one other target creature you control, except
/// her name is {this} and she has this ability", "volrath becomes a copy of target creature with a counter on it, except it's
/// 7/5 and it has this ability" (the last exception read as an empty pump and the ability on its own), and Mimeoplasm, Revered
/// One's "except it's 0/0 and has this ability" (batch 48 dropped the ability).
/// </summary>
public sealed class ActivatedCopyKeepsAbilityTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Picker : IDecisionMaker
    {
        public ObjectId Pick;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: true),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && x.Object == Pick).Take(1)),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Game Start(Picker us)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), us, new Picker(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        return id;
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

    static Characteristics Of(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    [Fact]
    public void Irma_becomes_a_copy_keeping_her_name_and_her_trigger()
    {
        var us = new Picker();
        var game = Start(us);
        var irma = Put(game, Cards.Named("Irma, Part-Time Mutant"));
        var bears = Put(game, Cards.Named("Grizzly Bears"));
        us.Pick = bears;

        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);

        Assert.Equal(3, Of(game, irma).Power);
        Assert.Contains(Characteristics.AbilitiesOf(game.State, game.State.Object(irma)), x => x is TriggeredAbility);
        // Negative case: the creature copied gets no ability.
        Assert.DoesNotContain(Characteristics.AbilitiesOf(game.State, game.State.Object(bears)), x => x is TriggeredAbility);
    }

    [Fact]
    public void Volrath_becomes_a_7_5_copy_that_can_do_it_again()
    {
        var us = new Picker();
        var game = Start(us);
        Put(game, Cards.Basic("Swamp"));
        var volrath = Put(game, Cards.Named("Volrath, the Shapestealer"));
        var bears = Put(game, Cards.Named("Grizzly Bears"));
        game.Emit(new CountersChanged(bears, "+1/+1", 1));
        us.Pick = bears;

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == volrath), P0);
        Settle(game);

        Assert.Equal(7, Of(game, volrath).Power);
        Assert.Equal(5, Of(game, volrath).Toughness);
        Assert.Contains(Characteristics.AbilitiesOf(game.State, game.State.Object(volrath)), x => x is ActivatedAbility);
    }

    [Fact]
    public void Volrath_cant_copy_a_creature_without_a_counter()
    {
        var us = new Picker();
        var game = Start(us);
        Put(game, Cards.Basic("Swamp"));
        var volrath = Put(game, Cards.Named("Volrath, the Shapestealer"));
        us.Pick = Put(game, Cards.Named("Grizzly Bears"));

        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == volrath);
    }

    [Fact]
    public void Mimeoplasm_keeps_its_ability_as_a_copy()
    {
        var us = new Picker();
        var game = Start(us);
        Put(game, Cards.Basic("Forest"));
        Put(game, Cards.Basic("Forest"));
        var mimeoplasm = Put(game, Cards.Named("Mimeoplasm, Revered One"));
        var card = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(card, Cards.Named("Grizzly Bears"), P0, P0, Zone.Hand)));
        game.MoveToZone(card, Zone.Exile, P0);
        game.Emit(new ExiledWith(new ExileLink(mimeoplasm, game.State.Object(mimeoplasm).ZoneChangeCount, card, game.State.Object(card).ZoneChangeCount)));
        game.Emit(new CountersChanged(mimeoplasm, "+1/+1", 3));
        us.Pick = card;

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == mimeoplasm && x.Text.Contains("copy", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);

        Assert.Equal(3, Of(game, mimeoplasm).Power);
        Assert.Contains(Characteristics.AbilitiesOf(game.State, game.State.Object(mimeoplasm)), x => x is ActivatedAbility);
    }
}
