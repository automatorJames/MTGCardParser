namespace MTGEngine.Tests;

/// <summary>
/// Mana abilities with something more (batch 1010): "if that mana is spent to cast a non-human creature spell, that creature
/// enters with an additional +1/+1 counter on it" (Animal Attendant, Biophagus), "if any of that mana is spent on a creature
/// spell, it gains haste until end of turn" after an exert cost (Arena of Glory), "spend this mana only to cast a legendary
/// spell, and that spell can't be countered" (Delighted Halfling), "any color among legendary creature cards in your
/// graveyard" (The Grey Havens) and "if a card is exiled with this land, add {c}{c} instead" (Ugin's Labyrinth).
/// </summary>
public sealed class ActivatedManaRiderTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Eager : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: true),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Game Start()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Eager(), new Eager(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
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

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Settle(game);
    }

    static int PlusOnes(Game game, ObjectId id) => game.State.Object(id).Counters?.GetValueOrDefault("+1/+1") ?? 0;

    [Theory]
    [InlineData("Animal Attendant", "Bear", 1)]
    [InlineData("Animal Attendant", "Human", 0)]
    [InlineData("Biophagus", "Human", 1)]
    public void A_creature_cast_with_the_mana_enters_with_a_counter(string source, string type, int counters)
    {
        var game = Start();
        Put(game, Cards.Named(source));
        var creature = Put(game, Cards.Vanilla("Test " + type, "{W}", 2, 2, type), Zone.Hand);

        // Only the creature's mana ability can pay {W}.
        Cast(game, creature);

        Assert.Equal(Zone.Battlefield, game.State.Object(creature).Zone);
        // Negative case: Animal Attendant's counter is only for a non-Human creature.
        Assert.Equal(counters, PlusOnes(game, creature));
    }

    [Fact]
    public void A_creature_cast_with_other_mana_gets_no_counter()
    {
        var game = Start();
        Put(game, Cards.Named("Animal Attendant"));
        Put(game, Cards.Basic("Plains"));
        game.Emit(new ManaAdded(P0, Color.White, 1));
        var creature = Put(game, Cards.Vanilla("Test Bear", "{W}", 2, 2, "Bear"), Zone.Hand);

        Cast(game, creature);

        Assert.Equal(0, PlusOnes(game, creature));
    }

    [Fact]
    public void Arena_of_glory_exerted_gives_a_creature_cast_with_its_mana_haste()
    {
        var game = Start();
        // (A mountain, so the arena enters untapped, and pays its {r}.)
        Put(game, Cards.Basic("Mountain"));
        var arena = Put(game, Cards.Named("Arena of Glory"));
        var exert = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == arena).ToList();
        game.Take(exert.First(x => x.Text.Contains("exert", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        var goblin = Put(game, Cards.Vanilla("Test Goblin", "{1}{R}", 2, 1, "Goblin"), Zone.Hand);
        game.Emit(new StepBegan(Step.Main1, P0));

        Cast(game, goblin);

        Assert.Equal(Zone.Battlefield, game.State.Object(goblin).Zone);
        Assert.True(Characteristics.Of(game.State, game.State.Object(goblin)).HasKeyword("Haste"));
    }

    [Theory]
    [InlineData(true, Zone.Stack)]
    [InlineData(false, Zone.Graveyard)]
    public void Delighted_halflings_mana_makes_a_legendary_spell_uncounterable(bool halfling, Zone ends)
    {
        var game = Start();
        Put(game, halfling ? Cards.Named("Delighted Halfling") : Cards.Basic("Plains"));
        var isamaru = Put(game, Cards.Named("Isamaru, Hound of Konda"), Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == isamaru), P0);
        game.CounterSpell(isamaru);

        // Negative case: paid for with a plains, it's countered.
        Assert.Equal(ends, game.State.Object(isamaru).Zone);
    }

    [Fact]
    public void Delighted_halflings_any_color_pays_only_for_legendary_spells()
    {
        var game = Start();
        var halfling = Put(game, Cards.Named("Delighted Halfling"));
        var bear = Put(game, Cards.Vanilla("Test Bear", "{W}", 2, 2, "Bear"), Zone.Hand);

        Assert.False(CanCast(game, bear));
        Assert.Contains(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == halfling);
    }

    [Theory]
    [InlineData("Isamaru, Hound of Konda", true)]
    [InlineData("Elite Vanguard", false)]
    public void The_grey_havens_makes_the_colors_of_legendary_creature_cards_in_your_graveyard(string dead, bool castable)
    {
        var game = Start();
        Put(game, Cards.Named("The Grey Havens"));
        Put(game, Cards.Named(dead), Zone.Graveyard);
        var bear = Put(game, Cards.Vanilla("Test Bear", "{W}", 2, 2, "Bear"), Zone.Hand);

        // Negative case: a nonlegendary white creature card gives it no white.
        Assert.Equal(castable, CanCast(game, bear));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Ugins_labyrinth_adds_two_with_a_card_exiled_with_it(bool imprinted, bool castable)
    {
        var game = Start();
        var labyrinth = Put(game, Cards.Named("Ugin's Labyrinth"));
        if (imprinted)
        {
            var card = Put(game, Cards.Named("Ornithopter"), Zone.Exile);
            game.Emit(new ExiledWith(new ExileLink(labyrinth, game.State.Object(labyrinth).ZoneChangeCount, card, game.State.Object(card).ZoneChangeCount)));
        }
        var stone = Put(game, Cards.Named("Mind Stone"), Zone.Hand);

        // Negative case: with nothing exiled, it adds one.
        Assert.Equal(castable, CanCast(game, stone));
    }
}
