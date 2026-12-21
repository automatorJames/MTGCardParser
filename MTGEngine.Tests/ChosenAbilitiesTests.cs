namespace MTGEngine.Tests;

public sealed class ChosenAbilitiesTests
{
    static readonly PlayerId You = new(0);
    static readonly PlayerId Opp = new(1);

    sealed class SequentialPicker(params string[] picks) : IDecisionMaker
    {
        int _index;
        public List<IReadOnlyList<string>> SeenOptions { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseOne ask)
            {
                SeenOptions.Add(ask.Options);
                if (_index < picks.Length)
                {
                    var wanted = picks[_index++];
                    var idx = ask.Options.FindIndex(x => string.Equals(x, wanted, StringComparison.OrdinalIgnoreCase));
                    return DecisionResponse.Choose(Math.Max(0, idx));
                }
                return DecisionResponse.Choose(0);
            }
            return DecisionResponse.Pass;
        }
    }

    static readonly CardDefinition HumanSoldier = Cards.Vanilla("Test Human", "{1}{W}", 2, 2, "Human", "Soldier");

    static readonly CardDefinition Bear = Cards.Vanilla("Test Bear", "{1}{G}", 2, 2, "Bear");

    static (Game game, ObjectId entered, SequentialPicker picker) CastLeader(string name, params string[] picks)
    {
        var picker = new SequentialPicker(picks);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 20)),
            Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), picker, handSize: 0);
        game.Emit(new StepBegan(Step.Main1, You));
        var card = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(card, Cards.Named(name), You, You, Zone.Hand)));
        game.Emit(new ManaAdded(You, Color.White, 4));
        game.Take(Assert.Single(game.LegalActions(You).OfType<CastSpell>(), a => a.Card == card), You);
        game.ResolveStack();
        return (game, card, picker);
    }

    [Fact]
    public void GreymondGrantsBothChosenAbilitiesToHumansYouControlOnly()
    {
        var (game, greymond, picker) = CastLeader("Greymond, Avacyn's Stalwart", "FirstStrike", "Lifelink");

        // Second prompt must exclude the first chosen ability.
        Assert.Equal(2, picker.SeenOptions.Count);
        Assert.Equal(3, picker.SeenOptions[0].Count);
        Assert.Equal(2, picker.SeenOptions[1].Count);
        Assert.DoesNotContain("FirstStrike", picker.SeenOptions[1]);

        var allyHuman = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(allyHuman, HumanSoldier, You, You, Zone.Battlefield)));
        var allyBear = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(allyBear, Bear, You, You, Zone.Battlefield)));
        var oppHuman = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(oppHuman, HumanSoldier, Opp, Opp, Zone.Battlefield)));

        var greymondTraits = Characteristics.Of(game.State, game.State.Object(greymond));
        Assert.True(greymondTraits.HasKeyword("FirstStrike"));
        Assert.True(greymondTraits.HasKeyword("Lifelink"));
        Assert.False(greymondTraits.HasKeyword("Vigilance"));

        var allyHumanTraits = Characteristics.Of(game.State, game.State.Object(allyHuman));
        Assert.True(allyHumanTraits.HasKeyword("FirstStrike"));
        Assert.True(allyHumanTraits.HasKeyword("Lifelink"));
        Assert.False(allyHumanTraits.HasKeyword("Vigilance"));

        // Negative cases: non-Human you control and opponent's Human do not get the chosen abilities.
        var bearTraits = Characteristics.Of(game.State, game.State.Object(allyBear));
        Assert.False(bearTraits.HasKeyword("FirstStrike"));
        Assert.False(bearTraits.HasKeyword("Lifelink"));

        var oppTraits = Characteristics.Of(game.State, game.State.Object(oppHuman));
        Assert.False(oppTraits.HasKeyword("FirstStrike"));
        Assert.False(oppTraits.HasKeyword("Lifelink"));
    }

    [Fact]
    public void RickGrantsBothChosenAbilitiesAndForcesDistinctChoices()
    {
        var (game, rick, _) = CastLeader("Rick, Steadfast Leader", "Vigilance", "Lifelink");

        var traits = Characteristics.Of(game.State, game.State.Object(rick));
        Assert.True(traits.HasKeyword("Vigilance"));
        Assert.True(traits.HasKeyword("Lifelink"));
        Assert.False(traits.HasKeyword("FirstStrike"));
    }
}
