namespace MTGRulesIR.Tests;

/// <summary>Round sixteen of the lowering: zones named together, and "until the end of your next turn" as a duration.</summary>
[Collection(nameof(GrammarCollection))]
public sealed class RoundSixteenTests(GrammarFixture fixture)
{
    [Fact]
    public void ChoosingFromAPlayersGraveyardNamesTheZone()
    {
        var effect = Assert.IsType<EffectLine>(fixture.LowerAbility("target opponent chooses an artifact card in their graveyard.")).Effect;
        var choose = Assert.IsType<ChooseCards>(effect);
        var from = Assert.IsType<ObjectSelector>(choose.From);
        Assert.Equal("Graveyard", from.Filter.Zone.Zone);
    }

    [Fact]
    public void TwoZonesNamedTogetherAreBothKept()
    {
        var effect = Assert.IsType<EffectLine>(fixture.LowerAbility("you choose a nonland card from that player's graveyard or hand and exile it.")).Effect;
        var choose = Assert.IsType<ChooseCards>(Assert.IsType<Sequence>(effect).Steps[0]);
        var from = Assert.IsType<ObjectSelector>(choose.From);
        Assert.Equal("Graveyard/Hand", from.Filter.Zone.Zone);
    }

    [Fact]
    public void PlayingUntilTheEndOfYourNextTurnLastsRatherThanWaits()
    {
        var rules = fixture.Lower("exile the top card of your library. you may play it until the end of your next turn.", "Sorcery");
        var lasting = Assert.IsType<Lasting>(Assert.IsType<SpellAbility>(rules.Lines[0].Abilities[1]).Effect);
        var until = Assert.IsType<UntilPhase>(lasting.Duration);
        Assert.Equal("Turn", until.Phase.Phase);
        Assert.Equal("End", until.Phase.Part);
        Assert.True(until.Phase.Next);
        Assert.IsType<PlayCard>(Assert.IsType<Optional>(lasting.Effect).Effect);
    }
}
