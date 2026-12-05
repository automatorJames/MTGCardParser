namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and twenty-six: keywords a permanent gives to spells, and to cards in a hand or a
/// graveyard. "Instant and sorcery spells you control have rebound", "the first spell you cast each turn has cascade",
/// "spells you cast have ripple 4", "each creature card in your graveyard has unearth {2}{b}" and the like lower to the
/// keyword given to what a selector names; the engine looked for these keywords on the card alone, so the permanents
/// did nothing.
/// </summary>
public sealed class EngineRoundOneHundredTwentySixTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes as much as it may: every target offered, the other player's first, yes to every question; passes priority.</summary>
    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Lands(Game game, string basic, int count, int player = 0)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(basic), player);
    }

    static bool CanCast(Game game, ObjectId card, PlayerId? player = null) => game.LegalActions(player ?? P0).OfType<CastSpell>().Any(x => x.Card == card);

    /// <summary>A card in the first player's hand, cast and resolved with all it sets off.</summary>
    static ObjectId Cast(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        return spell;
    }

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    static CardDefinition Golem => Cards.Vanilla("Golem", "{3}", 3, 3) with { Types = ["Artifact", "Creature"] };

    [Fact]
    public void CastThroughTimeGivesRebound()
    {
        // "Instant and sorcery spells you control have rebound."
        var game = Started();
        Put(game, Cards.Named("Cast Through Time"), 0);
        Lands(game, "Mountain", 1);
        var shock = Cast(game, Cards.Named("Shock"));
        Assert.Equal(18, game.P1().Life);
        Assert.Equal(Zone.Exile, game.State.Object(shock).Zone);
    }

    [Fact]
    public void WithoutItASpellGoesToTheGraveyard()
    {
        var game = Started();
        Lands(game, "Mountain", 1);
        var shock = Cast(game, Cards.Named("Shock"));
        Assert.Equal(Zone.Graveyard, game.State.Object(shock).Zone);
    }

    [Fact]
    public void SoulfireGrandMasterGivesSpellsLifelink()
    {
        // "Instant and sorcery spells you control have lifelink."
        var game = Started();
        Put(game, Cards.Named("Soulfire Grand Master"), 0);
        Lands(game, "Mountain", 1);
        Cast(game, Cards.Named("Shock"));
        Assert.Equal(18, game.P1().Life);
        Assert.Equal(22, game.P0().Life);
    }

    [Fact]
    public void PestilentSpiritGivesSpellsDeathtouch()
    {
        // "Instant and sorcery spells you control have deathtouch."
        var game = Started();
        Put(game, Cards.Named("Pestilent Spirit"), 0);
        var ox = Put(game, Ox, 1);
        Lands(game, "Mountain", 1);
        Cast(game, Cards.Named("Shock"));
        Assert.Equal(Zone.Graveyard, game.State.Object(ox).Zone);
    }

    [Fact]
    public void JudithGivesTheSpellDeathtouchAndLifelink()
    {
        // "Whenever you cast an instant or sorcery spell, choose one — • That spell gains deathtouch and lifelink. • …"
        var game = Started();
        Put(game, Cards.Named("Judith, Carnage Connoisseur"), 0);
        var ox = Put(game, Ox, 1);
        Lands(game, "Mountain", 1);
        Cast(game, Cards.Named("Shock"));
        Assert.Equal(Zone.Graveyard, game.State.Object(ox).Zone);
        Assert.Equal(22, game.P0().Life);
    }

    [Fact]
    public void PrismariGivesSpellsStorm()
    {
        // "Instant and sorcery spells you cast have storm."
        var game = Started();
        Put(game, Cards.Named("Prismari, the Inspiration"), 0);
        Lands(game, "Mountain", 2);
        Cast(game, Cards.Named("Shock"));
        Assert.Equal(18, game.P1().Life);
        // The second spell of the turn is copied once.
        Cast(game, Cards.Named("Lightning Bolt"));
        Assert.Equal(12, game.P1().Life);
    }

    [Fact]
    public void MaelstromNexusGivesTheFirstSpellCascade()
    {
        // "The first spell you cast each turn has cascade."
        var game = Started();
        Put(game, Cards.Named("Maelstrom Nexus"), 0);
        var cub = Put(game, Cub, 0, Zone.Library);
        var second = Put(game, Cub, 0, Zone.Library);
        Lands(game, "Swamp", 6);
        Cast(game, Cards.Named("Read the Bones"));
        // One of the two was found by the cascade and cast for nothing.
        Assert.Equal(1, new[] { cub, second }.Count(x => game.State.Object(x).Zone == Zone.Battlefield));
        // The second spell of the turn has none.
        Cast(game, Cards.Named("Read the Bones"));
        Assert.Equal(1, new[] { cub, second }.Count(x => game.State.Object(x).Zone == Zone.Battlefield));
    }

    [Fact]
    public void ThrummingStoneGivesSpellsRipple()
    {
        // "Spells you cast have ripple 4."
        var game = Started();
        Put(game, Cards.Named("Thrumming Stone"), 0);
        Lands(game, "Forest", 1);
        // The top four cards of the library, two of them with the spell's name.
        var cubs = new[] { Put(game, Cub, 0, Zone.Library), Put(game, Cub, 0, Zone.Library) };
        foreach (var cub in cubs)
            game.MoveToZone(cub, Zone.Library, position: 0);
        var top = game.P0().Library.Take(4).ToList();
        Assert.All(cubs, x => Assert.Contains(x, top));
        Cast(game, Cub);
        Assert.Equal(3, game.BattlefieldOf(0).Count(x => x.Card.Name == "Cub"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TevalGivesSpellsDelve(bool teval)
    {
        // "Spells you cast have delve." "Whenever you cast a spell, you lose life equal to its mana value."
        var game = Started();
        if (teval)
            Put(game, Cards.Named("Teval, Arbiter of Virtue"), 0);
        Lands(game, "Swamp", 1);
        var buried = new[] { Put(game, Cub, 0, Zone.Graveyard), Put(game, Cub, 0, Zone.Graveyard) };
        var bones = Put(game, Cards.Named("Read the Bones"), 0, Zone.Hand);
        Assert.Equal(teval, CanCast(game, bones));
        if (!teval)
            return;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bones), P0);
        Settle(game);
        Assert.All(buried, x => Assert.Equal(Zone.Exile, game.State.Object(x).Zone));
        // Three for the spell's mana value, two for the bones.
        Assert.Equal(15, game.P0().Life);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InspiringStatuaryGivesNonartifactSpellsImprovise(bool statuary)
    {
        // "Nonartifact spells you cast have improvise."
        var game = Started();
        Put(game, statuary ? Cards.Named("Inspiring Statuary") : Golem, 0);
        Put(game, Golem, 0);
        Lands(game, "Swamp", 1);
        var bones = Put(game, Cards.Named("Read the Bones"), 0, Zone.Hand);
        Assert.Equal(statuary, CanCast(game, bones));
        // An artifact spell gets no help.
        var golem = Put(game, Golem, 0, Zone.Hand);
        Assert.False(CanCast(game, golem));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MycosynthGolemGivesArtifactCreatureSpellsAffinity(bool mycosynth)
    {
        // "Artifact creature spells you cast have affinity for artifacts."
        var game = Started();
        Put(game, mycosynth ? Cards.Named("Mycosynth Golem") : Golem, 0);
        Put(game, Golem, 0);
        Put(game, Golem, 0);
        var golem = Put(game, Golem, 0, Zone.Hand);
        Assert.Equal(mycosynth, CanCast(game, golem));
        // What isn't an artifact creature costs what it costs.
        var cub = Put(game, Cub, 0, Zone.Hand);
        Assert.False(CanCast(game, cub));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SamutGivesSpellsSplitSecond(bool samut)
    {
        // "Instant and sorcery spells you control have split second."
        var game = Started();
        if (samut)
            Put(game, Cards.Named("Samut, Tyrant of Naktamun"), 0);
        Lands(game, "Mountain", 1);
        Lands(game, "Mountain", 1, player: 1);
        var answer = Put(game, Cards.Named("Shock"), 1, Zone.Hand);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == shock), P0);
        Assert.Equal(!samut, CanCast(game, answer, P1));
    }

    static bool Offered(Game game, ObjectId source) => game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == source);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LierGivesInstantsAndSorceriesInTheGraveyardFlashback(bool lier)
    {
        // "Each instant and sorcery card in your graveyard has flashback. The flashback cost is equal to that card's mana cost."
        var game = Started();
        if (lier)
            Put(game, Cards.Named("Lier, Disciple of the Drowned"), 0);
        Lands(game, "Mountain", 1);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        var cub = Put(game, Cub, 0, Zone.Graveyard);
        Assert.Equal(lier, CanCast(game, shock));
        Assert.False(CanCast(game, cub));
        if (!lier)
            return;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == shock), P0);
        Settle(game);
        Assert.Equal(18, game.P1().Life);
        Assert.Equal(Zone.Exile, game.State.Object(shock).Zone);
    }

    [Fact]
    public void IrohGivesFlashbackOnlyDuringItsControllersTurn()
    {
        // "During your turn, each non-lesson instant and sorcery card in your graveyard has flashback. The flashback cost is equal to that card's mana cost."
        var game = Started();
        Put(game, Cards.Named("Iroh, Grand Lotus"), 0);
        Lands(game, "Mountain", 1);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        Assert.True(CanCast(game, shock));
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Assert.False(CanCast(game, shock));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SedrisGivesCreaturesInTheGraveyardUnearth(bool sedris)
    {
        // "Each creature card in your graveyard has unearth {2}{b}."
        var game = Started();
        if (sedris)
            Put(game, Cards.Named("Sedris, the Traitor King"), 0);
        Lands(game, "Swamp", 3);
        var cub = Put(game, Cub, 0, Zone.Graveyard);
        var theirs = Put(game, Cub, 1, Zone.Graveyard);
        Assert.Equal(sedris, Offered(game, cub));
        Assert.False(Offered(game, theirs));
        if (!sedris)
            return;
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == cub), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(cub).Zone);
        // It is exiled at the beginning of the next end step.
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(cub).Zone);
    }

    [Fact]
    public void HomingSliverGivesSliversInHandSlivercycling()
    {
        // "Each sliver card in each player's hand has slivercycling {3}."
        var game = Started();
        Put(game, Cards.Named("Homing Sliver"), 1);
        Lands(game, "Forest", 3);
        var sliver = Put(game, Cards.Vanilla("Plain Sliver", "{4}", 2, 2, "Sliver"), 0, Zone.Hand);
        var wanted = Put(game, Cards.Vanilla("Other Sliver", "{4}", 2, 2, "Sliver"), 0, Zone.Library);
        var cub = Put(game, Cub, 0, Zone.Hand);
        Assert.False(Offered(game, cub));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == sliver), P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(sliver).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(wanted).Zone);
    }

    [Fact]
    public void SatoruGivesCreaturesInHandNinjutsu()
    {
        // "Each creature card in your hand has ninjutsu {2}{u}{b}."
        var game = Started();
        Put(game, Cards.Named("Satoru Umezawa"), 0);
        var cub = Put(game, Cub, 0, Zone.Hand);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        var theirs = Put(game, Cub, 1, Zone.Hand);
        static bool Ninjutsu(Game game, ObjectId card) =>
            Characteristics.AbilitiesOf(game.State, game.State.Object(card)).Any(x => x is ZoneAbility { Zone: Zone.Hand, Ability.Effect: NinjutsuEnter });
        Assert.True(Ninjutsu(game, cub));
        Assert.False(Ninjutsu(game, shock));
        Assert.False(Ninjutsu(game, theirs));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LoreholdGivesInstantsAndSorceriesInHandMiracle(bool lorehold)
    {
        // "Each instant and sorcery card in your hand has miracle {2}." "At the beginning of each opponent's upkeep, you may discard a card. If you do, draw a card."
        var game = Started();
        Put(game, lorehold ? Cards.Named("Lorehold, the Historian") : Cub, 0);
        Lands(game, "Mountain", 2);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Library);
        game.MoveToZone(bolt, Zone.Library, position: 0);
        Put(game, Cub, 0, Zone.Hand);
        // In the other player's upkeep a card is discarded and the bolt is drawn, the first card drawn that turn.
        game.PlayTurn(P1);
        Assert.Equal(lorehold ? 17 : 20, game.P1().Life);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Cast Through Time", "Soulfire Grand Master", "Pestilent Spirit", "Prismari, the Inspiration", "Maelstrom Nexus", "Thrumming Stone", "Teval, Arbiter of Virtue",
                     "Inspiring Statuary", "Mycosynth Golem", "Samut, Tyrant of Naktamun", "Lier, Disciple of the Drowned", "Sedris, the Traitor King", "Homing Sliver", "Satoru Umezawa",
                     "Lorehold, the Historian", "Iroh, Grand Lotus", "Judith, Carnage Connoisseur",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
