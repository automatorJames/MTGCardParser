using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and sixty-four: override batch 159 — changing targets, and copying spells and abilities on the
/// stack (rules 115.7 and 707.10). New targets are legal as the spell's controller would choose them, never the spell
/// itself; "change the target" means another one, and where the effect says what it must be ("a player", "a creature",
/// "enchanted creature if able") one of those, the target staying as it is where there is none. A copy is controlled by
/// the player who copied it: "each other player copies that spell", "each other player may copy that spell".
/// </summary>
public sealed class EngineRoundTwoHundredSixtyFourTests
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

    /// <summary>
    /// Notes every choice of targets it's asked for, and answers with the target <paramref name="prefer"/> names, offered or
    /// not (an answer the engine must refuse when it isn't); otherwise as the eager agent.
    /// </summary>
    sealed class Recorder(Func<ChooseTargets, TargetRef?> prefer = null, bool yes = true) : IDecisionMaker
    {
        public readonly List<ChooseTargets> Asked = [];
        readonly EagerAgent eager = new(yes);

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets targets)
            {
                Asked.Add(targets);
                if (prefer?.Invoke(targets) is { } pick)
                    return DecisionResponse.Of([pick]);
            }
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

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    /// <summary>The card put in the player's hand and cast, with mana enough.</summary>
    static ObjectId Cast(Game game, PlayerId player, string name)
    {
        var card = Put(game, Cards.Named(name), player.Value, Zone.Hand);
        Flush(game, player.Value);
        game.Take(game.LegalActions(player).OfType<CastSpell>().First(x => x.Card == card), player);
        return card;
    }

    static bool CanCast(Game game, PlayerId player, string name)
    {
        var card = Put(game, Cards.Named(name), player.Value, Zone.Hand);
        Flush(game, player.Value);
        return game.LegalActions(player).OfType<CastSpell>().Any(x => x.Card == card);
    }

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    /// <summary>The next turn, the given player's, in its first main phase (for a sorcery of theirs).</summary>
    static void NextTurn(Game game, PlayerId player)
    {
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        game.Emit(new StepBegan(Step.Main1, player));
    }

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static TargetRef At(PlayerId player) => TargetRef.Of(player);

    static TargetRef At(ObjectId id) => TargetRef.Of(id);

    /// <summary>The choices of a new target for <paramref name="spell"/> once it was on the stack (its source is the spell).</summary>
    static List<ChooseTargets> Retargets(Recorder recorder, ObjectId spell, int askedBefore) => recorder.Asked.Skip(askedBefore).Where(x => x.Source == spell).ToList();

    // ---- Bugs found in cards already executable ----

    [Fact]
    public void NewTargetsForAnOpponentsSpellAreJudgedAsItsControllerWouldChooseThem()
    {
        // "You may choose new targets for target spell": an opponent's Lightning Bolt may be pointed at their own hexproof
        // creature (it is theirs), not at yours (hexproof keeps it from their spells). Before, legality was judged as the
        // chooser would target, the other way round.
        TargetRef? theirs = null;
        var me = new Recorder(asked => theirs is { } t && asked.Candidates.Contains(t) ? t : null);
        var them = new Recorder(asked => At(P0));
        var game = Started(me, them);
        var myScout = Put(game, Cards.Named("Gladecover Scout"), 0);
        var theirScout = Put(game, Cards.Named("Gladecover Scout"), 1);
        theirs = At(theirScout);
        var bolt = Cast(game, P1, "Lightning Bolt");
        Assert.Equal(At(P0), Assert.Single(game.State.Stack).Targets.Single());

        var before = me.Asked.Count;
        Cast(game, P0, "Redirect");
        game.ResolveStack();

        var retarget = Assert.Single(Retargets(me, bolt, before));
        Assert.Contains(At(theirScout), retarget.Candidates);
        Assert.DoesNotContain(At(myScout), retarget.Candidates);
        Assert.Equal(Zone.Graveyard, Where(game, theirScout));
        Assert.Equal(Zone.Battlefield, Where(game, myScout));
        Assert.Equal(20, Life(game, P0));
    }

    [Fact]
    public void ChangingTheTargetOfASpellMeansAnotherTarget()
    {
        // "Change the target of target spell with a single target" (115.7a): to another legal target. Before, the chooser
        // could "change" it to the same one, and Deflection did nothing.
        var me = new Recorder(asked => asked.Candidates.Contains(At(P0)) ? At(P0) : null);
        var them = new Recorder(asked => At(P0));
        var game = Started(me, them);
        Put(game, Bear(), 1);
        var bolt = Cast(game, P1, "Lightning Bolt");

        var before = me.Asked.Count;
        Cast(game, P0, "Deflection");
        game.ResolveStack();

        var retarget = Assert.Single(Retargets(me, bolt, before));
        Assert.DoesNotContain(At(P0), retarget.Candidates);
        Assert.Equal(20, Life(game, P0));
        Assert.Contains(game.Log.OfType<TargetsChanged>(), x => x.Targets.Single() != At(P0));
    }

    [Fact]
    public void AnAnswerNamingATargetNotOfferedIsRefused()
    {
        // An agent answering with the target that was already there (or any illegal one) doesn't get it: the new target is
        // one of those offered.
        var me = new Recorder(asked => asked.Prompt == "Choose the new target" ? At(P0) : null);
        var them = new Recorder(asked => At(P0));
        var game = Started(me, them);
        var bear = Put(game, Bear(), 1);
        Cast(game, P1, "Lightning Bolt");
        Cast(game, P0, "Deflection");
        game.ResolveStack();

        Assert.Equal(20, Life(game, P0));
        Assert.True(Life(game, P1) == 17 || Where(game, bear) == Zone.Graveyard);
    }

    [Fact]
    public void ACopyNeverHasItselfAmongItsNewTargets()
    {
        // A spell can't target itself (115.5): a copy of Counterspell, choosing new targets, isn't offered the copy.
        // Twincast's own target is the counterspell (named, as the eager agent would take the opponent's bolt first).
        TargetRef? counter = null;
        var me = new Recorder(asked => counter is { } c && asked.Candidates.Contains(c) && asked.Source != c.Object ? c : null);
        var them = new Recorder(asked => At(P0));
        var game = Started(me, them);
        Cast(game, P1, "Lightning Bolt");
        counter = At(Cast(game, P0, "Counterspell"));
        var before = me.Asked.Count;
        Cast(game, P0, "Twincast");
        game.ResolveStack();

        var copied = Assert.Single(game.Log.OfType<SpellCopied>());
        var copy = copied.Item.Spell.Value;
        var forTheCopy = Assert.Single(me.Asked.Skip(before), x => x.Source == copy);
        Assert.DoesNotContain(At(copy), forTheCopy.Candidates);
    }

    [Fact]
    public void TheHeuristicBotRedirectsOnlyAmongLegalTargets()
    {
        // The bot, changing the target of an opponent's bolt at it, is offered neither itself (the target already) nor its
        // own hexproof creature (no legal target for the opponent's spell), and picks one of the rest.
        var them = new Recorder(asked => At(P0));
        var game = Started(new HeuristicAgent(7), them);
        var myScout = Put(game, Cards.Named("Gladecover Scout"), 0);
        Put(game, Bear(), 1);
        Put(game, Cards.Named("Gladecover Scout"), 1);
        Cast(game, P1, "Lightning Bolt");
        Cast(game, P0, "Deflection");
        game.ResolveStack();

        Assert.Equal(20, Life(game, P0));
        Assert.Equal(Zone.Battlefield, Where(game, myScout));
        var changed = Assert.Single(game.Log.OfType<TargetsChanged>());
        Assert.NotEqual(At(P0), changed.Targets.Single());
        Assert.NotEqual(At(myScout), changed.Targets.Single());
    }

    // ---- Rebound, Silver Wyvern, Sideswipe ----

    [Fact]
    public void ReboundSendsASpellAtAPlayerToAnotherPlayer()
    {
        // "Change the target of target spell that targets only a player. The new target must be a player."
        var me = new Recorder();
        var them = new Recorder(asked => At(P0));
        var game = Started(me, them);
        var bear = Put(game, Bear(), 1);
        var bolt = Cast(game, P1, "Lightning Bolt");

        var before = me.Asked.Count;
        Cast(game, P0, "Rebound");
        game.ResolveStack();

        var retarget = Assert.Single(Retargets(me, bolt, before));
        Assert.Equal(At(P1), Assert.Single(retarget.Candidates));
        Assert.Equal(20, Life(game, P0));
        Assert.Equal(17, Life(game, P1));
        Assert.Equal(Zone.Battlefield, Where(game, bear));
    }

    [Fact]
    public void ReboundHasNoTargetWhileTheSpellTargetsACreature()
    {
        var them = new Recorder(asked => asked.Candidates.FirstOrDefault(x => x.IsObject));
        var game = Started(new EagerAgent(), them);
        Put(game, Bear(), 0);
        Cast(game, P1, "Lightning Bolt");

        Assert.False(CanCast(game, P0, "Rebound"));
    }

    [Fact]
    public void SilverWyvernTurnsASpellAtItToAnotherCreatureLegalForThatSpell()
    {
        // "{U}: Change the target of target spell or ability that targets only this creature. The new target must be a
        // creature": a creature, not a player, and one the spell's controller could target (their own hexproof one, not mine).
        TargetRef? want = null;
        var me = new Recorder(asked => want is { } w && asked.Candidates.Contains(w) ? w : null);
        ObjectId wyvern = default;
        var them = new Recorder(asked => At(wyvern));
        var game = Started(me, them);
        wyvern = Put(game, Cards.Named("Silver Wyvern"), 0);
        var myScout = Put(game, Cards.Named("Gladecover Scout"), 0);
        var bear = Put(game, Bear(), 1);
        var theirScout = Put(game, Cards.Named("Gladecover Scout"), 1);
        want = At(theirScout);
        var bolt = Cast(game, P1, "Lightning Bolt");

        var before = me.Asked.Count;
        Flush(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == wyvern), P0);
        game.ResolveStack();

        var retarget = Assert.Single(Retargets(me, bolt, before));
        Assert.All(retarget.Candidates, x => Assert.True(x.IsObject));
        Assert.DoesNotContain(At(wyvern), retarget.Candidates);
        Assert.DoesNotContain(At(myScout), retarget.Candidates);
        Assert.Contains(At(bear), retarget.Candidates);
        Assert.Equal(Zone.Graveyard, Where(game, theirScout));
        Assert.Equal(Zone.Battlefield, Where(game, wyvern));
        Assert.Equal(0, game.State.Object(wyvern).Damage);
    }

    [Fact]
    public void SideswipeChangesTheTargetsOfAnArcaneSpellOnly()
    {
        var me = new Recorder(asked => asked.Candidates.Contains(At(P1)) ? At(P1) : null);
        var them = new Recorder(asked => At(P0));
        var game = Started(me, them);
        Cast(game, P1, "Glacial Ray");
        Cast(game, P0, "Sideswipe");
        game.ResolveStack();

        Assert.Equal(20, Life(game, P0));
        Assert.Equal(18, Life(game, P1));

        Cast(game, P1, "Lightning Bolt");
        Assert.False(CanCast(game, P0, "Sideswipe"));
    }

    // ---- Captured by the Consulate ----

    [Fact]
    public void CapturedByTheConsulateTakesAnOpponentsSingleTargetSpell()
    {
        // "Whenever an opponent casts a spell, if it has a single target, change the target to enchanted creature if able."
        ObjectId captive = default, other = default;
        var me = new Recorder(asked => asked.Candidates.Contains(At(captive)) ? At(captive) : null);
        var them = new Recorder(asked => asked.Candidates.Contains(At(other)) ? At(other) : At(P0));
        var game = Started(me, them);
        captive = Put(game, Bear("Captive"), 1);
        Cast(game, P0, "Captured by the Consulate");
        game.ResolveStack();
        other = Put(game, Bear("Other"), 1);

        Cast(game, P1, "Giant Growth");
        game.CheckStateAndTriggers();
        game.ResolveStack();

        Assert.Equal(5, Traits(game, captive).Power);
        Assert.Equal(2, Traits(game, other).Power);
    }

    [Fact]
    public void CapturedByTheConsulateLeavesATargetTheCreatureCantBe()
    {
        // If able: Lava Spike can target only a player or planeswalker, so it stays on me; and my own spells aren't touched.
        ObjectId captive = default, mine = default;
        var me = new Recorder(asked => asked.Candidates.Contains(At(mine)) ? At(mine) : asked.Candidates.Contains(At(captive)) ? At(captive) : null);
        var them = new Recorder(asked => At(P0));
        var game = Started(me, them);
        mine = Put(game, Bear("Mine"), 0);
        captive = Put(game, Bear("Captive"), 1);
        Cast(game, P0, "Captured by the Consulate");
        game.ResolveStack();

        NextTurn(game, P1);
        Cast(game, P1, "Lava Spike");
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(17, Life(game, P0));

        Cast(game, P0, "Giant Growth");
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(5, Traits(game, mine).Power);
        Assert.Equal(2, Traits(game, captive).Power);
    }

    // ---- Hive Mind, Curse of Echoes ----

    [Fact]
    public void HiveMindGivesEachOtherPlayerACopyTheyControl()
    {
        // "Whenever a player casts an instant or sorcery spell, each other player copies that spell. Each of those players
        // may choose new targets for their copy."
        var me = new Recorder(asked => asked.Candidates.Contains(At(P1)) ? At(P1) : null);
        var them = new Recorder(asked => asked.Candidates.Contains(At(P0)) ? At(P0) : null);
        var game = Started(me, them);
        Put(game, Cards.Named("Hive Mind"), 0);

        Cast(game, P1, "Lightning Bolt");
        game.CheckStateAndTriggers();
        game.ResolveStack();
        var copy = Assert.Single(game.Log.OfType<SpellCopied>());
        Assert.Equal(P0, copy.Item.Controller);
        Assert.Equal(17, Life(game, P0));
        Assert.Equal(17, Life(game, P1));

        // My own spell: the other player, not I, gets the copy (and points it at me).
        Cast(game, P0, "Lava Spike");
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(P1, game.Log.OfType<SpellCopied>().Last().Item.Controller);
        Assert.Equal(2, game.Log.OfType<SpellCopied>().Count());
        Assert.Equal(14, Life(game, P0));
        Assert.Equal(14, Life(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CurseOfEchoesLetsTheOtherPlayerCopyTheEnchantedPlayersSpell(bool copies)
    {
        // "Whenever enchanted player casts an instant or sorcery spell, each other player may copy that spell and may choose
        // new targets for the copy they control."
        var me = new Recorder(asked => asked.Candidates.Contains(At(P1)) ? At(P1) : null, yes: copies);
        var them = new Recorder(asked => asked.Candidates.Contains(At(P0)) ? At(P0) : null);
        var game = Started(me, them);
        var curse = Cast(game, P0, "Curse of Echoes");
        game.ResolveStack();
        Assert.Equal(P1, game.State.Object(curse).AttachedToPlayer);

        Cast(game, P1, "Lightning Bolt");
        game.CheckStateAndTriggers();
        game.ResolveStack();

        Assert.Equal(17, Life(game, P0));
        Assert.Equal(copies ? 17 : 20, Life(game, P1));
        Assert.Equal(copies ? 1 : 0, game.Log.OfType<SpellCopied>().Count(x => x.Item.Controller == P0));

        // The curse is on the other player: my own spells aren't copied.
        Cast(game, P0, "Lava Spike");
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(copies ? 1 : 0, game.Log.OfType<SpellCopied>().Count());
    }

    // ---- Ivy, Gleeful Spellthief ----

    [Fact]
    public void IvyCopiesASpellAtAnotherCreatureAndTheCopyTargetsIvy()
    {
        // "Whenever a player casts a spell that targets only a single creature other than Ivy, you may copy that spell. The
        // copy targets Ivy."
        ObjectId bear = default;
        var them = new Recorder(asked => asked.Candidates.Contains(At(bear)) ? At(bear) : null);
        var game = Started(new EagerAgent(), them);
        var ivy = Put(game, Cards.Named("Ivy, Gleeful Spellthief"), 0);
        bear = Put(game, Bear(), 1);

        Cast(game, P1, "Giant Growth");
        game.CheckStateAndTriggers();
        game.ResolveStack();

        var copy = Assert.Single(game.Log.OfType<SpellCopied>());
        Assert.Equal(P0, copy.Item.Controller);
        Assert.Equal(5, Traits(game, ivy).Power);
        Assert.Equal(5, Traits(game, bear).Power);
    }

    [Fact]
    public void IvyDoesntCopyASpellAtIvyOrAtAPlayer()
    {
        ObjectId ivy = default;
        var them = new Recorder(asked => asked.Candidates.Contains(At(ivy)) ? At(ivy) : At(P0));
        var game = Started(new EagerAgent(), them);
        ivy = Put(game, Cards.Named("Ivy, Gleeful Spellthief"), 0);
        Put(game, Bear(), 1);

        Cast(game, P1, "Giant Growth");
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(5, Traits(game, ivy).Power);
        NextTurn(game, P1);
        Cast(game, P1, "Lava Spike");
        game.CheckStateAndTriggers();
        game.ResolveStack();

        Assert.Empty(game.Log.OfType<SpellCopied>());
        Assert.Equal(17, Life(game, P0));
    }

    [Fact]
    public void IvysCopyOfAnAuraSpellBecomesATokenOnIvy()
    {
        ObjectId bear = default;
        var them = new Recorder(asked => asked.Candidates.Contains(At(bear)) ? At(bear) : null);
        var game = Started(new EagerAgent(), them);
        var ivy = Put(game, Cards.Named("Ivy, Gleeful Spellthief"), 0);
        bear = Put(game, Bear(), 0);

        NextTurn(game, P1);
        Cast(game, P1, "Pacifism");
        game.CheckStateAndTriggers();
        game.ResolveStack();

        var pacifisms = game.State.Battlefield.Where(x => x.Card.Name == "Pacifism").ToList();
        Assert.Equal(2, pacifisms.Count);
        Assert.Contains(pacifisms, x => x.IsToken && x.AttachedTo == ivy);
        Assert.Contains(pacifisms, x => !x.IsToken && x.AttachedTo == bear);
    }

    // ---- Kaya, Bane of the Dead ----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void KayaLetsMySpellsTargetAHexproofOpponentAndTheirHexproofPermanents(bool kaya)
    {
        // "Your opponents and permanents your opponents control with hexproof can be the targets of spells and abilities you
        // control as though they didn't have hexproof."
        var me = new Recorder();
        var game = Started(me);
        if (kaya)
            Put(game, Cards.Named("Kaya, Bane of the Dead"), 0);
        Put(game, Cards.Named("Aegis of the Gods"), 1);
        var scout = Put(game, Cards.Named("Gladecover Scout"), 1);
        var mine = Put(game, Cards.Named("Gladecover Scout"), 0);

        var bolt = Cast(game, P0, "Lightning Bolt");

        var offered = Assert.Single(me.Asked, x => x.Source == bolt).Candidates;
        Assert.Equal(kaya, offered.Contains(At(P1)));
        Assert.Equal(kaya, offered.Contains(At(scout)));
        Assert.Contains(At(mine), offered);
    }

    [Fact]
    public void KayaDoesntLetAnOpponentsSpellsTargetMyHexproof()
    {
        // Only spells and abilities Kaya's controller controls, at that player's opponents: my opponent's bolt still can't
        // target me or my hexproof scout while I control Kaya.
        var them = new Recorder();
        var game = Started(new EagerAgent(), them);
        Put(game, Cards.Named("Kaya, Bane of the Dead"), 0);
        Put(game, Cards.Named("Aegis of the Gods"), 0);
        var mine = Put(game, Cards.Named("Gladecover Scout"), 0);

        var bolt = Cast(game, P1, "Lightning Bolt");

        var offered = Assert.Single(them.Asked, x => x.Source == bolt).Candidates;
        Assert.DoesNotContain(At(P0), offered);
        Assert.DoesNotContain(At(mine), offered);
    }

    // ---- Spinerock Tyrant ----

    [Fact]
    public void SpinerockTyrantCopiesASingleTargetSpellAndBothGainWither()
    {
        // "Whenever you cast an instant or sorcery spell with a single target, you may copy it. If you do, those spells gain
        // wither. You may choose new targets for the copy."
        ObjectId giant = default;
        var me = new Recorder(asked => asked.Candidates.Contains(At(giant)) ? At(giant) : null);
        var game = Started(me);
        Put(game, Cards.Named("Spinerock Tyrant"), 0);
        giant = Put(game, Cards.Vanilla("Giant", "{4}{G}", 5, 5), 1);

        Cast(game, P0, "Shock");
        game.CheckStateAndTriggers();
        game.ResolveStack();

        Assert.Single(game.Log.OfType<SpellCopied>());
        Assert.Equal(4, game.State.Object(giant).CountersOf("-1/-1"));
        Assert.Equal(0, game.State.Object(giant).Damage);
    }

    [Fact]
    public void SpinerockTyrantIgnoresASpellWithoutASingleTarget()
    {
        var game = Started();
        Put(game, Cards.Named("Spinerock Tyrant"), 0);

        Cast(game, P0, "Divination");
        game.CheckStateAndTriggers();
        game.ResolveStack();

        Assert.Empty(game.Log.OfType<SpellCopied>());
    }
}
