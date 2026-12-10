using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and seventy-six: override batch 171 — copying spells and cards, and casting the copies (rules
/// 707.10 and 707.12). "Copy that card. You may cast the copy": a card off the stack is copied where it is, and the copy is
/// cast then, while the effect resolves, from that zone (so not from the hand), or it ceases to exist; it is cast, so
/// "whenever you cast" sees it, but it isn't a card, so "whenever a player casts a card" doesn't; a copy of a permanent
/// spell resolves into a token. Conspire and casualty given to spells by a permanent, "when you next cast … or activate a
/// loyalty ability this turn", and the casts and copies of Eye of the Storm, Spelltwine and Finale of Promise.
/// </summary>
public sealed class EngineRoundTwoHundredSeventySixTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the first option; passes priority.</summary>
    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    /// <summary>Notes every choice of targets it's asked for, answering as the eager agent.</summary>
    sealed class Recorder : IDecisionMaker
    {
        public readonly List<ChooseTargets> Asked = [];
        readonly EagerAgent eager = new();

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets targets)
                Asked.Add(targets);
            return eager.Decide(state, decision);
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

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    /// <summary>The card put in the player's hand and cast, with mana enough.</summary>
    static ObjectId Cast(Game game, PlayerId player, string name) => Cast(game, player, Cards.Named(name));

    static ObjectId Cast(Game game, PlayerId player, CardDefinition card)
    {
        var id = Put(game, card, player.Value, Zone.Hand);
        Flush(game, player.Value);
        game.Take(game.LegalActions(player).OfType<CastSpell>().First(x => x.Card == id), player);
        return id;
    }

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static void NextTurn(Game game, PlayerId player)
    {
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new StepBegan(Step.Main1, player));
    }

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static TargetRef At(ObjectId id) => TargetRef.Of(id);

    /// <summary>The copies of cards cast: tokens cast as spells, with the options they were cast with.</summary>
    static List<(SpellCast Cast, ImmutableHashSet<string> Options)> CopiesCast(Game game)
    {
        var tokens = game.Log.OfType<ObjectCreated>().Where(x => x.Object.IsToken).Select(x => x.Object.Id).ToHashSet();
        return game.Log.OfType<SpellCast>().Where(x => x.Item.Spell is { } id && tokens.Contains(id))
            .Select(x => (x, game.Log.OfType<CastOptionsChosen>().Last(o => o.Spell == x.Item.Spell).Options)).ToList();
    }

    /// <summary>Whether a copy of a card is left anywhere but the stack and the battlefield (rule 704.5e says none may be).</summary>
    static bool CopiesLeftOver(Game game) => game.State.Objects.Values.Any(x => x.IsToken && x.Zone is not (Zone.Battlefield or Zone.Stack));

    // ---- Bugs found in cards already executable: a copy of a card was never made, so never cast ----

    [Fact]
    public void BloodthirstyAdversaryCastsCopiesOfTheCardsItExiles()
    {
        // "… then exile up to that many target instant and/or sorcery cards with mana value 3 or less from your graveyard
        // and copy them. You may cast any number of the copies without paying their mana costs." It copied itself before.
        var game = Started();
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Graveyard);
        var divination = Put(game, Cards.Named("Divination"), 0, Zone.Graveyard);
        Flush(game);
        var hand = Hand(game, P0);

        Put(game, Cards.Named("Bloodthirsty Adversary"), 0);
        Settle(game);

        Assert.Equal(17, Life(game, P1));
        Assert.Equal(hand + 2, Hand(game, P0));
        Assert.Equal(Zone.Exile, Where(game, bolt));
        Assert.Equal(Zone.Exile, Where(game, divination));
        Assert.Equal(2, CopiesCast(game).Count);
        Assert.False(CopiesLeftOver(game));
    }

    [Fact]
    public void ShikosCopyIsCastFromExileAndSeenByCastTriggers()
    {
        // "Exile target nonland card with mana value 3 or less from your graveyard. Copy it, then you may cast the copy without
        // paying its mana cost." The copy is made in exile and cast from there (rule 707.12), not from the hand; it is cast,
        // so "whenever you cast an instant or sorcery spell" sees it.
        var game = Started();
        Put(game, Cards.Named("Young Pyromancer"), 0);
        var divination = Put(game, Cards.Named("Divination"), 0, Zone.Graveyard);
        var hand = Hand(game, P0);

        Put(game, Cards.Named("Shiko, Paragon of the Way"), 0);
        Settle(game);

        var (cast, options) = Assert.Single(CopiesCast(game));
        Assert.Equal(P0, cast.Item.Controller);
        Assert.Contains("FromExile", options);
        Assert.DoesNotContain("FromHand", options);
        Assert.Equal(hand + 2, Hand(game, P0));
        Assert.Equal(Zone.Exile, Where(game, divination));
        Assert.Contains(game.State.Battlefield, x => x.IsToken && x.Card.Subtypes.Contains("Elemental"));
        Assert.False(CopiesLeftOver(game));
    }

    [Fact]
    public void ACopyOfAPermanentCardResolvesIntoAToken()
    {
        // "(A copy of a permanent spell becomes a token.)" (rule 707.10f.)
        var game = Started();
        var bear = Put(game, Bear("Cub"), 0, Zone.Graveyard);

        Put(game, Cards.Named("Shiko, Paragon of the Way"), 0);
        Settle(game);

        var cub = Assert.Single(game.State.Battlefield, x => x.Card.Name == "Cub");
        Assert.True(cub.IsToken);
        Assert.Equal(Zone.Exile, Where(game, bear));
    }

    [Fact]
    public void ACopyNotCastCeasesToExist()
    {
        // Rule 707.12 and 704.5e: a copy of a card that isn't cast as the effect resolves ceases to exist.
        var game = Started(new EagerAgent(yes: false));
        var divination = Put(game, Cards.Named("Divination"), 0, Zone.Graveyard);
        var hand = Hand(game, P0);

        Put(game, Cards.Named("Shiko, Paragon of the Way"), 0);
        Settle(game);

        Assert.Empty(CopiesCast(game));
        Assert.Equal(hand, Hand(game, P0));
        Assert.Equal(Zone.Exile, Where(game, divination));
        Assert.False(CopiesLeftOver(game));
        Assert.Contains(game.Log, x => x is ObjectCeased);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DemilichsCopyIsCastForItsCostOrNotAtAll(bool mana)
    {
        // "Whenever this creature attacks, exile up to one target instant or sorcery card from your graveyard. Copy it. You
        // may cast the copy." The copy's mana cost is paid then; without the mana it isn't cast, and ceases to exist.
        var game = Started();
        var demilich = Put(game, Cards.Named("Demilich"), 0);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Graveyard);
        if (mana)
            game.Emit(new ManaAdded(P0, Color.Red, 1));

        game.Emit(new AttackersDeclared(P0, [demilich]));
        Settle(game);

        Assert.Equal(mana ? 17 : 20, Life(game, P1));
        Assert.Equal(Zone.Exile, Where(game, bolt));
        Assert.Equal(mana ? 1 : 0, CopiesCast(game).Count);
        Assert.Equal(0, game.State.Player(P0).Pool.Total);
        Assert.False(CopiesLeftOver(game));
    }

    [Fact]
    public void ArcaneBombardmentCastsACopyOfEachCardExiledWithIt()
    {
        // "Whenever you cast your first instant or sorcery spell each turn, exile an instant or sorcery card at random from
        // your graveyard. Then copy each card exiled with this enchantment. You may cast any number of the copies without
        // paying their mana costs." The copy cast is the second spell this turn, so it doesn't trigger this again.
        var game = Started();
        Put(game, Cards.Named("Arcane Bombardment"), 0);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Graveyard);

        Cast(game, P0, "Shock");
        Settle(game);
        Assert.Equal(15, Life(game, P1));
        Assert.Equal(Zone.Exile, Where(game, bolt));

        Cast(game, P0, "Shock");
        Settle(game);
        Assert.Equal(13, Life(game, P1));
        Assert.Single(CopiesCast(game));
    }

    [Fact]
    public void EveryRowOfWizardsSpellbooksTableCastsTheCopy()
    {
        // "1—9 | Copy that card. You may cast the copy. 10—19 | … by paying {1} rather than paying its mana cost. 20 | Copy
        // each card exiled with Wizard's Spellbook. You may cast any number of the copies without paying their mana costs."
        // The cast had been a line of its own between the rows, which broke the table: only the first row joined the roll.
        var game = Started();
        var book = Put(game, Cards.Named("Wizard's Spellbook"), 0);
        var wall = Put(game, Cards.Vanilla("Wall", "{G}", 0, 999), 1);
        HashSet<string> rows = [];
        for (var i = 0; i < 80 && rows.Count < 3; i++)
        {
            Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Graveyard);
            game.Untap(book);
            Flush(game);
            var damage = game.State.Object(wall).Damage;
            var copies = CopiesCast(game).Count;
            game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == book), P0);
            Settle(game);
            var row = game.LastDieRoll switch { <= 9 => "1-9", <= 19 => "10-19", _ => "20" };
            rows.Add(row);
            // Row 20 copies every bolt exiled with it so far.
            Assert.True(game.State.Object(wall).Damage - damage >= 3, row);
            Assert.True(CopiesCast(game).Count > copies, row);
        }
        Assert.Equal(3, rows.Count);
        Assert.False(CopiesLeftOver(game));
    }

    [Fact]
    public void LoathsomeTrollsTableJoinsItsRollPastTheActivationLimit()
    {
        // "{3}{G}: Roll a d20. Activate only if this card is in your graveyard. 1—9 | Put this card on top of your library.
        // 10—19 | Return this card to your hand. 20 | Return this card to the battlefield tapped." The limit between the roll
        // and the rows, and the ability's working from the graveyard, had kept every row off the roll: the card stayed put.
        var game = Started();
        var troll = Put(game, Cards.Named("Loathsome Troll"), 0, Zone.Graveyard);
        Flush(game);

        game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == troll), P0);
        Settle(game);

        var expected = game.LastDieRoll switch { <= 9 => Zone.Library, <= 19 => Zone.Hand, _ => Zone.Battlefield };
        Assert.Equal(expected, Where(game, troll));
    }

    // ---- Eye of the Storm ----

    [Fact]
    public void EyeOfTheStormExilesTheCardCastAndCastsCopiesOfEveryCardExiledWithIt()
    {
        // "Whenever a player casts an instant or sorcery card, exile it. Then that player copies each instant or sorcery card
        // exiled with this enchantment. For each copy, the player may cast the copy without paying its mana cost." A copy cast
        // isn't a card, so the copies don't trigger it again.
        var game = Started();
        Put(game, Cards.Named("Eye of the Storm"), 0);

        var bolt = Cast(game, P0, "Lightning Bolt");
        Settle(game);
        Assert.Equal(Zone.Exile, Where(game, bolt));
        Assert.Equal(17, Life(game, P1));

        var shock = Cast(game, P0, "Shock");
        Settle(game);
        Assert.Equal(Zone.Exile, Where(game, shock));
        Assert.Equal(12, Life(game, P1));
        Assert.Equal(3, CopiesCast(game).Count);
        Assert.Equal(2, game.Log.OfType<ExiledWith>().Count());
        Assert.False(CopiesLeftOver(game));
    }

    [Fact]
    public void EyeOfTheStormsCopiesAreTheCastersOwn()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        Put(game, Cards.Named("Eye of the Storm"), 0);
        NextTurn(game, P1);

        Cast(game, P1, "Lightning Bolt");
        Settle(game);

        var (cast, _) = Assert.Single(CopiesCast(game));
        Assert.Equal(P1, cast.Item.Controller);
        Assert.Equal(17, Life(game, P0));
    }

    // ---- Spelltwine ----

    [Fact]
    public void SpelltwineCastsBothCopiesIfAbleEvenWhenItsCasterWouldDecline()
    {
        // "Exile target instant or sorcery card from your graveyard and target instant or sorcery card from an opponent's
        // graveyard. Copy those cards. Cast the copies if able without paying their mana costs. Exile Spelltwine."
        var game = Started(new EagerAgent(yes: false));
        var divination = Put(game, Cards.Named("Divination"), 0, Zone.Graveyard);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Graveyard);
        var hand = Hand(game, P0);

        var twine = Cast(game, P0, "Spelltwine");
        Settle(game);

        Assert.Equal(17, Life(game, P1));
        Assert.Equal(hand + 2, Hand(game, P0));
        Assert.Equal(Zone.Exile, Where(game, twine));
        Assert.Equal(Zone.Exile, Where(game, divination));
        Assert.Equal(Zone.Exile, Where(game, bolt));
        Assert.All(CopiesCast(game), x => Assert.Equal(P0, x.Cast.Item.Controller));
        Assert.Equal(2, CopiesCast(game).Count);
    }

    // ---- Raiding Schemes ----

    [Fact]
    public void RaidingSchemesGivesNoncreatureSpellsConspire()
    {
        // "Each noncreature spell you cast has conspire."
        var game = Started();
        Put(game, Cards.Named("Raiding Schemes"), 0);
        var goblins = new[] { Put(game, Cards.Vanilla("Goblin", "{R}", 1, 1), 0), Put(game, Cards.Vanilla("Goblin", "{R}", 1, 1), 0) };

        Cast(game, P0, "Shock");
        Settle(game);

        Assert.Equal(16, Life(game, P1));
        Assert.All(goblins, x => Assert.True(game.State.Object(x).Tapped));
        Assert.Single(game.Log.OfType<SpellCopied>());
    }

    [Fact]
    public void RaidingSchemesDoesntGiveCreatureSpellsConspire()
    {
        var game = Started();
        Put(game, Cards.Named("Raiding Schemes"), 0);
        Put(game, Cards.Vanilla("Goblin", "{R}", 1, 1), 0);
        Put(game, Cards.Vanilla("Goblin", "{R}", 1, 1), 0);

        Cast(game, P0, Cards.Vanilla("Raider", "{R}", 1, 1));
        Settle(game);

        Assert.Empty(game.Log.OfType<SpellCopied>());
        Assert.Single(game.State.Battlefield, x => x.Card.Name == "Raider");
    }

    [Fact]
    public void AConspiredCopyOfAnAuraSpellBecomesAToken()
    {
        // "(A copy of a permanent spell becomes a token.)"
        var game = Started();
        Put(game, Cards.Named("Raiding Schemes"), 0);
        Put(game, Cards.Vanilla("Knight", "{W}", 2, 2), 0);
        Put(game, Cards.Vanilla("Knight", "{W}", 2, 2), 0);
        Put(game, Bear(), 1);

        Cast(game, P0, "Pacifism");
        Settle(game);

        var pacifisms = game.State.Battlefield.Where(x => x.Card.Name == "Pacifism").ToList();
        Assert.Equal(2, pacifisms.Count);
        Assert.Single(pacifisms, x => x.IsToken);
    }

    // ---- Silverquill, the Disputant ----

    [Fact]
    public void SilverquillGivesInstantsAndSorceriesCasualtyOne()
    {
        // "Each instant and sorcery spell you cast has casualty 1."
        var game = Started();
        var silverquill = Put(game, Cards.Named("Silverquill, the Disputant"), 0);
        var bear = Put(game, Bear(), 0);

        Cast(game, P0, "Lightning Bolt");
        Settle(game);

        Assert.Equal(14, Life(game, P1));
        Assert.Single(new[] { silverquill, bear }, x => Where(game, x) == Zone.Graveyard);
        Assert.Single(game.Log.OfType<SpellCopied>());
    }

    [Fact]
    public void SilverquillDoesntGiveCreatureSpellsCasualty()
    {
        var game = Started();
        Put(game, Cards.Named("Silverquill, the Disputant"), 0);
        var bear = Put(game, Bear(), 0);

        Cast(game, P0, Bear("Cub"));
        Settle(game);

        Assert.Empty(game.Log.OfType<SpellCopied>());
        Assert.Equal(Zone.Battlefield, Where(game, bear));
    }

    // ---- Repeated Reverberation ----

    [Fact]
    public void RepeatedReverberationCopiesTheNextInstantTwiceAndOnlyThatOne()
    {
        // "When you next cast an instant spell, cast a sorcery spell, or activate a loyalty ability this turn, copy that spell
        // or ability twice. You may choose new targets for the copies."
        var game = Started();
        Cast(game, P0, "Repeated Reverberation");
        Settle(game);

        Cast(game, P0, "Lightning Bolt");
        Settle(game);
        Assert.Equal(11, Life(game, P1));

        Cast(game, P0, "Shock");
        Settle(game);
        Assert.Equal(9, Life(game, P1));
        Assert.Equal(2, game.Log.OfType<SpellCopied>().Count());
    }

    [Fact]
    public void RepeatedReverberationCopiesALoyaltyAbilityTwice()
    {
        var game = Started();
        var ajani = Put(game, Cards.Named("Ajani Goldmane"), 0);
        game.Emit(new CountersChanged(ajani, "loyalty", 4));
        Cast(game, P0, "Repeated Reverberation");
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == ajani), P0);
        Settle(game);

        Assert.Equal(26, Life(game, P0));
    }

    [Fact]
    public void RepeatedReverberationIsGoneAtTheEndOfTheTurn()
    {
        var game = Started();
        Cast(game, P0, "Repeated Reverberation");
        Settle(game);
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));

        Cast(game, P0, "Lightning Bolt");
        Settle(game);

        Assert.Empty(game.Log.OfType<SpellCopied>());
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void NewTargetsForTheCopiesHonourHexproofAndProtection()
    {
        // The copies' controller chooses new targets as for a spell they control: not an opponent's hexproof creature, nor a
        // creature with protection from the spell's color.
        var me = new Recorder();
        var game = Started(me);
        var scout = Put(game, Cards.Named("Gladecover Scout"), 1);
        var tender = Put(game, Cards.Named("Burrenton Forge-Tender"), 1);
        var bear = Put(game, Bear(), 1);
        Cast(game, P0, "Repeated Reverberation");
        Settle(game);

        Cast(game, P0, "Lightning Bolt");
        Settle(game);

        var copies = game.Log.OfType<SpellCopied>().Select(x => x.Item.Spell).ToHashSet();
        Assert.Equal(2, copies.Count);
        var retargets = me.Asked.Where(x => x.Source is { } source && copies.Contains(source)).ToList();
        Assert.Equal(2, retargets.Count);
        Assert.All(retargets, asked =>
        {
            Assert.Contains(At(bear), asked.Candidates);
            Assert.DoesNotContain(At(scout), asked.Candidates);
            Assert.DoesNotContain(At(tender), asked.Candidates);
        });
    }

    // ---- Finale of Promise ----

    [Fact]
    public void FinaleOfPromiseCastsWhatsWithinXAndExilesItAfter()
    {
        // "You may cast up to one target instant card and/or up to one target sorcery card from your graveyard each with mana
        // value X or less without paying their mana costs. If a spell cast this way would be put into your graveyard, exile it
        // instead." With X 2, Divination (mana value 3) can't be chosen; X under 10 makes no copies.
        var game = Started();
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Graveyard);
        var divination = Put(game, Cards.Named("Divination"), 0, Zone.Graveyard);
        var finale = Put(game, Cards.Named("Finale of Promise"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 4));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == finale), P0);
        Settle(game);

        Assert.Equal(17, Life(game, P1));
        Assert.Equal(Zone.Exile, Where(game, bolt));
        Assert.Equal(Zone.Graveyard, Where(game, divination));
        Assert.Empty(game.Log.OfType<SpellCopied>());
    }

    [Fact]
    public void FinaleOfPromiseWithXTenOrMoreCopiesEachSpellTwice()
    {
        // "If X is 10 or more, copy each of those spells twice. You may choose new targets for the copies."
        var game = Started();
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Graveyard);
        var divination = Put(game, Cards.Named("Divination"), 0, Zone.Graveyard);
        var hand = Hand(game, P0);

        Cast(game, P0, "Finale of Promise");
        Settle(game);

        Assert.Equal(11, Life(game, P1));
        Assert.Equal(hand + 6, Hand(game, P0));
        Assert.Equal(4, game.Log.OfType<SpellCopied>().Count());
        Assert.Equal(Zone.Exile, Where(game, bolt));
        Assert.Equal(Zone.Exile, Where(game, divination));
    }
}
