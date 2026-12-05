namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and thirty-one: six more glyphs that had no lowering rule. Mana from a Treasure spent to
/// cast a spell, attacking creatures that become blocked, an ability "from an artifact source", damage a source would
/// deal prevented, one card of either of two kinds (or one of each of several) from among the cards looked at, and
/// "when you lose control of".
/// </summary>
public sealed class EngineRoundOneHundredThirtyOneTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes as much as it may: every target offered, the other player's first, yes to every question; passes priority. Of colors it takes the one it was given, where one was.</summary>
    sealed class EagerAgent(string color = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                ChooseOne one when color is not null => DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(x => x.Equals(color, StringComparison.OrdinalIgnoreCase)))),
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

    static Game Started(string color = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(color), new EagerAgent(color), 0);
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

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    /// <summary>A card in the first player's hand, cast and left on the stack.</summary>
    static ObjectId OnTheStack(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    /// <summary>A card in the first player's hand, cast and resolved with all it sets off.</summary>
    static ObjectId Cast(Game game, CardDefinition card)
    {
        var spell = OnTheStack(game, card);
        Settle(game);
        return spell;
    }

    /// <summary>An ability of a permanent, activated and left on the stack (a mana ability is done at once).</summary>
    static void Begin(Game game, ObjectId source) =>
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static Zone ZoneOf(Game game, ObjectId id) => game.State.Object(id).Zone;

    static CardDefinition Cub => Cards.Vanilla("Cub", "{G}", 1, 1);

    static CardDefinition Ox => Cards.Vanilla("Ox", "{1}{W}", 2, 4);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HiredHexbladeDrawsWhenTreasureManaWasSpentOnIt(bool treasure)
    {
        // "When this creature enters, if mana from a Treasure was spent to cast it, you draw a card and you lose 1 life."
        var game = Started();
        Lands(game, "Swamp", 2);
        if (treasure)
            Begin(game, game.CreateToken(new TokenSpec(Predefined: "Treasure"), P0));
        Cast(game, Cards.Named("Hired Hexblade"));
        Assert.Equal(treasure ? 1 : 0, game.P0().Hand.Count);
        Assert.Equal(treasure ? 19 : 20, game.P0().Life);
    }

    [Fact]
    public void TreasureManaSpentOnOneSpellIsntSpentOnTheNext()
    {
        var game = Started();
        Lands(game, "Swamp", 4);
        Begin(game, game.CreateToken(new TokenSpec(Predefined: "Treasure"), P0));
        Cast(game, Cards.Named("Hired Hexblade"));
        Cast(game, Cards.Named("Hired Hexblade"));
        Assert.Single(game.P0().Hand);
        Assert.Equal(19, game.P0().Life);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DevourIntellectTakesANonlandCardWhenTreasureManaWasSpent(bool treasure)
    {
        // "Target opponent discards a card. If mana from a Treasure was spent to cast this spell, instead that player reveals their hand, you choose a nonland card from it, then that player discards that card."
        var game = Started("Black");
        var land = Put(game, Cards.Basic("Plains"), 1, Zone.Hand);
        var cub = Put(game, Cub, 1, Zone.Hand);
        if (treasure)
            Begin(game, game.CreateToken(new TokenSpec(Predefined: "Treasure"), P0));
        else
            Lands(game, "Swamp", 1);
        Cast(game, Cards.Named("Devour Intellect"));
        Assert.Single(game.P1().Hand);
        if (treasure)
        {
            Assert.Equal(Zone.Graveyard, ZoneOf(game, cub));
            Assert.Equal(Zone.Hand, ZoneOf(game, land));
        }
    }

    [Fact]
    public void TreasureManaLeftInThePoolWasntSpent()
    {
        // The Treasure's mana is white and the spell costs {B}: the swamp pays, and the opponent discards the card of their choice (with a land alone in hand, a nonland card chosen from it would be none).
        var game = Started("White");
        Put(game, Cards.Basic("Plains"), 1, Zone.Hand);
        Lands(game, "Swamp", 1);
        Begin(game, game.CreateToken(new TokenSpec(Predefined: "Treasure"), P0));
        Cast(game, Cards.Named("Devour Intellect"));
        Assert.Empty(game.P1().Hand);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(7, 3)]
    public void FarWanderingsSearchesForThreeLandsInsteadOfOne(int graveyard, int lands)
    {
        // "Search your library for a basic land card, put that card onto the battlefield tapped, then shuffle. Threshold — If there are seven or more cards in your graveyard, instead search your library for up to three basic land cards, put them onto the battlefield tapped, then shuffle."
        var game = Started();
        Lands(game, "Forest", 3);
        for (var i = 0; i < graveyard; i++)
            Put(game, Cub, 0, Zone.Graveyard);
        Cast(game, Cards.Named("Far Wanderings"));
        Assert.Equal(3 + lands, game.State.Objects.Values.Count(x => x.Zone == Zone.Battlefield && x.Controller == P0 && x.Card.IsLand));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SmaugDrawsForASpellTreasureManaWasSpentOn(bool treasure)
    {
        // "Whenever you cast a spell, if mana from a Treasure was spent to cast it, you draw a card and lose 1 life."
        var game = Started("Green");
        Put(game, Cards.Named("Smaug, Wicked Worm"), 0);
        if (treasure)
            Begin(game, game.CreateToken(new TokenSpec(Predefined: "Treasure"), P0));
        else
            Lands(game, "Forest", 1);
        Cast(game, Cub);
        Assert.Equal(treasure ? 1 : 0, game.P0().Hand.Count);
        Assert.Equal(treasure ? 19 : 20, game.P0().Life);
    }

    [Fact]
    public void PriceOfLoyaltyGivesTwoPowerForTreasureMana()
    {
        // "Gain control of target creature until end of turn. Untap that creature. It gains haste until end of turn. If mana from a Treasure was spent to cast this spell, that creature gets +2/+0 until end of turn."
        var game = Started("Red");
        var ox = Put(game, Ox, 1);
        Lands(game, "Mountain", 2);
        Begin(game, game.CreateToken(new TokenSpec(Predefined: "Treasure"), P0));
        Cast(game, Cards.Named("Price of Loyalty"));
        Assert.Equal(P0, game.State.Object(ox).Controller);
        Assert.Equal(4, Traits(game, ox).Power);
    }

    [Fact]
    public void CurtainOfLightMakesAnUnblockedAttackerBlocked()
    {
        // "Cast this spell only during combat after blockers are declared. Target unblocked attacking creature becomes blocked. Draw a card."
        var game = Started();
        var cub = Put(game, Cub, 0);
        var ox = Put(game, Ox, 0);
        Lands(game, "Plains", 6);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [cub, ox]));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        Assert.False(History.WasBlocked(game.State, cub));
        Cast(game, Cards.Named("Curtain of Light"));
        Assert.Single(new[] { cub, ox }, x => History.WasBlocked(game.State, x));
        Assert.Single(game.P0().Hand);
        // A blocked creature isn't one a second Curtain may be cast on once both are.
        Cast(game, Cards.Named("Curtain of Light"));
        Assert.All(new[] { cub, ox }, x => Assert.True(History.WasBlocked(game.State, x)));
        Assert.False(CanCast(game, Put(game, Cards.Named("Curtain of Light"), 0, Zone.Hand)));
    }

    [Fact]
    public void FogPatchMakesEveryAttackerBlocked()
    {
        // "Attacking creatures become blocked."
        var game = Started();
        var cub = Put(game, Cub, 0);
        var ox = Put(game, Ox, 0);
        var home = Put(game, Ox, 0);
        Lands(game, "Forest", 2);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [cub, ox]));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        Cast(game, Cards.Named("Fog Patch"));
        Assert.True(History.WasBlocked(game.State, cub));
        Assert.True(History.WasBlocked(game.State, ox));
        Assert.False(History.WasBlocked(game.State, home));
    }

    [Fact]
    public void RustCountersAnAbilityOfAnArtifactOnly()
    {
        // "Counter target activated ability from an artifact source."
        var game = Started();
        var splitter = Put(game, Cards.Named("Bonesplitter"), 0);
        var cub = Put(game, Cub, 0);
        var whelp = Put(game, Cards.Named("Dragon Whelp"), 0);
        Lands(game, "Forest", 3);
        Lands(game, "Mountain", 2);
        var rust = Put(game, Cards.Named("Rust"), 0, Zone.Hand);
        Assert.False(CanCast(game, rust));
        // A creature's ability isn't from an artifact source.
        Begin(game, whelp);
        Assert.False(CanCast(game, rust));
        Settle(game);
        Begin(game, splitter);
        Assert.True(CanCast(game, rust));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == rust), P0);
        Settle(game);
        Assert.Null(game.State.Object(splitter).AttachedTo);
        Assert.Equal(1, Traits(game, cub).Power);
    }

    [Fact]
    public void IndenturedOafDealsNoDamageToRedCreatures()
    {
        // "Prevent all damage that this creature would deal to red creatures."
        var game = Started();
        var oaf = Put(game, Cards.Named("Indentured Oaf"), 0);
        var red = Put(game, Cards.Vanilla("Imp", "{R}", 1, 1), 1);
        var green = Put(game, Cub, 1);
        game.DealDamage(oaf, TargetRef.Of(red), 4, false);
        game.DealDamage(oaf, TargetRef.Of(green), 4, false);
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Battlefield, ZoneOf(game, red));
        Assert.Equal(Zone.Graveyard, ZoneOf(game, green));
        // Another source's damage to a red creature isn't prevented.
        game.DealDamage(green, TargetRef.Of(red), 1, false);
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Graveyard, ZoneOf(game, red));
    }

    [Fact]
    public void PrismaticStrandsPreventsDamageFromSourcesOfTheChosenColor()
    {
        // "Prevent all damage that sources of the color of your choice would deal this turn." (The first color offered is white.)
        var game = Started();
        Lands(game, "Plains", 3);
        var white = Put(game, Ox, 1);
        var green = Put(game, Cub, 1);
        Cast(game, Cards.Named("Prismatic Strands"));
        game.DealDamage(white, TargetRef.Of(P0), 2, false);
        Assert.Equal(20, game.P0().Life);
        game.DealDamage(green, TargetRef.Of(P0), 1, false);
        Assert.Equal(19, game.P0().Life);
    }

    [Fact]
    public void FrontierSeekerTakesAPlainsFromTheTopFive()
    {
        // "When this creature enters, look at the top five cards of your library. You may reveal a Mount creature card or a Plains card from among them and put it into your hand. Put the rest on the bottom of your library in a random order."
        var game = Started();
        var first = Put(game, Cards.Basic("Plains"), 0, Zone.Hand);
        var second = Put(game, Cards.Basic("Plains"), 0, Zone.Hand);
        game.MoveToZone(first, Zone.Library, position: 0);
        game.MoveToZone(second, Zone.Library, position: 2);
        var library = game.P0().Library.Count;
        Put(game, Cards.Named("Frontier Seeker"), 0);
        Settle(game);
        // One card of the two that could be taken; the other went to the bottom with the forests.
        Assert.Single(game.P0().Hand);
        Assert.Single(new[] { first, second }, x => ZoneOf(game, x) == Zone.Hand);
        Assert.Equal(library - 1, game.P0().Library.Count);
        Assert.Contains(game.P0().Library.Skip(library - 5), x => x == first || x == second);
    }

    [Fact]
    public void KaaliaTakesOneOfEachKind()
    {
        // "When Kaalia enters, look at the top six cards of your library. You may reveal an Angel card, a Demon card, and/or a Dragon card from among them and put them into your hand. Put the rest on the bottom of your library in a random order."
        var game = Started();
        var cards = new[] { "Dragon Whelp", "Righteous Valkyrie", "Dragon Whelp" }.Select(name => Put(game, Cards.Named(name), 0, Zone.Hand)).ToList();
        foreach (var card in cards)
            game.MoveToZone(card, Zone.Library, position: 0);
        Put(game, Cards.Named("Kaalia, Zenith Seeker"), 0);
        Settle(game);
        Assert.Equal("Dragon Whelp, Righteous Valkyrie", string.Join(", ", game.P0().Hand.Select(x => game.State.Object(x).Card.Name).Order()));
        Assert.Contains(game.P0().Hand, x => game.State.Object(x).Card.Name == "Righteous Valkyrie");
        Assert.Contains(game.P0().Hand, x => game.State.Object(x).Card.Name == "Dragon Whelp");
        Assert.Equal(31, game.P0().Library.Count);
    }

    [Fact]
    public void RayOfCommandTapsTheCreatureWhenControlOfItIsLost()
    {
        // "Untap target creature an opponent controls and gain control of it until end of turn. That creature gains haste until end of turn. When you lose control of the creature, tap it."
        var game = Started();
        var ox = Put(game, Ox, 1);
        Lands(game, "Island", 4);
        Cast(game, Cards.Named("Ray of Command"));
        Assert.Equal(P0, game.State.Object(ox).Controller);
        Assert.False(game.State.Object(ox).Tapped);
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Settle(game);
        Assert.Equal(P1, game.State.Object(ox).Controller);
        Assert.True(game.State.Object(ox).Tapped);
    }

    [Fact]
    public void MagusOfTheUnseenTapsTheArtifactWhenControlOfItIsLost()
    {
        // "{1}{U}, {T}: Untap target artifact an opponent controls and gain control of it until end of turn. It gains haste until end of turn. When you lose control of the artifact, tap it."
        var game = Started();
        var magus = Put(game, Cards.Named("Magus of the Unseen"), 0);
        var splitter = Put(game, Cards.Named("Bonesplitter"), 1);
        Lands(game, "Island", 2);
        Begin(game, magus);
        Settle(game);
        Assert.Equal(P0, game.State.Object(splitter).Controller);
        Assert.False(game.State.Object(splitter).Tapped);
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Settle(game);
        Assert.Equal(P1, game.State.Object(splitter).Controller);
        Assert.True(game.State.Object(splitter).Tapped);
    }

    [Fact]
    public void OgreGeargrabberUnattachesTheEquipmentWhenControlOfItIsLost()
    {
        // "Whenever this creature attacks, gain control of target Equipment an opponent controls until end of turn. Attach it to this creature. When you lose control of that Equipment, unattach it."
        var game = Started();
        var ogre = Put(game, Cards.Named("Ogre Geargrabber"), 0);
        var splitter = Put(game, Cards.Named("Bonesplitter"), 1);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [ogre]));
        Settle(game);
        Assert.Equal(P0, game.State.Object(splitter).Controller);
        Assert.Equal(ogre, game.State.Object(splitter).AttachedTo);
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Settle(game);
        Assert.Equal(P1, game.State.Object(splitter).Controller);
        Assert.Null(game.State.Object(splitter).AttachedTo);
    }

    [Fact]
    public void EchoCopiesAnAbilityOfACreatureAndWeaverOfHarmonyDoesnt()
    {
        // "Copy target activated or triggered ability you control from a creature source" (Echo); "from an enchantment source" (Weaver of Harmony).
        var game = Started();
        var whelp = Put(game, Cards.Named("Dragon Whelp"), 0);
        var echo = Put(game, Cards.Named("Echo, Perceptive Prodigy"), 0);
        var weaver = Put(game, Cards.Named("Weaver of Harmony"), 0);
        Lands(game, "Mountain", 1);
        Lands(game, "Forest", 2);
        Begin(game, whelp);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == weaver);
        Begin(game, echo);
        Settle(game);
        Assert.Equal(4, Traits(game, whelp).Power);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[]
                 {
                     "Hired Hexblade", "Jaded Sell-Sword", "Smaug, Wicked Worm", "Price of Loyalty", "Devour Intellect", "Curtain of Light", "Dazzling Beauty", "Fog Patch", "Trap Runner",
                     "Rust", "Brown Ouphe", "Indentured Oaf", "Goblin Furrier", "Prismatic Strands", "Frontier Seeker", "Kaalia, Zenith Seeker", "Paradox Surveyor", "Garruk's Harbinger",
                     "Ray of Command", "Duplicity", "Gustha's Scepter", "Magus of the Unseen", "Ogre Geargrabber", "Echo, Perceptive Prodigy", "Weaver of Harmony", "Scientist Supreme of A.I.M.",
                     "Gift of the Gargantuan", "Choking Vines", "Refraction Trap",
                 })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
