using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Urza's Saga: chapter II gives it "{2}, {t}: create a 0/0 construct with 'this token gets +1/+1 for each artifact you control'",
/// chapter III searches for an artifact with mana cost {0} or {1} (read as a nonland artifact of mana value 1 or less).
/// </summary>
public sealed class UrzasSagaTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Yes : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                YesNo => new DecisionResponse(Yes: true),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId InLibrary(Game game, string name)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Cards.Named(name), P0, P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Library, P0, position: 3);
        return id;
    }

    static Effect Chapter(int chapter) =>
        Cards.Named("Urza's Saga").Abilities.OfType<ChapterAbility>().Single(x => x.Chapters.Contains(chapter)).Effect;

    [Theory]
    [InlineData("Sol Ring", true)]
    [InlineData("Seat of the Synod", false)]
    public void Chapter_three_fetches_a_cheap_nonland_artifact(string card, bool fetched)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new Yes(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var wanted = InLibrary(game, card);

        Interpreter.Execute(Chapter(3), new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));

        Assert.Equal(fetched ? Zone.Battlefield : Zone.Library, game.State.Object(wanted).Zone);
    }

    [Fact]
    public void Chapter_two_grants_the_construct_ability()
    {
        var grant = Assert.IsType<GrantAbility>(Chapter(2));
        var make = Assert.IsType<ActivatedAbility>(grant.Ability);
        Assert.Contains(make.Costs, x => x is TapSelf);
        var token = Assert.IsType<TokenSpec>(Assert.IsType<CreateTokens>(make.Effect).Token);
        Assert.Contains("Construct", token.Subtypes);
    }
}
