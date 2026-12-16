using System.Collections.Immutable;
using MTGDuel.Server.Logs;
using MTGDuel.Server.Views;
using MTGEngine.Core;
using Xunit;

namespace MTGDuel.Tests;

/// <summary>Engine decisions as prompts and answers back: backing out of a spell's or ability's targets.</summary>
public sealed class PromptTests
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
}
