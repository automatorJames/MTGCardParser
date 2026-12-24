using System.Collections.Immutable;
using Xunit;
using MTGDuel.Server.Assistant;
using MTGDuel.Server.Logs;
using MTGDuel.Server.Play;
using MTGDuel.Server.Playtest;
using MTGDuel.Server.Views;
using MTGEngine.Core;

namespace MTGDuel.Tests;

/// <summary>A creature's combat damage divided among the creatures it fights: one prompt for the whole division, its answer checked.</summary>
public sealed class DivideDamageTests
{
    static readonly DivideDamage Divide = new(new PlayerId(1), "Divide Ram's 5 damage among the creatures blocking it", new ObjectId(9), 5,
        [new DamageShare(new ObjectId(20), 4, 2), new DamageShare(new ObjectId(21), 4, 0), new DamageShare(new ObjectId(22), 3, 3)]);

    static PromptView Prompt => Prompts.ToPrompt(7, null, Divide);

    static ImmutableList<int> Answered(params int[] amounts) => Prompts.ToResponse(Divide, new PromptAnswer(7, Amounts: amounts)).Amounts;

    [Fact]
    public void The_prompt_shows_each_creature_with_whats_lethal_and_suggested()
    {
        Assert.Equal(("divide", 1, 5, 9), (Prompt.Kind, Prompt.Player, Prompt.Max, Prompt.Source));
        Assert.Equal([new ShareView(20, 4, 2), new ShareView(21, 4, 0), new ShareView(22, 3, 3)], Prompt.Shares);
    }

    [Fact]
    public void Only_a_division_of_all_the_damage_is_taken()
    {
        Assert.Equal([0, 5, 0], Answered(0, 5, 0));
        Assert.Equal([1, 1, 3], Answered(1, 1, 3));
        ImmutableList<int> suggested = [2, 0, 3];
        Assert.Equal(suggested, Answered(1, 1, 1));
        Assert.Equal(suggested, Answered(4, 4, 3));
        Assert.Equal(suggested, Answered(6, 0, -1));
        Assert.Equal(suggested, Answered(5));
        Assert.Equal(suggested, Answered(null));
    }

    [Fact]
    public void It_is_logged_and_read_back()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(RecordedResponse.From(new DecisionResponse(Amounts: [0, 5, 0])), EventJson.Options);
        Assert.Equal([0, 5, 0], System.Text.Json.JsonSerializer.Deserialize<RecordedResponse>(json, EventJson.Options).ToResponse().Amounts);
        Assert.DoesNotContain("mounts", System.Text.Json.JsonSerializer.Serialize(RecordedResponse.From(new DecisionResponse(Index: 2)), EventJson.Options));
    }

    // A game logged when each creature but the last was asked about by itself, until no damage was left.
    [Fact]
    public void The_numbers_of_an_older_log_make_the_same_division()
    {
        DecisionResponse From(params int[] numbers)
        {
            var given = new Queue<int>(numbers);
            var response = RecordedResponse.FromNumbers(Divide, given.Dequeue);
            Assert.Empty(given);
            return response;
        }
        Assert.Equal([2, 0, 3], From(2, 0).Amounts);
        Assert.Equal([1, 4, 0], From(1, 4).Amounts);
        Assert.Equal([5, 0, 0], From(5).Amounts);
        Assert.Equal([5, 0, 0], From(9).Amounts);
    }

    [Fact]
    public void A_resumed_answer_holds_only_for_the_same_division()
    {
        static DecisionResponse Refit(DivideDamage asked, ResumedAnswer answer) => (DecisionResponse)typeof(MTGDuel.Server.Play.Match)
            .GetMethod("Refit", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, [null, asked, answer]);
        var saved = new ResumedAnswer(0, new DecisionResponse(Amounts: [0, 5, 0]), false, Prompt);
        Assert.Equal([0, 5, 0], Refit(Divide, saved).Amounts);
        Assert.Null(Refit(Divide with { Total = 6 }, saved));
        Assert.Null(Refit(Divide with { Among = Divide.Among.SetItem(1, new DamageShare(new ObjectId(21), 3, 0)) }, saved));
    }

    [Fact]
    public void A_playtester_gives_an_amount_for_each_and_a_wrong_sum_is_refused()
    {
        PromptAnswer Answer(int[] amounts, int? number = null) => PlaytestText.Answer(Prompt, null, null, null, number, false, amounts: amounts);
        Assert.Equal([0, 1, 4], Answer([0, 1, 4]).Amounts);
        Assert.Equal([2, 0, 3], Answer(null).Amounts);
        foreach (var wrong in new int[][] { [1, 1, 1], [5], [6, 0, -1] })
            Assert.Contains("5 in all", Assert.Throws<ArgumentException>(() => Answer(wrong)).Message);
        Assert.Throws<ArgumentException>(() => Answer(null, number: 3));
        var view = new SeatView("m", 1, 1, 5, 1, "CombatDamage", 1, [], [], [], false, null, false);
        Assert.Contains("4 is lethal; 0 suggested", CompactText.Decision(view, Prompt));
        Assert.Contains("amounts=[", PlaytestText.Decision(view, Prompt));
    }
}
