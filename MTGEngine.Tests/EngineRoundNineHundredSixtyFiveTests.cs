namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and sixty-five, from the per-card sweep (ConsoleUtility sweep) and Sonnet subagent playtests.
/// </summary>
public sealed class EngineRoundNineHundredSixtyFiveTests
{
    static readonly PlayerId P0 = new(0);

    static ObjectId Put(Game game, CardDefinition card, PlayerId who, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, who, who, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, who);
        return id;
    }

    [Fact]
    public void An_activated_ability_is_offered_by_its_printed_line()
    {
        // Acidic Dagger's ability was offered as "Sequence".
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Plains"), P0);
        Put(game, Cards.Named("Grizzly Bears"), P0);
        var dagger = Put(game, Cards.Named("Acidic Dagger"), P0);
        var offered = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == dagger).ToList();
        Assert.NotEmpty(offered);
        Assert.All(offered, x => Assert.StartsWith("{4}, {T}:", x.Text));
    }

    [Fact]
    public void Each_trigger_on_a_line_is_named_by_its_own_sentence()
    {
        // "When Kroxa enters, sacrifice it unless it escaped. Whenever Kroxa enters or attacks, …": "(ability 2)".
        var card = Cards.Named("Kroxa, Titan of Death's Hunger");
        var names = card.Abilities.Select(x => x is MTGRulesIR.Model.LabeledAbility { Ability: var inner } ? inner : x).OfType<MTGRulesIR.Model.TriggeredAbility>()
            .Select(x => Interpreter.TriggerText.TryGetValue(x.Effect, out var text) ? text : null).ToList();
        Assert.Equal(2, names.Count(x => x is not null));
        Assert.Contains(names, x => x?.StartsWith("Whenever", StringComparison.Ordinal) == true);
    }

    [Theory]
    [InlineData("Ifnir Deadlands")]
    [InlineData("Mana Confluence")]
    public void A_land_that_pays_life_for_a_color_makes_spells_castable(string land)
    {
        // Ifnir Deadlands, the only black source: Fatal Push was never offered, and the player died holding it.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Named(land), P0);
        Put(game, Cards.Named("Grizzly Bears"), new PlayerId(1));
        var push = Put(game, Cards.Named("Fatal Push"), P0, Zone.Hand);
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == push);
        Assert.NotNull(cast);
        game.Take(cast, P0);
        Assert.Equal(Zone.Stack, game.State.Object(push).Zone);
        Assert.Equal(19, game.State.Player(P0).Life);
    }
}
