using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and fifty-six, from Sonnet subagent playtests.
/// </summary>
public sealed class EngineRoundNineHundredFiftySixTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Agent(), new Agent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        return id;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void As_foretold_offers_a_free_cast(int lands)
    {
        var game = Started();
        var foretold = Put(game, Cards.Named("As Foretold"));
        game.Emit(new CountersChanged(foretold, "time", 4));
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic("Island"));
        var mage = Put(game, Cards.Named("Snapcaster Mage"), Zone.Hand);
        var casts = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == mage).ToList();
        Assert.True(casts.Count == (lands == 0 ? 1 : 2), string.Join("; ", casts));
    }
}

public sealed class EngineRoundNineHundredFiftySixMoreTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public List<Decision> Seen { get; } = [];
        public Func<ChooseTargets, IEnumerable<TargetRef>> Targets { get; set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Seen.Add(decision);
            return decision switch
            {
                ChooseTargets targets when Targets is not null => DecisionResponse.Of(Targets(targets)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: false),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    static (Game Game, Agent Me, Agent Them) Started()
    {
        var me = new Agent();
        var them = new Agent();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), me, them, 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return (game, me, them);
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId who, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, who, who, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, who);
        return id;
    }

    [Fact]
    public void Teferis_plus_one_untaps_your_land_and_taps_their_creature()
    {
        var (game, me, _) = Started();
        var teferi = Put(game, Cards.Named("Teferi, Who Slows the Sunset"), P0);
        game.Emit(new CountersChanged(teferi, "Loyalty", 3));
        var land = Put(game, Cards.Basic("Forest"), P0);
        game.Emit(new Tapped(land));
        var elf = Put(game, Cards.Named("Llanowar Elves"), P1);
        me.Targets = t => t.Candidates.Where(x => x.Object == land || x.Object == elf).Take(t.Max);
        var plus = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == teferi && x.Text.StartsWith("[+1]"));
        game.Take(plus, P0);
        game.ResolveStack();
        Assert.False(game.State.Object(land)!.Tapped);
        Assert.True(game.State.Object(elf)!.Tapped);
    }

    [Fact]
    public void Teferis_plus_one_doesnt_tap_your_own_untapped_land()
    {
        var (game, me, _) = Started();
        var teferi = Put(game, Cards.Named("Teferi, Who Slows the Sunset"), P0);
        game.Emit(new CountersChanged(teferi, "Loyalty", 3));
        var land = Put(game, Cards.Basic("Forest"), P0);
        var theirs = Put(game, Cards.Basic("Plains"), P1);
        me.Targets = t => t.Candidates.Where(x => x.Object == land).Take(t.Max);
        var plus = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == teferi && x.Text.StartsWith("[+1]"));
        game.Take(plus, P0);
        game.ResolveStack();
        Assert.False(game.State.Object(land)!.Tapped);
        Assert.False(game.State.Object(theirs)!.Tapped);
    }

    [Fact]
    public void Boseijus_channel_ability_is_offered_by_its_text()
    {
        var (game, _, _) = Started();
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Forest"), P0);
        Put(game, Cards.Named("Dark Depths"), P1);
        var boseiju = Put(game, Cards.Named("Boseiju, Who Endures"), P0, Zone.Hand);
        var channel = Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == boseiju);
        Assert.DoesNotContain("Sequence", channel.Text);
        Assert.Contains("destroy", channel.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Marit_lage_is_named_as_printed()
    {
        var spec = Cards.Named("Dark Depths").Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<MTGRulesIR.Model.TokenSpec>().First();
        Assert.Equal("Marit Lage", CardDefinition.FromToken(spec).Name);
    }

    [Theory]
    [InlineData("all creatures have \"at the beginning of your upkeep, destroy this creature unless you pay {1}.\"", "Pay {1}", "destroy this creature")]
    [InlineData("at the beginning of your upkeep, sacrifice this creature unless you pay {2}.", "Pay {2}", "sacrifice this creature")]
    public void An_unless_you_prompt_leaves_out_quote_marks(string line, string pay, string otherwise)
    {
        var split = Interpreter.UnlessYou(line);
        Assert.Equal((pay, otherwise), split);
    }
}

public sealed class EngineRoundNineHundredFiftySixLastTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Game Started(int library = 30)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), library)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Agent(), new Agent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId who, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, who, who, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, who);
        return id;
    }

    [Fact]
    public void Inscribed_tablet_draws_nothing_when_a_land_went_to_hand()
    {
        var game = Started();
        var tablet = Put(game, Cards.Named("Inscribed Tablet"), P0);
        Put(game, Cards.Basic("Plains"), P0);
        var hand = game.State.Player(P0).Hand.Count;
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == tablet), P0);
        game.ResolveStack();
        // The land found, and no card drawn besides.
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void Inscribed_tablet_draws_when_no_land_was_revealed()
    {
        var game = Started();
        foreach (var card in game.State.Player(P0).Library.Take(5).ToList())
            game.MoveToZone(card, Zone.Exile, P0);
        var bears = Enumerable.Range(0, 6).Select(_ => Put(game, Cards.Named("Llanowar Elves"), P0, Zone.Hand)).ToList();
        foreach (var bear in bears)
            game.MoveToZone(bear, Zone.Library, P0);
        var tablet = Put(game, Cards.Named("Inscribed Tablet"), P0);
        Put(game, Cards.Basic("Plains"), P0);
        var hand = game.State.Player(P0).Hand.Count;
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == tablet), P0);
        game.ResolveStack();
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bortuk_returns_the_chosen_card_not_itself(bool cheap)
    {
        var game = Started();
        // Three basic land types, and six lands for {4}{b}{g}.
        foreach (var land in new[] { "Plains", "Swamp", "Forest", "Swamp", "Forest", "Swamp" })
            Put(game, Cards.Basic(land), P0);
        var dead = Put(game, Cards.Named(cheap ? "Llanowar Elves" : "Hill Giant"), P0, Zone.Graveyard);
        var bortuk = Put(game, Cards.Named("Bortuk Bonerattle"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bortuk), P0);
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(bortuk)!.Zone);
        Assert.Equal(cheap ? Zone.Battlefield : Zone.Hand, game.State.Object(dead)!.Zone);
    }

    [Theory]
    [InlineData(6, true)]
    [InlineData(5, false)]
    public void Katildas_disturb_is_offered_only_when_thalias_tax_can_be_paid(int lands, bool offered)
    {
        var game = Started();
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic("Plains"), P0);
        Put(game, Cards.Named("Thalia, Guardian of Thraben"), P0);
        var katilda = Put(game, Cards.Named("Katilda, Dawnhart Martyr // Katilda's Rising Dawn"), P0, Zone.Graveyard);
        Assert.Equal(offered, game.LegalActions(P0).Any(x => x is CastSpell { Alternative: Game.DisturbCast } cast && cast.Card == katilda));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Deathtouch_is_bought_only_in_a_fight(bool blocked, bool pointless)
    {
        var game = Started();
        Put(game, Cards.Basic("Swamp"), P0);
        var swarm = Put(game, Cards.Named("Battlefly Swarm"), P0);
        if (blocked)
        {
            var elf = Put(game, Cards.Named("Llanowar Elves"), P1);
            game.Emit(new StepBegan(Step.DeclareBlockers, P0));
            game.Emit(new AttackersDeclared(P0, [swarm]));
            game.Emit(new BlockersDeclared(P1, [(elf, swarm)]));
        }
        var buy = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == swarm);
        Assert.Equal(pointless, Restraint.Pointless(game.State, P0, buy));
    }
}
