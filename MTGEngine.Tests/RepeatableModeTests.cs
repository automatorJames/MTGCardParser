namespace MTGEngine.Tests;

public sealed class RepeatableModeTests
{
    static readonly PlayerId You = new(0);

    sealed class Pick(string fragment) : IDecisionMaker
    {
        int _target;

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseNumber ask => new DecisionResponse(Number: ask.Max),
            ChooseOne { Modes: not null } ask => DecisionResponse.Choose(ask.Options.FindIndex(text => text.Contains(fragment, StringComparison.OrdinalIgnoreCase))),
            ChooseTargets ask => DecisionResponse.Of([ask.Candidates[_target++ % Math.Min(2, ask.Candidates.Count)]]),
            _ => DecisionResponse.Pass
        };
    }

    static Game Cast(string name, string mode, params (Color color, int amount)[] mana)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 20)),
            Cards.DeckOf("B", (Cards.Basic("Forest"), 20)), new Pick(mode), handSize: 0);
        game.Emit(new StepBegan(Step.Main1, You));
        var card = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(card, Cards.Named(name), You, You, Zone.Hand)));
        foreach (var (color, amount) in mana)
            game.Emit(new ManaAdded(You, color, amount));
        game.Take(Assert.Single(game.LegalActions(You).OfType<CastSpell>(), a => a.Card == card), You);
        game.ResolveStack();
        return game;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void DoomsdayCanChooseTheSameModeXTimes(int x)
    {
        var game = Cast("Doomsday Confluence", "Dalek", (Color.Black, 2 * x + 1));
        Assert.Equal(x, Assert.Single(game.Log.OfType<ModesChosen>()).Modes.Count);
        Assert.Equal(x, game.BattlefieldOf(0).Count(o => o.IsToken && o.Card.Subtypes.Contains("Dalek")));
    }

    [Fact]
    public void CoalitionChoosesFiveIndependentPlayerTargets()
    {
        var game = Cast("Unite the Coalition", "draws a card", (Color.White, 3), (Color.Blue, 1), (Color.Black, 1), (Color.Red, 1), (Color.Green, 1));
        Assert.Equal(3, game.P0().Hand.Count);
        Assert.Equal(2, game.P1().Hand.Count);
    }

    [Fact]
    public void MaestrosCanTargetTheSameGraveyardCardForAllThreeChoices()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 20)),
            Cards.DeckOf("B", (Cards.Basic("Forest"), 20)), new Pick("monocolored"), handSize: 0);
        game.Emit(new StepBegan(Step.Main1, You));
        var bolt = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(bolt, Cards.Named("Lightning Bolt"), You, You, Zone.Hand)));
        game.MoveToZone(bolt, Zone.Graveyard, You);
        var spell = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(spell, Cards.Named("Maestros Confluence"), You, You, Zone.Hand)));
        foreach (var color in new[] { Color.Blue, Color.Black, Color.Red })
            game.Emit(new ManaAdded(You, color, 2));

        game.Take(Assert.Single(game.LegalActions(You).OfType<CastSpell>(), a => a.Card == spell), You);
        var targets = Assert.Single(game.State.Stack).Targets;
        Assert.Equal(3, targets.Count);
        Assert.All(targets, target => Assert.Equal(bolt, target.Object));
        game.ResolveStack();
        Assert.Equal(bolt, Assert.Single(game.P0().Hand));
    }

    [Fact]
    public void OrdinaryChooseTwoStillRequiresDistinctModes()
    {
        var game = Cast("Incendiary Command", "each creature", (Color.Red, 5));
        var chosen = Assert.Single(game.Log.OfType<ModesChosen>()).Modes;
        Assert.Equal(2, chosen.Distinct().Count());
    }

    [Fact]
    public void FieryConfluenceCanRepeatDamageWithoutAnArtifactTarget()
    {
        var game = Cast("Fiery Confluence", "each opponent", (Color.Red, 4));
        Assert.Equal(14, game.P1().Life);
    }
}
