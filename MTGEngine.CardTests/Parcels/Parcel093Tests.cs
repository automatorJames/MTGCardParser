using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 093: a hundred cards drawn at random from those without a play of their own.</summary>
public sealed class Parcel093Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        public readonly Dictionary<string, string> Picks = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            foreach (var (part, pick) in Picks)
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                    switch (decision)
                    {
                        case ChooseTargets targets:
                            var names = pick.Split('|').ToList();
                            return DecisionResponse.Of(targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => names.IndexOf(Name(state, x))).Take(targets.Max));
                        case YesNo: return new DecisionResponse(Yes: pick != "no");
                        case ChooseNumber: return new DecisionResponse(Number: int.Parse(pick));
                        case ChooseOne one: return DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(x => x.Contains(pick, StringComparison.OrdinalIgnoreCase))));
                    }
            return rest.Decide(state, decision);
        }
    }

    static string Name(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value)?.Card.Name : null;

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Game, Mind[]> _minds = [];

    static Game Start(Do first = null, Do second = null)
    {
        Mind[] minds = [new(first ?? new Do()), new(second ?? new Do())];
        var game = CardPlay.Start(minds[0], minds[1]);
        _agents.AddOrUpdate(game, [minds[0].Rest, minds[1].Rest]);
        _minds.Add(game, minds);
        return game;
    }

    static Mind Of(Game game, PlayerId? who = null) => _minds.GetValue(game, _ => null)[(who ?? P0).Value];

    /// <summary>From now on this is the answer to prompts with that part.</summary>
    static void Say(Game game, string part, string pick, PlayerId? who = null) => Of(game, who).Picks[part] = pick;

    /// <summary>The names offered by the last choice of objects or players whose prompt has this part.</summary>
    static string Offer(Game game, string part = "", PlayerId? who = null) =>
        Of(game, who).Asked.OfType<ChooseTargets>().LastOrDefault(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase)) is { } asked ? string.Join(",", asked.Candidates.Select(x => Name(game.State, x)).Order()) : null;

    static int Times(Game game, string part, PlayerId? who = null) => Of(game, who).Asked.Count(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase));

    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Creature(name, power, toughness, type, cost) with { Subtypes = [.. type.Split(' ')], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P1);

    static ObjectId Stone(Game game, PlayerId? owner = null, string name = "Stone") => Put(game, Thing(name, "{2}", "Artifact"), owner ?? P0);

    static ObjectId Charm(Game game, PlayerId? owner = null, string name = "Charm", string cost = "{1}{W}") => Put(game, Thing(name, cost, "Enchantment"), owner ?? P0);

    static CardDefinition Trick(string cost = "{1}", string type = "Sorcery", string name = "Trick") => Thing(name, cost, type);

    static ObjectId Held(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Hand);

    static ObjectId Held(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Hand);

    static ObjectId Grave(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Graveyard);

    static ObjectId Grave(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Graveyard);

    /// <summary>Puts cards that do nothing on top of a library, the first one topmost: "Ox:3" is a creature of mana value 3, "Rune:1:Instant" a card of that type, and a basic land is itself.</summary>
    static ObjectId[] Deck(Game game, string cards, PlayerId? of = null)
    {
        var ids = cards.Split(' ').Reverse().Select(x => x.Split(':')).Select(x => Top(game, x.Length == 1 ? Named(x[0]) : x.Length == 2 ? Creature(x[0], cost: $"{{{x[1]}}}") : Thing(x[0], $"{{{x[1]}}}", x[2].Split('+')), of)).ToArray();
        return [.. ids.Reverse()];
    }

    static string Bottoms(Game game, int count, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.TakeLast(count).Select(x => game.State.Object(x).Card.Name).Order());

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static string GraveOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Graveyard.Select(x => game.State.Object(x).Card.Name).Order());

    /// <summary>How many cards were looked at by each scry (or surveil) so far.</summary>
    static string Scried(Game game, PlayerId? of = null, bool surveil = false) =>
        string.Join(",", game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil && x.Player == (of ?? P0)).Select(x => x.Top.Count + x.Bottom.Count));

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static string All(Game game, ObjectId id, params string[] keywords) => string.Join(",", keywords.Where(x => Has(game, id, x)));

    static void Gain(Game game, int life, PlayerId? who = null)
    {
        game.ChangeLife(who ?? P0, life, "test");
        Settle(game);
    }

    static void Go(Game game, Step step) => Combat(game, step, []);

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        if (!steps.Contains(Step.Untap)) game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps) Go(game, step);
        if (steps.Length == 0) game.Emit(new StepBegan(Step.Main1, player));
    }

    /// <summary>These attack, and what triggers has resolved. Names all that attack.</summary>
    static string Declare(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        return string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name));
    }

    /// <summary>After <see cref="Declare"/>: these are the blocks wanted. Names all that block.</summary>
    static string Blocks(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        Combat(game, Step.DeclareBlockers, [], blocks);
        return string.Join(",", game.State.Battlefield.Where(x => x.Blocking is not null).Select(x => x.Card.Name));
    }

    static void Strike(Game game)
    {
        Go(game, Step.CombatDamage);
        Go(game, Step.EndCombat);
        game.Emit(new CombatEnded());
    }

    static bool For(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Any(x => x.Card == card && (way is null || Game.AlternativeName(x.Alternative) == way));
    }

    /// <summary>Casts the card from where it is for this mana, in the way named ("with mutate").</summary>
    static ObjectId As(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null, bool settle = true, int left = 0)
    {
        Assert.True(For(game, card, mana, way, by), "not offered");
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card && (way is null || Game.AlternativeName(x.Alternative) == way)), by ?? P0);
        Assert.Equal(left, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId As(Game game, string card, string mana, string way = null, PlayerId? by = null, bool settle = true) => As(game, Held(game, card, by), mana, way, by, settle);

    static ObjectId As(Game game, CardDefinition card, string mana, string way = null, PlayerId? by = null, bool settle = true) => As(game, Held(game, card, by), mana, way, by, settle);

    static ObjectId Come(Game game, CardDefinition card, PlayerId? owner = null)
    {
        var id = Put(game, card, owner ?? P0);
        Settle(game);
        return id;
    }

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Emerge" or "Disguise" or "Mayhem" or "Mutate" or "Backup" or "Suspend" or "Nightbound" or "Daybound" or "Kicker" or "Devour" or "Undying" or "Melee" or "Equip" or "Ward" or "Improvise" or "Convoke" or "Delve" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle")).Order());

    /// <summary>"4/4 Flying,Trample": size and every keyword but those that say how it is cast or cycled.</summary>
    static string Is(Game game, params ObjectId[] ids) => string.Join("; ", ids.Select(x => $"{PT(game, x)} {Kw(game, x)}".Trim()));

    static string Turned(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? "T" : "U"));

    static string Counted(Game game, string kind, params ObjectId[] ids) => string.Join(",", ids.Select(x => Counters(game, x, kind)));

    /// <summary>Casts a card in this way for exactly this mana, after seeing that less isn't enough.</summary>
    static ObjectId Way(Game game, string card, string mana, string way, bool settle = true)
    {
        var id = Held(game, card);
        foreach (var less in TooLittle(mana))
            Assert.False(For(game, id, less, way), $"castable for {less}");
        return As(game, id, mana, way, settle: settle);
    }

    /// <summary>A spell that does nothing is cast and, unless told otherwise, resolves with what it triggered.</summary>
    static ObjectId Spell(Game game, string cost, string type = "Instant", PlayerId? by = null, bool settle = true) => As(game, Trick(cost, type), cost, by: by, settle: settle);

    /// <summary>From now on everything that may attack does, and not what the last fight named.</summary>
    static void All(Game game)
    {
        foreach (var who in new[] { P0, P1 }) (Of(game, who).Rest.Attacking, Of(game, who).Rest.Blocking) = (null, null);
    }

    static void Draws(Game game, int count, PlayerId? who = null)
    {
        game.Draw(who ?? P0, count);
        Settle(game);
    }

    /// <summary>Taps it without anything else, for a play about untapping.</summary>
    static void Tire(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    /// <summary>"2-1": the cards this player has drawn and discarded so far.</summary>
    static string Flow(Game game, PlayerId? of = null)
    {
        var who = of ?? P0;
        return $"{game.Log.OfType<Drew>().Count(x => x.Player == who && x.Card is not null)}-{game.Log.OfType<Discarded>().Count(x => x.Player == who)}";
    }

    /// <summary>Does this in a main phase of the other player's turn, and goes on in your next.</summary>
    static void Theirs(Game game, Action does)
    {
        Turn(game, P1);
        does();
        Turn(game, P0);
    }

    static ObjectId Junk(Game game, PlayerId? of = null, string name = "Junk") => Held(game, Trick(name: name), of);

    /// <summary>What has triggered waits on the stack while this happens, and then resolves.</summary>
    static void Before(Game game, Action happens)
    {
        game.CheckStateAndTriggers();
        Assert.NotEmpty(game.State.Stack);
        happens();
        Settle(game);
    }

    /// <summary>Casts the back face of a card from the hand for exactly this mana.</summary>
    static ObjectId Back(Game game, string card, string mana)
    {
        var id = Held(game, card);
        bool Open() => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == id && x.Alternative == Game.BackFaceCast);
        foreach (var less in TooLittle(mana))
        {
            Pool(game, less);
            game.Emit(new PriorityGiven(P0));
            Assert.False(Open(), $"castable for {less}");
        }
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == id && x.Alternative == Game.BackFaceCast), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        return id;
    }

    /// <summary>The next turn, with the day or night that the last one's spells make of it.</summary>
    static void Dawn(Game game, PlayerId player)
    {
        var spells = game.State.ThisTurnEventList.OfType<SpellCast>().Count(x => x.Item.Controller == game.State.ActivePlayer);
        Turn(game, player);
        typeof(Game).GetMethod("DayNightAtTurnStart", Hidden).Invoke(game, [spells]);
        Settle(game);
    }

    static CardDefinition Golem(string name = "Golem", int power = 2, int toughness = 2, string cost = "{2}") => Body(name, power, toughness, "Golem", cost) with { Types = ["Artifact", "Creature"] };

    /// <summary>Taps or uses it for mana with an empty pool: the symbols it made.</summary>
    static string Makes(Game game, ObjectId source)
    {
        Pool(game, "");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).First(x => x is TapForMana tap && tap.Source == source || x is ActivateAbility use && use.Source == source), P0);
        game.TapsForManaByHand = [];
        var pool = game.P0().Pool;
        return string.Concat(Colors.All.Select(x => new string(ManaCost.Symbol(x)[0], pool.Colored.GetValueOrDefault(x)))) + new string('C', pool.Total - Colors.All.Sum(x => pool.Colored.GetValueOrDefault(x)));
    }

    [Theory]
    [InlineData(3, true, 1)]
    [InlineData(2, true, 0)]
    [InlineData(9, false, 0)]
    public void Werewolf_Pack_Leader_draws_where_six_power_attacks(int power, bool beside, int drawn)
    {
        var game = Start();
        var it = Play(game, "Werewolf Pack Leader", "{G}{G}");
        var other = Mine(game, power);
        Foe(game, 9);
        Declare(game, beside ? [it, other] : [it]);
        Assert.Equal($"{drawn}-0", Flow(game));
    }

    [Fact]
    public void Werewolf_Pack_Leader_becomes_a_five_by_three_that_is_no_human_until_end_of_turn()
    {
        var game = Start();
        var it = Put(game, "Werewolf Pack Leader");
        Count(game, it, "+1/+1", 1);
        Assert.Equal("4/4 Green Creature Human Werewolf", Looks(game, it));
        Pay(game, it, "{3}{G}");
        Assert.Equal(("6/4 Green Creature Werewolf", true), (Looks(game, it), Has(game, it, "Trample")));
        Turn(game, P1);
        Assert.Equal(("4/4 Green Creature Human Werewolf", false), (Looks(game, it), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData(true, "2/2", "2/2")]
    [InlineData(false, "1/1", "3/3")]
    public void Nahiri_the_Lithomancer_makes_a_Kor_that_may_take_an_equipment_of_yours(bool yes, string kor, string bear)
    {
        var game = Start(new Do("Leonin Scimitar", yes: yes));
        var it = Play(game, "Nahiri, the Lithomancer", "{3}{W}{W}");
        var mine = Mine(game);
        Wear(game, "Leonin Scimitar", mine);
        Put(game, "Shuko");
        Put(game, "Bonesplitter", P1);
        Use(game, it, "kor soldier");
        Assert.Equal(($"{kor} White Creature Kor Soldier", bear, 5), (Made(game), PT(game, mine), Counters(game, it, "loyalty")));
        if (yes) Assert.Equal("Leonin Scimitar,Shuko", Offer(game));
        Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void Nahiri_the_Lithomancer_puts_an_equipment_from_hand_or_graveyard_onto_the_battlefield()
    {
        var game = Start(new Do("Bonesplitter"));
        var it = Put(game, "Nahiri, the Lithomancer");
        var (held, dead) = (Held(game, "Leonin Scimitar"), Grave(game, "Bonesplitter"));
        Held(game, Thing("Stone", "{1}", "Artifact"));
        Grave(game, "Vulshok Morningstar", P1);
        Use(game, it, "from your hand or graveyard");
        Assert.Equal(("Hand,Battlefield", 1, "Bonesplitter,Leonin Scimitar"), (Zones(game, held, dead), Counters(game, it, "loyalty"), Offer(game)));
        Say(game, "", "Leonin Scimitar");
        Count(game, it, "loyalty", 1);
        Turn(game, P0);
        Use(game, it, "from your hand or graveyard");
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, held), In(game, it)));
    }

    [Fact]
    public void Nahiri_the_Lithomancer_forges_the_Stoneforged_Blade()
    {
        var game = Start();
        var it = Put(game, "Nahiri, the Lithomancer");
        Count(game, it, "loyalty", 8);
        var mine = Mine(game);
        Use(game, it, "stoneforged blade");
        var blade = Tokens(game).Single();
        Assert.Equal(("Stoneforged Blade", "Colorless Artifact Equipment", true, 1), (blade.Card.Name, Looks(game, blade.Id), Has(game, blade.Id, "Indestructible"), Counters(game, it, "loyalty")));
        Pool(game, "");
        game.Take(Abilities(game, blade.Id).Single(), P0);
        Settle(game);
        Assert.Equal("7/7 DoubleStrike", Is(game, mine));
    }

    [Fact]
    public void Rollick_of_Abandon_makes_all_creatures_stronger_and_frailer_until_end_of_turn()
    {
        var game = Start();
        var (mine, big, foe) = (Mine(game), Mine(game, 2, 4, "Big"), Foe(game, 1, 3));
        Play(game, "Rollick of Abandon", "{3}{R}{R}");
        Assert.Equal(("Graveyard,Battlefield,Battlefield", "4/2", "3/1"), (Zones(game, mine, big, foe), PT(game, big), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal(("2/4", "1/3"), (PT(game, big), PT(game, foe)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Guardian_Beast_shields_your_noncreature_artifacts_while_untapped(bool tapped)
    {
        var game = Start(null, new Do("Stone"));
        var it = Play(game, "Guardian Beast", "{3}{B}");
        Assert.Equal("2/4", PT(game, it));
        var (stone, golem, theirs) = (Stone(game), Put(game, Golem(), P0), Stone(game, P1, "Theirs"));
        if (tapped) Tire(game, it);
        Assert.Equal((!tapped, false, false), (Has(game, stone, "Indestructible"), Has(game, golem, "Indestructible"), Has(game, theirs, "Indestructible")));
        var thief = Put(game, "Aladdin", P1);
        Use(game, thief, by: P1);
        Assert.Equal(tapped ? P1 : P0, game.State.Object(stone).Controller);
        Dies(game, thief);
        Assert.Equal(P0, game.State.Object(stone).Controller);
        Dies(game, theirs);
        Dies(game, golem);
        var aura = Cast(game, Named("Relic Ward") with { Keywords = ["Flash"] }, P1);
        Assert.Equal(tapped ? (Zone.Battlefield, stone) : (Zone.Graveyard, null), (In(game, aura), game.State.Object(aura).AttachedTo));
        if (tapped) Dies(game, aura);
        Cast(game, "Shatter", P1);
        Assert.Equal(tapped ? Zone.Graveyard : Zone.Battlefield, In(game, stone));
    }

    [Fact]
    public void Guardian_Beast_leaves_auras_that_were_there_before_and_does_not_stop_sacrifices()
    {
        var game = Start();
        var stone = Stone(game);
        var ward = Wear(game, "Relic Ward", stone);
        Cast(game, "Guardian Beast");
        Assert.Equal((Zone.Battlefield, stone), (In(game, ward), game.State.Object(ward).AttachedTo));
        game.Sacrifice(P0, stone);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, stone));
    }

    [Theory]
    [InlineData(1, 1, 18)]
    [InlineData(2, 2, 19)]
    public void Spike_Tailed_Ceratops_blocks_two(int blocked, int damage, int life)
    {
        var game = Start();
        var it = Play(game, "Spike-Tailed Ceratops", "{4}{G}");
        Assert.Equal("4/4", PT(game, it));
        var foes = new[] { Foe(game, 1, 1), Foe(game, 1, 1), Foe(game, 1, 1) };
        Turn(game, P1);
        Fight(game, foes, [.. foes.Take(blocked).Select(x => (it, x))]);
        Assert.Equal((damage, life), (Damage(game, it), Life(game)));
    }

    [Fact]
    public void Spike_Tailed_Ceratops_does_not_block_three()
    {
        var game = Start();
        var it = Put(game, "Spike-Tailed Ceratops");
        var foes = new[] { Foe(game, 1, 1), Foe(game, 1, 1), Foe(game, 1, 1) };
        Turn(game, P1);
        Fight(game, foes, [.. foes.Select(x => (it, x))]);
        Assert.Equal((2, 19), (Damage(game, it), Life(game)));
    }

    [Theory]
    [InlineData("{1}{G}", 1)]
    [InlineData("{1}{R}", 0)]
    public void Ring_of_Kalonia_gives_trample_and_grows_a_green_bearer_in_your_upkeep(string cost, int grown)
    {
        var game = Start();
        var ring = Play(game, "Ring of Kalonia", "{2}");
        var mine = Mine(game, cost: cost);
        Pay(game, ring, "{1}");
        Assert.True(Has(game, mine, "Trample"));
        OnlyAsASorcery(game, ring, "{1}");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(0, Counters(game, mine) - grown);
        Begin(game, Step.Upkeep);
        Assert.Equal(2 * grown, Counters(game, mine));
    }

    [Fact]
    public void Horizon_Chimera_flashes_in_and_gains_a_life_for_each_card_you_draw()
    {
        var game = Start();
        Turn(game, P1);
        var it = Play(game, "Horizon Chimera", "{2}{G}{U}");
        Assert.Equal("3/2 Flash,Flying,Trample", Is(game, it));
        Draws(game, 2, P1);
        Assert.Equal(20, Life(game));
        Draws(game, 2);
        Assert.Equal((22, 2), (Life(game), game.Log.OfType<LifeChanged>().Count(x => x.Player == P0)));
    }

    [Theory]
    [InlineData(false, "Blightstep Pathway // Searstep Pathway", "B")]
    [InlineData(true, "Searstep Pathway", "R")]
    public void Blightstep_Pathway_or_Searstep_Pathway_is_played_for_its_own_color(bool back, string name, string color)
    {
        var game = Start();
        var it = Held(game, "Blightstep Pathway // Searstep Pathway");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == it && x.Back == back), P0);
        Settle(game);
        Assert.Equal((1, false, color), (On(game, name), Tapped(game, it), TapsFor(game, it)));
    }

    [Fact]
    public void Task_Mage_Assembly_serves_any_player_as_a_sorcery_and_goes_with_the_last_creature()
    {
        var game = Start(new Do("Foe"), new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Task Mage Assembly", "{2}{R}");
        Pay(game, it, "{2}");
        Assert.Equal((1, false), (Damage(game, foe), Offered(game, it, "{2}", by: P1)));
        Turn(game, P1);
        Assert.False(Offered(game, it, "{2}"));
        Pay(game, it, "{2}", by: P1);
        Assert.Equal((1, 20, 20), (Damage(game, mine), Life(game), Life(game, P1)));
        Dies(game, mine);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Dies(game, foe);
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), game.Log.OfType<Sacrificed>().Count()));
    }

    [Fact]
    public void Rank_and_File_shrinks_the_green_creatures_there_are()
    {
        var game = Start();
        var (mine, foe, red, small) = (Mine(game), Foe(game), Foe(game, cost: "{R}"), Foe(game, 1, 1));
        var it = Play(game, "Rank and File", "{2}{B}{B}");
        var late = Mine(game);
        Assert.Equal(("3/3; 1/1; 1/1; 2/2; 2/2", Zone.Graveyard), (Is(game, it, mine, foe, red, late), In(game, small)));
        Turn(game, P1);
        Assert.Equal("2/2; 2/2", Is(game, mine, foe));
    }

    [Fact]
    public void Titanias_Boon_puts_a_counter_on_each_creature_you_control()
    {
        var game = Start();
        var all = new[] { Mine(game), Mine(game), Foe(game), Stone(game) };
        Play(game, "Titania's Boon", "{3}{G}");
        Assert.Equal("1,1,0,0", Counted(game, "+1/+1", all));
    }

    [Fact]
    public void Phyrexian_Awakening_incubates_four_and_keeps_Phyrexians_vigilant()
    {
        var game = Start();
        Play(game, "Phyrexian Awakening", "{2}{W}");
        var egg = Tokens(game).Single().Id;
        Assert.Equal(("Colorless Artifact Incubator", 4), (Looks(game, egg), Counters(game, egg)));
        Pay(game, egg, "{2}");
        Assert.Equal(("4/4 Colorless Artifact Creature Phyrexian", "4/4 Vigilance"), (Looks(game, egg), Is(game, egg)));
        Assert.Equal("2/2; 2/2; 2/2 Vigilance", Is(game, Foe(game, type: "Phyrexian"), Mine(game), Mine(game, type: "Phyrexian")));
    }

    [Theory]
    [InlineData("{1}{G}", false)]
    [InlineData("{1}{B}", true)]
    [InlineData("{2}", true)]
    public void Marsh_Lurker_gains_fear_for_a_swamp(string cost, bool blocks)
    {
        var game = Start();
        var it = Play(game, "Marsh Lurker", "{3}{B}");
        Put(game, "Forest");
        Assert.False(Offered(game, it));
        Put(game, "Swamp", P1);
        Assert.False(Offered(game, it));
        var swamp = Put(game, "Swamp");
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, "3/2 Fear"), (In(game, swamp), Is(game, it)));
        var foe = Put(game, cost == "{2}" ? Golem() : Body("Foe", cost: cost), P1);
        Declare(game, it);
        Assert.Equal(blocks, Blocks(game, (foe, it)) != "");
        Turn(game, P1);
        Assert.False(Has(game, it, "Fear"));
    }

    [Fact]
    public void Devoted_Druid_untaps_for_a_counter_as_long_as_it_lives()
    {
        var game = Start();
        var it = Play(game, "Devoted Druid", "{1}{G}");
        Assert.Equal(("0/2", "G"), (PT(game, it), TapsFor(game, it)));
        Tire(game, it);
        Pay(game, it, text: "untap", settle: false);
        Assert.Equal((1, true), (Counters(game, it, "-1/-1"), Tapped(game, it)));
        Settle(game);
        Assert.Equal(("-1/1", false), (PT(game, it), Tapped(game, it)));
        Tire(game, it);
        Pay(game, it, text: "untap");
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Demon_of_Wailing_Agonies_flies_and_without_a_commander_has_no_more()
    {
        var game = Start();
        var it = Play(game, "Demon of Wailing Agonies", "{3}{B}{B}");
        var (foe, bird) = (Foe(game), Foe(game, 0, 9, "Bird", keywords: "Flying"));
        Assert.Equal("4/4 Flying", Is(game, it));
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        Assert.Equal((16, "Battlefield,Battlefield"), (Life(game, P1), Zones(game, foe, bird)));
    }

    [Fact]
    public void Ooze_Patrol_mills_two_and_counts_each_artifact_or_creature_card_once()
    {
        var game = Start();
        Grave(game, Golem());
        Grave(game, Thing("Stone", "{1}", "Artifact"));
        Grave(game, Trick());
        Grave(game, Bear, P1);
        Deck(game, "Ox:3 Rune:1:Instant Elk:2");
        var it = Play(game, "Ooze Patrol", "{3}{G}");
        Assert.Equal(("5/5", 3, "Golem,Ox,Rune,Stone,Trick"), (PT(game, it), Counters(game, it), GraveOf(game)));
    }

    [Theory]
    [InlineData(1, "")]
    [InlineData(2, "Foe,Foe")]
    public void Pyreheart_Wolf_gives_your_creatures_menace_as_it_attacks(int blockers, string blocking)
    {
        var game = Start();
        var it = Play(game, "Pyreheart Wolf", "{2}{R}");
        var mine = Mine(game);
        var foes = new[] { Foe(game), Foe(game) };
        Declare(game, it, mine);
        Assert.Equal((true, true, false), (Has(game, it, "Menace"), Has(game, mine, "Menace"), Has(game, foes[0], "Menace")));
        Assert.Equal(blocking, Blocks(game, [.. foes.Take(blockers).Select(x => (x, mine))]));
        Turn(game, P1);
        Assert.False(Has(game, mine, "Menace"));
    }

    [Fact]
    public void Pyreheart_Wolf_returns_once_with_a_counter()
    {
        var game = Start();
        var it = Put(game, "Pyreheart Wolf");
        Dies(game, it);
        var back = game.State.Battlefield.Single(x => x.Card.Name == "Pyreheart Wolf");
        Assert.Equal((P0, 1), (back.Controller, back.CountersOf("+1/+1")));
        Dies(game, back.Id);
        Assert.Equal(0, On(game, "Pyreheart Wolf", P1) + On(game, "Pyreheart Wolf"));
    }

    [Fact]
    public void Circle_of_Protection_Black_prevents_the_next_damage_of_a_black_source()
    {
        var game = Start(new Do("Dark"));
        var it = Play(game, "Circle of Protection: Black", "{1}{W}");
        var (dark, other, green) = (Foe(game, 3, 3, "Dark", cost: "{1}{B}"), Foe(game, 3, 3, "Other", cost: "{1}{B}"), Foe(game));
        Pay(game, it, "{1}");
        Assert.Equal("Dark,Other", Offer(game));
        Hit(game, green, P0, 2);
        Assert.Equal(18, Life(game));
        Hit(game, other, P0, 1);
        Assert.Equal(17, Life(game));
        Hit(game, dark, P0, 3);
        Assert.Equal(17, Life(game));
        Hit(game, dark, P0, 3);
        Assert.Equal(14, Life(game));
        Pay(game, it, "{1}");
        Turn(game, P1);
        Hit(game, dark, P0, 3);
        Assert.Equal(11, Life(game));
    }

    [Theory]
    [InlineData(true, 6)]
    [InlineData(false, 0)]
    public void Mordant_Dragon_breathes_and_burns_a_creature_of_the_player_it_hit(bool yes, int damage)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Mordant Dragon", "{3}{R}{R}{R}");
        Assert.Equal("5/5 Flying", Is(game, it));
        Pay(game, it, "{1}{R}");
        Assert.Equal("6/5", PT(game, it));
        Mine(game);
        var foe = Foe(game, 2, 9);
        Fight(game, [it]);
        Assert.Equal((14, damage, "Foe"), (Life(game, P1), Damage(game, foe), Offer(game)));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tithing_Blade_takes_a_creature_of_their_choice_and_is_crafted_into_Consuming_Sepulcher(bool dead)
    {
        var game = Start(null, new Do("Worse"));
        var (foe, worse) = (Foe(game), Foe(game, 1, 1, "Worse"));
        var it = Play(game, "Tithing Blade // Consuming Sepulcher", "{1}{B}");
        Assert.Equal("Battlefield,Graveyard", Zones(game, foe, worse));
        Grave(game, Trick());
        Stone(game);
        Assert.False(Offered(game, it, "{4}{B}"));
        var meal = dead ? Grave(game, Bear) : Mine(game);
        OnlyAsASorcery(game, it, "{4}{B}");
        Pay(game, it, "{4}{B}");
        Assert.Equal((Zone.Exile, 1, 0), (In(game, meal), On(game, "Consuming Sepulcher"), On(game, "Tithing Blade // Consuming Sepulcher")));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        Begin(game, Step.Upkeep);
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Yggdrasil_exiles_creature_cards_and_raises_one_of_those_it_exiled()
    {
        var game = Start(new Do("Ox"));
        var (dead, rune, theirs) = (Grave(game, Creature("Deer")), Grave(game, Trick()), Grave(game, Bear, P1));
        Put(game, Creature("Stranger"), P0, Zone.Exile);
        var it = Play(game, "Yggdrasil, Rebirth Engine", "{3}");
        Assert.Equal("Exile,Graveyard,Graveyard", Zones(game, dead, rune, theirs));
        var deck = Deck(game, "Ox:5 Rune:1:Instant Elk:2 Yak:2");
        Pay(game, it, "{T}", "top three");
        Assert.Equal("Exile,Exile,Exile,Library", Zones(game, deck));
        game.Emit(new Untapped(it));
        OnlyAsASorcery(game, it, "{4}", "battlefield");
        Pay(game, it, "{4}{T}", "battlefield");
        Assert.Equal(("Deer,Elk,Ox", Zone.Battlefield, true), (Offer(game), In(game, deck[0]), Has(game, deck[0], "Haste")));
        Turn(game, P1);
        Assert.Equal((Zone.Battlefield, false), (In(game, deck[0]), Has(game, deck[0], "Haste")));
    }

    [Theory]
    [InlineData(true, true, 20, false)]
    [InlineData(true, false, 15, true)]
    [InlineData(false, true, 15, true)]
    public void Minion_of_Leshrac_wants_another_creature_each_upkeep(bool other, bool yes, int life, bool tapped)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Minion of Leshrac", "{4}{B}{B}{B}");
        Assert.Equal("5/5", PT(game, it));
        var mine = other ? Mine(game) : Foe(game);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(20, Life(game));
        Begin(game, Step.Upkeep);
        Assert.Equal((life, tapped, other && yes ? Zone.Graveyard : Zone.Battlefield, Zone.Battlefield), (Life(game), Tapped(game, it), In(game, mine), In(game, it)));
    }

    [Fact]
    public void Minion_of_Leshrac_is_not_tapped_where_its_damage_was_prevented()
    {
        var game = Start(new Do("Minion of Leshrac"));
        var it = Put(game, "Minion of Leshrac");
        Cast(game, "Pay No Heed");
        Begin(game, Step.Upkeep);
        Assert.Equal((20, false), (Life(game), Tapped(game, it)));
    }

    [Fact]
    public void Minion_of_Leshrac_destroys_a_creature_or_land_and_black_cannot_touch_it()
    {
        var game = Start(new Do("Foe|Island"));
        var it = Put(game, "Minion of Leshrac");
        var (foe, land, dark) = (Foe(game), Put(game, "Island", P1), Foe(game, 2, 2, "Dark", cost: "{B}"));
        Stone(game, P1);
        Pay(game, it, "{T}");
        Assert.Equal(("Dark,Foe,Island", Zone.Graveyard), (Offer(game), In(game, foe)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}");
        Assert.Equal(Zone.Graveyard, In(game, land));
        game.Emit(new Untapped(it));
        Declare(game, it);
        Assert.Equal("", Blocks(game, (dark, it)));
    }

    [Fact]
    public void Plague_Dogs_die_for_a_card_and_sicken_all_creatures()
    {
        var game = Start();
        var it = Play(game, "Plague Dogs", "{4}{B}");
        var (mine, small) = (Mine(game), Foe(game, 1, 1));
        Pay(game, it, "{2}");
        Assert.Equal(("Graveyard,Battlefield,Graveyard", "1/1", "1-0"), (Zones(game, it, mine, small), PT(game, mine), Flow(game)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("Creature", true)]
    [InlineData("Artifact", false)]
    public void Hall_of_the_Bandit_Lord_hastens_a_creature_cast_with_its_mana(string type, bool haste)
    {
        var game = Start();
        var it = PlayLand(game, "Hall of the Bandit Lord");
        Assert.True(Tapped(game, it));
        Assert.Equal("C", TapsFor(game, it));
        game.Emit(new Untapped(it));
        var (spell, other) = (Held(game, Thing("Comer", "{1}", type, "Artifact")), Held(game, Thing("Other", "{1}", type, "Artifact")));
        As(game, spell, "");
        Assert.Equal((17, true, haste), (Life(game), Tapped(game, it), Has(game, spell, "Haste")));
        As(game, other, "{1}");
        Assert.False(Has(game, other, "Haste"));
        Turn(game, P1);
        Assert.Equal(haste, Has(game, spell, "Haste"));
    }

    [Theory]
    [InlineData("none", Zone.Graveyard)]
    [InlineData("mine", Zone.Battlefield)]
    [InlineData("theirs", Zone.Graveyard)]
    [InlineData("late", Zone.Battlefield)]
    public void Stenchskipper_stays_only_beside_a_goblin(string goblin, Zone then)
    {
        var game = Start();
        var it = Play(game, "Stenchskipper", "{3}{B}");
        Assert.Equal("6/5 Flying", Is(game, it));
        if (goblin == "mine") Mine(game, type: "Goblin");
        if (goblin == "theirs") Foe(game, type: "Goblin");
        Turn(game, P1);
        game.Emit(new StepBegan(Step.End, P1));
        if (goblin == "late") Before(game, () => Mine(game, type: "Goblin"));
        Settle(game);
        Assert.Equal(then, In(game, it));
    }

    [Theory]
    [InlineData("Foe", "Exile,Hand")]
    [InlineData("Junk", "Battlefield,Exile")]
    public void Nicol_Bolas_Dragon_God_draws_and_has_them_exile_a_card_or_a_permanent(string what, string zones)
    {
        var game = Start(null, new Do(what));
        var it = Play(game, "Nicol Bolas, Dragon-God", "{U}{B}{B}{B}{R}");
        var (foe, card, mine) = (Foe(game), Junk(game, P1), Mine(game));
        Use(game, it, "you draw a card");
        Assert.Equal((zones, "1-0", 5, "Foe,Junk"), (Zones(game, foe, card), Flow(game), Counters(game, it, "loyalty"), Offer(game, who: P1)));
        Assert.Equal((Zone.Battlefield, 0), (In(game, mine), Abilities(game, it).Count));
    }

    [Fact]
    public void Nicol_Bolas_Dragon_God_destroys_a_creature_or_planeswalker()
    {
        var game = Start(new Do("Ral Zarek"));
        var it = Put(game, "Nicol Bolas, Dragon-God");
        var ral = Put(game, "Ral Zarek", P1);
        Foe(game);
        Stone(game, P1);
        Use(game, it, "destroy target");
        Assert.Equal((Zone.Graveyard, 1, "Foe,Nicol Bolas, Dragon-God,Ral Zarek"), (In(game, ral), Counters(game, it, "loyalty"), Offer(game)));
    }

    [Theory]
    [InlineData("Ral Zarek", false)]
    [InlineData("Rakdos, Lord of Riots", false)]
    [InlineData("Hall of the Bandit Lord", true)]
    [InlineData("Ooze Patrol", true)]
    public void Nicol_Bolas_Dragon_God_beats_who_has_no_legendary_creature_or_planeswalker(string card, bool lost)
    {
        var game = Start();
        var it = Put(game, "Nicol Bolas, Dragon-God");
        Count(game, it, "loyalty", 5);
        Put(game, card, P1);
        Use(game, it, "loses the game");
        Assert.Equal((lost, false, 1), (game.P1().Lost, game.P0().Lost, Counters(game, it, "loyalty")));
    }

    [Fact]
    public void Nicol_Bolas_Dragon_God_has_the_loyalty_abilities_of_others_as_his_own()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Nicol Bolas, Dragon-God");
        var (ral, nahiri) = (Put(game, "Ral Zarek", P1), Put(game, "Nahiri, the Lithomancer"));
        Assert.Equal((3, 2), (Abilities(game, it).Count(x => x.Text.Contains("draw a card") || x.Text.Contains("Destroy target") || x.Text.Contains("kor soldier")), Abilities(game, nahiri).Count));
        Use(game, it, "3 damage");
        Assert.Equal((17, 2, 4, 3), (Life(game, P1), Counters(game, it, "loyalty"), Counters(game, ral, "loyalty"), Counters(game, nahiri, "loyalty")));
        Assert.Equal(it, game.Log.OfType<DamageDealt>().Single().Source);
        Assert.Empty(Abilities(game, it));
        Assert.Equal(2, Abilities(game, nahiri).Count);
    }

    [Fact]
    public void Rakdos_Lord_of_Riots_waits_for_an_opponents_loss_and_makes_creatures_cheaper_by_it()
    {
        var game = Start();
        var held = Held(game, "Rakdos, Lord of Riots");
        Hit(game, Foe(game), P0, 3);
        Assert.False(CanCast(game, held));
        Hit(game, Mine(game), P1, 3);
        Gain(game, 5, P1);
        var it = Play(game, "Rakdos, Lord of Riots", "{B}{B}{R}{R}");
        Assert.Equal("6/6 Flying,Trample", Is(game, it));
        var (cub, rune) = (Held(game, Body("Cub", cost: "{4}{G}")), Held(game, Trick("{4}{G}")));
        Assert.Equal((true, false, false, false), (Castable(game, cub, "{1}{G}"), Castable(game, cub, "{G}"), Castable(game, cub, "{4}"), Castable(game, rune, "{3}{G}")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((false, true, false), (Castable(game, cub, "{3}{G}"), Castable(game, cub, "{4}{G}"), CanCast(game, held)));
    }

    [Fact]
    public void Psychic_Barrier_counters_a_creature_spell_for_a_life()
    {
        var game = Start();
        var rune = As(game, Trick("{1}", "Instant"), "{1}", by: P1, settle: false);
        var it = Held(game, "Psychic Barrier");
        Assert.False(CanCast(game, it));
        Settle(game);
        var foe = As(game, Bear with { Keywords = ["Flash"] }, "{1}{G}", by: P1, settle: false);
        Play(game, "Psychic Barrier", "{U}{U}");
        Assert.Equal((Zone.Graveyard, 19, 20), (In(game, foe), Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData("nothing", "")]
    [InlineData("artifact", "")]
    [InlineData("theirs", "")]
    [InlineData("creature", "Mogg Conscripts")]
    public void Mogg_Conscripts_attack_only_after_a_creature_spell_of_yours(string spell, string attacking)
    {
        var game = Start();
        var it = Play(game, "Mogg Conscripts", "{R}");
        Assert.Equal("2/2", PT(game, it));
        Turn(game, P0);
        if (spell == "artifact") As(game, Thing("Stone", "{1}", "Artifact"), "{1}");
        if (spell == "theirs") As(game, Bear with { Keywords = ["Flash"] }, "{1}{G}", by: P1);
        if (spell == "creature") As(game, Bear, "{1}{G}");
        Assert.Equal(attacking, Declare(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Thran_Turbine_gives_mana_in_your_upkeep_for_anything_but_spells(bool yes)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Thran Turbine", "{1}");
        var (mill, rune) = (Put(game, "Millstone"), Held(game, Trick("{2}", "Instant")));
        Begin(game, Step.Upkeep);
        game.Emit(new PriorityGiven(P0));
        var open = game.LegalActions(P0);
        Assert.Equal((yes, false), (open.OfType<ActivateAbility>().Any(x => x.Source == mill), open.OfType<CastSpell>().Any(x => x.Card == rune)));
        game.Emit(new PoolEmptied(P0));
        Begin(game, Step.Upkeep, P1);
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is ActivateAbility);
    }

    [Theory]
    [InlineData("Bear", 20)]
    [InlineData("Spirit", 18)]
    public void Rending_Flame_burns_a_Spirits_controller_too(string type, int life)
    {
        var game = Start();
        var foe = Foe(game, 2, 5, type: type);
        Play(game, "Rending Flame", "{2}{R}");
        Assert.Equal((Zone.Graveyard, life, 20), (In(game, foe), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Rending_Flame_burns_a_planeswalker()
    {
        var game = Start(new Do("Ral Zarek"));
        var ral = Put(game, "Ral Zarek", P1);
        Count(game, ral, "loyalty", 2);
        Play(game, "Rending Flame", "{2}{R}");
        Assert.Equal((1, 20, "Ral Zarek"), (Counters(game, ral, "loyalty"), Life(game, P1), Offer(game)));
    }

    [Fact]
    public void Spring_Splasher_weakens_a_creature_of_the_defending_player()
    {
        var game = Start();
        var it = Play(game, "Spring Splasher", "{1}{U}");
        Mine(game);
        var foe = Foe(game, 4, 4);
        Declare(game, it);
        Assert.Equal(("1/4", "Foe"), (PT(game, foe), Offer(game)));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, foe));
    }

    [Theory]
    [InlineData("Foe", 2, 20)]
    [InlineData("Foe|P1", 1, 19)]
    [InlineData("Foe|P1|P0", 1, 19)]
    public void Fire_divides_two_damage_among_one_or_two_targets(string at, int damage, int life)
    {
        var game = Start(new Do(at));
        var foe = Foe(game, 2, 5);
        Play(game, "Fire // Ice", "{1}{R}");
        Assert.Equal((damage, life, 20), (Damage(game, foe), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Ice_taps_a_permanent_and_draws()
    {
        var game = Start(new Do("Stone"));
        var stone = Stone(game, P1);
        Back(game, "Fire // Ice", "{1}{U}");
        Assert.Equal((true, "1-0", "Fire // Ice"), (Tapped(game, stone), Flow(game), GraveOf(game)));
    }

    [Fact]
    public void Barricade_Breaker_is_improvised_and_must_attack()
    {
        var game = Start();
        var (a, b) = (Stone(game), Stone(game));
        Mine(game);
        Stone(game, P1);
        var it = Held(game, "Barricade Breaker");
        Assert.False(For(game, it, "{4}"));
        As(game, it, "{5}");
        Assert.Equal(("7/5", "TT"), (PT(game, it), Turned(game, a, b)));
        Turn(game, P0);
        Assert.Equal("Barricade Breaker", Declare(game));
    }

    [Fact]
    public void Rally_the_Ranks_strengthens_your_creatures_of_the_chosen_type()
    {
        var game = Start(new Do(says: "Elf"));
        var (elf, both, bear, foe) = (Mine(game, type: "Elf"), Mine(game, type: "Elf Bear"), Mine(game), Foe(game, type: "Elf"));
        Play(game, "Rally the Ranks", "{1}{W}");
        Assert.Equal("3/3; 3/3; 2/2; 2/2", Is(game, elf, both, bear, foe));
    }

    [Theory]
    [InlineData("3", "3,0,0")]
    [InlineData("1", "1,2,0")]
    public void Vastwood_Hydra_enters_with_X_counters_and_hands_them_on(string first, string then)
    {
        var game = Start(new Do("One|Two"));
        Say(game, "Choose X", "3");
        var it = As(game, "Vastwood Hydra", "{3}{G}{G}");
        Assert.Equal(("3/3", 3), (PT(game, it), Counters(game, it)));
        var all = new[] { Mine(game, name: "One"), Mine(game, name: "Two"), Foe(game) };
        Say(game, "Distribute", first == "3" ? "One" : "One|Two");
        Say(game, "Divide", first);
        Count(game, it, "-1/-1", 3);
        Assert.Equal((Zone.Graveyard, then), (In(game, it), Counted(game, "+1/+1", all)));
    }

    [Fact]
    public void Vastwood_Hydra_need_not_hand_its_counters_on()
    {
        var game = Start(new Do(yes: false));
        var (it, mine) = (Put(game, "Vastwood Hydra"), Mine(game));
        Settle(game);
        Assert.Equal((Zone.Graveyard, 0), (In(game, it), Counters(game, mine)));
    }

    [Theory]
    [InlineData("Boros Guildgate", "RW", false)]
    [InlineData("Goldmire Bridge", "BW", true)]
    public void Lands_that_enter_tapped_for_either_of_two_colors(string card, string colors, bool indestructible)
    {
        var game = Start();
        var it = PlayLand(game, card);
        Assert.Equal((true, colors, indestructible), (Tapped(game, it), TapsFor(game, it), Has(game, it, "Indestructible")));
        game.Emit(new Untapped(it));
        foreach (var mana in new[] { $"{{{colors[0]}}}", $"{{{colors[1]}}}" })
        {
            As(game, Trick(mana), "");
            Assert.True(Tapped(game, it));
            game.Emit(new Untapped(it));
        }
        game.Destroy(it);
        Settle(game);
        Assert.Equal(indestructible ? Zone.Battlefield : Zone.Graveyard, In(game, it));
        Assert.Equal(indestructible ? "Colorless Artifact Land" : "Colorless Land Gate", Looks(game, it));
    }

    [Fact]
    public void Canopy_Stalker_must_be_blocked_if_able()
    {
        var game = Start();
        var it = Play(game, "Canopy Stalker", "{3}{G}");
        Assert.Equal("4/2", PT(game, it));
        var (foe, mine) = (Foe(game), Mine(game));
        Declare(game, it, mine);
        Assert.Equal("Foe", Blocks(game));
        Assert.Equal(it, game.State.Object(foe).Blocking);
    }

    [Fact]
    public void Canopy_Stalker_gains_a_life_for_each_creature_that_died_this_turn()
    {
        var game = Start();
        Dies(game, Mine(game));
        Turn(game, P0);
        var it = Put(game, "Canopy Stalker");
        Dies(game, Foe(game));
        Dies(game, Stone(game));
        game.MoveToZone(it, Zone.Graveyard);
        Before(game, () => game.MoveToZone(Mine(game), Zone.Graveyard));
        Assert.Equal(23, Life(game));
    }

    [Fact]
    public void Dragons_Rage_Channeler_surveils_for_noncreature_spells_and_rages_in_delirium()
    {
        var game = Start();
        var it = Play(game, "Dragon's Rage Channeler", "{R}");
        As(game, Bear, "{1}{G}");
        As(game, Trick(), "{1}", by: P0);
        Assert.Equal("1", Scried(game, surveil: true));
        foreach (var card in game.P0().Graveyard.ToList()) game.MoveToZone(card, Zone.Exile);
        Grave(game, Golem());
        Grave(game, Trick("{1}", "Instant"));
        Assert.Equal(("1/1", ""), (Is(game, it), Declare(game)));
        Grave(game, Trick("{1}", "Instant"));
        Grave(game, Named("Forest"));
        Assert.Equal("3/3 Flying", Is(game, it));
        Turn(game, P0);
        Assert.Equal("Dragon's Rage Channeler", Declare(game));
    }

    [Theory]
    [InlineData("Rakdos, Lord of Riots")]
    [InlineData("Rock Jockey")]
    [InlineData("Haakon, Stromgald Scourge")]
    public void Rakdos_and_others_that_limit_their_own_casting_limit_no_other_spell(string card)
    {
        var game = Start();
        PlayLand(game, "Forest");
        Put(game, card);
        Assert.Equal((true, true), (Castable(game, Held(game, Bear), "{1}{G}"), Castable(game, Held(game, Trick()), "{1}")));
        Assert.False(CanCast(game, Held(game, card)));
    }

    [Theory]
    [InlineData("Kitchen Finks", "-1/-1")]
    [InlineData("Pyreheart Wolf", "+1/+1")]
    public void A_borrowed_creature_with_persist_or_undying_goes_back_to_its_owner(string card, string counter)
    {
        var game = Start();
        var it = Put(game, card, P1);
        game.Emit(new ControlChanged(it, P0));
        Dies(game, it);
        Assert.Equal((1, 0), (On(game, card, P1), On(game, card)));
        Assert.Equal(1, Counters(game, game.State.Battlefield.Single(x => x.Card.Name == card).Id, counter));
    }

    [Fact]
    public void Pyreheart_Wolf_with_a_counter_stays_dead_of_as_many_of_the_other_kind()
    {
        var game = Start();
        var (it, big) = (Put(game, "Pyreheart Wolf"), Mine(game, 4, 4));
        foreach (var id in new[] { it, big }) game.Emit(new CountersChanged(id, "+1/+1", 1));
        foreach (var id in new[] { it, big }) game.Emit(new CountersChanged(id, "-1/-1", 2));
        Settle(game);
        Assert.Equal((Zone.Graveyard, 0, 1), (In(game, it), Counters(game, big), Counters(game, big, "-1/-1")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Everything_Comes_to_Dust_spares_creatures_that_share_a_type_with_one_that_convoked_it(bool convoked)
    {
        var game = Start();
        var helper = Mine(game, name: "Helper", type: "Elf Bear");
        var (kin, elf, other) = (Foe(game, name: "Kin"), Mine(game, name: "Elf", type: "Elf"), Foe(game, name: "Other", type: "Goblin"));
        var (golem, stone, charm, land) = (Put(game, Golem() with { Subtypes = ["Golem", "Bear"] }, P0), Stone(game), Charm(game, P1), Put(game, "Forest", P1));
        Tire(game, elf, golem);
        if (!convoked) Tire(game, helper);
        var it = Held(game, "Everything Comes to Dust");
        Assert.Equal(convoked, For(game, it, "{6}{W}{W}{W}"));
        As(game, it, convoked ? "{6}{W}{W}{W}" : "{7}{W}{W}{W}");
        Assert.Equal((convoked ? "Battlefield,Battlefield,Battlefield" : "Exile,Exile,Exile") + ",Exile,Exile,Exile,Exile,Battlefield", Zones(game, helper, kin, elf, other, golem, stone, charm, land));
    }

    [Theory]
    [InlineData(1, "Graveyard,Battlefield,Battlefield", 1)]
    [InlineData(2, "Graveyard,Graveyard,Battlefield", 2)]
    [InlineData(0, "Battlefield,Battlefield,Battlefield", 0)]
    public void Eliminate_the_Competition_destroys_as_many_as_you_sacrifice(int x, string foes, int given)
    {
        var game = Start(new Do("One|Two|Three|Ann|Bob", number: x));
        var all = new[] { Foe(game, name: "One"), Foe(game, name: "Two"), Foe(game, name: "Three") };
        var (ann, bob) = (Mine(game, name: "Ann"), Mine(game, name: "Bob"));
        Play(game, "Eliminate the Competition", "{4}{B}", settle: false);
        Assert.Equal((given, 3), (game.Log.OfType<Sacrificed>().Count(x => x.Player == P0), On(game, "One", P1) + On(game, "Two", P1) + On(game, "Three", P1)));
        Settle(game);
        Assert.Equal((foes, 2 - given), (Zones(game, all), On(game, "Ann") + On(game, "Bob")));
    }

    [Fact]
    public void Cloud_Elemental_flies_and_blocks_only_fliers()
    {
        var game = Start();
        var it = Play(game, "Cloud Elemental", "{2}{U}");
        Assert.Equal("2/3 Flying", Is(game, it));
        var (foe, bird) = (Foe(game), Foe(game, name: "Bird", keywords: "Flying"));
        Turn(game, P1);
        Declare(game, foe, bird);
        Assert.Equal("", Blocks(game, (it, foe)));
        Assert.Equal("Cloud Elemental", Blocks(game, (it, bird)));
    }

    [Theory]
    [InlineData("Breeding Pool", true, 1)]
    [InlineData("Forest", true, 1)]
    [InlineData("Breeding Pool", false, 0)]
    public void Silverglade_Elemental_may_fetch_any_Forest_card(string land, bool yes, int on)
    {
        var game = Start(new Do(land, yes: yes));
        Top(game, "Breeding Pool");
        Top(game, "Island");
        var it = Play(game, "Silverglade Elemental", "{4}{G}");
        Assert.Equal(("4/4", on, 0, 42 - on), (PT(game, it), On(game, land), game.State.Battlefield.Count(x => x.Tapped), Library(game)));
        if (yes) Assert.DoesNotContain("Island", Offer(game));
    }

    [Fact]
    public void Splinters_Technique_finds_any_card()
    {
        var game = Start(new Do("Rune"));
        var deck = Deck(game, "Ox:3 Rune:1:Instant");
        Play(game, "Splinter's Technique", "{3}{B}");
        Assert.Equal(("Rune", Zone.Library, 1), (HandOf(game), In(game, deck[0]), game.Log.OfType<LibrarySearched>().Count()));
    }

    [Fact]
    public void Splinters_Technique_is_sneaked_in_for_an_unblocked_attacker()
    {
        var game = Start(new Do("Rune"));
        Deck(game, "Ox:3 Rune:1:Instant");
        var (mine, blocked, idle, foe) = (Mine(game), Mine(game, 2, 5, "Blocked"), Mine(game, name: "Idle"), Foe(game));
        var it = Held(game, "Splinter's Technique");
        Assert.False(For(game, it, "{1}{B}"));
        Declare(game, mine, blocked);
        Assert.False(For(game, it, "{1}{B}"));
        Blocks(game, (foe, blocked));
        foreach (var less in TooLittle("{1}{B}")) Assert.False(For(game, it, less));
        As(game, it, "{1}{B}", "with sneak");
        Assert.Equal(("Hand,Battlefield,Battlefield,Graveyard", "Mine,Rune"), (Zones(game, mine, blocked, idle, it), HandOf(game)));
    }

    [Fact]
    public void Splinters_Technique_cannot_be_sneaked_in_where_all_attackers_are_blocked()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Held(game, "Splinter's Technique");
        Declare(game, mine);
        Blocks(game, (foe, mine));
        Assert.False(For(game, it, "{1}{B}"));
    }

    [Fact]
    public void Plague_Spitter_hurts_all_in_your_upkeep_and_as_it_dies()
    {
        var game = Start();
        var it = Play(game, "Plague Spitter", "{2}{B}");
        var (mine, foe) = (Mine(game, 2, 5), Foe(game, 2, 5));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(20, Life(game));
        Begin(game, Step.Upkeep);
        Assert.Equal((1, 1, 1, 19, 19), (Damage(game, it), Damage(game, mine), Damage(game, foe), Life(game), Life(game, P1)));
        Begin(game, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, 3, 3, 17, 17), (In(game, it), Damage(game, mine), Damage(game, foe), Life(game), Life(game, P1)));
    }

    [Fact]
    public void Child_of_the_Pack_makes_wolves_and_Savage_Packmate_leads_them_by_night()
    {
        var game = Start();
        var it = Play(game, "Child of the Pack // Savage Packmate", "{2}{R}{G}");
        Assert.Equal("2/5", PT(game, it));
        Pay(game, it, "{2}{R}{G}");
        var foe = Foe(game);
        Assert.Equal("2/2 Green Creature Wolf", Made(game));
        Dawn(game, P1);
        Assert.Equal("2/5", PT(game, it));
        Dawn(game, P0);
        Assert.Equal(("5/5 Trample", "3/2 Green Creature Wolf", "2/2", 0), (Is(game, it), Made(game), PT(game, foe), Abilities(game, it).Count));
        Spell(game, "{1}");
        Dawn(game, P1);
        Assert.Equal("5/5", PT(game, it));
        Turn(game, P0);
        Spell(game, "{1}");
        Spell(game, "{1}");
        Dawn(game, P1);
        Assert.Equal(("2/5", "2/2 Green Creature Wolf"), (PT(game, it), Made(game)));
    }

    [Fact]
    public void Era_of_Enlightenment_scries_gains_life_and_becomes_Hand_of_Enlightenment()
    {
        var game = Start();
        var it = Play(game, "Era of Enlightenment // Hand of Enlightenment", "{1}{W}");
        Assert.Equal(("2", 20), (Scried(game), Life(game)));
        Turn(game, P1, Step.Draw, Step.Main1);
        Assert.Equal(20, Life(game));
        Turn(game, P0, Step.Draw, Step.Main1);
        Assert.Equal(("2", 22, 2), (Scried(game), Life(game), Counters(game, it, "lore")));
        Turn(game, P0, Step.Draw, Step.Main1);
        var hand = game.State.Battlefield.Single();
        Assert.Equal(("Hand of Enlightenment", "2/2 White Creature Enchantment Human Monk", "2/2 FirstStrike", 22), (hand.Card.Name, Looks(game, hand.Id), Is(game, hand.Id), Life(game)));
    }

    [Fact]
    public void Demon_of_Catastrophes_costs_one_creature()
    {
        var game = Start(new Do("Mine"));
        var held = Held(game, "Demon of Catastrophes");
        Foe(game);
        Assert.False(CanCast(game, held));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var it = Play(game, "Demon of Catastrophes", "{2}{B}{B}", settle: false);
        Assert.Equal("Graveyard,Battlefield,Stack", Zones(game, mine, other, it));
        Settle(game);
        Assert.Equal("6/6 Flying,Trample", Is(game, it));
    }

    [Fact]
    public void Shade_of_Trokair_grows_for_white_mana()
    {
        var game = Start();
        var it = Play(game, "Shade of Trokair", "{3}{W}");
        Pay(game, it, "{W}");
        Pay(game, it, "{W}");
        Assert.Equal("3/4", PT(game, it));
        Turn(game, P1);
        Assert.Equal("1/2", PT(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shade_of_Trokair_is_suspended_for_three_of_your_upkeeps(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Way(game, "Shade of Trokair", "{W}", "suspend");
        Assert.Equal((Zone.Exile, 3), (In(game, it), Counters(game, it, "time")));
        Begin(game, Step.Upkeep, P1);
        Begin(game, Step.Upkeep);
        Begin(game, Step.Upkeep);
        Assert.Equal((Zone.Exile, 1), (In(game, it), Counters(game, it, "time")));
        Begin(game, Step.Upkeep);
        Assert.Equal(yes ? Zone.Battlefield : Zone.Exile, In(game, it));
        if (yes) Assert.Equal("1/2 Haste", Is(game, it));
    }

    [Theory]
    [InlineData("{G}{W}", false)]
    [InlineData("{W}{W}", true)]
    public void Sundering_Growth_destroys_and_populates_if_its_target_is_still_there(string mana, bool gone)
    {
        var game = Start(new Do("Charm"));
        Cast(game, "Raise the Alarm");
        Cast(game, "Raise the Alarm", P1);
        var (charm, stone) = (Charm(game, P1), Stone(game, P1));
        Foe(game);
        var it = Held(game, "Sundering Growth");
        Assert.Equal((false, false), (For(game, it, "{G}{1}"), For(game, it, "{W}")));
        As(game, it, mana, settle: false);
        Assert.Equal("Charm,Stone", Offer(game));
        if (gone) Dies(game, charm);
        Settle(game);
        Assert.Equal((Zone.Graveyard, gone ? 2 : 3, 2), (In(game, charm), Tokens(game).Count, Tokens(game, P1).Count));
        Assert.All(Tokens(game), x => Assert.Equal("1/1 White Creature Soldier", Looks(game, x.Id)));
    }

    [Fact]
    public void Ethereal_Guidance_and_Make_a_Stand_strengthen_the_creatures_you_have()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Ethereal Guidance", "{2}{W}");
        var late = Mine(game);
        Assert.Equal("4/3; 2/2; 2/2", Is(game, mine, foe, late));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
        Play(game, "Make a Stand", "{2}{W}");
        var later = Mine(game);
        Assert.Equal("3/2 Indestructible; 2/2; 3/2 Indestructible; 2/2", Is(game, mine, foe, late, later));
        game.Destroy(mine);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Theory]
    [InlineData("nobody", 16, 16)]
    [InlineData("before", 20, 16)]
    [InlineData("meanwhile", 20, 16)]
    public void Titan_Hunter_hurts_each_player_whose_turn_passed_without_a_death(string dies, int theirs, int yours)
    {
        var game = Start();
        var it = Play(game, "Titan Hunter", "{4}{B}");
        Assert.Equal("4/5", PT(game, it));
        var mine = Mine(game);
        Turn(game, P1);
        if (dies == "before") Dies(game, mine);
        game.Emit(new StepBegan(Step.End, P1));
        if (dies == "meanwhile") Before(game, () => game.MoveToZone(mine, Zone.Graveyard));
        Settle(game);
        Assert.Equal((20, theirs), (Life(game), Life(game, P1)));
        Turn(game, P0);
        Begin(game, Step.End);
        Assert.Equal((yours, theirs), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Titan_Hunter_gains_four_life_for_a_creature_even_itself()
    {
        var game = Start();
        var it = Put(game, "Titan Hunter");
        Foe(game);
        Pay(game, it, "{1}{B}");
        Assert.Equal((24, Zone.Graveyard, 1), (Life(game), In(game, it), On(game, "Foe", P1)));
    }

    [Fact]
    public void Deathcap_Cultivator_taps_for_two_colors_and_is_deadly_in_delirium()
    {
        var game = Start();
        var it = Play(game, "Deathcap Cultivator", "{1}{G}");
        Assert.Equal(("2/1", "BG"), (Is(game, it), TapsFor(game, it)));
        Grave(game, Golem());
        Grave(game, Trick());
        Grave(game, "Island", P1);
        Assert.Equal("2/1", Is(game, it));
        Grave(game, "Forest");
        Assert.Equal("2/1 Deathtouch", Is(game, it));
    }

    [Theory]
    [InlineData(5, 2, true, 17)]
    [InlineData(1, 5, true, 16)]
    [InlineData(3, 3, true, 20)]
    [InlineData(5, 2, false, 20)]
    public void Jaws_of_Defeat_bite_for_the_difference_of_power_and_toughness(int power, int toughness, bool mine, int life)
    {
        var game = Start();
        Play(game, "Jaws of Defeat", "{3}{B}");
        Come(game, Body("Comer", power, toughness), mine ? P0 : P1);
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Down_has_a_player_discard_two_and_Dirty_returns_a_card()
    {
        var game = Start(new Do("P1|Ox"), new Do("B|C"));
        foreach (var name in new[] { "A", "B", "C" }) Junk(game, P1, name);
        var (ox, rune) = (Grave(game, Creature("Ox")), Grave(game, Trick()));
        Play(game, "Down // Dirty", "{3}{B}");
        Assert.Equal(("A", "B,C"), (HandOf(game, P1), GraveOf(game, P1)));
        Back(game, "Down // Dirty", "{2}{G}");
        Assert.Equal("Hand,Graveyard", Zones(game, ox, rune));
    }

    [Fact]
    public void Down_and_Dirty_are_cast_fused_from_the_hand()
    {
        var game = Start(new Do("P1|Ox"));
        foreach (var name in new[] { "A", "B", "C" }) Junk(game, P1, name);
        var ox = Grave(game, Creature("Ox"));
        var it = Held(game, "Down // Dirty");
        bool Fused(string mana)
        {
            Pool(game, mana);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == it && x.Alternative == Game.FusedCast);
        }
        Assert.Equal((false, false, true), (Fused("{4}{B}{G}"), Fused("{6}{B}"), Fused("{5}{B}{G}")));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == it && x.Alternative == Game.FusedCast), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        Assert.Equal((1, Zone.Hand, Zone.Graveyard), (Hand(game, P1), In(game, ox), In(game, it)));
    }

    [Theory]
    [InlineData("Foe", "Elk")]
    [InlineData("Elk", "Foe")]
    [InlineData("", "Foe")]
    public void Spin_into_Myth_puts_a_creature_on_its_library_and_fateseals_two(string under, string top)
    {
        var game = Start();
        Deck(game, "Elk:2 Yak:2", P1);
        var foe = Foe(game);
        var it = Held(game, "Spin into Myth");
        Say(game, "bottom", under);
        As(game, it, "{4}{U}");
        Assert.Equal((Zone.Library, top), (In(game, foe), game.State.Object(game.P1().Library[0]).Card.Name));
        if (under != "") Assert.Equal(under, Bottoms(game, 1, P1));
        Assert.Equal(40, Library(game));
    }

    [Fact]
    public void Telepathy_shows_you_your_opponents_hands()
    {
        var game = Start();
        var (theirs, mine) = (Junk(game, P1), Junk(game));
        Assert.False(game.State.Object(theirs).IsKnownTo(P0));
        Play(game, "Telepathy", "{U}");
        var late = Top(game, Bear, P1);
        Draws(game, 1, P1);
        Assert.Equal((true, true, false), (game.State.Object(theirs).IsKnownTo(P0), game.State.Object(late).IsKnownTo(P0), game.State.Object(mine).IsKnownTo(P1)));
    }

    [Fact]
    public void Cactuar_runs_home_at_the_end_of_your_turns_but_the_first()
    {
        var game = Start();
        var it = Play(game, "Cactuar", "{G}");
        Assert.Equal("3/3 Trample", Is(game, it));
        Begin(game, Step.End);
        Turn(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P0);
        Begin(game, Step.End);
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void Relic_of_Progenitus_has_a_player_exile_a_card_and_then_exiles_every_graveyard()
    {
        var game = Start(new Do("P1|Elk"), new Do("Ox"));
        var it = Play(game, "Relic of Progenitus", "{1}");
        var (elk, ox, mine) = (Grave(game, Creature("Elk"), P1), Grave(game, Creature("Ox"), P1), Grave(game, Bear));
        Pay(game, it, "{T}");
        Assert.Equal("Graveyard,Exile,Graveyard", Zones(game, elk, ox, mine));
        Pay(game, it, "{1}");
        Assert.Equal(("Exile,Exile,Exile,Exile", "1-0"), (Zones(game, elk, ox, mine, it), Flow(game)));
    }

    [Theory]
    [InlineData(0, "{2}{G}{W}", "{1}{G}{W}")]
    [InlineData(1, "{1}{G}{W}", "{G}{W}")]
    [InlineData(3, "{G}{W}", "{2}{W}")]
    public void Banquet_Guests_come_cheaper_for_Foods_and_eat_them(int foods, string mana, string less)
    {
        var game = Start(new Do(number: 2));
        var food = Thing("Cake", "{1}", "Artifact") with { Subtypes = ["Food"] };
        for (var i = 0; i < foods; i++) Put(game, food, P0);
        Put(game, food, P1);
        var it = Held(game, "Banquet Guests");
        Pool(game, less);
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == it && x.MaxX >= 2);
        As(game, it, mana);
        Assert.Equal("4/4 Trample", Is(game, it));
        Assert.Equal(foods > 0, Offered(game, it, "{2}"));
        if (foods == 0) return;
        Pay(game, it, "{2}");
        Assert.Equal((foods - 1, "4/4 Indestructible,Trample"), (On(game, "Cake"), Is(game, it)));
        Turn(game, P1);
        Assert.Equal("4/4 Trample", Is(game, it));
    }

    [Fact]
    public void Fugitive_Druid_draws_when_an_aura_spell_of_anyone_is_aimed_at_it()
    {
        var game = Start(new Do("Fugitive Druid"), new Do("Fugitive Druid"));
        var it = Play(game, "Fugitive Druid", "{3}{G}");
        Assert.Equal("3/2", PT(game, it));
        Cast(game, "Giant Growth");
        Use(game, Put(game, "Leonin Scimitar"));
        Assert.Equal("0-0", Flow(game));
        Cast(game, "Rancor");
        Assert.Equal("1-0", Flow(game));
        Cast(game, Named("Pacifism") with { Keywords = ["Flash"] }, P1);
        Assert.Equal(("2-0", "0-0"), (Flow(game), Flow(game, P1)));
    }

    [Fact]
    public void Wulfgar_of_Icewind_Dale_has_attacks_trigger_twice()
    {
        var game = Start();
        var it = Play(game, "Wulfgar of Icewind Dale", "{3}{R}{G}");
        var leader = Put(game, "Werewolf Pack Leader");
        Put(game, "Raid Bombardment");
        Put(game, "Hissing Miasma", P1);
        Put(game, "Horizon Chimera");
        var small = Mine(game, 1, 1);
        Declare(game, it, leader, small);
        // Two cards drawn, each a life; the Miasma three times, once for each attacker.
        Assert.Equal(("6/6", "2-0", 18, 19), (PT(game, it), Flow(game), Life(game, P1), Life(game)));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, it));
    }

    [Theory]
    [InlineData(true, "Hand,Exile,Exile")]
    [InlineData(false, "Exile,Exile,Exile")]
    public void Ethereal_Forager_delves_and_takes_an_instant_or_sorcery_back_as_it_attacks(bool yes, string zones)
    {
        var game = Start(new Do("Rune", yes: yes));
        var (rune, ox) = (Grave(game, Trick("{1}", "Instant", "Rune")), Grave(game, Creature("Ox")));
        var stranger = Put(game, Trick("{1}", "Instant", "Rune"), P0, Zone.Exile);
        var it = Held(game, "Ethereal Forager");
        Assert.Equal((false, false), (For(game, it, "{1}{U}{U}"), For(game, it, "{3}{U}")));
        As(game, it, "{2}{U}{U}");
        Assert.Equal(("3/3 Flying", "Exile,Exile"), (Is(game, it), Zones(game, rune, ox)));
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal(zones, Zones(game, rune, ox, stranger));
    }

    [Theory]
    [InlineData(5, false, 22, "2-0")]
    [InlineData(5, true, 22, "2-0")]
    [InlineData(1, false, 20, "0-0")]
    public void Hydroid_Krasis_gives_half_X_rounded_down_as_it_is_cast(int x, bool countered, int life, string drawn)
    {
        var game = Start(new Do(number: x));
        var it = As(game, "Hydroid Krasis", $"{{{x}}}{{G}}{{U}}", settle: false);
        game.CheckStateAndTriggers();
        if (countered)
        {
            Cast(game, "Psychic Barrier", P1, settle: false);
            ResolveTop(game);
            Assert.Equal((Zone.Graveyard, 19), (In(game, it), Life(game)));
            life--;
        }
        Settle(game);
        Assert.Equal((life, drawn), (Life(game), Flow(game)));
        if (!countered) Assert.Equal($"{x}/{x} Flying,Trample", Is(game, it));
    }

    [Theory]
    [InlineData("", Zone.Graveyard)]
    [InlineData("Indestructible", Zone.Battlefield)]
    public void Sip_of_Hemlock_costs_the_controller_two_life_even_if_the_creature_survives(string keyword, Zone then)
    {
        var game = Start();
        var foe = Foe(game, keywords: keyword);
        Play(game, "Sip of Hemlock", "{4}{B}{B}");
        Assert.Equal((then, 18, 20), (In(game, foe), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Corpse_Cobble_joins_the_sacrificed_and_flashes_back_for_others()
    {
        var game = Start(new Do("Big|Small"));
        var (big, small, keep, foe) = (Mine(game, 4, 1, "Big"), Mine(game, 1, 1, "Small"), Mine(game, 3, 3, "Keep"), Foe(game));
        var it = Play(game, "Corpse Cobble", "{U}{B}");
        Assert.Equal(("Graveyard,Graveyard,Battlefield,Battlefield", "5/5 Blue Black Creature Zombie", "5/5 Menace"), (Zones(game, big, small, keep, foe), Made(game), Is(game, Tokens(game).Single().Id)));
        Say(game, "", "Keep");
        foreach (var less in TooLittle("{3}{U}{B}")) Assert.False(For(game, it, less));
        As(game, it, "{3}{U}{B}", "with flashback");
        Assert.Equal((Zone.Exile, Zone.Graveyard, "3/3 Blue Black Creature Zombie, 5/5 Blue Black Creature Zombie"), (In(game, it), In(game, keep), Made(game)));
    }

    [Fact]
    public void Corpse_Cobble_may_take_nothing_and_make_nothing_that_lives()
    {
        var game = Start(new Do(few: true));
        var mine = Mine(game);
        Say(game, "", "");
        Play(game, "Corpse Cobble", "{U}{B}");
        Assert.Equal((Zone.Battlefield, 0), (In(game, mine), Tokens(game).Count));
    }

    [Theory]
    [InlineData(5, 2, 3)]
    [InlineData(2, 0, 2)]
    public void Sacred_Boon_prevents_three_and_gives_a_toughness_counter_for_each_prevented(int dealt, int damage, int counters)
    {
        var game = Start();
        var (mine, foe) = (Mine(game, 2, 6), Foe(game));
        Put(game, "Aladdin", P1);
        var it = Held(game, "Sacred Boon");
        Say(game, "", "Mine");
        As(game, it, "{1}{W}");
        Hit(game, foe, mine, dealt);
        Assert.Equal((damage, 0), (Damage(game, mine), Counters(game, mine, "+0/+1")));
        Begin(game, Step.End);
        Assert.Equal((counters, $"2/{6 + counters}"), (Counters(game, mine, "+0/+1"), PT(game, mine)));
        Begin(game, Step.End, P1);
        Assert.Equal(counters, Counters(game, mine, "+0/+1"));
    }

    [Theory]
    [InlineData(true, 7)]
    [InlineData(false, 0)]
    public void Channel_Harm_turns_damage_from_their_sources_on_a_creature(bool yes, int damage)
    {
        var game = Start(new Do("Foe", yes: yes));
        var (foe, mine, rock) = (Foe(game, 3, 9), Mine(game, 2, 9), Put(game, "Ral Zarek"));
        Play(game, "Channel Harm", "{5}{W}");
        Hit(game, foe, P0, 3);
        Hit(game, foe, mine, 3);
        Hit(game, foe, rock, 1);
        Assert.Equal((20, 0, 4, damage), (Life(game), Damage(game, mine), Counters(game, rock, "loyalty"), Damage(game, foe)));
        Hit(game, mine, P0, 2);
        Hit(game, foe, P1, 1);
        Assert.Equal((18, 19), (Life(game), Life(game, P1)));
        Turn(game, P1);
        Hit(game, foe, P0, 3);
        Assert.Equal(15, Life(game));
    }

    [Theory]
    [InlineData(true, 22)]
    [InlineData(false, 20)]
    public void Lullmages_Familiar_gains_two_life_for_a_kicked_spell(bool kicked, int life)
    {
        var game = Start(new Do("P1", kicked ? null : "kick"));
        var it = Play(game, "Lullmage's Familiar", "{1}{G}{U}");
        Assert.Equal(("2/4", "GU"), (PT(game, it), TapsFor(game, it)));
        Cast(game, "Burst Lightning");
        Assert.Equal((life, kicked ? 16 : 18), (Life(game), Life(game, P1)));
        Cast(game, "Burst Lightning", P1);
        Assert.Equal(life, Life(game));
    }

    [Theory]
    [InlineData(false, "{2}{G}{G}{G}")]
    [InlineData(true, "{2}{G}{G}")]
    public void Chord_of_Calling_calls_a_creature_of_mana_value_X_or_less(bool convoke, string mana)
    {
        var game = Start(new Do("Yak|Ox", number: 2));
        var deck = Deck(game, "Yak:3 Ox:2 Rune:1:Instant");
        var mine = convoke ? Mine(game) : default;
        As(game, "Chord of Calling", mana);
        Assert.Equal(("Library,Battlefield,Library", "Ox"), (Zones(game, deck), Offer(game)));
        if (convoke) Assert.True(Tapped(game, mine));
    }

    [Fact]
    public void Jhovall_Rider_tramples()
    {
        var game = Start();
        var it = Play(game, "Jhovall Rider", "{4}{W}");
        Fight(game, [it], (Foe(game, 1, 1), it));
        Assert.Equal(("3/3 Trample", 18), (Is(game, it), Life(game, P1)));
    }

    [Fact]
    public void Colossadactyl_tramples_and_reaches_fliers()
    {
        var game = Start();
        var it = Play(game, "Colossadactyl", "{2}{G}{G}");
        var bird = Foe(game, 1, 1, keywords: "Flying");
        Fight(game, [it], (bird, it));
        Assert.Equal(("4/5 Reach,Trample", 17), (Is(game, it), Life(game, P1)));
        var second = Foe(game, 1, 1, "Bird", keywords: "Flying");
        game.Emit(new Untapped(it));
        Turn(game, P1);
        Declare(game, second);
        Assert.Equal("Colossadactyl", Blocks(game, (it, second)));
    }

    [Fact]
    public void Tajuru_Blightblade_kills_whatever_it_hurts()
    {
        var game = Start();
        var it = Play(game, "Tajuru Blightblade", "{G}");
        var foe = Foe(game, 1, 9);
        Assert.Equal("1/1 Deathtouch", Is(game, it));
        Fight(game, [it], (foe, it));
        Assert.Equal("Graveyard,Graveyard", Zones(game, it, foe));
    }

    [Theory]
    [InlineData(true, 18, 2, Zone.Graveyard)]
    [InlineData(false, 20, 0, Zone.Battlefield)]
    public void Captain_Howler_is_warded_by_mana_and_life(bool pays, int life, int spent, Zone then)
    {
        var game = Start(null, new Do("Captain Howler, Sea Scourge", yes: pays));
        var it = Play(game, "Captain Howler, Sea Scourge", "{2}{U}{R}");
        Assert.Equal("5/4", PT(game, it));
        Cast(game, "Murder", P1, settle: false);
        var left = game.P1().Pool.Total;
        Settle(game);
        Assert.Equal((then, life, spent), (In(game, it), Life(game, P1), left - game.P1().Pool.Total));
    }

    [Fact]
    public void Captain_Howler_strengthens_a_creature_for_each_discard_and_draws_as_it_hits()
    {
        var game = Start(new Do("Mine"));
        Put(game, "Captain Howler, Sea Scourge");
        var mine = Mine(game);
        Foe(game);
        Cast(game, "Faithless Looting");
        Assert.Equal(("6/2", "2-2", 1), (PT(game, mine), Flow(game), Of(game).Asked.OfType<ChooseTargets>().Count(x => x.Candidates.Any(y => Name(game.State, y) == "Foe"))));
        Fight(game, [mine]);
        Assert.Equal((14, "3-2"), (Life(game, P1), Flow(game)));
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, mine));
        Fight(game, [mine]);
        Assert.Equal("3-2", Flow(game));
    }

    [Theory]
    [InlineData("Stone", true)]
    [InlineData("Island", true)]
    [InlineData("Mine", true)]
    [InlineData("Charm", false)]
    public void Infuse_untaps_and_draws_in_the_next_turns_upkeep(string what, bool untaps)
    {
        var game = Start(new Do(what));
        var all = new[] { Stone(game), Put(game, "Island"), Mine(game), Charm(game) };
        Tire(game, all);
        Play(game, "Infuse", "{2}{U}");
        Assert.Equal(untaps, all.Any(x => game.State.Object(x).Card.Name == what && !Tapped(game, x)));
        Assert.Equal(("Island,Mine,Stone", "0-0"), (Offer(game), Flow(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("1-0", Flow(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("1-0", Flow(game));
    }

    [Theory]
    [InlineData(null, "{6}", "3/6 Colorless Artifact Creature Golem")]
    [InlineData("as a prototype", "{2}{G}", "1/3 Green Artifact Creature Golem")]
    public void Cradle_Clearcutter_is_cast_whole_or_as_a_prototype_and_taps_for_its_power(string way, string mana, string looks)
    {
        var game = Start();
        var it = way is null ? Play(game, "Cradle Clearcutter", mana) : Way(game, "Cradle Clearcutter", mana, way);
        Assert.Equal(looks, Looks(game, it));
        Count(game, it, "+1/+1", 2);
        Turn(game, P0);
        Assert.Equal(new string('G', Now(game, it).Power), Makes(game, it));
        Assert.True(Tapped(game, it));
        game.MoveToZone(it, Zone.Hand);
        Assert.Equal("3/6 Colorless Artifact Creature Golem", Looks(game, it));
    }

    [Fact]
    public void Volcanic_Spray_hurts_those_without_flying_and_each_player_twice()
    {
        var game = Start();
        var (mine, foe, bird) = (Mine(game, 2, 3), Foe(game, 2, 3), Foe(game, 2, 3, keywords: "Flying"));
        var it = Play(game, "Volcanic Spray", "{1}{R}");
        Assert.Equal((1, 1, 0, 19, 19), (Damage(game, mine), Damage(game, foe), Damage(game, bird), Life(game), Life(game, P1)));
        foreach (var less in TooLittle("{1}{R}")) Assert.False(For(game, it, less));
        As(game, it, "{1}{R}", "with flashback");
        Assert.Equal((2, 0, 18, 18, Zone.Exile), (Damage(game, foe), Damage(game, bird), Life(game), Life(game, P1), In(game, it)));
    }

    [Fact]
    public void Pyromancers_Gauntlet_adds_two_to_your_red_spells_and_planeswalkers()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Play(game, "Pyromancer's Gauntlet", "{5}");
        Cast(game, "Lightning Javelin");
        Assert.Equal(15, Life(game, P1));
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal(17, Life(game));
        Hit(game, Mine(game, cost: "{R}"), P1, 1);
        Assert.Equal(14, Life(game, P1));
        Use(game, Put(game, "Ral Zarek"), "3 damage");
        Assert.Equal(9, Life(game, P1));
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 2, 9));
        Cast(game, "Volcanic Spray");
        Assert.Equal((3, 3, 14, 6), (Damage(game, mine), Damage(game, foe), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("P1", 17, 0)]
    [InlineData("Foe", 20, 3)]
    public void Lightning_Javelin_hits_any_target_and_scries(string at, int life, int damage)
    {
        var game = Start(new Do(at));
        var foe = Foe(game, 2, 5);
        Play(game, "Lightning Javelin", "{3}{R}");
        Assert.Equal((life, damage, "1"), (Life(game, P1), Damage(game, foe), Scried(game)));
    }

    [Fact]
    public void Maraxus_of_Keld_counts_your_untapped_artifacts_creatures_and_lands()
    {
        var game = Start();
        var it = Play(game, "Maraxus of Keld", "{4}{R}{R}");
        Assert.Equal("1/1", PT(game, it));
        Put(game, Golem(), P0);
        var (stone, land, mine) = (Stone(game), Put(game, "Forest"), Mine(game));
        Charm(game);
        Stone(game, P1);
        Assert.Equal("5/5", PT(game, it));
        Tire(game, land, mine, it);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Ferrafor_makes_a_Saproling_for_each_counter_on_a_players_creatures()
    {
        var game = Start(new Do("P1"));
        var (foe, other, mine, stone) = (Foe(game), Foe(game), Mine(game), Stone(game, P1));
        Count(game, foe, "+1/+1", 2);
        Count(game, other, "stun", 1);
        Count(game, mine, "+1/+1", 4);
        Count(game, stone, "charge", 5);
        var it = Play(game, "Ferrafor, Young Yew", "{6}{G}");
        Assert.Equal(("4/7", 3, 0), (PT(game, it), Tokens(game).Count, Tokens(game, P1).Count));
        Assert.All(Tokens(game), x => Assert.Equal("1/1 Green Creature Saproling", Looks(game, x.Id)));
    }

    [Fact]
    public void Ferrafor_doubles_each_kind_of_counter_on_a_creature()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Ferrafor, Young Yew");
        var (foe, mine) = (Foe(game), Mine(game));
        Count(game, foe, "+1/+1", 3);
        Count(game, foe, "stun", 1);
        Count(game, mine, "+1/+1", 1);
        Pay(game, it, "{T}");
        Assert.Equal((6, 2, 1), (Counters(game, foe), Counters(game, foe, "stun"), Counters(game, mine)));
    }

    [Theory]
    [InlineData("Talisman of Curiosity", "{2}", "CGU", "{G}", "{U}")]
    [InlineData("Adarkar Wastes", null, "CUW", "{W}", "{U}")]
    public void Colorless_mana_is_free_and_colored_mana_hurts(string card, string cost, string taps, string one, string other)
    {
        var game = Start();
        var it = cost is null ? PlayLand(game, card) : Play(game, card, cost);
        Assert.Equal((false, taps), (Tapped(game, it), TapsFor(game, it)));
        foreach (var (mana, life) in new[] { ("{1}", 20), (one, 19), (other, 18) })
        {
            As(game, Trick(mana), "");
            Assert.Equal((true, life), (Tapped(game, it), Life(game)));
            game.Emit(new Untapped(it));
        }
        Assert.Equal(it, game.Log.OfType<DamageDealt>().Last().Source);
    }

    [Fact]
    public void Surreal_Memoir_returns_an_instant_and_again_in_your_next_upkeep()
    {
        var game = Start();
        var (rune, other, sorcery, theirs) = (Grave(game, Trick("{1}", "Instant")), Grave(game, Trick("{1}", "Instant")), Grave(game, Trick()), Grave(game, Trick("{1}", "Instant"), P1));
        var it = Play(game, "Surreal Memoir", "{3}{R}");
        Assert.Equal((Zone.Exile, 1), (In(game, it), Hand(game)));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(1, Hand(game));
        Begin(game, Step.Upkeep);
        Assert.Equal(("Hand,Hand,Graveyard,Graveyard", Zone.Graveyard), (Zones(game, rune, other, sorcery, theirs), In(game, it)));
    }

    [Theory]
    [InlineData("One|Two", "8/8", 4)]
    [InlineData("", "4/4", 0)]
    public void Mycoloth_devours_and_sprouts_a_Saproling_for_each_counter(string meal, string size, int sprouts)
    {
        var game = Start();
        var all = new[] { Mine(game, name: "One"), Mine(game, name: "Two"), Mine(game, name: "Three"), Foe(game) };
        Say(game, "", meal);
        var it = Play(game, "Mycoloth", "{3}{G}{G}");
        Assert.Equal((size, meal == "" ? 3 : 1, 1), (PT(game, it), all.Take(3).Count(x => In(game, x) == Zone.Battlefield), On(game, "Foe", P1)));
        Begin(game, Step.Upkeep, P1);
        Assert.Empty(Tokens(game));
        Begin(game, Step.Upkeep);
        Assert.Equal(sprouts, Tokens(game).Count(x => Looks(game, x.Id) == "1/1 Green Creature Saproling"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Orcish_Farmer_makes_a_land_a_Swamp_until_its_controllers_untap_step(bool theirs)
    {
        var game = Start(new Do("Adarkar Wastes"));
        var it = Play(game, "Orcish Farmer", "{1}{R}{R}");
        Assert.Equal("2/2", PT(game, it));
        var land = Put(game, "Adarkar Wastes", theirs ? P1 : P0);
        Pay(game, it, "{T}");
        Assert.Equal(("B", "Colorless Land Swamp"), (TapsFor(game, land), Looks(game, land)));
        Turn(game, theirs ? P0 : P1, Step.Untap, Step.Upkeep);
        Assert.Equal("B", TapsFor(game, land));
        Turn(game, theirs ? P1 : P0, Step.Untap, Step.Upkeep);
        Assert.Equal(("CUW", "Colorless Land"), (TapsFor(game, land), Looks(game, land)));
    }

    [Theory]
    [InlineData(4, true, 30)]
    [InlineData(3, true, 25)]
    [InlineData(5, false, 25)]
    public void Feed_the_Clan_gains_ten_instead_beside_power_four(int power, bool mine, int life)
    {
        var game = Start();
        if (mine) Mine(game, power); else Foe(game, power);
        Play(game, "Feed the Clan", "{1}{G}");
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Crusader_of_Odric_is_as_big_as_your_host()
    {
        var game = Start();
        var it = Play(game, "Crusader of Odric", "{2}{W}");
        Assert.Equal("1/1", PT(game, it));
        Mine(game);
        Foe(game);
        Stone(game);
        Assert.Equal("2/2", PT(game, it));
        var dead = Grave(game, "Crusader of Odric");
        Assert.Equal("2/2", PT(game, dead));
    }

    [Theory]
    [InlineData("Lightning Javelin", 14, "0-0")]
    [InlineData("Titania's Boon", 20, "1-0")]
    [InlineData("Surreal Memoir", 20, "1-0")]
    public void Shiko_and_Narset_copy_your_second_spell_if_it_has_a_target_or_draw(string second, int life, string drawn)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Shiko and Narset, Unified", "{1}{U}{R}{W}");
        Assert.Equal("4/4 Flying,Vigilance", Is(game, it));
        Turn(game, P0);
        Cast(game, "Lightning Bolt", P1);
        var before = (Life(game), Life(game, P1));
        Gain(game, 20 - before.Item1);
        Gain(game, 20 - before.Item2, P1);
        Spell(game, "{1}");
        Assert.Equal("0-0", Flow(game));
        Cast(game, second);
        Assert.Equal((life, drawn), (Life(game, P1), Flow(game)));
        Spell(game, "{1}");
        Assert.Equal((life, drawn), (Life(game, P1), Flow(game)));
        Turn(game, P1);
        Spell(game, "{1}");
        Spell(game, "{1}");
        Assert.Equal(drawn[0] - '0' + 1, Flow(game)[0] - '0');
    }

    [Fact]
    public void Shiko_and_Narset_may_aim_the_copy_elsewhere_and_count_earlier_spells()
    {
        var game = Start();
        var foe = Foe(game, 2, 9);
        Say(game, "target", "P1");
        Cast(game, "Shiko and Narset, Unified");
        Say(game, "target", "Foe");
        Cast(game, "Giant Growth", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((2, "0-0"), (game.State.Stack.Count, Flow(game)));
        Settle(game);
        Assert.Equal("8/15", PT(game, foe));
    }

    [Fact]
    public void Iron_Will_toughens_or_is_cycled()
    {
        var game = Start();
        var mine = Mine(game);
        Play(game, "Iron Will", "{W}");
        Assert.Equal("2/6", PT(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
        var it = Held(game, "Iron Will");
        Pay(game, it, "{2}", "cycling");
        Assert.Equal((Zone.Graveyard, "1-1"), (In(game, it), Flow(game)));
    }

    [Fact]
    public void Fend_Off_prevents_a_creatures_combat_damage_or_is_cycled()
    {
        var game = Start(new Do("Foe"));
        var (foe, other, mine) = (Foe(game, 3, 3), Foe(game, 1, 1, "Other"), Mine(game, 2, 9));
        Turn(game, P1);
        Play(game, "Fend Off", "{1}{W}");
        Fight(game, [foe, other], (mine, foe));
        Assert.Equal((0, 2, 19), (Damage(game, mine), Damage(game, foe), Life(game)));
        Hit(game, foe, mine, 1);
        Assert.Equal(1, Damage(game, mine));
        game.Emit(new Untapped(foe));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal(16, Life(game));
        var it = Held(game, "Fend Off");
        Pay(game, it, "{2}", "cycling");
        Assert.Equal((Zone.Graveyard, "1-1"), (In(game, it), Flow(game)));
    }

    [Fact]
    public void Markov_Blademaster_grows_between_its_two_strikes()
    {
        var game = Start();
        var it = Play(game, "Markov Blademaster", "{1}{R}{R}");
        Assert.Equal("1/1 DoubleStrike", Is(game, it));
        // As the turn runs it: a combat damage step for each strike, the first one's trigger resolved between them.
        Declare(game, it);
        Blocks(game);
        foreach (var first in new[] { true, false })
        {
            typeof(Game).GetMethod("DealCombatDamage", Hidden).Invoke(game, [first]);
            Settle(game);
        }
        Assert.Equal((17, "3/3"), (Life(game, P1), PT(game, it)));
        Hit(game, it, P1, 3, combat: false);
        Assert.Equal("3/3", PT(game, it));
    }

    [Theory]
    [InlineData("Mine|Foe", "Battlefield,Graveyard", 2)]
    [InlineData("Mine", "Battlefield,Battlefield", 0)]
    public void Struggle_for_Skemfar_strengthens_your_creature_and_it_fights_up_to_one(string aims, string zones, int damage)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game, 2, 3));
        Say(game, "", aims);
        Play(game, "Struggle for Skemfar", "{3}{G}");
        Assert.Equal((zones, "3/3", damage), (Zones(game, mine, foe), PT(game, mine), Damage(game, mine)));
    }

    [Fact]
    public void Struggle_for_Skemfar_is_foretold_for_a_later_turn()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game, 2, 3));
        var it = Way(game, "Struggle for Skemfar", "{2}", "foretell");
        Assert.Equal((Zone.Exile, true, false), (In(game, it), game.State.Object(it).FaceDown, For(game, it, "{3}{G}")));
        Turn(game, P1);
        Assert.False(For(game, it, "{G}"));
        Turn(game, P0);
        Assert.False(For(game, it, "{1}"));
        As(game, it, "{G}", "foretold");
        Assert.Equal(("3/3", Zone.Graveyard, Zone.Graveyard), (PT(game, mine), In(game, foe), In(game, it)));
    }

    [Fact]
    public void Ghalmas_Warden_grows_with_three_artifacts()
    {
        var game = Start();
        var it = Play(game, "Ghalma's Warden", "{3}{W}");
        Stone(game);
        Put(game, Golem(), P0);
        Stone(game, P1);
        Assert.Equal("2/4", PT(game, it));
        var third = Stone(game);
        Assert.Equal("4/6", PT(game, it));
        Dies(game, third);
        Assert.Equal("2/4", PT(game, it));
    }

    [Theory]
    [InlineData(5, 2, Zone.Hand)]
    [InlineData(2, 2, Zone.Graveyard)]
    [InlineData(2, 5, Zone.Graveyard)]
    public void Titans_Revenge_deals_X_and_returns_if_the_clash_is_won(int mine, int theirs, Zone then)
    {
        var game = Start(new Do("P1", number: 3));
        Deck(game, $"Ox:{mine}");
        Deck(game, $"Elk:{theirs}", P1);
        var it = As(game, "Titan's Revenge", "{3}{R}{R}");
        Assert.Equal((17, then), (Life(game, P1), In(game, it)));
    }

    [Fact]
    public void Titans_Revenge_without_its_target_has_no_clash()
    {
        var game = Start(new Do("Foe", number: 3));
        Deck(game, "Ox:5");
        var foe = Foe(game);
        var it = As(game, "Titan's Revenge", "{3}{R}{R}", settle: false);
        Dies(game, foe);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Giant_Growth_gives_three_and_three_until_end_of_turn()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game, name: "Target"));
        Say(game, "", "Mine");
        Play(game, "Giant Growth", "{G}");
        Assert.Equal("5/5; 2/2", Is(game, mine, foe));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("P0|Mine", 18, 20, "2-0", 1)]
    [InlineData("P1|Mine", 20, 18, "0-0", 1)]
    [InlineData("P0", 18, 20, "2-0", 0)]
    public void Cost_of_Brilliance_draws_two_for_two_life_and_may_grow_a_creature(string aims, int life, int theirs, string drawn, int counters)
    {
        var game = Start();
        var mine = Mine(game);
        Say(game, "", aims);
        Play(game, "Cost of Brilliance", "{2}{B}");
        Assert.Equal((life, theirs, drawn, counters), (Life(game), Life(game, P1), Flow(game), Counters(game, mine)));
    }

    [Fact]
    public void Conversion_Apparatus_turns_mana_to_energy_and_energy_to_mana()
    {
        var game = Start();
        var it = Play(game, "Conversion Apparatus", "{3}");
        Assert.Equal("C", TapsFor(game, it));
        var (rune, one) = (Held(game, Trick("{W}{U}{U}")), Held(game, Trick("{1}")));
        Assert.Equal((false, true), (For(game, rune, ""), For(game, one, "")));
        Pay(game, it, "{3}{T}");
        Assert.Equal((3, false), (game.P0().Energy, For(game, rune, "")));
        game.Emit(new Untapped(it));
        Say(game, "color", "Blue");
        Pay(game, it, "{T}", "any combination", left: 3);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal((0, 3, 3), (game.P0().Energy, game.P0().Pool.Colored[Color.Blue], Times(game, "color")));
    }
}
