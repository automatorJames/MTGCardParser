namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and thirty-eight: controlling another player during their next turn, tiered spells, paying
/// any amount of life or mana, spells cast for life equal to their mana value, and an additional land under a condition.
/// </summary>
public sealed class EngineRoundOneHundredThirtyEightTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes or no, a number and a choice as told; passes priority.</summary>
    sealed class EagerAgent(bool yes = true, int pick = 0, int? number = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: Math.Clamp(number ?? asked.Max, asked.Min, asked.Max)),
                ChooseOne one => new DecisionResponse(Math.Min(pick, one.Options.Count - 1)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    /// <summary>A game in the first player's first main phase; the first player says yes, the second no.</summary>
    static Game Started(int pick = 0, int? number = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(true, pick, number), new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static List<ObjectId> Lands(Game game, string basic, int count, int player = 0) =>
        Enumerable.Range(0, count).Select(_ => Put(game, Cards.Basic(basic), player)).ToList();

    static ObjectId Cast(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        return spell;
    }

    static void Activate(Game game, ObjectId source, string starting = null)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source && (starting is null || x.Text.StartsWith(starting, StringComparison.Ordinal))), P0);
        Settle(game);
    }

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    /// <summary>Who answers for the second player: the first player's agent says yes, the second's no.</summary>
    static bool FirstDecidesForSecond(Game game) => game.Decide(new YesNo(P1, "?")).Yes;

    [Fact]
    public void MindslaverControlsThePlayerDuringTheirNextTurn()
    {
        // "{4}, {T}, Sacrifice Mindslaver: You control target player during that player's next turn."
        var game = Started();
        Lands(game, "Forest", 4);
        var mindslaver = Put(game, Cards.Named("Mindslaver"), 0);
        Activate(game, mindslaver);
        Assert.Equal(Zone.Graveyard, game.State.Object(mindslaver).Zone);
        Assert.False(FirstDecidesForSecond(game));
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        Assert.True(FirstDecidesForSecond(game));
        Assert.Equal(P0, game.State.DecidingFor(P1));
        Assert.Equal(P0, game.State.DecidingFor(P0));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        Assert.False(FirstDecidesForSecond(game));
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        Assert.False(FirstDecidesForSecond(game));
    }

    [Fact]
    public void WorstFearsControlsThePlayerAndIsExiled()
    {
        // "You control target player during that player's next turn. Exile Worst Fears."
        var game = Started();
        Lands(game, "Swamp", 8);
        var fears = Cast(game, Cards.Named("Worst Fears"));
        Assert.Equal(Zone.Exile, game.State.Object(fears).Zone);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        Assert.True(FirstDecidesForSecond(game));
    }

    [Fact]
    public void SorinMarkovControlsThePlayer()
    {
        // "[−7]: You control target player during that player's next turn."
        var game = Started();
        var sorin = Put(game, Cards.Named("Sorin Markov"), 0);
        game.Emit(new CountersChanged(sorin, "loyalty", 5));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == sorin && x.Index == 2), P0);
        Settle(game);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        Assert.True(FirstDecidesForSecond(game));
    }

    [Theory]
    [InlineData(0, 1, 3)]
    [InlineData(1, 3, 3)]
    [InlineData(1, 1, 1)]
    public void FireMagicIsCastForTheTierChosen(int tier, int mountains, int tapped)
    {
        // "Tiered (Choose one additional cost.)" "• Fire — {0} — Fire Magic deals 1 damage to each creature." "• Fira — {2} — … 2 damage …" ({R}.)
        var game = Started(pick: tier);
        var lands = Lands(game, "Mountain", mountains);
        if (tapped > mountains)
            lands.AddRange(Lands(game, "Mountain", tapped - mountains));
        var ox = Put(game, Ox, 1);
        var cub = Put(game, Cub, 1);
        var magic = Put(game, Cards.Named("Fire Magic"), 0, Zone.Hand);
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == magic);
        Assert.NotNull(cast);
        game.Take(cast, P0);
        Settle(game);
        if (tier == 1 && mountains < 3)
        {
            // Fira can't be paid for with one Mountain: nothing was cast for nothing.
            Assert.True(game.State.Object(magic).Zone == Zone.Hand || game.State.Object(ox).Damage <= 1);
            return;
        }
        Assert.Equal(Zone.Graveyard, game.State.Object(magic).Zone);
        Assert.Equal(tier + 1, game.State.Object(ox).Damage);
        Assert.Equal(Zone.Graveyard, game.State.Object(cub).Zone);
        Assert.Equal(tier == 0 ? 1 : 3, lands.Count(x => game.State.Object(x).Tapped));
    }

    [Fact]
    public void VizkopaConfessorPaysAnyAmountOfLife()
    {
        // "When this creature enters, pay any amount of life. Target opponent reveals that many cards from their hand. You choose one of them and exile it."
        var game = Started(number: 3);
        var hand = Enumerable.Range(0, 4).Select(_ => Put(game, Cub, 1, Zone.Hand)).ToList();
        Put(game, Cards.Named("Vizkopa Confessor"), 0);
        Settle(game);
        Assert.Equal(17, game.State.Player(P0).Life);
        Assert.Equal(1, hand.Count(x => game.State.Object(x).Zone == Zone.Exile));
        Assert.Equal(3, hand.Count(x => game.State.Object(x).Zone == Zone.Hand));
    }

    [Fact]
    public void KarnLivingLegacyPaysAnyAmountOfMana()
    {
        // "[−1]: Pay any amount of mana. Look at that many cards from the top of your library, then put one of those cards into your hand and the rest on the bottom of your library in a random order."
        var game = Started(number: 2);
        var forests = Lands(game, "Forest", 3);
        var karn = Put(game, Cards.Named("Karn, Living Legacy"), 0);
        var hand = game.State.Player(P0).Hand.Count;
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == karn && x.Index == 1), P0);
        Settle(game);
        Assert.Equal(2, forests.Count(x => game.State.Object(x).Tapped));
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void BolassCitadelCastsFromTheTopForLife()
    {
        // "You may play lands and cast spells from the top of your library. If you cast a spell this way, pay life equal to its mana value rather than pay its mana cost."
        var game = Started();
        Put(game, Cards.Named("Bolas's Citadel"), 0);
        var ox = Put(game, Ox, 0, Zone.Library);
        Assert.Equal(ox, game.State.Player(P0).Library[0]);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == ox), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(ox).Zone);
        Assert.Equal(18, game.State.Player(P0).Life);
    }

    [Fact]
    public void BolassCitadelNeedsTheLife()
    {
        var game = Started();
        Put(game, Cards.Named("Bolas's Citadel"), 0);
        var giant = Put(game, Cards.Vanilla("Giant", "{5}{G}", 7, 7), 0, Zone.Library);
        game.ChangeLife(P0, -15, "test");
        Lands(game, "Forest", 6);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == giant);
    }

    [Fact]
    public void InsideInformationsCardsAreCastForLife()
    {
        // "Exile the top X cards of target opponent's library. You may play those cards this turn. If you cast a spell this way, pay life equal to its mana value rather than pay its mana cost."
        var game = Started(number: 1);
        Lands(game, "Island", 3);
        Lands(game, "Swamp", 3);
        var ox = Put(game, Ox, 1, Zone.Library);
        Cast(game, Cards.Named("Inside Information"));
        Assert.Equal(Zone.Exile, game.State.Object(ox).Zone);
        var untapped = game.State.Battlefield.Count(x => x.Controller == P0 && !x.Tapped);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == ox), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(ox).Zone);
        Assert.Equal(P0, game.State.Object(ox).Controller);
        Assert.Equal(18, game.State.Player(P0).Life);
        Assert.Equal(untapped, game.State.Battlefield.Count(x => x.Controller == P0 && !x.Tapped && x.Id != ox));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ThranduilsCompanyGivesALandWithAnotherElf(bool elf)
    {
        // "As long as you control another Elf, you may play an additional land on each of your turns."
        var game = Started();
        Put(game, Cards.Named("Thranduil's Company"), 0);
        if (elf)
            Put(game, Cards.Vanilla("Scout", "{G}", 1, 1, "Elf"), 0);
        var first = Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == first), P0);
        Settle(game);
        Assert.Equal(elf, game.LegalActions(P0).OfType<PlayLand>().Any());
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Admiral's Order", "Bolas's Citadel", "Construct a Cosmic Cube", "Fire Magic", "Gwenom, Remorseless", "Ice Magic", "Inside Information", "Karn, Living Legacy", "Mindslaver",
                     "Nashi, Moon Sage's Scion", "Plunge into Darkness", "Restoration Magic", "Sorin Markov", "The Dominion Bracelet", "Thranduil's Company", "Thunder Magic", "Vizkopa Confessor", "Worst Fears",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
