using System.Collections.Immutable;
using MTGDuel.Server.Logs;
using MTGDuel.Server.Views;
using MTGEngine.Agents;
using MTGEngine.Core;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>Engine decisions as prompts and answers back: backing out of a spell's or ability's targets; what each action is called.</summary>
public sealed class PromptTests(Corpus corpus) : IClassFixture<Corpus>
{
    static readonly PlayerId P0 = new(0);
    static readonly ImmutableList<TargetRef> Candidates = [TargetRef.Of(new PlayerId(1)), TargetRef.Of(new ObjectId(7))];

    static ChooseTargets Targets(bool cancelable) => new(P0, "Choose a target", Candidates, 1, 1, new ObjectId(3), null, cancelable);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_targets_prompt_says_whether_it_may_be_backed_out_of(bool cancelable)
    {
        var prompt = Prompts.ToPrompt(5, null, Targets(cancelable));
        Assert.Equal("targets", prompt.Kind);
        Assert.Equal(cancelable, prompt.Cancelable);
    }

    [Fact]
    public void Cancel_backs_out_of_a_cancelable_prompt()
    {
        var response = Prompts.ToResponse(Targets(true), new PromptAnswer(5, Cancel: true));
        Assert.True(response.Cancel);
    }

    [Fact]
    public void Cancel_is_refused_where_backing_out_isnt_allowed_and_the_targets_answer_stands()
    {
        var answer = new PromptAnswer(5, Targets: [new TargetView(7, null, null)], Cancel: true);
        var response = Prompts.ToResponse(Targets(false), answer);
        Assert.False(response.Cancel);
        Assert.Equal([TargetRef.Of(new ObjectId(7))], response.Targets);
    }

    [Fact]
    public void A_recorded_cancel_replays_as_a_cancel()
    {
        var recorded = RecordedResponse.From(new DecisionResponse(Cancel: true));
        Assert.True(recorded.Cancel);
        Assert.True(recorded.ToResponse().Cancel);
        Assert.False(RecordedResponse.From(new DecisionResponse(Index: 2)).ToResponse().Cancel);
    }

    /// <summary>A game on its first main phase with eight Mountains out and a Room (Glassworks // Shattered Yard) in hand.</summary>
    Game WithRoomInHand(out ObjectId room)
    {
        var mountain = corpus.Catalog.Definition("Mountain");
        var deck = new Deck("A", Enumerable.Repeat(mountain, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var _ in Enumerable.Range(0, 8))
            Put(game, mountain, Zone.Battlefield);
        room = Put(game, corpus.Catalog.Definition("Glassworks // Shattered Yard"), Zone.Hand);
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        return id;
    }

    [Fact]
    public void A_rooms_two_casts_are_named_by_their_doors()
    {
        var game = WithRoomInHand(out var room);
        var prompt = Prompts.ToPrompt(1, game.State, new ChooseAction(P0, game.LegalActions(P0)));
        var casts = prompt.Actions.Where(x => x.Kind == "cast" && x.Object == room.Value).Select(x => x.Text).OrderBy(x => x).ToList();
        Assert.Equal(["Cast Glassworks", "Cast Shattered Yard"], casts);
    }

    [Fact]
    public void Unlocking_a_door_is_named_by_the_locked_door_and_offered_on_the_room()
    {
        var game = WithRoomInHand(out var room);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == room && x.Alternative != Game.BackFaceCast), P0);
        while (game.State.Stack.Count > 0)
            game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(room).Zone);
        var prompt = Prompts.ToPrompt(2, game.State, new ChooseAction(P0, game.LegalActions(P0)));
        var unlock = Assert.Single(prompt.Actions, x => x.Text.StartsWith("Unlock"));
        Assert.Equal("Unlock Shattered Yard", unlock.Text);
        Assert.Equal("activate", unlock.Kind);
        Assert.Equal(room.Value, unlock.Object);
    }

    /// <summary>
    /// The server plays the cards the engine runs, judged as the lowering report judges them: a sorcery's bare "manifest
    /// dread" line is the keyword action (Under the Skin was refused), while a card that transforms without its back face
    /// still isn't offered.
    /// </summary>
    [Fact]
    public void The_server_plays_what_the_engine_runs()
    {
        var runnable = corpus.Catalog.RunnableNames.ToHashSet();
        Assert.Contains("Under the Skin", runnable);
        Assert.Contains("Growing Dread", runnable);
        Assert.DoesNotContain("Mysterious Tome // Chilling Chronicle", runnable);
    }
}
