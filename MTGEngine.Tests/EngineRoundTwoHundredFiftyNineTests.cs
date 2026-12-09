using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and fifty-nine: override batch 154, card names — names compared by what each object has
/// (a split card both halves', a spell cast as one half that half's, a double-faced card its face's, a face-down one
/// none), named choices offered from what the chooser can see and made by two players, playing restrictions that
/// read the name of a permanent or an exiled card, a discard cost of two cards with the same name, and cards that
/// count as named for one spell — and, found on the way, casting restrictions "with the same name as the exiled
/// card" and Reflector Mage's that never applied, and Dragon's Approach exiling fewer than four.
/// </summary>
public sealed class EngineRoundTwoHundredFiftyNineTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>
    /// Takes every target offered, the other player's first; answers yes or no as told, the largest number; names the
    /// first option, or the one it's told to; passes priority. Keeps the options and candidates it was offered.
    /// </summary>
    sealed class EagerAgent(bool yes = true, string naming = null) : IDecisionMaker
    {
        public List<ImmutableList<string>> Offered { get; } = [];
        public List<ImmutableList<TargetRef>> Candidates { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseOne one:
                    Offered.Add(one.Options);
                    return new DecisionResponse(Math.Max(0, naming is null ? 0 : one.Options.IndexOf(naming)));
                case ChooseTargets targets:
                    Candidates.Add(targets.Candidates);
                    return DecisionResponse.Of(targets.Candidates
                        .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                        .Take(targets.Max));
                case YesNo:
                    return new DecisionResponse(Yes: yes);
                case ChooseNumber asked:
                    return new DecisionResponse(Number: asked.Max);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    /// <summary>A game in the first player's first main phase; the first player says yes, the second no.</summary>
    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    /// <summary>Four mana of every color.</summary>
    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    static void Cast(Game game, ObjectId card, PlayerId? player = null) =>
        game.Take(game.LegalActions(player ?? P0).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == -1), player ?? P0);

    /// <summary>Whether the card can be cast now as it's offered first (a split card: its first half).</summary>
    static bool CanCast(Game game, ObjectId card, PlayerId? player = null) => game.LegalActions(player ?? P0).OfType<CastSpell>().Any(x => x.Card == card && x.Alternative == -1);

    /// <summary>Whether the card's other face or half can be cast now.</summary>
    static bool CanCastOtherHalf(Game game, ObjectId card, PlayerId? player = null) => game.LegalActions(player ?? P0).OfType<CastSpell>().Any(x => x.Card == card && x.Alternative == Game.BackFaceCast);

    static bool CanPlay(Game game, ObjectId card, PlayerId? player = null) => game.LegalActions(player ?? P0).OfType<PlayLand>().Any(x => x.Card == card);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static CardDefinition Bear(string name = "Bear", params string[] subtypes) => Cards.Vanilla(name, "{1}{G}", 2, 2, subtypes);

    static GameObject Card(CardDefinition card, Zone zone, ImmutableHashSet<string> castWith = null) => new(new ObjectId(1), card, P0, P0, zone, CastWith: castWith);

    [Fact]
    public void NamesAreEachHalfOfASplitCardButOnlyTheHalfCast()
    {
        // Rule 709.3, 709.4: a split card has both halves' names except as a spell cast as one half; fused, both.
        var split = Cards.Named("Fire // Ice");
        Assert.Equal(["Fire", "Ice"], Filters.NamesOf(Card(split, Zone.Hand)));
        Assert.Equal(["Fire", "Ice"], Filters.NamesOf(Card(split, Zone.Graveyard)));
        Assert.Equal(["Fire"], Filters.NamesOf(Card(split, Zone.Stack)));
        Assert.Equal(["Ice"], Filters.NamesOf(Card(split.Back, Zone.Stack)));
        Assert.Equal(["Fire", "Ice"], Filters.NamesOf(Card(split, Zone.Stack, ["Fused"])));
        Assert.True(Filters.SameName(Card(split, Zone.Graveyard), Card(split.Back, Zone.Stack)));
        Assert.False(Filters.SameName(Card(split, Zone.Stack), Card(split.Back, Zone.Stack)));
    }

    [Fact]
    public void ACardWithTwoFacesHasTheNameOfTheFaceItShows()
    {
        // Rule 712.8: a double-faced card's front face's name everywhere but where its back face is up; an adventurer
        // card's creature name except as an adventure spell; a face-down permanent has no name.
        var delver = Cards.Named("Delver of Secrets // Insectile Aberration");
        Assert.Equal(["Delver of Secrets"], Filters.NamesOf(Card(delver, Zone.Battlefield)));
        Assert.Equal(["Delver of Secrets"], Filters.NamesOf(Card(delver, Zone.Graveyard)));
        Assert.Equal(["Insectile Aberration"], Filters.NamesOf(Card(delver, Zone.Battlefield) with { Card = delver.Back, Transformed = true, FrontFace = delver }));
        var giant = Cards.Named("Bonecrusher Giant // Stomp");
        Assert.Equal(["Bonecrusher Giant"], Filters.NamesOf(Card(giant, Zone.Hand)));
        Assert.Equal(["Stomp"], Filters.NamesOf(Card(giant.Back, Zone.Stack)));
        Assert.Empty(Filters.NamesOf(Card(Bear(), Zone.Battlefield) with { FaceDown = true }));
        Assert.False(Filters.SameName(Card(Bear(), Zone.Battlefield) with { FaceDown = true }, Card(Bear(), Zone.Battlefield) with { FaceDown = true }));
        // A token's name is the one it was given.
        Assert.True(Filters.SameName(Card(Bear() with { IsToken = true }, Zone.Battlefield), Card(Bear(), Zone.Hand)));
    }

    [Fact]
    public void CorneredMarketStopsSpellsAndNonbasicLandsNamedLikeANontokenPermanent()
    {
        // "Players can't cast spells with the same name as a nontoken permanent. Players can't play nonbasic lands with
        // the same name as a nontoken permanent."
        var game = Started();
        Put(game, Cards.Named("Cornered Market"), 1);
        Put(game, Bear(), 1);
        Put(game, Bear("Cub") with { IsToken = true }, 1);
        Put(game, Cards.Named("Sheltered Valley"), 1);
        Put(game, Cards.Basic("Forest"), 1);
        Flush(game);
        var bear = Put(game, Bear(), 0, Zone.Hand);
        var cub = Put(game, Bear("Cub"), 0, Zone.Hand);
        var valley = Put(game, Cards.Named("Sheltered Valley"), 0, Zone.Hand);
        var forest = Put(game, Cards.Basic("Forest"), 0, Zone.Hand);

        Assert.False(CanCast(game, bear));
        // Only a token is named Cub; a basic land may be played whatever its name.
        Assert.True(CanCast(game, cub));
        Assert.False(CanPlay(game, valley));
        Assert.True(CanPlay(game, forest));
    }

    [Fact]
    public void ExclusionRitualStopsSpellsWithTheExiledCardsName()
    {
        // "When this enchantment enters, exile target nonland permanent. Players can't cast spells with the same name as
        // the exiled card." Until now the restriction read no exiled card and stopped nothing.
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Exclusion Ritual"), 1);
        Settle(game);
        Assert.Equal(Zone.Exile, Where(game, bear));
        Flush(game);
        var second = Put(game, Bear(), 0, Zone.Hand);
        var other = Put(game, Bear("Cub"), 0, Zone.Hand);
        Assert.True(CanCast(game, other));
        Assert.False(CanCast(game, second));
    }

    [Fact]
    public void ReflectorMageStopsTheBouncedNameForItsOwnerUntilItsControllersNextTurn()
    {
        // "That creature's owner can't cast spells with the same name as that creature until your next turn": the name
        // read as the ability resolves. Until now "that creature" meant nothing later and nothing was stopped.
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named("Reflector Mage"), 1);
        Settle(game);
        Assert.Equal(Zone.Hand, Where(game, bear));
        Flush(game);
        var other = Put(game, Bear("Cub"), 0, Zone.Hand);
        Assert.True(CanCast(game, other));
        Assert.False(CanCast(game, bear));
        // Only the owner is stopped, and only that name.
        var restriction = Assert.Single(game.State.PlayRestrictionList);
        Assert.Equal(P0, restriction.Player);
    }

    [Fact]
    public void NullChamberNamesOneCardForEachPlayerFromWhatTheyCanSee()
    {
        // "As this enchantment enters, you and an opponent each choose a card name other than a basic land card name.
        // Spells with the chosen names can't be cast and lands with the chosen names can't be played."
        var you = new EagerAgent();
        var opponent = new EagerAgent(false);
        var game = Started(you, opponent);
        Put(game, Cards.Named("Sheltered Valley"), 1);
        var hidden = Put(game, Bear("Wolf"), 1, Zone.Hand);
        var ox = Put(game, Bear("Ox"), 0);
        var secret = Put(game, Bear("Elk"), 0, Zone.Hand);
        Flush(game);
        var chamber = Put(game, Cards.Named("Null Chamber"), 0, Zone.Hand);
        Cast(game, chamber);
        Settle(game);

        Assert.Equal("Sheltered Valley", game.State.Object(chamber).Chosen("CardName"));
        Assert.Equal("Ox", game.State.Object(chamber).Chosen(Choices.SecondCardName));
        // Only names of cards the chooser can see or owns; no basic land.
        var mine = Assert.Single(you.Offered);
        var theirs = Assert.Single(opponent.Offered);
        Assert.DoesNotContain("Wolf", mine);
        Assert.DoesNotContain("Forest", mine);
        Assert.Contains("Elk", mine);
        Assert.DoesNotContain("Elk", theirs);
        Assert.Contains("Wolf", theirs);
        Assert.DoesNotContain("Plains", theirs);

        var valley = Put(game, Cards.Named("Sheltered Valley"), 0, Zone.Hand);
        var secondOx = Put(game, Bear("Ox"), 0, Zone.Hand);
        Assert.False(CanPlay(game, valley));
        Assert.False(CanCast(game, secondOx));
        Assert.True(CanCast(game, secret));
        // Each player is stopped.
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Flush(game, 1);
        var theirOx = Put(game, Bear("Ox"), 1, Zone.Hand);
        Assert.False(CanCast(game, theirOx, P1));
        Assert.True(CanCast(game, hidden, P1));
        Assert.Equal(Zone.Battlefield, Where(game, ox));
    }

    [Fact]
    public void NamingOneHalfOfASplitCardStopsOnlyThatHalf()
    {
        // A split card in a graveyard offers both halves' names; with "Ice" named, Fire can still be cast and Ice can't.
        var game = Started(new EagerAgent(naming: "Ice"), new EagerAgent(false, naming: "Ice"));
        Put(game, Cards.Named("Fire // Ice"), 1, Zone.Graveyard);
        Flush(game);
        var chamber = Put(game, Cards.Named("Null Chamber"), 0, Zone.Hand);
        Cast(game, chamber);
        Settle(game);
        Assert.Equal("Ice", game.State.Object(chamber).Chosen("CardName"));

        Flush(game);
        var split = Put(game, Cards.Named("Fire // Ice"), 0, Zone.Hand);
        Assert.True(CanCast(game, split));
        Assert.False(CanCastOtherHalf(game, split));
    }

    [Fact]
    public void ShelteredValleySacrificesYourOtherValleysAsItEnters()
    {
        // "If this land would enter, instead sacrifice each other permanent named {this} you control, then put this land
        // onto the battlefield."
        var game = Started();
        var old = Put(game, Cards.Named("Sheltered Valley"), 0);
        var theirs = Put(game, Cards.Named("Sheltered Valley"), 1);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        var valley = Put(game, Cards.Named("Sheltered Valley"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == valley), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, valley));
        Assert.Equal(Zone.Graveyard, Where(game, old));
        Assert.Equal(Zone.Battlefield, Where(game, theirs));
        Assert.Equal(Zone.Battlefield, Where(game, forest));
    }

    [Theory]
    [InlineData("Sphinx's Approach", "Sphinx", 4, true)]
    [InlineData("Sphinx's Approach", "Sphinx", 3, false)]
    [InlineData("Dragon's Approach", "Dragon", 4, true)]
    [InlineData("Dragon's Approach", "Dragon", 3, false)]
    public void TheApproachExilesItselfAndFourMoreOnlyWithFourThere(string name, string kind, int inGraveyard, bool found)
    {
        // "You may exile this spell and four cards named {this} from your graveyard. If you do, search your library for
        // a sphinx creature card, put it onto the battlefield": with three there, nothing is exiled and nothing found.
        var game = Started();
        var copies = Enumerable.Range(0, inGraveyard).Select(_ => Put(game, Cards.Named(name), 0, Zone.Graveyard)).ToList();
        var creature = Put(game, Bear("Wyrm", kind), 0, Zone.Library);
        Put(game, Cards.Basic("Forest"), 0, Zone.Library);
        Put(game, Cards.Basic("Forest"), 0, Zone.Library);
        Flush(game);
        var approach = Put(game, Cards.Named(name), 0, Zone.Hand);
        var hand = game.P0().Hand.Count;
        Cast(game, approach);
        Settle(game);

        Assert.Equal(found ? Zone.Battlefield : Zone.Library, Where(game, creature));
        Assert.Equal(found ? Zone.Exile : Zone.Graveyard, Where(game, approach));
        Assert.All(copies, x => Assert.Equal(found ? Zone.Exile : Zone.Graveyard, Where(game, x)));
        if (kind == "Sphinx")
            Assert.Equal(hand - 1 + 2, game.P0().Hand.Count);
    }

    [Fact]
    public void MoratoriumStoneExilesEveryCardAndPermanentWithTheTargetsName()
    {
        // "Exile target nonland card from a graveyard, all other cards from graveyards with the same name as that card,
        // and all permanents with that name": tokens with the name too.
        var game = Started();
        var stone = Put(game, Cards.Named("Moratorium Stone"), 0);
        var target = Put(game, Bear(), 1, Zone.Graveyard);
        var mine = Put(game, Bear(), 0, Zone.Graveyard);
        var cubCard = Put(game, Bear("Cub"), 0, Zone.Graveyard);
        var permanent = Put(game, Bear(), 1);
        var token = Put(game, Bear() with { IsToken = true }, 0);
        var cub = Put(game, Bear("Cub"), 1);
        Flush(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == stone).MaxBy(x => x.Index), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, stone));
        Assert.Equal(Zone.Exile, Where(game, target));
        Assert.Equal(Zone.Exile, Where(game, mine));
        Assert.Equal(Zone.Exile, Where(game, permanent));
        Assert.False(game.State.Object(token) is { Zone: Zone.Battlefield });
        Assert.Equal(Zone.Graveyard, Where(game, cubCard));
        Assert.Equal(Zone.Battlefield, Where(game, cub));
    }

    [Fact]
    public void SphinxOfTheChimesDiscardsTwoNonlandCardsWithTheSameName()
    {
        // "Discard two nonland cards with the same name: Draw four cards." Only the two that share a name are offered.
        var agent = new EagerAgent();
        var game = Started(agent);
        var sphinx = Put(game, Cards.Named("Sphinx of the Chimes"), 0);
        var cub = Put(game, Bear("Cub"), 0, Zone.Hand);
        var bears = new[] { Put(game, Bear(), 0, Zone.Hand), Put(game, Bear(), 0, Zone.Hand) };
        Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        var hand = game.P0().Hand.Count;
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == sphinx), P0);
        Settle(game);

        Assert.All(bears, x => Assert.Equal(Zone.Graveyard, Where(game, x)));
        Assert.Equal(Zone.Hand, Where(game, cub));
        Assert.Equal(hand - 2 + 4, game.P0().Hand.Count);
        // The first card offered is one with a partner, the second the partner.
        Assert.Equal(bears.Select(x => x.Value).Order(), agent.Candidates[0].Select(x => x.Object.Value.Value).Order());
        Assert.Single(agent.Candidates[1]);
    }

    [Fact]
    public void SphinxOfTheChimesCantBeActivatedWithoutTwoNonlandCardsSharingAName()
    {
        var game = Started();
        var sphinx = Put(game, Cards.Named("Sphinx of the Chimes"), 0);
        Put(game, Bear("Cub"), 0, Zone.Hand);
        Put(game, Bear(), 0, Zone.Hand);
        // Two lands with one name don't do.
        Put(game, Cards.Named("Sheltered Valley"), 0, Zone.Hand);
        Put(game, Cards.Named("Sheltered Valley"), 0, Zone.Hand);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == sphinx);
    }

    [Fact]
    public void ADiscardCostTakesOnlyTheCardsItNames()
    {
        // "{g}, {t}, discard a creature card: search your library for a creature card": until now any card paid it.
        var agent = new EagerAgent();
        var game = Started(agent);
        var shaman = Put(game, Cards.Named("Fauna Shaman"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        Flush(game);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == shaman);

        var bear = Put(game, Bear(), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == shaman), P0);
        Assert.Equal(Zone.Graveyard, Where(game, bear));
        Assert.Equal(Zone.Hand, Where(game, forest));
        Assert.Contains(agent.Candidates, offered => offered.SequenceEqual([TargetRef.Of(bear)]));
    }

    [Fact]
    public void GrandeurDiscardsAnotherCardWithItsName()
    {
        // "Grandeur — Discard another card named {this}: …"
        var game = Started();
        var baru = Put(game, Cards.Named("Baru, Fist of Krosa"), 0);
        Put(game, Bear(), 0, Zone.Hand);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == baru);

        var second = Put(game, Cards.Named("Baru, Fist of Krosa"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == baru), P0);
        Assert.Equal(Zone.Graveyard, Where(game, second));
        Assert.Equal(Zone.Battlefield, Where(game, baru));
    }

    [Theory]
    [InlineData("Muscle Burst", "Diligent Farmhand", true)]
    [InlineData("Muscle Burst", "Pardic Firecat", false)]
    [InlineData("Flame Burst", "Pardic Firecat", true)]
    [InlineData("Flame Burst", "Diligent Farmhand", false)]
    public void ACardInAGraveyardCountsAsNamedForItsBurst(string burst, string counted, bool counts)
    {
        // "If this card is in a graveyard, effects from spells named muscle burst count it as a card named muscle burst":
        // Muscle Burst gives +x/+x and Flame Burst deals x, where x is 3 (2) plus the cards named it in all graveyards.
        var game = Started();
        var bear = Put(game, Bear(), 0);
        Put(game, Cards.Named(burst), 1, Zone.Graveyard);
        Put(game, Cards.Named(counted), 1, Zone.Graveyard);
        // On the battlefield, it isn't counted.
        Put(game, Cards.Named(counted), 0);
        Flush(game);
        var spell = Put(game, Cards.Named(burst), 0, Zone.Hand);
        Cast(game, spell);
        Settle(game);

        var extra = counts ? 1 : 0;
        if (burst == "Muscle Burst")
            Assert.Equal(2 + 3 + 1 + extra, Characteristics.Of(game.State, game.State.Object(bear)).Power);
        else
            Assert.Equal(20 - (2 + 1 + extra), game.P1().Life);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Cornered Market", "Null Chamber", "Sheltered Valley", "Sphinx's Approach", "Moratorium Stone", "Sphinx of the Chimes", "Diligent Farmhand", "Pardic Firecat",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
