using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and sixty-seven, from Sonnet subagent playtests and corpus checks on their findings.
/// </summary>
public sealed class EngineRoundNineHundredSixtySevenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId who, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, who, who, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, who);
        return id;
    }

    sealed class Yes : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, 1)).Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    [Fact]
    public void Gonti_lets_its_controller_cast_the_card_it_exiled()
    {
        // Thief of Sanity's reading (batch 657): "that card" was the cards put on the bottom after it.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Named("Grizzly Bears"), 30)), new Yes(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Swamp"), P0);
        Put(game, Cards.Named("Gonti, Lord of Luxury"), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        var exiled = game.State.Objects.Values.Where(x => x.Owner == P1 && x.Zone == Zone.Exile).Select(x => x.Id).ToList();
        Assert.Single(exiled);
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == exiled[0]);
    }

    [Theory]
    [InlineData("Opt", true)]
    [InlineData("Grizzly Bears", false)]
    public void Rediscover_the_way_chapter_three_counts_each_noncreature_spell_that_turn(string spell, bool strikes)
    {
        // As Showdown of the Skalds' (batch 657): a one-shot delayed effect on a play-card event that never came.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Yes(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Forest"), P0);
        Put(game, Cards.Basic("Island"), P0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), P0);
        var saga = Put(game, Cards.Named("Rediscover the Way"), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        for (var i = 0; i < 2; i++)
        {
            game.Emit(new CountersChanged(saga, "lore", 1));
            game.CheckStateAndTriggers();
            game.ResolveStack();
        }
        var cast = Put(game, Cards.Named(spell), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == cast), P0);
        game.ResolveStack();
        Assert.Equal(strikes, Characteristics.Of(game.State, game.State.Object(bear)).HasKeyword("DoubleStrike"));
    }

    sealed class Number(int x) : IDecisionMaker
    {
        public List<Decision> Seen { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Seen.Add(decision);
            return decision switch
            {
                ChooseNumber => new DecisionResponse(Number: x),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, 1)).Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Ugins_minus_x_asks_for_x(int x, bool exiled)
    {
        // Offered as "[0]", activated for X = 0: nothing exiled, no loyalty removed.
        var me = new Number(x);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), me, new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var ugin = Put(game, Cards.Named("Ugin, the Spirit Dragon"), P0);
        game.Emit(new CountersChanged(ugin, "loyalty", 7 - game.State.Object(ugin).CountersOf("loyalty")));
        var bear = Put(game, Cards.Named("Grizzly Bears"), P1);
        var minus = game.LegalActions(P0).OfType<ActivateAbility>().Single(a => a.Source == ugin && a.Text.StartsWith("[−X]", StringComparison.Ordinal));
        game.Take(minus, P0);
        game.ResolveStack();
        Assert.Contains(me.Seen, d => d is ChooseNumber { Max: 7 });
        Assert.Equal(7 - x, game.State.Object(ugin).CountersOf("loyalty"));
        Assert.Equal(exiled ? Zone.Exile : Zone.Battlefield, game.State.Object(bear).Zone);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Chromatic_sphere_makes_a_spell_needing_its_color_castable(bool sphere)
    {
        // Ancient Stirrings wasn't offered with a Sphere as the only green source, and the turn passed by itself.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new Yes(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Basic("Plains"), P0);
        Put(game, Cards.Basic("Plains"), P0);
        var held = game.State.Player(P0).Hand.Count;
        if (sphere)
            Put(game, Cards.Named("Chromatic Sphere"), P0);
        var stirrings = Put(game, Cards.Named("Ancient Stirrings"), P0, Zone.Hand);
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == stirrings);
        Assert.Equal(sphere, cast is not null);
        if (!sphere)
            return;
        game.Take(cast, P0);
        Assert.Equal(Zone.Stack, game.State.Object(stirrings).Zone);
        // The Sphere was sacrificed and drew its card.
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Name == "Chromatic Sphere");
        Assert.Equal(held + 1, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void Dark_depths_ability_names_the_card()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Plains"), P0);
        var depths = Put(game, Cards.Named("Dark Depths"), P0);
        var offered = game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == depths);
        Assert.Contains("Dark Depths", offered.Text);
        Assert.DoesNotContain("{", offered.Text.Replace("{3}", ""));
    }

    [Theory]
    [InlineData("Soul Salvage", Intent.Help)]
    [InlineData("Unsummon", Intent.Harm)]
    public void Returning_cards_from_a_graveyard_to_hand_is_help_not_a_bounce(string spell, Intent expected)
    {
        // The bot cast Soul Salvage choosing none of its own creature cards.
        var me = new Number(0);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), me, new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic(spell == "Unsummon" ? "Island" : "Swamp"), P0);
        Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Graveyard);
        Put(game, Cards.Named("Grizzly Bears"), P1);
        var card = Put(game, Cards.Named(spell), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        var asked = me.Seen.OfType<ChooseTargets>().First();
        Assert.Equal(expected, TargetIntent.Of(game.State, asked).Intent);
    }
}
