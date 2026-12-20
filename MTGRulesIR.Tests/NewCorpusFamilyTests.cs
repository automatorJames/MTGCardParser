namespace MTGRulesIR.Tests;

/// <summary>Families of wording from the cards new to the corpus: old "enters the battlefield", "enters with a number of counters equal to", walker tokens, multiplayer phrasings read in a two-player game ("your team", "for each opponent you have" "unless you have two or more opponents"), and the Gates' color choice and mana.</summary>
[Collection(nameof(GrammarCollection))]
public sealed class NewCorpusFamilyTests(GrammarFixture fixture)
{
    LineRules Only(string text, string types)
    {
        var line = Assert.Single(fixture.Lower(text, types).Lines);
        Assert.True(line.FullyLowered, string.Join("; ", line.Opaque));
        return line;
    }

    [Fact]
    public void Enters_the_battlefield_is_enters()
    {
        var line = Only("when {this} enters the battlefield, draw a card.", "Creature");

        var trigger = Assert.IsType<ObjectEvent>(Assert.IsType<TriggeredAbility>(Assert.Single(line.Abilities)).Trigger);
        Assert.Equal(["EntersTheBattlefield"], trigger.Events);
    }

    [Fact]
    public void Enters_with_a_number_of_counters_equal_to_a_count()
    {
        var line = Only("this creature enters with a number of +1/+1 counters on it equal to the number of lands you control.", "Creature");

        var enters = Assert.IsType<EntersBattlefield>(Assert.IsType<ReplacementAbility>(Assert.Single(line.Abilities)).Effect);
        var counters = Assert.IsType<PutCounters>(Assert.Single(enters.With)).Counters;
        Assert.Equal("+1/+1", counters.Kind);
        Assert.IsType<CountOf>(counters.Count);
    }

    [Fact]
    public void Walker_tokens_are_black_zombies()
    {
        var line = Only("when {this} enters, create two walker tokens. (they're 2/2 black zombie creatures.)", "Creature");

        var create = Assert.IsType<CreateTokens>(Assert.IsType<TriggeredAbility>(line.Abilities[0]).Effect);
        var token = Assert.IsType<TokenSpec>(create.Token);
        Assert.Equal("walker", token.Name);
        Assert.Equal(["Zombie"], token.Subtypes);
        Assert.Equal(["Black"], token.Colors);
    }

    [Fact]
    public void Unless_you_have_two_or_more_opponents_counts_them()
    {
        var line = Only("this land enters tapped unless you have two or more opponents.", "Land");

        var enters = Assert.IsType<EntersBattlefield>(Assert.IsType<ReplacementAbility>(Assert.Single(line.Abilities)).Effect);
        var compare = Assert.IsType<CompareCount>(Assert.IsType<Not>(enters.If).Condition);
        Assert.Equal(Comparison.GreaterOrEqual, compare.Comparison);
    }

    [Fact]
    public void Your_team_is_you()
    {
        var line = Only("knights your team controls have flying and haste.", "Creature");

        Assert.DoesNotContain("team", System.Text.Json.JsonSerializer.Serialize<object>(line.Abilities));
    }

    [Fact]
    public void For_each_opponent_you_have_counts_opponents()
    {
        Only("equipped creature gets +1/+0 for each opponent you have.", "Artifact");
    }

    [Fact]
    public void A_gate_chooses_another_color_and_adds_either_mana()
    {
        var lines = fixture.Lower("as this land enters, choose a color other than black.\n{t}: add {b} or one mana of the chosen color.", "Land").Lines;

        var choose = Assert.IsType<ChooseEffect>(Assert.IsType<AsEventHappens>(Assert.IsType<ReplacementAbility>(Assert.Single(lines[0].Abilities)).Effect).Effect);
        Assert.Equal(["Color"], choose.Kinds);
        Assert.Equal(["Black"], choose.Except);
        var add = Assert.IsType<AddMana>(Assert.IsType<ActivatedAbility>(Assert.Single(lines[1].Abilities)).Effect);
        Assert.Collection(add.Options,
            x => Assert.Equal(["{b}"], Assert.IsType<ManaAmount>(x).Symbols),
            x => Assert.Equal("TheChosenColor", Assert.IsType<ManaChoice>(x).Choice));
    }

    [Fact]
    public void Once_during_each_of_your_turns_is_a_permission_and_its_limit()
    {
        var line = Only("once during each of your turns, you may cast an instant or sorcery spell from your graveyard by sacrificing a creature in addition to paying its other costs.", "Enchantment");

        Assert.Collection(line.Abilities,
            x =>
            {
                var may = Assert.IsType<MayPlayFrom>(Assert.IsType<StaticAbility>(x).Effect);
                Assert.Equal("Graveyard", may.From.Zone);
                Assert.IsType<Sacrifice>(Assert.IsType<ActionCost>(may.Using).Action);
                Assert.Equal("You", Assert.IsType<PlayerSelector>(Assert.IsType<DuringPhase>(may.Duration).Phase.Whose).Kind.ToString());
            },
            x => Assert.Equal("OnceEachTurn", Assert.Single(Assert.IsType<ActivationLimits>(x).Timings).Kind));
    }

    [Fact]
    public void A_draw_trigger_can_leave_out_the_draw_steps_own_draw()
    {
        var line = Only("whenever an opponent draws a card except the first one they draw in each of their draw steps, create a 1/1 green snake creature token.", "Creature");

        var draw = Assert.IsType<Draw>(Assert.IsType<EffectEvent>(Assert.IsType<TriggeredAbility>(Assert.Single(line.Abilities)).Trigger).Effect);
        Assert.True(draw.ExceptFirstDraw);
    }

    // Orcish Bowmasters: one effect on entering and on the opponent's extra draws.
    [Fact]
    public void Entering_and_an_opponents_extra_draw_trigger_one_effect()
    {
        var line = Only("when this creature enters and whenever an opponent draws a card except the first one they draw in each of their draw steps, this creature deals 1 damage to any target. then amass orcs 1.", "Creature");

        var either = Assert.IsType<EitherEvent>(Assert.IsType<TriggeredAbility>(Assert.Single(line.Abilities)).Trigger);
        Assert.Collection(either.Events,
            x => Assert.IsType<ObjectEvent>(x),
            x => Assert.True(Assert.IsType<Draw>(Assert.IsType<EffectEvent>(x).Effect).ExceptFirstDraw));
    }

    // "With an assassin or commander": there are no commanders, so it's prowl's condition with an assassin.
    [Fact]
    public void Freerunning_with_its_reminder_is_the_keyword()
    {
        var line = Only("freerunning {1}{u} (you may cast this spell for its freerunning cost if you dealt combat damage to a player this turn with an assassin or commander.)", "Sorcery");

        Assert.Equal("Freerunning", Assert.Single(Assert.IsType<KeywordLine>(Assert.Single(line.Abilities)).Keywords).Keyword);
    }

    [Theory]
    [InlineData("will of the planeswalkers — starting with you, each player votes for planeswalk or chaos. if planeswalk gets more votes, planeswalk. if chaos gets more votes or the vote is tied, chaos ensues.")]
    [InlineData("you may planeswalk.")]
    public void Planechase_text_lowers_to_nothing(string text)
    {
        var line = Only(text, "Sorcery");

        Assert.True(line.FullyLowered);
        Assert.Empty(line.Abilities);
    }

    [Fact]
    public void A_card_from_your_hand_or_graveyard_is_in_either_zone()
    {
        var line = Only("[−6]: you may put an artifact card from your hand or graveyard onto the battlefield.", "Planeswalker");

        Assert.True(line.FullyLowered);
        var move = Assert.IsType<ChangeZone>(Assert.IsType<Optional>(Assert.IsType<LoyaltyAbility>(Assert.Single(line.Abilities)).Effect).Effect);
        Assert.Equal("Hand/Graveyard", Assert.IsType<ObjectSelector>(move.Objects).Filter.Zone.Zone);
    }

    [Theory]
    [InlineData("living metal (during your turn, this vehicle is also a creature.)", "LivingMetal")]
    [InlineData("more than meets the eye {r}{w} (you may cast this card converted for {r}{w}.)", "MoreThanMeetsTheEye")]
    public void Transformers_keywords_read_with_their_reminders(string text, string keyword)
    {
        var line = Only(text, "Artifact");

        Assert.Equal(keyword, Assert.Single(Assert.IsType<KeywordLine>(Assert.Single(line.Abilities)).Keywords).Keyword);
    }

    [Theory]
    [InlineData("the \"legend rule\" doesn't apply to tokens you control.", "Token")]
    [InlineData("the \"legend rule\" doesn't apply to slivers you control.", "Sliver")]
    public void The_legend_rule_exemption_names_its_permanents(string text, string kind)
    {
        var line = Only(text, "Creature");

        var off = Assert.IsType<LegendRuleOff>(Assert.IsType<StaticAbility>(Assert.Single(line.Abilities)).Effect);
        Assert.Equal(kind, Assert.Single(Assert.IsType<ObjectSelector>(off.Objects).Filter.Kinds).Value);
    }

    [Theory]
    [InlineData("creatures you control with no abilities get +1/+1.", false)]
    [InlineData("creatures you control with abilities get +1/+1.", true)]
    public void With_no_abilities_is_a_qualifier(string text, bool negated)
    {
        var line = Only(text, "Creature");

        var pump = Assert.IsType<Pump>(Assert.IsType<StaticAbility>(Assert.Single(line.Abilities)).Effect);
        var qualifier = Assert.Single(Assert.IsType<ObjectSelector>(pump.Objects).Filter.Qualifiers);
        Assert.Equal(("NoAbilities", "AbilityPresence", negated), (qualifier.Quality, qualifier.Vocabulary, qualifier.Negated));
    }

    [Fact]
    public void Creating_tokens_plus_an_additional_one_is_a_replacement()
    {
        var line = Only("if you would create one or more tokens, instead create those tokens plus an additional food token.", "Creature");

        var replacement = Assert.IsType<Replacement>(Assert.IsType<ReplacementAbility>(Assert.Single(line.Abilities)).Effect);
        var steps = Assert.IsType<Sequence>(Assert.IsType<Instead>(replacement.Instead).Effect).Steps;
        Assert.IsType<ThoseTokens>(Assert.IsType<CreateTokens>(steps[0]).Token);
        Assert.Equal("Food", Assert.IsType<TokenSpec>(Assert.IsType<CreateTokens>(steps[1]).Token).Predefined);
    }

    [Fact]
    public void Exiling_it_after_looking_at_the_top_card_exiles_that_card()
    {
        var line = Only("whenever {this} deals combat damage to a player, look at the top card of that player's library, then exile it face down.", "Creature");

        var steps = Assert.IsType<Sequence>(Assert.IsType<TriggeredAbility>(Assert.Single(line.Abilities)).Effect).Steps;
        Assert.IsType<ObjectSelector>(Assert.IsType<Exile>(steps[1]).Objects);
    }

    [Fact]
    public void Time_travel_is_a_keyword_action_with_its_reminder()
    {
        var line = Only("whenever {this} deals combat damage to a player, time travel. (for each suspended card you own and each permanent you control with a time counter on it, you may add or remove a time counter.)", "Creature");

        var action = Assert.IsType<KeywordAction>(Assert.IsType<TriggeredAbility>(Assert.Single(line.Abilities)).Effect);
        Assert.Equal("TimeTravel", Assert.Single(action.Actions).Keyword);
    }

    [Theory]
    [InlineData("goad all creatures your opponents control. (until your next turn, those creatures attack each combat if able and attack a player other than you if able.)", "Sorcery", "All")]
    [InlineData("whenever a creature you control deals combat damage to a player, goad each creature that player controls. (until your next turn, those creatures attack each combat if able and attack a player other than you if able.)", "Creature", "Each")]
    public void Goad_takes_all_or_each_creature(string text, string types, string quantifier)
    {
        var line = Only(text, types);

        var goad = Assert.Single(line.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<KeywordAction>());
        Assert.Equal("Goad", Assert.Single(goad.Actions).Keyword);
        Assert.Equal(quantifier, Assert.IsType<ObjectSelector>(goad.Objects).Quantifier.ToString());
    }

    [Fact]
    public void Untap_and_goad_untaps_that_creature()
    {
        var line = Only("untap and goad that creature.", "Sorcery");

        var steps = Assert.IsType<Sequence>(Assert.IsType<SpellAbility>(Assert.Single(line.Abilities)).Effect).Steps;
        Assert.IsType<Reference>(Assert.IsType<Untap>(steps[0]).Objects);
    }

    [Fact]
    public void A_token_with_flying_and_crew_has_both()
    {
        var line = Only("create a 3/3 colorless vehicle artifact token with flying and crew 2.", "Sorcery");

        var create = Assert.Single(line.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<CreateTokens>());
        Assert.Equal(["Flying", "Crew"], Assert.IsType<TokenSpec>(create.Token).Keywords.Select(x => x.Keyword));
        Assert.Empty(line.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<KeywordAction>());
    }

    [Theory]
    [InlineData("whenever this creature deals combat damage to a player, roll a d20. draw cards equal to the result.", "Creature")]
    [InlineData("at the beginning of your upkeep, roll a d4. scry x, where x is the result.", "Enchantment")]
    public void The_result_is_the_die_roll(string text, string types)
    {
        var line = Only(text, types);

        Assert.Contains(line.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<Special>(), x => x.Kind == "LastDieRoll");
    }

    [Theory]
    [InlineData("when this creature enters, you become the monarch.", "Creature", null)]
    [InlineData("when this creature enters, target opponent becomes the monarch.", "Creature", PlayerKind.TargetOpponent)]
    [InlineData("{4}, {t}, sacrifice this land: you become the monarch.", "Land", null)]
    public void Becoming_the_monarch(string text, string types, PlayerKind? who)
    {
        var line = Only(text, types);

        var action = Assert.Single(line.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<KeywordAction>());
        Assert.Equal("BecomeTheMonarch", Assert.Single(action.Actions).Keyword);
        Assert.Equal(who, (action.Objects as PlayerSelector)?.Kind);
    }

    [Theory]
    [InlineData("at the beginning of your end step, if you're the monarch, put a +1/+1 counter on this creature.", "Creature", false)]
    [InlineData("at the beginning of your upkeep, if an opponent is the monarch, create a 1/1 black assassin creature token with deathtouch and haste.", "Enchantment", false)]
    [InlineData("when {this} enters, if there is no monarch, you become the monarch.", "Creature", true)]
    public void Is_the_monarch(string text, string types, bool negated)
    {
        var line = Only(text, types);

        var nodes = line.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).ToList();
        Assert.Contains(nodes.OfType<HasDesignation>(), x => x.Designation == "Monarch");
        Assert.Equal(negated, nodes.OfType<Not>().Any(x => x.Condition is HasDesignation));
    }

    [Fact]
    public void Whenever_you_become_the_monarch()
    {
        var line = Only("whenever you become the monarch, target player sacrifices a creature of their choice.", "Creature");

        Assert.Equal("YouBecomeTheMonarch", Assert.IsType<NamedEvent>(Assert.IsType<TriggeredAbility>(Assert.Single(line.Abilities)).Trigger).Kind);
    }

    [Theory]
    [InlineData("partner with pippin, warden of isengard (when this creature enters, target player may put pippin into their hand from their library, then shuffle.)", "pippin, warden of isengard")]
    [InlineData("partner with will kenrith", "will kenrith")]
    public void Partner_with_fetches_the_partner(string text, string partner)
    {
        var line = Only(text, "Creature");

        var search = Assert.IsType<SearchLibrary>(Assert.IsType<TriggeredAbility>(Assert.Single(line.Abilities)).Effect);
        Assert.Equal(PlayerKind.TargetPlayer, Assert.IsType<PlayerSelector>(search.Searcher).Kind);
        Assert.Equal(partner, Assert.Single(line.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<Named>()).Name);
    }

    [Theory]
    [InlineData("melee (whenever this creature attacks, it gets +1/+1 until end of turn for each opponent you attacked this combat.)", "Melee")]
    [InlineData("dethrone (whenever this creature attacks the player with the most life or tied for most life, put a +1/+1 counter on it.)", "Dethrone")]
    [InlineData("assist (another player can pay up to {5} of this spell's cost.)", "Assist")]
    [InlineData("myriad (whenever this creature attacks, for each opponent other than defending player, you may create a token copy that's tapped and attacking that player or a planeswalker they control. exile the tokens at end of combat.)", "Myriad")]
    public void Multiplayer_keywords_reminders_are_known(string text, string keyword)
    {
        var line = Only(text, "Creature");

        Assert.Equal(keyword, Assert.Single(Assert.Single(line.Abilities.OfType<KeywordLine>()).Keywords).Keyword);
    }

    [Theory]
    [InlineData("lieutenant — at the beginning of combat on your turn, if you control your commander, draw a card.", "Creature")]
    [InlineData("commander creatures you own have \"at the beginning of your upkeep, exile the top card of your library. this creature gets +x/+0 until end of turn, where x is that card's mana value. you may play that card this turn.\"", "Enchantment")]
    [InlineData("commander creatures you own have \"whenever this creature attacks, it gains double strike until end of turn.\"", "Enchantment")]
    [InlineData("whenever your commander enters or attacks, you may pay {2}. if you do, return this card from your graveyard to your hand.", "Instant")]
    [InlineData("when you cast this spell, copy it for each time you've cast your commander from the command zone this game.", "Sorcery")]
    [InlineData("rulebreaker — a deck with this commander can have any land cards.", "Creature")]
    public void Commander_only_text_is_nothing(string text, string types)
    {
        var line = Only(text, types);

        Assert.Empty(line.Abilities);
    }

    [Theory]
    [InlineData("enchanted creature gets +2/+2 and is goaded. (it attacks each combat if able and attacks a player other than you if able.)")]
    [InlineData("enchanted creature has indestructible and is goaded.")]
    public void Is_goaded_attacks_each_combat(string text)
    {
        var line = Only(text, "Enchantment");

        Assert.Contains(line.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<MustCombat>(), x => x.Actions.SequenceEqual(["Attack"]));
    }

    [Fact]
    public void A_full_party_is_four_in_the_party()
    {
        var line = Only("at the beginning of combat on your turn, if you have a full party, put a +1/+1 counter on each creature you control and those creatures gain deathtouch until end of turn.", "Creature");

        var full = line.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<CompareCount>().First(x => x.Count is CountOf);
        Assert.Equal(4, Assert.IsType<Fixed>(full.Threshold).Value);
        Assert.Contains(Assert.IsType<ObjectSelector>(Assert.IsType<CountOf>(full.Count).Of).Filter.With!, x => x is Related { Relation: Relation.InPartyOf });
    }

    [Fact]
    public void Convert_is_transform()
    {
        var line = Only("whenever {this} deals combat damage to a player, convert it.", "Artifact");

        Assert.IsType<Transform>(Assert.IsType<TriggeredAbility>(Assert.Single(line.Abilities)).Effect);
    }

    [Fact]
    public void An_opponent_at_random_is_the_one_opponent()
    {
        var line = Only("at the beginning of combat on your turn, choose an opponent at random. this creature attacks that player this combat if able.", "Creature");

        Assert.True(line.FullyLowered);
        Assert.Contains("\"MustCombat\"", IrJson.Serialize(line.Abilities[0]));
    }

    [Fact]
    public void The_ring_tempting_you_is_an_event_and_the_ring_bearer_a_designation()
    {
        var line = Only("whenever the ring tempts you, if you chose a creature other than {this} as your ring-bearer, draw a card.", "Creature");

        var trigger = Assert.IsType<TriggeredAbility>(Assert.Single(line.Abilities));
        Assert.Equal("RingTemptsYou", Assert.IsType<NamedEvent>(trigger.Trigger).Kind);
        var notBearer = Assert.IsType<ObjectIs>(trigger.If);
        Assert.True(notBearer.Negated);
        Assert.Equal("RingBearer", Assert.Single(notBearer.Aspects).Value);
    }

    [Fact]
    public void The_ring_tempts_you_after_an_ability_is_part_of_its_effect()
    {
        var line = Only("sacrifice {this}: creatures you control gain indestructible until end of turn. the ring tempts you.", "Creature");

        var effect = Assert.IsType<Sequence>(Assert.IsType<ActivatedAbility>(Assert.Single(line.Abilities)).Effect);
        Assert.Equal("TheRingTemptsYou", Assert.Single(Assert.IsType<KeywordAction>(effect.Steps[^1]).Actions).Keyword);
    }
}
