using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and forty-six: Phyrexian mana paid with life where the mana isn't there, and compleated;
/// mana that may only be spent to foretell, to cast face-down spells, to turn permanents face up or to unlock a door;
/// cards that become plotted by an effect, and "when this card becomes plotted"; and cost changes for spells by where
/// they are cast from and whose turn it is.
/// </summary>
public sealed class EngineRoundOneHundredFortySixTests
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

    /// <summary>Remembers what its player was asked.</summary>
    sealed class Recording(IDecisionMaker inner) : IDecisionMaker
    {
        public List<Decision> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            return inner.Decide(state, decision);
        }
    }

    /// <summary>A game in the first player's first main phase; the first player says yes, the second no.</summary>
    static Game Started(IDecisionMaker first = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static bool CanActivate(Game game, ObjectId source) => game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == source);

    /// <summary>A planeswalker on the battlefield with loyalty to spare.</summary>
    static ObjectId Walker(Game game, string name)
    {
        var walker = Put(game, Cards.Named(name), 0);
        if (game.State.Object(walker).CountersOf("loyalty") < 6)
            game.Emit(new CountersChanged(walker, "loyalty", 6));
        return walker;
    }

    static void Loyalty(Game game, ObjectId walker, string change)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == walker && x.Text.StartsWith(change)), P0);
        Settle(game);
    }

    /// <summary>Player 0 attacks with everything or with nothing; player 1 blocks or doesn't.</summary>
    static Game Fighting(bool attacks = true, bool blocks = false) =>
        GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: attacks), new GreedyAgent(attacks: false, blocks: blocks), 0);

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

    static void Activate(Game game, ObjectId source, int? index = null)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source && (index is null || x.Index == index)), P0);
        Settle(game);
    }

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{3}{W}", 4, 4);

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static bool CanCastNormally(Game game, ObjectId card, PlayerId? player = null) =>
        game.LegalActions(player ?? P0).OfType<CastSpell>().Any(x => x.Card == card && x.Alternative == -1 && !x.Free);

    static bool CanCastAnotherWay(Game game, ObjectId card) =>
        game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card && x.Alternative != -1);

    static CardDefinition Merfolk => Cards.Vanilla("Merfolk", "{U}", 1, 1);

    static void NextTurn(Game game, PlayerId player)
    {
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new StepBegan(Step.Main1, player));
    }

    [Theory]
    [InlineData(0, 18)]
    [InlineData(1, 20)]
    public void PhyrexianManaIsPaidWithLifeWhereTheManaIsNotThere(int islands, int life)
    {
        // Gitaxian Probe, {U/P}: a blue mana or 2 life.
        var game = Started();
        var lands = Lands(game, "Island", islands);
        var hand = Hand(game, P0);

        Cast(game, Cards.Named("Gitaxian Probe"));

        Assert.Equal(life, Life(game, P0));
        Assert.All(lands, x => Assert.True(game.State.Object(x).Tapped));
        Assert.Equal(hand + 1, Hand(game, P0));
    }

    [Fact]
    public void DismemberTakesFourLifeWithOneLand()
    {
        // Dismember, {1}{B/P}{B/P}: "Target creature gets -5/-5 until end of turn."
        var game = Started();
        Lands(game, "Forest", 1);
        var ox = Put(game, Ox, 1);

        Cast(game, Cards.Named("Dismember"));

        Assert.Equal(16, Life(game, P0));
        Assert.Equal(Zone.Graveyard, game.State.Object(ox).Zone);
    }

    [Fact]
    public void AnAbilitysPhyrexianManaIsPaidWithLife()
    {
        // Blinding Souleater: "{W/P}, {T}: Tap target creature."
        var game = Started();
        var souleater = Put(game, Cards.Named("Blinding Souleater"), 0);
        var ox = Put(game, Ox, 1);

        Activate(game, souleater);

        Assert.Equal(18, Life(game, P0));
        Assert.True(game.State.Object(ox).Tapped);
    }

    [Fact]
    public void PhyrexianManaNeverTakesTheLastLife()
    {
        var game = Started();
        var probe = Put(game, Cards.Named("Gitaxian Probe"), 0, Zone.Hand);
        Assert.True(CanCastNormally(game, probe));

        game.ChangeLife(P0, -18, "test");

        Assert.False(CanCastNormally(game, probe));
    }

    [Theory]
    [InlineData("Jace, the Perfected Mind", "Island", 4, 0)]
    [InlineData("Jace, the Perfected Mind", "Island", 3, 2)]
    public void ACompleatedPlaneswalkerEntersWithTwoFewerCountersWhenLifeWasPaid(string name, string land, int lands, int lifePaid)
    {
        // "Compleated ({U/P} can be paid with {U} or 2 life. If life was paid, this planeswalker enters with two fewer loyalty counters.)"
        var game = Started();
        Lands(game, land, lands);
        var card = Cards.Named(name);

        var walker = Cast(game, card);

        Assert.Equal(Zone.Battlefield, game.State.Object(walker).Zone);
        Assert.Equal(20 - lifePaid, Life(game, P0));
        Assert.Equal(card.Loyalty.Value - lifePaid, game.State.Object(walker).CountersOf("loyalty"));
    }

    [Fact]
    public void TamiyoCompleatedSagePaysItsHybridPhyrexianSymbolWithLife()
    {
        // {2}{G}{G/U/P}{U}: the hybrid Phyrexian symbol is a green mana, a blue mana or 2 life.
        var game = Started();
        Lands(game, "Forest", 3);
        Lands(game, "Island", 1);
        var card = Cards.Named("Tamiyo, Compleated Sage");

        var walker = Cast(game, card);

        Assert.Equal(18, Life(game, P0));
        Assert.Equal(card.Loyalty.Value - 2, game.State.Object(walker).CountersOf("loyalty"));
    }

    [Theory]
    [InlineData("Karfell Harbinger")]
    [InlineData("Unblinking Observer")]
    public void ManaForInstantsAndSorceriesDoesNotCastCreatures(string name)
    {
        // "{T}: Add {U}. Spend this mana only to foretell a card from your hand or cast an instant or sorcery spell."
        // "{T}: Add {U}. Spend this mana only to pay a disturb cost or cast an instant or sorcery spell."
        var game = Started();
        Put(game, Cards.Named(name), 0);
        var scour = Put(game, Cards.Named("Tome Scour"), 0, Zone.Hand);
        var merfolk = Put(game, Merfolk, 0, Zone.Hand);

        Assert.True(CanCastNormally(game, scour));
        Assert.False(CanCastNormally(game, merfolk));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void KarfellHarbingersManaForetells(bool harbinger, bool foretells)
    {
        // Foretelling costs {2}: an Island and the Harbinger's mana.
        var game = Started();
        Lands(game, "Island", 1);
        if (harbinger)
            Put(game, Cards.Named("Karfell Harbinger"), 0);
        var bolt = Put(game, Cards.Named("Demon Bolt"), 0, Zone.Hand);

        Assert.Equal(foretells, CanCastAnotherWay(game, bolt));
        if (!foretells)
            return;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt && x.Alternative != -1), P0);
        Assert.Equal(Zone.Exile, game.State.Object(bolt).Zone);
    }

    [Fact]
    public void TinStreetGossipsManaCastsFaceDownAndTurnsFaceUp()
    {
        // "{T}: Add {R}{G}. Spend this mana only to cast face-down spells or to turn creatures face up."
        var game = Started();
        Lands(game, "Island", 1);
        Put(game, Cards.Named("Tin Street Gossip"), 0);
        var aven = Put(game, Cards.Named("Ascending Aven"), 0, Zone.Hand);
        var bear = Put(game, Bear(), 0, Zone.Hand);

        // {3} face down with the Island and the Gossip's two; a Bear for {1}{G} gets none of it.
        Assert.True(CanCastAnotherWay(game, aven));
        Assert.False(CanCastNormally(game, bear));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == aven && x.Alternative != -1), P0);
        Settle(game);
        Assert.True(game.State.Object(aven).FaceDown);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void OvergrownZealotsManaTurnsAPermanentFaceUp(bool zealot, bool turns)
    {
        // "{T}: Add two mana of any one color. Spend this mana only to turn permanents face up."
        var game = Started();
        Lands(game, "Island", 6);
        var aven = Put(game, Cards.Named("Ascending Aven"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == aven && x.Alternative != -1), P0);
        Settle(game);
        // Ascending Aven's morph is {2}{U}: one Island is left untapped.
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand && !x.Tapped).Skip(1).ToList())
            game.Tap(land.Id);
        var merfolk = Put(game, Cards.Vanilla("Big Merfolk", "{1}{U}{U}", 3, 3), 0, Zone.Hand);
        if (zealot)
            Put(game, Cards.Named("Overgrown Zealot"), 0);

        Assert.Equal(turns, game.LegalActions(P0).OfType<TurnFaceUp>().Any());
        Assert.False(CanCastNormally(game, merfolk));
    }

    [Fact]
    public void CreepingPeepersManaCastsEnchantmentsOnly()
    {
        // "{T}: Add {U}. Spend this mana only to cast an enchantment spell, unlock a door, or turn a permanent face up."
        var game = Started();
        Put(game, Cards.Named("Creeping Peeper"), 0);
        var glamour = Put(game, new CardDefinition("Glamour", ManaCost.Parse("{U}"), [], ["Enchantment"], [], null, null, null, [], [], [Color.Blue]), 0, Zone.Hand);
        var merfolk = Put(game, Merfolk, 0, Zone.Hand);

        Assert.True(CanCastNormally(game, glamour));
        Assert.False(CanCastNormally(game, merfolk));
    }

    [Fact]
    public void KellanJoinsUpPlotsACardFromHand()
    {
        // "When Kellan Joins Up enters, you may exile a nonland card with mana value 3 or less from your hand. If you do, it becomes plotted."
        var game = Started();
        var cub = Put(game, Cub, 0, Zone.Hand);

        Put(game, Cards.Named("Kellan Joins Up"), 0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(cub).Zone);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == cub);
        // On a later turn it's cast without paying its mana cost.
        NextTurn(game, P1);
        NextTurn(game, P0);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == cub), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(cub).Zone);
    }

    [Fact]
    public void MakeYourOwnLuckPlotsOneOfTheTopThree()
    {
        // "Look at the top three cards of your library. You may exile a nonland card from among them. If you do, it becomes plotted. Put the rest into your hand."
        var game = Started();
        Lands(game, "Forest", 5);
        Lands(game, "Island", 5);
        var cub = Put(game, Cub, 0, Zone.Library);
        var hand = Hand(game, P0);

        Cast(game, Cards.Named("Make Your Own Luck"));

        Assert.Equal(Zone.Exile, game.State.Object(cub).Zone);
        Assert.NotNull(game.State.Object(cub).Chosen("PlottedTurn"));
        Assert.Equal(hand + 2, Hand(game, P0));
    }

    [Fact]
    public void LonghornSharpshooterShootsWhenItBecomesPlotted()
    {
        // "When this card becomes plotted, it deals 2 damage to any target."
        var game = Started();
        var longhorn = Put(game, Cards.Named("Longhorn Sharpshooter"), 0, Zone.Hand);

        Put(game, Cards.Named("Kellan Joins Up"), 0);
        Settle(game);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(longhorn).Zone);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void AloeAlchemistPumpsWhenItBecomesPlotted()
    {
        // "When this card becomes plotted, target creature gets +3/+2 and gains trample until end of turn."
        var game = Started();
        var bear = Put(game, Bear(), 1);
        Put(game, Cards.Named("Aloe Alchemist"), 0, Zone.Hand);

        Put(game, Cards.Named("Kellan Joins Up"), 0);
        Settle(game);
        Settle(game);

        Assert.Equal(5, Traits(game, bear).Power);
        Assert.True(Traits(game, bear).HasKeyword("Trample"));
    }

    [Fact]
    public void AvenInterrupterPlotsTheSpellItExiles()
    {
        // "When this creature enters, exile target spell. It becomes plotted."
        var game = Started();
        Lands(game, "Mountain", 1);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == shock), P0);

        Put(game, Cards.Named("Aven Interrupter"), 1);
        Settle(game);

        Assert.Equal(20, Life(game, P1));
        Assert.Equal(Zone.Exile, game.State.Object(shock).Zone);
        Assert.NotNull(game.State.Object(shock).Chosen("PlottedTurn"));
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(5, true)]
    public void AvenInterrupterTaxesSpellsCastFromGraveyards(int islands, bool castable)
    {
        // "Spells your opponents cast from graveyards or from exile cost {2} more to cast." Think Twice's flashback is {2}{U}.
        var game = Started();
        Lands(game, "Island", islands);
        Put(game, Cards.Named("Aven Interrupter"), 1);
        Settle(game);
        var twice = Put(game, Cards.Named("Think Twice"), 0, Zone.Graveyard);

        Assert.Equal(castable, CanCastAnotherWay(game, twice));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("Bilbo, Thief in the Night", true)]
    [InlineData("Patrician Geist", true)]
    public void SpellsCastFromTheGraveyardCostLess(string name, bool castable)
    {
        // "Spells you cast from anywhere other than your hand cost {1} less to cast"; "spells you cast from your graveyard cost {1} less to cast".
        var game = Started();
        Lands(game, "Island", 2);
        if (name is not null)
            Put(game, Cards.Named(name), 0);
        var twice = Put(game, Cards.Named("Think Twice"), 0, Zone.Graveyard);
        var inHand = Put(game, Cards.Vanilla("Big Merfolk", "{1}{U}{U}", 3, 3), 0, Zone.Hand);

        Assert.Equal(castable, CanCastAnotherWay(game, twice));
        Assert.False(CanCastNormally(game, inHand));
    }

    [Fact]
    public void PaladinClassTaxesOpponentsOnYourTurnOnly()
    {
        // "Spells your opponents cast during your turn cost {1} more to cast."
        var game = Started();
        Put(game, Cards.Named("Paladin Class"), 0);
        Put(game, Cards.Basic("Mountain"), 1);
        var shock = Put(game, Cards.Named("Shock"), 1, Zone.Hand);

        Assert.False(CanCastNormally(game, shock, P1));
        NextTurn(game, P1);
        Assert.True(CanCastNormally(game, shock, P1));
    }

    [Fact]
    public void ALandThatMakesTwoColorsPaysForBoth()
    {
        // Gruul Turf: "{T}: Add {R}{G}." A Bear is {1}{G}. (The Turf's own trigger, still waiting, then returns it to hand.)
        var game = Started();
        var turf = Put(game, Cards.Named("Gruul Turf"), 0);
        game.Emit(new Untapped(turf));

        var bear = Cast(game, Bear());

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
    }

    [Theory]
    [InlineData("Sol Ring", "{2}")]
    [InlineData("Gilded Lotus", "{G}{G}{G}")]
    public void ASourceOfSeveralManaPaysForSeveralSymbols(string name, string cost)
    {
        // "{T}: Add {C}{C}." "{T}: Add three mana of any one color."
        var game = Started();
        Put(game, Cards.Named(name), 0);

        var spell = Cast(game, Cards.Vanilla("Thing", cost, 2, 2));

        Assert.Equal(Zone.Battlefield, game.State.Object(spell).Zone);
    }

    [Fact]
    public void ASpellReturnedToItsOwnersHandDoesNotResolve()
    {
        // Unsubstantiate: "Return target spell or creature to its owner's hand."
        var game = Started();
        Lands(game, "Mountain", 1);
        Lands(game, "Island", 2);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == shock), P0);

        Cast(game, Cards.Named("Unsubstantiate"));

        Assert.Equal(Zone.Hand, game.State.Object(shock).Zone);
        Assert.Equal(20, Life(game, P1));
        Assert.Equal(20, Life(game, P0));
        Assert.True(game.State.StackIsEmpty);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Jace, the Perfected Mind", "Vraska, Betrayal's Sting", "Nahiri, the Unforgiving", "Lukka, Bound to Ruin", "Tamiyo, Compleated Sage", "Ajani, Sleeper Agent",
                     "Niko Defies Destiny", "Karfell Harbinger", "Unblinking Observer", "Tin Street Gossip", "Overgrown Zealot", "Creeping Peeper", "Kellan Joins Up", "Make Your Own Luck",
                     "Longhorn Sharpshooter", "Aloe Alchemist", "Aven Interrupter", "Bilbo, Thief in the Night", "Paladin Class",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
