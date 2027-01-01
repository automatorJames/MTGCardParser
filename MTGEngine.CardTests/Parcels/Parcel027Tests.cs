using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 027: abilities with an ability word (landfall, heroic, constellation, magecraft, enrage, inspired, battalion and their like).</summary>
public sealed class Parcel027Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/>, or asks for the card of that name, with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        static string SourceOf(GameState state, Decision decision) =>
            (decision switch { ChooseTargets x => x.Source, YesNo x => x.Source, _ => null }) is { } id ? state.Object(id)?.Card.Name : null;

        public readonly Dictionary<string, string> Picks = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            foreach (var (part, pick) in Picks)
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase) || SourceOf(state, decision) == part)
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

    /// <summary>From now on this is the answer to prompts with that part, and to what the card of that name asks.</summary>
    static void Say(Game game, string part, string pick, PlayerId? who = null) => Of(game, who).Picks[part] = pick;

    /// <summary>The names offered by the last choice of objects or players whose prompt has this part.</summary>
    static string Offer(Game game, string part = "", PlayerId? who = null) =>
        Of(game, who).Asked.OfType<ChooseTargets>().LastOrDefault(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase) || x.Source is { } id && game.State.Object(id)?.Card.Name == part) is { } asked ? string.Join(",", asked.Candidates.Select(x => Name(game.State, x)).Order()) : null;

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

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name));

    static string Tops(Game game, int count, PlayerId? of = null) => Names(game, game.State.Player(of ?? P0).Library.Take(count));

    static string Bottoms(Game game, int count, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.TakeLast(count).Select(x => game.State.Object(x).Card.Name).Order());

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static string GraveOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Graveyard.Select(x => game.State.Object(x).Card.Name).Order());

    static string ExileOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Exile.Select(x => game.State.Object(x).Card.Name).Order());

    /// <summary>How many cards were looked at by each scry (or surveil) so far.</summary>
    static string Scried(Game game, PlayerId? of = null, bool surveil = false) =>
        string.Join(",", game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil && x.Player == (of ?? P0)).Select(x => x.Top.Count + x.Bottom.Count));

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    static string All(Game game, ObjectId id, params string[] keywords) => string.Join(",", keywords.Where(x => Has(game, id, x)));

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

    static bool Playable(Game game, ObjectId card, string mana = "", PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    static void Land(Game game, ObjectId card, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        game.Take(game.LegalActions(by ?? P0).OfType<PlayLand>().First(x => x.Card == card), by ?? P0);
        Settle(game);
    }

    static ObjectId Come(Game game, CardDefinition card, PlayerId? owner = null)
    {
        var id = Put(game, card, owner ?? P0);
        Settle(game);
        return id;
    }

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Emerge" or "Disguise" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle")).Order());

    /// <summary>"4/4 Flying,Trample": size and every keyword but those that say how it is cast or cycled.</summary>
    static string Is(Game game, params ObjectId[] ids) => string.Join("; ", ids.Select(x => $"{PT(game, x)} {Kw(game, x)}".Trim()));

    static string Turned(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? "T" : "U"));

    static string Counted(Game game, string kind, params ObjectId[] ids) => string.Join(",", ids.Select(x => Counters(game, x, kind)));

    static void Top1(Game game)
    {
        game.CheckStateAndTriggers();
        ResolveTop(game);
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

    /// <summary>The player casts this spell, for this mana, at the first of those names that it may be aimed at.</summary>
    static ObjectId Aim(Game game, string at, PlayerId? by = null, string spell = "Giant Growth", string cost = "{G}", bool settle = true)
    {
        Say(game, spell, at, by);
        return As(game, spell, cost, by: by, settle: settle);
    }

    static ObjectId Field(Game game, PlayerId? of = null, string name = "Forest") => Come(game, Named(name), of);

    static ObjectId Rite(Game game, PlayerId? of = null) => Come(game, Thing("Rite", "{1}{W}", "Enchantment"), of);

    /// <summary>Its player's next turn begins with it tapped: it untaps in the untap step, and what that triggers resolves in the upkeep.</summary>
    static void Awake(Game game, ObjectId id)
    {
        Tire(game, id);
        Turn(game, P0, Step.Untap, Step.Upkeep);
    }

    /// <summary>An instant without a target is cast and copied by Twincast: cast, cast and copied, for what looks at instants.</summary>
    static void Doubled(Game game)
    {
        Spell(game, "{1}", settle: false);
        Say(game, "Twincast", "Trick");
        As(game, "Twincast", "{U}{U}");
    }

    /// <summary>These attack, and what that triggered is still on the stack.</summary>
    static void Charge(Game game, params ObjectId[] attackers)
    {
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(P1))));
        game.CheckStateAndTriggers();
    }

    /// <summary>Lands that are there already, tapped, so that they pay for nothing.</summary>
    static void Ground(Game game, PlayerId of, params string[] lands)
    {
        foreach (var land in lands) Tire(game, Put(game, land, of));
    }

    static int Waiting(Game game) => game.State.Stack.Count;

    static string On(Game game, ObjectId id) => $"{In(game, id)} {game.State.Object(id).Controller.Value}";

    static void Speed(Game game, int speed) => game.Emit(new SpeedChanged(P0, speed, game.State.Turn));

    static void Venom(Game game, PlayerId who, int poison) => game.Emit(new PoisonChanged(who, poison));

    [Fact]
    public void Sphinxs_Disciple_draws_when_it_untaps_and_not_when_it_was_untapped()
    {
        var game = Start();
        var it = Play(game, "Sphinx's Disciple", "{3}{U}{U}");
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((0, "2/2 Flying"), (Hand(game), Is(game, it)));
        Awake(game, it);
        Assert.Equal((1, 0), (Hand(game), Hand(game, P1)));
        Tire(game, it);
        Say(game, "Twiddle", "Sphinx's Disciple", P1);
        Say(game, "Tap or untap", "Untap", P1);
        As(game, "Twiddle", "{U}", by: P1);
        Assert.Equal((2, false), (Hand(game), Tapped(game, it)));
    }

    [Fact]
    public void Eidolon_of_Blossoms_draws_for_itself_and_each_other_enchantment_of_yours()
    {
        var game = Start();
        Play(game, "Eidolon of Blossoms", "{2}{G}{G}");
        Assert.Equal(1, Hand(game));
        Come(game, Bear);
        Rite(game, P1);
        Assert.Equal((1, 0), (Hand(game), Hand(game, P1)));
        Rite(game);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Triton_Fortune_Hunter_draws_before_your_spell_that_targets_it_resolves_and_not_for_copies()
    {
        var game = Start();
        var (it, mine) = (Play(game, "Triton Fortune Hunter", "{2}{U}"), Mine(game));
        Aim(game, "Triton Fortune Hunter", settle: false);
        Top1(game);
        Assert.Equal((1, "2/2", 1), (Hand(game), PT(game, it), Waiting(game)));
        Settle(game);
        Aim(game, "Triton Fortune Hunter", P1);
        Assert.Equal((1, "8/8"), (Hand(game), PT(game, it)));
        Aim(game, "Mine", settle: false);
        Say(game, "Twincast", "Giant Growth");
        Say(game, "Giant Growth", "Triton Fortune Hunter");
        As(game, "Twincast", "{U}{U}");
        Assert.Equal((1, "11/11", "5/5"), (Hand(game), PT(game, it), PT(game, mine)));
    }

    [Fact]
    public void Mindreaver_exiles_three_cards_and_counters_a_spell_of_the_same_name()
    {
        var game = Start();
        var other = Put(game, "Mindreaver");
        var it = Play(game, "Mindreaver", "{U}{U}");
        Deck(game, "Shock Ox:3 Rune:1:Instant Elk:2", P1);
        Say(game, "Mindreaver", "P1");
        // The other one is away as the spell is cast, so that it is aimed at this one.
        game.MoveToZone(other, Zone.Hand);
        Aim(game, "Mindreaver");
        game.MoveToZone(other, Zone.Battlefield);
        Assert.Equal(("Ox,Rune,Shock", "Elk", 0), (ExileOf(game, P1), Tops(game, 1, P1), game.P0().Exile.Count));
        Aim(game, "P0", P1, "Lightning Bolt", "{R}", settle: false);
        Assert.False(Offered(game, it, "{U}{U}"));
        Settle(game);
        var spell = Aim(game, "P0", P1, "Shock", "{R}", settle: false);
        Assert.False(Offered(game, other, "{U}{U}"));
        Pay(game, it, "{U}{U}", "counter target spell");
        Assert.Equal((17, Zone.Graveyard, Zone.Graveyard, 0), (Life(game), In(game, spell), In(game, it), Waiting(game)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void Trapjaw_Tyrant_exiles_a_creature_until_it_leaves_and_none_if_the_damage_killed_it(int damage)
    {
        var game = Start();
        var it = Play(game, "Trapjaw Tyrant", "{3}{W}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        Hit(game, mine, it, damage);
        Assert.Equal("Foe", Offer(game, "Trapjaw Tyrant"));
        Assert.Equal(damage == 5 ? "Battlefield 1" : "Exile 1", On(game, foe));
        if (damage == 5) return;
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal("Battlefield 1", On(game, foe));
    }

    [Fact]
    public void Agent_of_Erebos_exiles_the_graveyard_of_the_target_player_for_each_enchantment()
    {
        var game = Start();
        Grave(game, Creature("Ours"));
        Grave(game, Creature("Theirs"), P1);
        Say(game, "Agent of Erebos", "P1");
        Play(game, "Agent of Erebos", "{3}{B}");
        Assert.Equal(("Ours", "", "Theirs", "P0,P1"), (GraveOf(game), GraveOf(game, P1), ExileOf(game, P1), Offer(game, "Agent of Erebos")));
        Say(game, "Agent of Erebos", "P0");
        Rite(game, P1);
        Assert.Equal("Ours", GraveOf(game));
        Rite(game);
        Assert.Equal(("", "Ours"), (GraveOf(game), ExileOf(game)));
    }

    [Fact]
    public void Apex_Altisaur_fights_as_it_enters_and_again_each_time_it_is_hurt()
    {
        var game = Start();
        var mine = Mine(game);
        var (small, mid, big) = (Foe(game, 1, 1, "Small"), Foe(game, 2, 3, "Mid"), Foe(game, 3, 30, "Big"));
        Say(game, "Apex Altisaur", "Small|Mid");
        var it = Play(game, "Apex Altisaur", "{7}{G}{G}");
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, 0, 3), (In(game, small), In(game, mid), Damage(game, big), Damage(game, it)));
        Assert.Equal("Big", Offer(game, "Apex Altisaur"));
        Hit(game, mine, it, 1);
        Assert.Equal((0, 4), (Damage(game, big), Damage(game, it)));
        Say(game, "Apex Altisaur", "Big");
        Hit(game, mine, it, 1);
        // Hurt to 5, it fights to 8 and to 11; the fight that triggers then finds it dead.
        Assert.Equal((20, Zone.Graveyard), (Damage(game, big), In(game, it)));
    }

    [Fact]
    public void Lotleth_Giant_deals_damage_to_the_opponent_for_each_creature_card_in_your_graveyard()
    {
        var game = Start();
        Deep(game);
        Play(game, "Lotleth Giant", "{6}{B}");
        Assert.Equal(("20:18", "P1"), (Lives(game), Offer(game, "Lotleth Giant")));
    }

    /// <summary>Your graveyard has two creature cards, one of them an artifact too, a land, and a sorcery: four cards, three of them permanent cards; the opponent's has a creature card.</summary>
    static void Deep(Game game)
    {
        Grave(game, Creature("Dead"));
        Grave(game, Thing("Golem", "{3}", "Artifact", "Creature"));
        Grave(game, Named("Forest"));
        Grave(game, Trick());
        Grave(game, Creature("Theirs"), P1);
    }

    /// <summary>White and blue among your permanents besides a land, and red among the opponent's.</summary>
    static void Colorful(Game game)
    {
        Rite(game);
        Mine(game, 1, 1, "Azure", cost: "{U}");
        Mine(game, 1, 1, "Azure", cost: "{U}");
        Foe(game, 3, 9, "Ruddy", cost: "{R}");
        Ground(game, P0, "Mountain");
    }

    [Fact]
    public void Luminollusk_gains_life_for_each_color_among_your_permanents()
    {
        var game = Start();
        Colorful(game);
        var it = Play(game, "Luminollusk", "{3}{G}");
        Assert.Equal(("23:20", "2/4 Deathtouch"), (Lives(game), Is(game, it)));
    }

    [Theory]
    [InlineData("yours", 22)]
    [InlineData("theirs", 20)]
    [InlineData("gone by then", 22)]
    public void Ravening_Warg_gains_life_as_it_attacks_beside_a_creature_with_power_4(string big, int life)
    {
        var game = Start();
        var it = Play(game, "Ravening Warg", "{1}{B}");
        var four = big == "theirs" ? Foe(game, 4, 4) : Mine(game, 4, 4);
        Mine(game, 3, 9);
        Charge(game, it);
        Assert.Equal(big == "theirs" ? 0 : 1, Waiting(game));
        if (big == "gone by then") game.MoveToZone(four, Zone.Graveyard);
        Settle(game);
        Assert.Equal((life, "2/2 Deathtouch"), (Life(game), Is(game, it)));
    }

    [Fact]
    public void Oreskos_Sun_Guide_gains_life_when_it_untaps()
    {
        var game = Start();
        var it = Play(game, "Oreskos Sun Guide", "{1}{W}");
        Assert.Equal(20, Life(game));
        Awake(game, it);
        Assert.Equal("22:20", Lives(game));
        Awake(game, Mine(game));
        Assert.Equal("22:20", Lives(game));
    }

    [Fact]
    public void Social_Climber_gains_life_for_each_other_creature_of_yours_that_enters()
    {
        var game = Start();
        Play(game, "Social Climber", "{2}{G}");
        Come(game, Bear, P1);
        Rite(game);
        Assert.Equal("20:20", Lives(game));
        Come(game, Bear);
        Assert.Equal("21:20", Lives(game));
    }

    [Fact]
    public void Underworld_Coinsmith_gains_life_for_enchantments_and_pays_life_to_drain()
    {
        var game = Start();
        var it = Play(game, "Underworld Coinsmith", "{W}{B}");
        Rite(game, P1);
        Assert.Equal("21:20", Lives(game));
        Rite(game);
        Assert.Equal("22:20", Lives(game));
        Pay(game, it, "{W}{B}", "loses 1 life", settle: false);
        Assert.Equal("21:20", Lives(game));
        Settle(game);
        Assert.Equal("21:19", Lives(game));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void Imperial_Ceratops_gains_life_when_it_is_dealt_damage_even_if_it_dies(int damage)
    {
        var game = Start();
        var it = Play(game, "Imperial Ceratops", "{4}{W}");
        Hit(game, Foe(game), it, damage);
        Assert.Equal(("22:20", damage == 5 ? Zone.Graveyard : Zone.Battlefield), (Lives(game), In(game, it)));
    }

    [Fact]
    public void Witherbloom_Pledgemage_gains_life_for_each_instant_or_sorcery_you_cast_or_copy()
    {
        var game = Start();
        Play(game, "Witherbloom Pledgemage", "{3}{B}{G}");
        Spell(game, "{1}", "Artifact");
        Spell(game, "{1}", by: P1);
        Assert.Equal("20:20", Lives(game));
        Spell(game, "{1}", "Sorcery");
        Assert.Equal("21:20", Lives(game));
        Doubled(game);
        Assert.Equal("24:20", Lives(game));
    }

    [Fact]
    public void Setessan_Battle_Priest_gains_life_when_your_spell_targets_it()
    {
        var game = Start();
        Play(game, "Setessan Battle Priest", "{1}{W}");
        Mine(game);
        Aim(game, "Mine");
        Aim(game, "Setessan Battle Priest", P1);
        Assert.Equal("20:20", Lives(game));
        Aim(game, "Setessan Battle Priest");
        Assert.Equal("22:20", Lives(game));
    }

    [Fact]
    public void Kraul_Foragers_gains_life_for_each_creature_card_in_your_graveyard()
    {
        var game = Start();
        Deep(game);
        Play(game, "Kraul Foragers", "{4}{G}");
        Assert.Equal("22:20", Lives(game));
    }

    [Fact]
    public void Architect_of_the_Untamed_gets_energy_for_lands_and_makes_a_beast_for_eight()
    {
        var game = Start();
        var it = Play(game, "Architect of the Untamed", "{2}{G}");
        PlayLand(game, "Forest");
        Field(game, P1);
        Assert.Equal((1, 0), (game.P0().Energy, game.P1().Energy));
        game.Emit(new EnergyChanged(P0, 6));
        Assert.False(Offered(game, it));
        Field(game);
        Pay(game, it, text: "create a 6/6");
        Assert.Equal((0, "6/6 Colorless Artifact Creature Beast"), (game.P0().Energy, Made(game)));
    }

    [Theory]
    [InlineData("Ox", "Elk")]
    [InlineData("", "Ox")]
    public void Chorus_of_the_Tides_scries_when_your_spell_targets_it(string away, string top)
    {
        var game = Start();
        var it = Play(game, "Chorus of the Tides", "{3}{U}");
        Deck(game, "Ox:1 Elk:2");
        Say(game, "Scry", away);
        Aim(game, "Chorus of the Tides", P1);
        Assert.Equal("", Scried(game));
        Aim(game, "Chorus of the Tides");
        Assert.Equal(("1", top, "9/8 Flying"), (Scried(game), Tops(game, 1), Is(game, it)));
    }

    [Theory]
    [InlineData("Evolution Sage")]
    [InlineData("Urban Daggertooth")]
    public void Evolution_Sage_and_Urban_Daggertooth_proliferate_what_you_choose(string name)
    {
        var game = Start();
        var it = Play(game, name, name == "Evolution Sage" ? "{2}{G}" : "{2}{G}{G}");
        var (mine, foe, bare) = (Mine(game), Foe(game, 5, 5), Mine(game, name: "Bare"));
        Count(game, mine, "+1/+1", 2);
        Count(game, mine, "flying", 1);
        Count(game, foe, "-1/-1", 1);
        Venom(game, P1, 2);
        Say(game, "Proliferate", "Mine|P1");
        if (name == "Evolution Sage") PlayLand(game, "Forest");
        else Hit(game, foe, it, 1);
        Assert.Equal("Foe,Mine,P1", Offer(game, "Proliferate"));
        Assert.Equal((3, 2, 1, 3), (Counters(game, mine), Counters(game, mine, "flying"), Counters(game, foe, "-1/-1"), game.P1().Poison));
        Assert.Equal((0, name == "Urban Daggertooth"), (Counters(game, bare), Has(game, it, "Vigilance")));
        Field(game, P1);
        Hit(game, it, mine, 1);
        Assert.Equal(3, Counters(game, mine));
    }

    [Fact]
    public void Osgood_Operation_Double_makes_a_copy_that_isnt_legendary_as_it_is_cast()
    {
        var game = Start();
        var it = Play(game, "Osgood, Operation Double", "{2}{U}{U}", settle: false);
        Top1(game);
        Assert.Equal(Zone.Stack, In(game, it));
        var token = Tokens(game).Single().Id;
        Settle(game);
        Assert.Equal(2, On(game, "Osgood, Operation Double"));
        Assert.Equal((true, false), (Now(game, it).Supertypes.Contains("Legendary"), Now(game, token).Supertypes.Contains("Legendary")));
        Assert.Equal(Looks(game, it), Looks(game, token));
    }

    [Fact]
    public void Osgood_Operation_Double_investigates_for_spells_cast_from_elsewhere_and_its_mana_is_for_artifacts()
    {
        var game = Start();
        Enter(game, "Osgood, Operation Double");
        var (stone, ox, again) = (Held(game, Thing("Stone", "{1}", "Artifact")), Held(game, Creature("Ox", cost: "{1}")), Grave(game, "Firebolt"));
        Assert.Equal((true, false), (Playable(game, stone), Playable(game, ox)));
        Aim(game, "P1", spell: "Firebolt", cost: "{R}");
        Assert.Empty(Tokens(game));
        As(game, again, "{4}{R}");
        Assert.Equal((16, "Colorless Artifact Clue"), (Life(game, P1), Made(game)));
        var clue = Tokens(game).Single().Id;
        Assert.Equal((false, true), (Offered(game, clue), Offered(game, clue, "{1}")));
        Use(game, clue);
        Assert.Equal(3, Hand(game));
    }

    [Fact]
    public void Geode_Rager_goads_each_creature_the_target_player_controls_until_your_next_turn()
    {
        var game = Start(second: new Do { Attacking = [] });
        var it = Play(game, "Geode Rager", "{4}{R}{R}");
        var (first, second) = (Foe(game, 1, 1, "First"), Foe(game, 1, 1, "Second"));
        Say(game, "Geode Rager", "P1");
        PlayLand(game, "Forest");
        Foe(game, 1, 1, "Late");
        Assert.Equal("4/3 FirstStrike", Is(game, it));
        Turn(game, P1);
        Assert.Equal("First,Second", Declare(game));
        Turn(game, P0);
        Turn(game, P1);
        Assert.Equal("", Declare(game));
    }

    [Fact]
    public void Lorehold_Apprentice_lets_your_spirits_deal_damage_for_the_turn()
    {
        var game = Start();
        var it = Play(game, "Lorehold Apprentice", "{R}{W}");
        var (ghost, bear, theirs) = (Mine(game, name: "Ghost", type: "Spirit"), Mine(game), Foe(game, type: "Spirit"));
        Spell(game, "{1}", by: P1);
        Assert.Empty(Abilities(game, ghost));
        Spell(game, "{1}");
        var late = Mine(game, name: "Late", type: "Spirit");
        Assert.Equal((0, 0, 0, 0), (Abilities(game, it).Count, Abilities(game, bear).Count, Abilities(game, late).Count, Abilities(game, theirs, P1).Count));
        Pay(game, ghost, "{T}", "1 damage");
        Assert.Equal("20:19", Lives(game));
        Turn(game, P1);
        game.Emit(new Untapped(ghost));
        Assert.Empty(Abilities(game, ghost));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Wargling_attacks_with_a_power_4_creature_and_yours_gain_trample(bool big)
    {
        var game = Start();
        var it = Play(game, "Wargling", "{1}{G}");
        var (mine, foe) = (Mine(game, big ? 4 : 3, 4), Foe(game, 4, 4));
        Declare(game, it);
        Assert.Equal(big ? "3/2 Trample; 4/4 Trample; 4/4" : "2/2; 3/4; 4/4", Is(game, it, mine, foe));
        Turn(game, P1);
        Assert.Equal(big ? "2/2; 4/4" : "2/2; 3/4", Is(game, it, mine));
    }

    [Fact]
    public void Chupacabra_Echo_weakens_by_the_permanent_cards_in_your_graveyard()
    {
        var game = Start();
        Deep(game);
        var (mine, foe) = (Mine(game), Foe(game, 5, 5));
        Play(game, "Chupacabra Echo", "{2}{B}{B}");
        Assert.Equal(("2/2", "Foe"), (PT(game, foe), Offer(game, "Chupacabra Echo")));
        Turn(game, P1);
        Assert.Equal("5/5 2/2", PTs(game, foe, mine));
    }

    [Fact]
    public void Strength_from_the_Fallen_strengthens_by_the_creature_cards_in_your_graveyard()
    {
        var game = Start();
        Deep(game);
        var mine = Mine(game);
        Say(game, "Strength from the Fallen", "Mine");
        Play(game, "Strength from the Fallen", "{1}{G}");
        Rite(game, P1);
        Assert.Equal("4/4", PT(game, mine));
        Rite(game);
        Assert.Equal("6/6", PT(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Heartlash_Cinder_counts_the_red_mana_symbols_hybrid_ones_too()
    {
        var game = Start();
        Mine(game, cost: "{2}{R}{R}");
        Mine(game, cost: "{1}{U/R}{U}");
        Foe(game, cost: "{R}{R}");
        var it = Play(game, "Heartlash Cinder", "{1}{R}");
        Assert.Equal("5/1 Haste", Is(game, it));
        Turn(game, P1);
        Assert.Equal("1/1 Haste", Is(game, it));
    }

    [Fact]
    public void Explosive_Prodigy_deals_damage_by_the_colors_among_your_permanents()
    {
        var game = Start();
        Colorful(game);
        Play(game, "Explosive Prodigy", "{1}{R}");
        Assert.Equal(("Ruddy", 3), (Offer(game, "Explosive Prodigy"), Damage(game, game.Find("Ruddy").Id)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Prismabasher_strengthens_as_many_as_your_colors_by_the_colors_there_are_then(bool fewer)
    {
        var game = Start();
        var rite = Rite(game);
        var (a, b, c) = (Mine(game, name: "A"), Mine(game, name: "B"), Mine(game, name: "C"));
        Foe(game, cost: "{R}");
        Say(game, "Prismabasher", "A|B|C");
        var it = Play(game, "Prismabasher", "{4}{G}{G}", settle: false);
        Top1(game);
        if (fewer) game.MoveToZone(rite, Zone.Graveyard);
        Settle(game);
        Assert.Equal(("A,B,C,Prismabasher", fewer ? "3/3 3/3 2/2" : "4/4 4/4 2/2", "6/6 Trample"), (Offer(game, "Prismabasher"), PTs(game, a, b, c), Is(game, it)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, a));
    }

    /// <summary>Two basic land types among your lands, and a third among the opponent's.</summary>
    static void Domain(Game game)
    {
        Ground(game, P0, "Forest", "Mountain", "Forest");
        Ground(game, P1, "Plains");
    }

    [Fact]
    public void Radha_Coalition_Warlord_strengthens_another_creature_by_the_land_types_when_she_taps()
    {
        var game = Start();
        Domain(game);
        var it = Play(game, "Radha, Coalition Warlord", "{2}{R}{G}");
        var mine = Mine(game);
        Foe(game);
        Declare(game, mine);
        Assert.Equal("2/2", PT(game, mine));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(mine));
        Declare(game, it);
        Assert.Equal(("Mine", "4/4 3/3"), (Offer(game, "Radha, Coalition Warlord"), PTs(game, mine, it)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Glister_Bairn_strengthens_another_creature_by_your_colors_as_combat_begins()
    {
        var game = Start();
        Rite(game);
        var it = Play(game, "Glister Bairn", "{2}{G}{U}{G}");
        var mine = Mine(game, cost: "{1}{G}");
        Foe(game, cost: "{R}");
        Go(game, Step.BeginCombat);
        Assert.Equal(("Mine", "5/5 1/4"), (Offer(game, "Glister Bairn"), PTs(game, mine, it)));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Briar_Hydra_puts_counters_by_the_land_types_when_it_strikes_a_player()
    {
        var game = Start();
        Domain(game);
        var it = Play(game, "Briar Hydra", "{5}{G}");
        var (mine, foe) = (Mine(game), Foe(game, 2, 4));
        Say(game, "Briar Hydra", "Mine");
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal(0, Counters(game, mine));
        Fight(game, [it], (foe, it));
        Assert.Equal(("20:17", 2, "Briar Hydra,Mine", "6/6 Trample"), (Lives(game), Counters(game, mine), Offer(game, "Briar Hydra"), Is(game, it)));
    }

    [Fact]
    public void Shimmercreep_drains_by_the_colors_among_your_permanents()
    {
        var game = Start();
        Colorful(game);
        var it = Play(game, "Shimmercreep", "{4}{B}");
        Assert.Equal(("23:17", "3/5 Menace"), (Lives(game), Is(game, it)));
    }

    [Theory]
    [InlineData("{W}{U}{R}{G}{B}", "25:15")]
    [InlineData("{2}{R}{R}{B}", "22:18")]
    [InlineData("", "20:20")]
    public void Radiant_Epicure_drains_by_the_colors_of_mana_spent_to_cast_it(string mana, string lives)
    {
        var game = Start();
        if (mana == "") Enter(game, "Radiant Epicure");
        else
        {
            Assert.False(For(game, Held(game, "Radiant Epicure"), "{W}{U}{R}{G}{G}"));
            As(game, "Radiant Epicure", mana);
        }
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("P1", 0, 6)]
    [InlineData("P0|P1", 6, 6)]
    public void Homer_the_Hermit_mills_twice_the_shellfish_you_control(string targets, int ours, int theirs)
    {
        var game = Start();
        Play(game, "Homer, the Hermit", "{B}{G}{U}");
        Mine(game, type: "Nautilus");
        Mine(game, type: "Trilobite Starfish");
        Mine(game);
        Foe(game, type: "Crab");
        Say(game, "Homer, the Hermit", targets);
        PlayLand(game, "Forest");
        Field(game, P1);
        Assert.Equal((ours, theirs), (Buried(game), Buried(game, P1)));
    }

    [Theory]
    [InlineData(3, "20:19")]
    [InlineData(2, "20:20")]
    public void Phyrexian_Atlas_taps_for_any_color_and_a_poisoned_opponent_loses_life(int poison, string lives)
    {
        var game = Start();
        var it = Play(game, "Phyrexian Atlas", "{3}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        Venom(game, P1, poison);
        Venom(game, P0, 5);
        As(game, Trick("{R}"), "");
        Assert.Equal((true, lives), (Tapped(game, it), Lives(game)));
    }

    [Fact]
    public void Grim_Guardian_drains_for_itself_and_each_other_enchantment_of_yours()
    {
        var game = Start();
        Play(game, "Grim Guardian", "{2}{B}");
        Rite(game, P1);
        Assert.Equal("20:19", Lives(game));
        Rite(game);
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Aether_Syphon_draws_and_mills_only_at_max_speed()
    {
        var game = Start();
        var it = Play(game, "Aether Syphon", "{1}{U}{U}");
        Assert.Equal(1, game.P0().Speed);
        Pay(game, it, "{2}{T}", "draw a card");
        Assert.Equal((1, 0), (Hand(game), Buried(game, P1)));
        game.ChangeLife(P1, -1, "test");
        Settle(game);
        game.ChangeLife(P1, -1, "test");
        Settle(game);
        Assert.Equal(2, game.P0().Speed);
        Speed(game, 4);
        game.Emit(new Untapped(it));
        Use(game, it);
        Draws(game, 1, P1);
        Assert.Equal((2, 2, 0), (Hand(game), Buried(game, P1), Buried(game)));
        Draws(game, 2);
        Assert.Equal(6, Buried(game, P1));
    }

    [Fact]
    public void Ruin_Crab_mills_the_opponent_three_for_each_land_of_yours()
    {
        var game = Start();
        Play(game, "Ruin Crab", "{U}");
        PlayLand(game, "Forest");
        Field(game, P1);
        Assert.Equal((0, 3), (Buried(game), Buried(game, P1)));
    }

    [Theory]
    [InlineData("P0", 3, 0)]
    [InlineData("P1", 0, 3)]
    public void Hedron_Crab_mills_the_target_player_three_for_each_land_of_yours(string target, int ours, int theirs)
    {
        var game = Start();
        Play(game, "Hedron Crab", "{U}");
        Say(game, "Hedron Crab", target);
        PlayLand(game, "Forest");
        Field(game, P1);
        Assert.Equal((ours, theirs), (Buried(game), Buried(game, P1)));
    }

    [Theory]
    [InlineData("P0", 4, 0)]
    [InlineData("P1", 0, 4)]
    public void Thassas_Devourer_mills_the_target_player_two_for_each_enchantment_of_yours(string target, int ours, int theirs)
    {
        var game = Start();
        Say(game, "Thassa's Devourer", target);
        Play(game, "Thassa's Devourer", "{4}{U}");
        Rite(game);
        Rite(game, P1);
        Assert.Equal((ours, theirs), (Buried(game), Buried(game, P1)));
    }

    [Fact]
    public void Icetill_Explorer_plays_a_second_land_from_the_graveyard_and_mills_for_each()
    {
        var game = Start();
        var old = Grave(game, "Mountain");
        Assert.False(Playable(game, old));
        Play(game, "Icetill Explorer", "{2}{G}{G}");
        PlayLand(game, "Forest");
        Assert.Equal((2, 0), (Buried(game), Buried(game, P1)));
        Land(game, old);
        Assert.Equal((Zone.Battlefield, 2), (In(game, old), Buried(game)));
        Assert.False(Playable(game, Held(game, "Forest")));
        Field(game, P1);
        Assert.Equal(2, Buried(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Goldenhide_Ox_has_the_target_creature_blocked_if_able(bool chosen)
    {
        var game = Start();
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        Say(game, "Goldenhide Ox", chosen ? "Mine" : "Foe");
        Play(game, "Goldenhide Ox", "{5}{G}");
        Assert.Equal("Foe,Goldenhide Ox,Mine,Other", Offer(game, "Goldenhide Ox"));
        Declare(game, mine, other);
        Assert.Equal(chosen ? "Foe" : "", Blocks(game));
        if (chosen) Assert.Equal(mine, game.State.Object(foe).Blocking);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Goldenhide_Ox_does_so_again_for_your_next_enchantment_and_not_next_turn(bool same)
    {
        var game = Start();
        Enter(game, "Goldenhide Ox");
        var mine = Mine(game);
        Foe(game);
        if (!same) Turn(game, P0);
        Say(game, "Goldenhide Ox", "Mine");
        if (same) Rite(game);
        else
        {
            Rite(game);
            Turn(game, P0);
        }
        Declare(game, mine);
        Assert.Equal(same ? "Foe" : "", Blocks(game));
    }

    [Fact]
    public void Artisan_of_Forms_becomes_copies_and_keeps_its_ability()
    {
        var game = Start();
        var it = Play(game, "Artisan of Forms", "{1}{U}");
        var ox = Foe(game, 3, 5, "Ox", "Ox", keywords: "Flying");
        var elk = Mine(game, 1, 4, "Elk", "Elk");
        Count(game, ox, "+1/+1", 1);
        Say(game, "Artisan of Forms", "no");
        Aim(game, "Artisan of Forms");
        Assert.Equal("4/4", PT(game, it));
        Say(game, "Artisan of Forms", "Ox");
        Aim(game, "Artisan of Forms", settle: false);
        Top1(game);
        Assert.Equal(("6/8 Flying", "Ox", 1), (Is(game, it), string.Join(",", Now(game, it).Subtypes), Waiting(game)));
        Settle(game);
        Say(game, "Ox", "Elk");
        game.MoveToZone(ox, Zone.Hand);
        Aim(game, "Ox");
        Assert.Equal(("10/13", "Elk"), (Is(game, it), string.Join(",", Now(game, it).Subtypes)));
        Turn(game, P0);
        Assert.Equal(("1/4", "1/4", Zone.Battlefield), (Is(game, it), Is(game, elk), In(game, elk)));
    }

    [Theory]
    [InlineData("Theirs", Zone.Hand, 1)]
    [InlineData("no", Zone.Battlefield, 0)]
    public void Triton_Cavalry_may_return_an_enchantment_to_its_owners_hand(string answer, Zone zone, int hand)
    {
        var game = Start();
        Play(game, "Triton Cavalry", "{3}{U}");
        var theirs = Charm(game, P1, "Theirs");
        Stone(game);
        Charm(game, name: "Ours");
        Say(game, "Triton Cavalry", answer);
        Aim(game, "Triton Cavalry", P1);
        Assert.Equal(Zone.Battlefield, In(game, theirs));
        Aim(game, "Triton Cavalry");
        Assert.Equal((zone, hand, "Ours,Theirs"), (In(game, theirs), Hand(game, P1), Offer(game, "Triton Cavalry")));
    }

    [Fact]
    public void Emeria_Angel_may_make_a_bird_for_each_land_of_yours()
    {
        var game = Start();
        var it = Play(game, "Emeria Angel", "{2}{W}{W}");
        PlayLand(game, "Forest");
        Field(game, P1);
        Assert.Equal(("1/1 White Creature Bird", "1/1 Flying", "3/3 Flying"), (Made(game), Is(game, Tokens(game).Single().Id), Is(game, it)));
        Say(game, "Emeria Angel", "no");
        Field(game);
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData("P1", "20:19")]
    [InlineData("P0", "19:20")]
    [InlineData("no", "20:20")]
    public void Cosis_Ravager_may_deal_damage_to_the_target_player(string answer, string lives)
    {
        var game = Start();
        Play(game, "Cosi's Ravager", "{3}{R}");
        Say(game, "Cosi's Ravager", answer);
        PlayLand(game, "Forest");
        Field(game, P1);
        Assert.Equal((lives, "P0,P1"), (Lives(game), Offer(game, "Cosi's Ravager")));
    }

    [Fact]
    public void Aesi_Tyrant_of_Gyre_Strait_plays_two_lands_and_may_draw_for_each()
    {
        var game = Start();
        Play(game, "Aesi, Tyrant of Gyre Strait", "{4}{G}{U}");
        PlayLand(game, "Forest");
        Assert.Equal(1, Hand(game));
        Say(game, "Aesi, Tyrant of Gyre Strait", "no");
        PlayLand(game, "Mountain");
        Assert.Equal(1, Hand(game));
        Assert.False(Playable(game, Held(game, "Forest")));
        Field(game, P1);
        Assert.Equal((2, 0), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Ogre", "Battlefield 0")]
    [InlineData("Rune", "Exile 0")]
    public void Summoners_Egg_hatches_the_card_exiled_face_down_if_it_is_a_creature(string card, string where)
    {
        var game = Start();
        var (ogre, rune) = (Held(game, Creature("Ogre", 5, 5)), Held(game, Trick(name: "Rune")));
        Say(game, "Choose", card);
        var it = Play(game, "Summoner's Egg", "{4}");
        var (chosen, kept) = card == "Ogre" ? (ogre, rune) : (rune, ogre);
        Assert.Equal((Zone.Exile, true, Zone.Hand), (In(game, chosen), game.State.Object(chosen).FaceDown, In(game, kept)));
        Dies(game, it);
        Assert.Equal((where, false, Zone.Hand), (On(game, chosen), game.State.Object(chosen).FaceDown, In(game, kept)));
    }

    [Fact]
    public void Summoners_Egg_may_be_left_empty()
    {
        var game = Start();
        var ogre = Held(game, Creature("Ogre", 5, 5));
        Say(game, "Summoner's Egg", "no");
        var it = Enter(game, "Summoner's Egg");
        Dies(game, it);
        Assert.Equal(Zone.Hand, In(game, ogre));
    }

    [Fact]
    public void Admonition_Angel_exiles_other_permanents_and_returns_them_to_their_owners_as_it_leaves()
    {
        var game = Start();
        var it = Play(game, "Admonition Angel", "{3}{W}{W}{W}");
        var (rite, stolen, foe) = (Rite(game), Foe(game, name: "Stolen"), Foe(game));
        game.Emit(new ControlChanged(stolen, P0));
        Say(game, "Admonition Angel", "Rite");
        PlayLand(game, "Forest");
        Assert.Equal(("Foe,Rite,Stolen", "6/6 Flying"), (Offer(game, "Admonition Angel"), Is(game, it)));
        Say(game, "Admonition Angel", "Stolen");
        Field(game);
        Say(game, "Admonition Angel", "no");
        Field(game);
        Assert.Equal("Exile,Exile,Battlefield", Zones(game, rite, stolen, foe));
        Dies(game, it);
        Assert.Equal(("Battlefield 0", "Battlefield 1"), (On(game, rite), On(game, stolen)));
    }

    [Fact]
    public void Admonition_Angel_gone_before_its_landfall_resolves_exiles_forever()
    {
        var game = Start();
        var it = Enter(game, "Admonition Angel");
        var foe = Foe(game);
        Put(game, "Forest");
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((Zone.Graveyard, Zone.Exile), (In(game, it), In(game, foe)));
    }

    [Theory]
    [InlineData("it dies")]
    [InlineData("they take it")]
    [InlineData("it is gone before")]
    public void Roil_Elemental_controls_the_creature_as_long_as_you_control_it(string end)
    {
        var game = Start();
        var it = Play(game, "Roil Elemental", "{3}{U}{U}{U}");
        var (foe, second) = (Foe(game), Foe(game, name: "Second"));
        Say(game, "Roil Elemental", "no");
        Field(game);
        Assert.Equal(("Battlefield 1", "3/2 Flying"), (On(game, foe), Is(game, it)));
        Say(game, "Roil Elemental", "Foe");
        if (end == "it is gone before")
        {
            Put(game, "Forest");
            game.CheckStateAndTriggers();
            game.MoveToZone(it, Zone.Graveyard);
            Settle(game);
            Assert.Equal("Battlefield 1", On(game, foe));
            return;
        }
        Field(game);
        Say(game, "Roil Elemental", "Second");
        Turn(game, P1);
        Turn(game, P0);
        Field(game);
        Assert.Equal(("Battlefield 0", "Battlefield 0"), (On(game, foe), On(game, second)));
        if (end == "it dies") Dies(game, it);
        else
        {
            Turn(game, P1);
            Aim(game, "Roil Elemental", P1, "Act of Treason", "{2}{R}");
        }
        Assert.Equal(("Battlefield 1", "Battlefield 1"), (On(game, foe), On(game, second)));
        Turn(game, P0);
        Assert.Equal("Battlefield 1", On(game, foe));
    }

    [Fact]
    public void Grazing_Gladehart_may_gain_life_for_each_land_of_yours()
    {
        var game = Start();
        Play(game, "Grazing Gladehart", "{2}{G}");
        PlayLand(game, "Forest");
        Field(game, P1);
        Assert.Equal("22:20", Lives(game));
        Say(game, "Grazing Gladehart", "no");
        Field(game);
        Assert.Equal("22:20", Lives(game));
    }

    [Theory]
    [InlineData("Foe", "Foe")]
    [InlineData("no", "")]
    public void Turntimber_Basilisk_may_have_the_target_creature_block_it(string answer, string blocks)
    {
        var game = Start();
        var it = Play(game, "Turntimber Basilisk", "{1}{G}{G}");
        var (mine, foe) = (Mine(game), Foe(game, 1, 9));
        Foe(game, name: "Free");
        Say(game, "Turntimber Basilisk", answer);
        PlayLand(game, "Forest");
        Declare(game, mine, it);
        Assert.Equal(blocks, Blocks(game));
        if (blocks == "") return;
        Assert.Equal(it, game.State.Object(foe).Blocking);
        Strike(game);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Mirkwood_Meditator_may_have_base_4_2_until_end_of_turn()
    {
        var game = Start();
        var it = Play(game, "Mirkwood Meditator", "{2}{U}");
        Count(game, it, "+1/+1", 1);
        Say(game, "Mirkwood Meditator", "no");
        PlayLand(game, "Forest");
        Assert.Equal("3/5", PT(game, it));
        Say(game, "Mirkwood Meditator", "yes");
        Field(game);
        Assert.Equal("5/3", PT(game, it));
        Turn(game, P1);
        Field(game, P1);
        Assert.Equal("3/5", PT(game, it));
    }

    [Theory]
    [InlineData("Foe", "4/4 2/2")]
    [InlineData("Mine", "5/5 1/1")]
    [InlineData("no", "5/5 2/2")]
    public void Caustic_Crawler_may_shrink_the_target_creature_for_the_turn(string answer, string sizes)
    {
        var game = Start();
        Play(game, "Caustic Crawler", "{3}{B}{B}");
        var (foe, mine) = (Foe(game, 5, 5), Mine(game));
        Say(game, "Caustic Crawler", answer);
        PlayLand(game, "Forest");
        Field(game, P1);
        Assert.Equal(sizes, PTs(game, foe, mine));
        Turn(game, P1);
        Assert.Equal("5/5 2/2", PTs(game, foe, mine));
    }

    [Fact]
    public void Avenger_of_Zendikar_plants_for_each_land_and_grows_your_plants()
    {
        var game = Start();
        Ground(game, P0, "Forest", "Mountain", "Forest");
        Ground(game, P1, "Plains");
        var (thorn, theirs, bear) = (Mine(game, type: "Plant"), Foe(game, type: "Plant"), Mine(game));
        Play(game, "Avenger of Zendikar", "{5}{G}{G}");
        Assert.Equal("0/1 Green Creature Plant, 0/1 Green Creature Plant, 0/1 Green Creature Plant", Made(game));
        PlayLand(game, "Forest");
        Field(game, P1);
        Assert.Equal(("1,0,0", "1/2,1/2,1/2"), (Counted(game, "+1/+1", thorn, theirs, bear), string.Join(",", Tokens(game).Select(x => PT(game, x.Id)))));
        Say(game, "Avenger of Zendikar", "no");
        Field(game);
        Assert.Equal(1, Counters(game, thorn));
    }

    [Fact]
    public void Ior_Ruin_Expedition_counts_lands_and_draws_two_for_three()
    {
        var game = Start();
        var it = Play(game, "Ior Ruin Expedition", "{1}{U}");
        PlayLand(game, "Forest");
        Field(game, P1);
        Field(game);
        Say(game, "Ior Ruin Expedition", "no");
        Field(game);
        Assert.Equal(2, Counters(game, it, "quest"));
        Assert.False(Offered(game, it));
        Say(game, "Ior Ruin Expedition", "yes");
        Field(game);
        Pay(game, it, text: "draw two cards", settle: false);
        Assert.Equal((Zone.Graveyard, 0), (In(game, it), Hand(game)));
        Settle(game);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Eternity_Vessel_keeps_your_life_total_and_may_give_it_back()
    {
        var game = Start();
        game.ChangeLife(P0, -7, "test");
        var it = Play(game, "Eternity Vessel", "{6}");
        Assert.Equal(13, Counters(game, it, "charge"));
        game.ChangeLife(P0, -9, "test");
        Count(game, it, "charge", 2);
        Say(game, "Eternity Vessel", "no");
        PlayLand(game, "Forest");
        Field(game, P1);
        Assert.Equal("4:20", Lives(game));
        Say(game, "Eternity Vessel", "yes");
        Field(game);
        Assert.Equal(("15:20", 15), (Lives(game), Counters(game, it, "charge")));
        game.ChangeLife(P0, 10, "test");
        Field(game);
        Assert.Equal("15:20", Lives(game));
    }

    [Fact]
    public void Calcite_Snapper_may_switch_its_power_and_toughness_for_the_turn()
    {
        var game = Start();
        var it = Play(game, "Calcite Snapper", "{1}{U}{U}");
        PlayLand(game, "Forest");
        Assert.Equal("4/1 Shroud", Is(game, it));
        Say(game, "Calcite Snapper", "no");
        Field(game);
        Field(game, P1);
        Assert.Equal("4/1", PT(game, it));
        Say(game, "Calcite Snapper", "yes");
        Field(game);
        Assert.Equal("1/4", PT(game, it));
        Field(game);
        Assert.Equal("4/1", PT(game, it));
        Turn(game, P1);
        Assert.Equal("1/4", PT(game, it));
        Mine(game);
        Aim(game, "Mine", P1, "Shock", "{R}");
        Assert.DoesNotContain("Calcite Snapper", Offer(game, "Shock", P1));
    }

    [Theory]
    [InlineData("Foe", true)]
    [InlineData("no", false)]
    public void Elite_Skirmisher_may_tap_the_target_creature(string answer, bool tapped)
    {
        var game = Start();
        Play(game, "Elite Skirmisher", "{2}{W}");
        var foe = Foe(game);
        Say(game, "Elite Skirmisher", answer);
        Aim(game, "Elite Skirmisher", P1);
        Assert.False(Tapped(game, foe));
        Aim(game, "Elite Skirmisher");
        Assert.Equal(tapped, Tapped(game, foe));
    }

    [Fact]
    public void Harvestguard_Alseids_prevents_all_damage_to_the_target_creature_this_turn()
    {
        var game = Start();
        var (mine, other, foe) = (Mine(game), Mine(game, 2, 9, "Other"), Foe(game, 1, 9));
        Say(game, "Harvestguard Alseids", "Mine");
        Play(game, "Harvestguard Alseids", "{2}{W}");
        Hit(game, foe, mine, 1);
        Aim(game, "Mine", P1, "Lightning Bolt", "{R}");
        Hit(game, foe, other, 1);
        Hit(game, mine, foe, 2);
        Assert.Equal((0, 1, 2), (Damage(game, mine), Damage(game, other), Damage(game, foe)));
        Say(game, "Harvestguard Alseids", "Other");
        Rite(game);
        Hit(game, foe, other, 5);
        Assert.Equal(1, Damage(game, other));
        Turn(game, P1);
        Hit(game, foe, mine, 1);
        Assert.Equal(1, Damage(game, mine));
    }

    [Fact]
    public void Symmetry_Sage_sets_the_base_power_of_your_creature_to_2()
    {
        var game = Start();
        var it = Play(game, "Symmetry Sage", "{U}");
        var (mine, foe) = (Mine(game, 5, 5), Foe(game));
        Count(game, mine, "+1/+1", 1);
        Say(game, "Symmetry Sage", "Mine");
        Spell(game, "{1}", by: P1);
        Assert.Equal("6/6", PT(game, mine));
        Spell(game, "{1}");
        Assert.Equal(("3/6", "0/2 Flying", "Mine,Symmetry Sage"), (PT(game, mine), Is(game, it), Offer(game, "Symmetry Sage")));
        Say(game, "Symmetry Sage", "Symmetry Sage");
        Spell(game, "{1}", "Sorcery");
        Assert.Equal("2/2", PT(game, it));
        Turn(game, P1);
        Assert.Equal("6/6 0/2", PTs(game, mine, it));
    }

    [Theory]
    [InlineData(8, "{U}{U}")]
    [InlineData(7, "{8}{U}{U}")]
    public void Octavia_Living_Thesis_costs_less_with_eight_instants_and_sorceries(int spells, string mana)
    {
        var game = Start();
        for (var i = 0; i < spells; i++) Grave(game, Trick(type: i % 2 == 0 ? "Instant" : "Sorcery"));
        Grave(game, Trick(), P1);
        Grave(game, Creature("Dead"));
        var it = Play(game, "Octavia, Living Thesis", mana);
        Assert.Equal("8/8", PT(game, it));
    }

    [Fact]
    public void Octavia_Living_Thesis_makes_the_target_creature_8_8_and_is_warded()
    {
        var game = Start();
        var it = Enter(game, "Octavia, Living Thesis");
        var (mine, foe) = (Mine(game), Foe(game));
        Count(game, mine, "+1/+1", 1);
        Say(game, "Octavia, Living Thesis", "Mine");
        Aim(game, "Octavia, Living Thesis", P1, "Shock", "{R}");
        Assert.Equal((0, "3/3"), (Damage(game, it), PT(game, mine)));
        Aim(game, "Octavia, Living Thesis", P1, "Shock", "{R}", settle: false);
        Pool(game, "{8}", P1);
        Settle(game);
        Assert.Equal((2, 0), (Damage(game, it), game.P1().Pool.Total));
        Spell(game, "{1}");
        Assert.Equal(("9/9", "Foe,Mine,Octavia, Living Thesis"), (PT(game, mine), Offer(game, "Octavia, Living Thesis")));
        Say(game, "Octavia, Living Thesis", "Foe");
        Spell(game, "{1}", "Sorcery");
        Assert.Equal("8/8", PT(game, foe));
        Turn(game, P1);
        Assert.Equal("3/3 2/2", PTs(game, mine, foe));
    }

    [Theory]
    [InlineData("Flying")]
    [InlineData("Menace")]
    [InlineData("Haste")]
    public void Wingnut_Bat_on_the_Belfry_gains_the_keyword_you_choose_and_helps_other_attackers(string keyword)
    {
        var game = Start(new Do(says: keyword));
        var it = Play(game, "Wingnut, Bat on the Belfry", "{1}{R}");
        Come(game, Bear, P1);
        Assert.Equal("1/2", Is(game, it));
        var (mine, home) = (Come(game, Body("Mine")), Come(game, Body("Home")));
        Assert.Equal($"1/2 {keyword}", Is(game, it));
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, it, mine);
        Assert.Equal("1/2 3/2 2/2", PTs(game, it, mine, home));
        Turn(game, P1);
        Assert.Equal("1/2; 2/2", Is(game, it, mine));
    }

    [Theory]
    [InlineData("Flying")]
    [InlineData("Lifelink")]
    public void Silverquill_Pledgemage_gains_the_keyword_you_choose_when_you_cast_an_instant(string keyword)
    {
        var game = Start(new Do(says: keyword));
        var it = Play(game, "Silverquill Pledgemage", "{1}{W}{B}");
        Spell(game, "{1}", by: P1);
        Spell(game, "{1}", "Artifact");
        Assert.Equal("3/1", Is(game, it));
        Spell(game, "{1}");
        Assert.Equal($"3/1 {keyword}", Is(game, it));
        Turn(game, P1);
        Assert.Equal("3/1", Is(game, it));
    }

    [Fact]
    public void Chasm_Guide_gives_your_creatures_haste_for_itself_and_each_other_ally()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Chasm Guide", "{3}{R}");
        Assert.Equal("3/2 Haste; 2/2 Haste; 2/2", Is(game, it, mine, foe));
        var late = Come(game, Body("Late"));
        Assert.False(Has(game, late, "Haste"));
        Come(game, Body("Theirs", type: "Ally"), P1);
        Assert.False(Has(game, late, "Haste"));
        Come(game, Body("Friend", type: "Human Ally"));
        Assert.True(Has(game, late, "Haste"));
        Turn(game, P1);
        Assert.Equal("3/2; 2/2", Is(game, it, mine));
    }

    [Fact]
    public void Warchanter_of_Mogis_gives_your_creature_intimidate_when_it_untaps()
    {
        var game = Start();
        var it = Play(game, "Warchanter of Mogis", "{3}{B}{B}");
        var mine = Mine(game, cost: "{1}{G}");
        var (red, green, golem) = (Foe(game, name: "Red", cost: "{R}"), Foe(game, name: "Green", cost: "{G}"), Put(game, Thing("Golem", "{3}", "Artifact", "Creature"), P1));
        Say(game, "Warchanter of Mogis", "Mine");
        Awake(game, it);
        Assert.Equal(("2/2 Intimidate", "Mine,Warchanter of Mogis"), (Is(game, mine), Offer(game, "Warchanter of Mogis")));
        Declare(game, mine);
        Assert.Equal("Green,Golem", Blocks(game, (red, mine), (green, mine), (golem, mine)));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Theory]
    [InlineData(4, "Mine")]
    [InlineData(4, "Wagon")]
    [InlineData(3, "Mine")]
    public void Pride_of_the_Road_gives_double_strike_at_max_speed(int speed, string target)
    {
        var game = Start();
        var it = Play(game, "Pride of the Road", "{3}{W}");
        Assert.Equal((1, "2/5", true), (game.P0().Speed, PT(game, it), Has(game, it, "Vigilance")));
        var (mine, wagon) = (Mine(game), Put(game, Thing("Wagon", "{2}", "Artifact") with { Subtypes = ["Vehicle"] }, P0));
        Foe(game);
        Stone(game);
        Speed(game, speed);
        Say(game, "Pride of the Road", target);
        Go(game, Step.BeginCombat);
        Assert.Equal(speed == 4 ? "Mine,Pride of the Road,Wagon" : null, Offer(game, "Pride of the Road"));
        Assert.Equal((speed == 4 && target == "Mine", speed == 4 && target == "Wagon", false), (Has(game, mine, "DoubleStrike"), Has(game, wagon, "DoubleStrike"), Has(game, it, "DoubleStrike")));
        Turn(game, P1, Step.BeginCombat);
        Assert.False(Has(game, mine, "DoubleStrike") || Has(game, wagon, "DoubleStrike"));
    }

    [Fact]
    public void Dreadbringer_Lampads_gives_the_target_creature_intimidate_for_each_enchantment()
    {
        var game = Start();
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var red = Foe(game, name: "Red", cost: "{R}");
        Say(game, "Dreadbringer Lampads", "Mine");
        Play(game, "Dreadbringer Lampads", "{4}{B}");
        Assert.Equal(("2/2 Intimidate; 2/2", "Dreadbringer Lampads,Mine,Other,Red"), (Is(game, mine, other), Offer(game, "Dreadbringer Lampads")));
        Say(game, "Dreadbringer Lampads", "Other");
        Rite(game, P1);
        Assert.False(Has(game, other, "Intimidate"));
        Rite(game);
        Assert.True(Has(game, other, "Intimidate"));
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (red, mine)));
        Turn(game, P1);
        Assert.Equal("2/2; 2/2", Is(game, mine, other));
    }

    [Theory]
    [InlineData(2, "22:14")]
    [InlineData(1, "20:16")]
    public void Boros_Mastiff_gains_lifelink_attacking_with_two_others(int others, string lives)
    {
        var game = Start();
        var it = Play(game, "Boros Mastiff", "{1}{W}");
        var friends = Enumerable.Range(0, 2).Select(x => Mine(game)).Take(others).ToArray();
        Fight(game, [it, .. friends]);
        Assert.Equal((lives, others == 2), (Lives(game), Has(game, it, "Lifelink")));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, it));
    }

    [Fact]
    public void Shoal_Serpent_loses_defender_for_the_turn()
    {
        var game = Start();
        var it = Play(game, "Shoal Serpent", "{5}{U}");
        Field(game, P1);
        Assert.Equal("", Declare(game, it));
        Field(game);
        Assert.Equal(("5/5", "Shoal Serpent"), (Is(game, it), Declare(game, it)));
        Turn(game, P1);
        Assert.Equal("5/5 Defender", Is(game, it));
    }

    [Fact]
    public void Deepwater_Hypnotist_weakens_an_opposing_creature_when_it_untaps()
    {
        var game = Start();
        var it = Play(game, "Deepwater Hypnotist", "{1}{U}");
        var (mine, foe) = (Mine(game), Foe(game, 5, 5));
        Awake(game, it);
        Assert.Equal(("2/5", "Foe", "2/2"), (PT(game, foe), Offer(game, "Deepwater Hypnotist"), PT(game, mine)));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Flowerfoot_Swordmaster_strengthens_your_mice_the_first_time_each_turn()
    {
        var game = Start();
        var it = Play(game, "Flowerfoot Swordmaster", "{W}");
        Assert.Empty(Tokens(game));
        var (mouse, bear, theirs) = (Mine(game, type: "Mouse"), Mine(game), Foe(game, type: "Mouse"));
        Aim(game, "Flowerfoot Swordmaster", P1);
        Assert.Equal("4/5 2/2", PTs(game, it, mouse));
        Aim(game, "Flowerfoot Swordmaster", settle: false);
        Top1(game);
        Assert.Equal("5/5 3/2 2/2 2/2", PTs(game, it, mouse, bear, theirs));
        Settle(game);
        Aim(game, "Flowerfoot Swordmaster");
        Assert.Equal("11/11 3/2", PTs(game, it, mouse));
        Turn(game, P1);
        Assert.Equal("1/2 2/2", PTs(game, it, mouse));
        Aim(game, "Flowerfoot Swordmaster");
        Assert.Equal("5/5 3/2", PTs(game, it, mouse));
    }

    [Fact]
    public void Flowerfoot_Swordmaster_with_offspring_makes_a_1_1_copy()
    {
        var game = Start();
        var it = As(game, "Flowerfoot Swordmaster", "{2}{W}");
        var token = Tokens(game).Single().Id;
        Assert.Equal(("1/2", "1/1 White Creature Mouse Soldier", "Flowerfoot Swordmaster"), (PT(game, it), Looks(game, token), game.State.Object(token).Card.Name));
        var wear = Put(game, "Adventuring Gear");
        game.MoveToZone(it, Zone.Hand);
        Say(game, "Adventuring Gear", "Flowerfoot Swordmaster");
        Use(game, wear, "equip");
        Assert.Equal("2/1", PT(game, token));
    }

    [Fact]
    public void Tajuru_Beastmaster_strengthens_your_creatures_for_itself_and_each_other_ally()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Tajuru Beastmaster", "{5}{G}");
        Come(game, Body("Theirs", type: "Ally"), P1);
        Come(game, Bear);
        Assert.Equal("6/6 3/3 2/2", PTs(game, it, mine, foe));
        Come(game, Body("Friend", type: "Human Ally"));
        Assert.Equal("7/7 4/4 2/2", PTs(game, it, mine, foe));
        Turn(game, P1);
        Assert.Equal("5/5 2/2", PTs(game, it, mine));
    }

    [Fact]
    public void Leonin_Lightscribe_strengthens_your_creatures_for_each_instant_cast_or_copied()
    {
        var game = Start();
        var it = Play(game, "Leonin Lightscribe", "{1}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        Spell(game, "{1}", by: P1);
        Assert.Equal("2/2 2/2 2/2", PTs(game, it, mine, foe));
        Doubled(game);
        Assert.Equal("5/5 5/5 2/2", PTs(game, it, mine, foe));
        Turn(game, P1);
        Assert.Equal("2/2 2/2", PTs(game, it, mine));
    }

    [Fact]
    public void Doomwake_Giant_weakens_opposing_creatures_for_each_enchantment()
    {
        var game = Start();
        var (mine, foe, tiny) = (Mine(game), Foe(game, 3, 3), Foe(game, 1, 1, "Tiny"));
        var it = Play(game, "Doomwake Giant", "{4}{B}");
        Rite(game, P1);
        Assert.Equal(("4/6 2/2 2/2", Zone.Graveyard), (PTs(game, it, mine, foe), In(game, tiny)));
        Rite(game);
        Assert.Equal("1/1", PT(game, foe));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, foe));
    }

    [Theory]
    [InlineData("Pious Wayfarer", "{W}", "3/3")]
    [InlineData("Oakheart Dryads", "{2}{G}", "4/4")]
    public void Pious_Wayfarer_and_Oakheart_Dryads_strengthen_a_creature_for_each_enchantment(string name, string mana, string size)
    {
        var game = Start();
        var mine = Mine(game);
        Foe(game);
        Say(game, name, "Mine");
        Play(game, name, mana);
        Rite(game, P1);
        Assert.Equal(name == "Oakheart Dryads" ? "3/3" : "2/2", PT(game, mine));
        Rite(game);
        Assert.Equal((size, $"Foe,Mine,{name}"), (PT(game, mine), Offer(game, name)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Silverquill_Apprentice_gives_the_target_creature_power_for_each_instant()
    {
        var game = Start();
        var it = Play(game, "Silverquill Apprentice", "{W}{B}");
        var foe = Foe(game);
        Say(game, "Silverquill Apprentice", "Foe");
        Spell(game, "{1}", by: P1);
        Spell(game, "{1}", "Artifact");
        Assert.Equal("2/2", PT(game, foe));
        Doubled(game);
        Assert.Equal(("5/2 2/2", "Foe,Silverquill Apprentice"), (PTs(game, foe, it), Offer(game, "Silverquill Apprentice")));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Theory]
    [InlineData(2, "2/1 3/2 2/2")]
    [InlineData(1, "1/1 2/2 2/2")]
    public void General_Thunderbolt_Ross_strengthens_the_attackers_with_two_others(int others, string sizes)
    {
        var game = Start();
        var it = Play(game, "General Thunderbolt Ross", "{W}");
        var friends = new[] { Mine(game), Mine(game) };
        var home = Mine(game, name: "Home");
        Declare(game, [it, .. friends.Take(others)]);
        Assert.Equal((sizes, true), (PTs(game, it, friends[0], home), Has(game, it, "FirstStrike")));
        Turn(game, P1);
        Assert.Equal("1/1 2/2", PTs(game, it, friends[0]));
    }

    [Theory]
    [InlineData("stays", "4/4", "2/2")]
    [InlineData("moves", "2/2", "4/4")]
    [InlineData("gone", "4/4", "2/2")]
    public void Adventuring_Gear_strengthens_the_creature_it_is_on_as_the_landfall_resolves(string gear, string first, string second)
    {
        var game = Start();
        var it = Play(game, "Adventuring Gear", "{1}");
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Say(game, "Adventuring Gear", "Mine");
        Pay(game, it, "{1}", "equip");
        Field(game, P1);
        Assert.Equal(mine, game.State.Object(it).AttachedTo);
        Put(game, "Forest");
        game.CheckStateAndTriggers();
        if (gear == "moves") game.Emit(new Attached(it, other));
        if (gear == "gone") game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal($"{first} {second}", PTs(game, mine, other));
        Turn(game, P1);
        Assert.Equal("2/2 2/2", PTs(game, mine, other));
    }

    [Fact]
    public void Nettle_Guard_toughens_the_first_time_each_turn_and_destroys_an_artifact_or_enchantment()
    {
        var game = Start();
        var gear = Put(game, "Adventuring Gear");
        var it = Play(game, "Nettle Guard", "{1}{W}");
        Say(game, "Adventuring Gear", "Nettle Guard");
        Use(game, gear, "equip");
        Assert.Equal("3/3", PT(game, it));
        Aim(game, "Nettle Guard");
        Assert.Equal("6/6", PT(game, it));
        Turn(game, P0);
        Assert.Equal("3/1", PT(game, it));
        var (rite, stone) = (Rite(game, P1), Stone(game, P1));
        Foe(game);
        Say(game, "Nettle Guard", "Stone");
        Pay(game, it, "{1}", "destroy target artifact");
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, Zone.Graveyard, "Adventuring Gear,Rite,Stone"), (In(game, stone), In(game, rite), In(game, it), Offer(game, "Nettle Guard")));
    }

    [Theory]
    [InlineData("yours", "3/3")]
    [InlineData("theirs", "1/1")]
    [InlineData("gone by then", "3/3")]
    public void Nighthowl_Pursuer_strengthens_attacking_beside_a_creature_with_power_4(string big, string size)
    {
        var game = Start();
        var it = Play(game, "Nighthowl Pursuer", "{B}");
        var four = big == "theirs" ? Foe(game, 4, 4) : Mine(game, 4, 4);
        Charge(game, it);
        if (big == "gone by then") game.MoveToZone(four, Zone.Graveyard);
        Settle(game);
        Assert.Equal($"{size} Menace", Is(game, it));
        Turn(game, P1);
        Assert.Equal("1/1 Menace", Is(game, it));
    }

    [Fact]
    public void Kragma_Butcher_strengthens_when_it_untaps()
    {
        var game = Start();
        var it = Play(game, "Kragma Butcher", "{2}{R}");
        Assert.Equal("2/3", PT(game, it));
        Awake(game, it);
        Assert.Equal("4/3", PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/3", PT(game, it));
    }

    [Fact]
    public void Jeskai_Devotee_strengthens_for_your_second_spell_each_turn()
    {
        var game = Start();
        var it = Play(game, "Jeskai Devotee", "{1}{R}");
        Spell(game, "{1}", by: P1);
        Spell(game, "{1}", by: P1);
        Assert.Equal("2/2", PT(game, it));
        Spell(game, "{1}", "Artifact");
        Assert.Equal("3/3", PT(game, it));
        Spell(game, "{1}");
        Assert.Equal("3/3", PT(game, it));
        Turn(game, P0);
        Spell(game, "{1}");
        Assert.Equal("2/2", PT(game, it));
        Spell(game, "{1}");
        Assert.Equal("3/3", PT(game, it));
    }

    [Theory]
    [InlineData("{U}", true)]
    [InlineData("{R}", true)]
    [InlineData("{W}", true)]
    [InlineData("{B}", false)]
    public void Jeskai_Devotee_turns_a_mana_into_a_colored_one_once_each_turn(string cost, bool can)
    {
        var game = Start();
        var it = Enter(game, "Jeskai Devotee");
        var (first, second) = (Held(game, Trick(cost)), Held(game, Trick(cost)));
        Assert.False(Playable(game, first));
        var lands = new[] { Put(game, "Forest"), Put(game, "Forest") };
        Assert.Equal(can, Playable(game, first));
        Assert.True(Offered(game, it, "{1}"));
        if (!can) return;
        As(game, first, "");
        Assert.Equal((Zone.Graveyard, 1), (In(game, first), lands.Count(x => Tapped(game, x))));
        Assert.False(Playable(game, second));
        Turn(game, P0);
        Assert.True(Playable(game, second));
    }

    [Fact]
    public void Rehearsed_Debater_strengthens_for_your_instants_and_sorceries_that_target_a_creature()
    {
        var game = Start();
        var it = Play(game, "Rehearsed Debater", "{2}{W}");
        Foe(game, 5, 5);
        Aim(game, "P1", spell: "Shock", cost: "{R}");
        Aim(game, "Foe", spell: "Holy Strength", cost: "{W}");
        Aim(game, "Foe", P1);
        Assert.Equal("3/3 Vigilance", Is(game, it));
        Aim(game, "Foe", spell: "Shock", cost: "{R}", settle: false);
        Top1(game);
        Assert.Equal(("4/4", 1), (PT(game, it), Waiting(game)));
        Settle(game);
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, it));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void Bellowing_Aegisaur_puts_counters_on_your_other_creatures_when_it_is_hurt(int damage)
    {
        var game = Start();
        var it = Play(game, "Bellowing Aegisaur", "{5}{W}");
        var (mine, other, foe) = (Mine(game), Mine(game), Foe(game));
        Hit(game, foe, it, damage);
        Assert.Equal(("0,1,1,0", damage == 5 ? Zone.Graveyard : Zone.Battlefield), (Counted(game, "+1/+1", it, mine, other, foe), In(game, it)));
    }

    [Fact]
    public void Stirring_Hopesinger_puts_counters_on_each_creature_of_yours()
    {
        var game = Start();
        var it = Play(game, "Stirring Hopesinger", "{2}{W}");
        var (mine, foe) = (Mine(game), Foe(game, 5, 5));
        Aim(game, "P1", spell: "Shock", cost: "{R}");
        Aim(game, "Foe", P1);
        Aim(game, "Foe", spell: "Holy Strength", cost: "{W}");
        Assert.Equal("0,0,0", Counted(game, "+1/+1", it, mine, foe));
        Aim(game, "Foe");
        Assert.Equal(("1,1,0", "2/4 Flying,Lifelink"), (Counted(game, "+1/+1", it, mine, foe), Is(game, it)));
    }

    [Fact]
    public void Mighty_Mutanimals_makes_a_mutant_and_puts_a_counter_for_each_other_creature()
    {
        var game = Start();
        var mine = Mine(game);
        Foe(game);
        Say(game, "Mighty Mutanimals", "Mine");
        var it = Play(game, "Mighty Mutanimals", "{2}{W}{W}");
        Assert.Equal(("2/2 Red Creature Mutant", "1,0"), (Made(game), Counted(game, "+1/+1", mine, it)));
        Come(game, Bear, P1);
        Assert.Equal(1, Counters(game, mine));
        Come(game, Body("New"));
        Assert.Equal((2, $"Mighty Mutanimals,Mine,{Tokens(game).Single().Card.Name},New"), (Counters(game, mine), Offer(game, "Mighty Mutanimals")));
    }

    [Fact]
    public void Karok_Wrangler_puts_a_counter_on_your_creature_for_each_instant_cast_or_copied()
    {
        var game = Start();
        var it = Play(game, "Karok Wrangler", "{4}{G}");
        var mine = Mine(game);
        Foe(game);
        Say(game, "Karok Wrangler", "Mine");
        Spell(game, "{1}", by: P1);
        Spell(game, "{1}", "Artifact");
        Assert.Equal(0, Counters(game, mine));
        Doubled(game);
        Assert.Equal(("3,0", "Karok Wrangler,Mine"), (Counted(game, "+1/+1", mine, it), Offer(game, "Karok Wrangler")));
    }

    [Fact]
    public void Graduation_Day_puts_a_counter_on_your_creature_for_each_spell_at_a_creature()
    {
        var game = Start();
        Play(game, "Graduation Day", "{W}");
        var mine = Mine(game);
        Foe(game, 5, 5);
        Aim(game, "P1", spell: "Shock", cost: "{R}");
        Aim(game, "Foe", P1);
        Assert.Equal(0, Counters(game, mine));
        Aim(game, "Foe");
        Assert.Equal((1, "Mine"), (Counters(game, mine), Offer(game, "Graduation Day")));
    }

    [Fact]
    public void Bristly_Bill_Spine_Sower_puts_a_counter_for_lands_and_doubles_those_on_your_creatures()
    {
        var game = Start();
        var it = Play(game, "Bristly Bill, Spine Sower", "{1}{G}");
        var (mine, foe) = (Mine(game), Foe(game));
        Count(game, mine, "+1/+1", 2);
        Count(game, mine, "charge", 1);
        Say(game, "Bristly Bill, Spine Sower", "Foe");
        PlayLand(game, "Forest");
        Field(game, P1);
        Say(game, "Bristly Bill, Spine Sower", "Mine");
        Field(game);
        Assert.Equal("0,3,1", Counted(game, "+1/+1", it, mine, foe));
        foreach (var land in game.State.Battlefield.Where(x => x.Card.Name == "Forest").ToList()) Tire(game, land.Id);
        Pay(game, it, "{3}{G}{G}", "double the number");
        Assert.Equal(("0,6,1", 1), (Counted(game, "+1/+1", it, mine, foe), Counters(game, mine, "charge")));
    }

    [Fact]
    public void The_Thirteenth_Doctor_puts_a_counter_for_spells_cast_from_elsewhere()
    {
        var game = Start();
        Play(game, "The Thirteenth Doctor", "{1}{G}{U}");
        var (mine, foe) = (Mine(game), Foe(game));
        var again = Grave(game, "Firebolt");
        Say(game, "The Thirteenth Doctor", "Foe");
        Aim(game, "P1", spell: "Firebolt", cost: "{R}");
        Assert.Equal("0,0", Counted(game, "+1/+1", mine, foe));
        As(game, again, "{4}{R}");
        Assert.Equal(("0,1", "Foe,Mine,The Thirteenth Doctor"), (Counted(game, "+1/+1", mine, foe), Offer(game, "The Thirteenth Doctor")));
    }

    [Fact]
    public void The_Thirteenth_Doctor_untaps_your_creatures_with_any_counter_in_your_end_step()
    {
        var game = Start();
        var it = Enter(game, "The Thirteenth Doctor");
        var (mine, charged, foe) = (Mine(game), Mine(game), Foe(game));
        var stone = Stone(game);
        foreach (var id in new[] { charged, foe, stone }) Count(game, id, "charge", 1);
        Tire(game, it, mine, charged, foe, stone);
        Turn(game, P1, Step.End);
        Assert.Equal("TTTTT", Turned(game, it, mine, charged, foe, stone));
        Turn(game, P0, Step.End);
        Assert.Equal("TTUTT", Turned(game, it, mine, charged, foe, stone));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(1, 0)]
    public void Makeshift_Battalion_gets_a_counter_attacking_with_two_others(int others, int counters)
    {
        var game = Start();
        var it = Play(game, "Makeshift Battalion", "{2}{W}");
        var friends = new[] { Mine(game), Mine(game) };
        Declare(game, [it, .. friends.Take(others)]);
        Assert.Equal((counters, 0), (Counters(game, it), Counters(game, friends[0])));
        Turn(game, P0);
        Declare(game, friends);
        Assert.Equal(counters, Counters(game, it));
    }

    [Fact]
    public void Pheres_Band_Tromper_gets_a_counter_when_it_untaps()
    {
        var game = Start();
        var it = Play(game, "Pheres-Band Tromper", "{3}{G}");
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal(0, Counters(game, it));
        Awake(game, it);
        Assert.Equal("4/4", PT(game, it));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 0)]
    public void Siegehorn_Ceratops_gets_two_counters_if_it_survives_the_damage(int damage, int counters)
    {
        var game = Start();
        var it = Play(game, "Siegehorn Ceratops", "{G}{W}");
        Hit(game, Foe(game), it, damage);
        Assert.Equal((counters, damage == 2 ? Zone.Graveyard : Zone.Battlefield), (Counters(game, it), In(game, it)));
    }

    [Fact]
    public void Dragonsguard_Elite_gets_counters_for_instants_and_doubles_them()
    {
        var game = Start();
        var it = Play(game, "Dragonsguard Elite", "{1}{G}");
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 1);
        Spell(game, "{1}", by: P1);
        Assert.Equal(0, Counters(game, it));
        Doubled(game);
        Assert.Equal(3, Counters(game, it));
        Pay(game, it, "{4}{G}{G}", "double the number");
        Assert.Equal(("6,1", "8/8"), (Counted(game, "+1/+1", it, mine), PT(game, it)));
    }

    [Theory]
    [InlineData("Mine", 2)]
    [InlineData("", 0)]
    public void Scolding_Administrator_gets_counters_and_leaves_them_all_to_up_to_one_creature(string target, int left)
    {
        var game = Start();
        var it = Play(game, "Scolding Administrator", "{W}{B}");
        var (mine, foe) = (Mine(game), Foe(game, 5, 5));
        Aim(game, "P1", spell: "Shock", cost: "{R}");
        Aim(game, "Foe", P1);
        Assert.Equal("2/2 Menace", Is(game, it));
        Aim(game, "Foe");
        Aim(game, "Foe", spell: "Shock", cost: "{R}");
        Assert.Equal("4/4 Menace", Is(game, it));
        Count(game, it, "flying", 1);
        Say(game, "Scolding Administrator", target);
        Dies(game, it);
        Assert.Equal((left, left / 2, 0), (Counters(game, mine), Counters(game, mine, "flying"), Counters(game, foe)));
    }

    [Fact]
    public void Scolding_Administrator_without_counters_leaves_nothing()
    {
        var game = Start();
        var it = Enter(game, "Scolding Administrator");
        Mine(game);
        game.MoveToZone(it, Zone.Graveyard);
        game.CheckStateAndTriggers();
        Assert.Equal(0, Waiting(game));
    }

    [Fact]
    public void Boon_of_the_Spirit_Realm_blesses_your_creatures_more_with_each_enchantment()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Boon of the Spirit Realm", "{3}{W}{W}");
        Assert.Equal((1, "3/3 2/2"), (Counters(game, it, "blessing"), PTs(game, mine, foe)));
        Rite(game, P1);
        Rite(game);
        Assert.Equal((2, "4/4 2/2"), (Counters(game, it, "blessing"), PTs(game, mine, foe)));
        Dies(game, it);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Spell_Satchel_collects_books_for_mana_and_cards()
    {
        var game = Start();
        var it = Play(game, "Spell Satchel", "{2}");
        Spell(game, "{1}", by: P1);
        Spell(game, "{1}", "Artifact");
        var ware = Held(game, Thing("Ware", "{1}", "Artifact"));
        Assert.Equal((0, false), (Counters(game, it, "book"), Playable(game, ware)));
        Doubled(game);
        Assert.Equal(3, Counters(game, it, "book"));
        As(game, ware, "");
        Assert.Equal((Zone.Battlefield, true, 2), (In(game, ware), Tapped(game, it), Counters(game, it, "book")));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{3}", "draw"));
        Count(game, it, "book", 2);
        Pay(game, it, "{3}{T}", "draw");
        Assert.Equal((1, 1), (Hand(game), Counters(game, it, "book")));
    }

    [Fact]
    public void Weather_Maker_collects_charges_for_mana_and_damage()
    {
        var game = Start();
        var it = Play(game, "Weather Maker", "{3}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        PlayLand(game, "Forest");
        Tire(game, game.Find("Forest", Zone.Battlefield).Id);
        Field(game, P1);
        Assert.Equal(1, Counters(game, it, "charge"));
        var (two, one) = (Held(game, Thing("Ware", "{2}", "Artifact")), Held(game, Trick("{R}")));
        Assert.Equal((false, true), (Playable(game, two), Playable(game, one)));
        Count(game, it, "charge", 1);
        As(game, two, "");
        Assert.Equal((Zone.Battlefield, 0, true), (In(game, two), Counters(game, it, "charge"), Tapped(game, it)));
        game.Emit(new Untapped(it));
        Count(game, it, "charge", 2);
        Assert.False(Offered(game, it, "", "3 damage"));
        Count(game, it, "charge", 2);
        Say(game, "Weather Maker", "P1");
        Pay(game, it, "{T}", "3 damage");
        Assert.Equal(("20:17", 1), (Lives(game), Counters(game, it, "charge")));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void Silverclad_Ferocidons_makes_the_opponent_sacrifice_a_permanent_of_their_choice(int damage)
    {
        var game = Start();
        var it = Play(game, "Silverclad Ferocidons", "{5}{R}{R}");
        var (mine, foe, stone) = (Mine(game), Foe(game), Stone(game, P1));
        Ground(game, P1, "Plains");
        Say(game, "", "Stone", P1);
        Hit(game, mine, it, damage);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, Zone.Battlefield, "Foe,Plains,Stone"), (In(game, stone), In(game, foe), In(game, mine), Offer(game, "", P1)));
    }

    [Fact]
    public void Agent_of_the_Fates_makes_the_opponent_sacrifice_a_creature_of_their_choice()
    {
        var game = Start();
        var it = Play(game, "Agent of the Fates", "{1}{B}{B}");
        var (foe, second) = (Foe(game), Foe(game, name: "Second"));
        Stone(game, P1);
        Aim(game, "Agent of the Fates", P1);
        Assert.Equal("Battlefield,Battlefield", Zones(game, foe, second));
        Say(game, "", "Second", P1);
        Aim(game, "Agent of the Fates");
        Assert.Equal(("Battlefield,Graveyard", "Foe,Second", true), (Zones(game, foe, second), Offer(game, "", P1), Has(game, it, "Deathtouch")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ranging_Raptors_may_fetch_a_basic_land_when_it_is_hurt(bool yes)
    {
        var game = Start();
        var it = Play(game, "Ranging Raptors", "{2}{G}");
        Deck(game, "Ox:3 Tundra Mountain");
        Say(game, "Ranging Raptors", yes ? "Mountain" : "no");
        Say(game, "Search", yes ? "Mountain" : "no");
        Hit(game, Foe(game), it, 1);
        var found = game.Find("Mountain").Id;
        Assert.Equal((yes ? "Battlefield 0" : "Library 0", yes), (On(game, found), Tapped(game, found)));
        if (yes) Assert.DoesNotContain("Tundra", Offer(game, "Search"));
    }

    [Fact]
    public void Strata_Scythe_counts_the_lands_named_as_the_one_it_exiled()
    {
        var game = Start();
        Ground(game, P0, "Mountain", "Mountain", "Forest");
        Ground(game, P1, "Mountain", "Plains");
        Deck(game, "Ox:3 Mountain Elk:1");
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Say(game, "Search", "Mountain");
        Say(game, "Strata Scythe", "Mine");
        var it = Play(game, "Strata Scythe", "{3}");
        Assert.Equal(("Mountain", "2/2"), (ExileOf(game), PT(game, mine)));
        Assert.DoesNotContain("Ox", Offer(game, "Search"));
        Pay(game, it, "{3}", "equip");
        Assert.Equal("5/5 2/2", PTs(game, mine, other));
        Field(game, name: "Mountain");
        Field(game);
        Assert.Equal("6/6", PT(game, mine));
    }

    [Fact]
    public void Anthousa_Setessan_Hero_makes_warriors_of_up_to_three_lands()
    {
        var game = Start();
        var it = Play(game, "Anthousa, Setessan Hero", "{3}{G}{G}");
        Ground(game, P0, "Forest", "Mountain", "Island", "Swamp");
        Ground(game, P1, "Plains");
        Say(game, "Anthousa, Setessan Hero", "Forest|Mountain|Swamp|Island");
        Aim(game, "Anthousa, Setessan Hero", P1);
        Assert.Equal("Colorless Land Forest", Looks(game, game.Find("Forest", Zone.Battlefield).Id));
        Aim(game, "Anthousa, Setessan Hero");
        string Land(string name) => Looks(game, game.Find(name, Zone.Battlefield).Id);
        Assert.Equal(("2/2 Colorless Creature Land Forest Warrior", "2/2 Colorless Creature Land Mountain Warrior", "2/2 Colorless Creature Land Swamp Warrior", "Colorless Land Island"), (Land("Forest"), Land("Mountain"), Land("Swamp"), Land("Island")));
        Assert.Equal(("Forest,Island,Mountain,Swamp", "G"), (Offer(game, "Anthousa, Setessan Hero"), TapsFor(game, game.Find("Forest", Zone.Battlefield).Id)));
        Turn(game, P1);
        Assert.Equal("Colorless Land Forest", Land("Forest"));
        Assert.Equal("4/5", PT(game, it));
    }

    [Theory]
    [InlineData(3, "stays", true)]
    [InlineData(2, "stays", false)]
    [InlineData(3, "gone by then", false)]
    public void Sigarda_Champion_of_Light_finds_a_human_with_three_different_powers(int power, string third, bool found)
    {
        var game = Start();
        var it = Play(game, "Sigarda, Champion of Light", "{1}{G}{W}{W}");
        var (man, theirs) = (Mine(game, 1, 1, "Man", "Human"), Foe(game, 1, 1, type: "Human"));
        var mine = Mine(game, power, 2);
        Assert.Equal("2/2; 1/1; 4/4 Flying,Trample", Is(game, man, theirs, it));
        Top(game, Creature("Sixth", type: "Human"));
        foreach (var name in new[] { "A", "B", "C" }) Top(game, Creature(name));
        var knave = Top(game, Creature("Knave", type: "Human"));
        Top(game, Trick());
        Charge(game, it);
        Assert.Equal(power == 3 ? 1 : 0, Waiting(game));
        if (third != "stays") game.MoveToZone(mine, Zone.Hand);
        var before = Hand(game);
        Settle(game);
        Assert.Equal((found ? Zone.Hand : Zone.Library, found ? 1 : 0), (In(game, knave), Hand(game) - before));
        Assert.Equal(found ? ("Sixth", "A,B,C,Trick") : ("Trick", "Forest,Forest,Forest,Forest"), (Tops(game, 1), Bottoms(game, 4)));
    }

    [Theory]
    [InlineData(true, true, Zone.Battlefield)]
    [InlineData(true, false, Zone.Hand)]
    [InlineData(false, true, Zone.Hand)]
    public void Whiskervale_Forerunner_finds_a_small_creature_for_the_battlefield_in_your_turn(bool mine, bool put, Zone zone)
    {
        var game = Start(new Do(no: put ? null : "onto the battlefield"));
        Play(game, "Whiskervale Forerunner", "{3}{W}");
        if (!mine) Turn(game, P1);
        var cards = Deck(game, "Giant:4 Rune:1:Instant Ox:3 Elk:5 Ape:6 Sixth:1");
        Aim(game, "Whiskervale Forerunner", P1);
        Assert.Equal("Giant", Tops(game, 1));
        Aim(game, "Whiskervale Forerunner", settle: false);
        Top1(game);
        Assert.Equal((zone, "Sixth", "Ape,Elk,Giant,Rune", 1), (In(game, cards[2]), Tops(game, 1), Bottoms(game, 4), Waiting(game)));
        Settle(game);
        Aim(game, "Whiskervale Forerunner");
        Assert.Equal("Sixth", Tops(game, 1));
    }

    [Theory]
    [InlineData("Elk", "Elk,Ape", "Ox")]
    [InlineData("", "Ape,Forest", "Elk,Ox")]
    public void Voda_Sea_Scavenger_looks_as_deep_as_your_land_types_and_may_keep_one(string keep, string top, string bottom)
    {
        var game = Start();
        Domain(game);
        Deck(game, "Ox:3 Elk:2 Ape:6");
        Say(game, "Choose", keep);
        Say(game, "on top", keep == "" ? "no" : keep);
        Play(game, "Voda Sea Scavenger", "{2}{U}");
        Assert.Equal((top, bottom, 0), (Tops(game, 2), Bottoms(game, keep == "" ? 2 : 1), Hand(game)));
    }

    [Theory]
    [InlineData("Meletis Astronomer", "{1}{U}", "Charm")]
    [InlineData("Nessian Wanderer", "{1}{G}", "Island")]
    [InlineData("Quandrix Apprentice", "{G}{U}", "Island")]
    public void Meletis_Astronomer_Nessian_Wanderer_and_Quandrix_Apprentice_find_a_card_among_three(string name, string mana, string found)
    {
        var game = Start();
        Play(game, name, mana);
        Deck(game, found == "Charm" ? "Ox:3 Charm:1:Enchantment Island Plains" : "Ox:3 Charm:1:Enchantment Island Mountain");
        Act(P1);
        Assert.Equal(("Ox", ""), (Tops(game, 1), HandOf(game)));
        Act(P0);
        Assert.Equal((found, found == "Charm" ? "Plains" : "Mountain", found == "Charm" ? "Island,Ox" : "Charm,Ox"), (HandOf(game), Tops(game, 1), Bottoms(game, 2)));

        void Act(PlayerId who)
        {
            if (name == "Nessian Wanderer") Rite(game, who);
            else if (name == "Quandrix Apprentice") Spell(game, "{1}", by: who);
            else Aim(game, name, who);
        }
    }

    [Theory]
    [InlineData(true, "Elk", "Elk", "Ape,Ox")]
    [InlineData(true, "", "Forest", "Ape,Elk,Ox")]
    [InlineData(false, "Elk", "Ox", "")]
    public void Gutless_Plunderer_looks_at_three_cards_if_you_attacked(bool raid, string keep, string top, string buried)
    {
        var game = Start();
        if (raid) Fight(game, [Mine(game)]);
        Combat(game, Step.Main2, []);
        Deck(game, "Ox:3 Elk:2 Ape:6");
        Say(game, "Choose", keep);
        Say(game, "on top", keep == "" ? "no" : keep);
        var it = Play(game, "Gutless Plunderer", "{2}{B}");
        Assert.Equal((top, buried, 0, "2/2 Deathtouch"), (Tops(game, 1), GraveOf(game), Hand(game), Is(game, it)));
    }

    [Theory]
    [InlineData("Ox:3", 17)]
    [InlineData("Mountain", 20)]
    public void Pain_Seer_puts_the_top_card_into_your_hand_for_its_mana_value(string card, int life)
    {
        var game = Start();
        var it = Play(game, "Pain Seer", "{1}{B}");
        var top = Deck(game, card)[0];
        Assert.Equal(Zone.Library, In(game, top));
        Awake(game, it);
        Assert.Equal((Zone.Hand, 1, life, 20), (In(game, top), Hand(game), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("fights", "5/2", 5, 1)]
    [InlineData("doesn't", "5/2", 0, 0)]
    [InlineData("no target", "5/2", 0, 0)]
    [InlineData("target gone", "3/2", 0, 0)]
    public void Kraul_Harpooner_gains_power_by_the_dead_and_may_fight_a_flyer(string how, string size, int dealt, int taken)
    {
        var game = Start(new Do(yes: how != "doesn't"));
        Deep(game);
        var bird = Foe(game, 1, 9, "Bird", keywords: "Flying");
        Foe(game);
        Mine(game, name: "Ours", keywords: "Flying");
        Say(game, "Choose", how == "no target" ? "" : "Bird");
        var it = Play(game, "Kraul Harpooner", "{1}{G}", settle: false);
        Top1(game);
        Assert.Equal("Bird", Offer(game, "Choose a target"));
        if (how == "target gone") game.MoveToZone(bird, Zone.Hand);
        Settle(game);
        Assert.Equal(($"{size} Reach", taken), (Is(game, it), Damage(game, it)));
        if (how != "target gone") Assert.Equal(dealt, Damage(game, bird));
        Turn(game, P1);
        Assert.Equal("3/2 Reach", Is(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Strongbox_Raider_exiles_two_cards_and_lets_you_play_one_until_the_end_of_your_next_turn(bool raid)
    {
        var game = Start();
        if (raid) Fight(game, [Mine(game)]);
        Combat(game, Step.Main2, []);
        var cards = Deck(game, "Ox:3 Elk:2");
        Say(game, "Choose", "Elk");
        Play(game, "Strongbox Raider", "{2}{R}{R}");
        if (!raid)
        {
            Assert.Equal("Library,Library", Zones(game, cards));
            return;
        }
        Assert.Equal("Exile,Exile", Zones(game, cards));
        Assert.Equal((false, true, false), (Playable(game, cards[0], "{3}"), Playable(game, cards[1], "{2}"), Playable(game, cards[1], "{1}")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((false, true), (Playable(game, cards[0], "{3}"), Playable(game, cards[1], "{2}")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Playable(game, cards[1], "{2}"));
    }

    [Fact]
    public void Eidolon_of_Astral_Winds_makes_your_creature_a_flying_4_4_for_the_turn()
    {
        var game = Start();
        var (mine, other) = (Mine(game), Mine(game, 7, 7, "Other"));
        Foe(game);
        Count(game, mine, "+1/+1", 1);
        Say(game, "Eidolon of Astral Winds", "Mine");
        var it = Play(game, "Eidolon of Astral Winds", "{2}{W}");
        Assert.Equal(("5/5 Flying; 7/7; 2/4 Vigilance", "Eidolon of Astral Winds,Mine,Other"), (Is(game, mine, other, it), Offer(game, "Eidolon of Astral Winds")));
        Say(game, "Eidolon of Astral Winds", "Other");
        Rite(game, P1);
        Assert.Equal("7/7", Is(game, other));
        Rite(game);
        Assert.Equal("4/4 Flying", Is(game, other));
        Turn(game, P1);
        Assert.Equal("3/3; 7/7", Is(game, mine, other));
    }

    [Theory]
    [InlineData(false, "4 damage", false, 16, "")]
    [InlineData(false, "look at", false, 20, "Elk")]
    [InlineData(true, "4 damage", false, 16, "Elk")]
    [InlineData(true, "4 damage", true, 16, "Elk")]
    public void Prophetic_Titan_does_one_or_with_delirium_both(bool delirium, string mode, bool graveGone, int life, string hand)
    {
        var game = Start();
        Deep(game);
        if (!delirium) game.MoveToZone(game.Find("Golem").Id, Zone.Exile);
        Deck(game, "Ox:3 Elk:2 Ape:6 Yak:1 Fifth:5");
        Say(game, "Choose a mode", mode);
        Say(game, "Choose a target", "P1");
        Say(game, "Choose", "Elk");
        Play(game, "Prophetic Titan", "{4}{U}{R}", settle: false);
        Top1(game);
        if (graveGone)
            foreach (var card in game.P0().Graveyard.ToList()) game.MoveToZone(card, Zone.Exile);
        Settle(game);
        Assert.Equal((life, hand, hand == "" ? "Ox" : "Fifth"), (Life(game, P1), HandOf(game), Tops(game, 1)));
        if (hand != "") Assert.Equal("Ape,Ox,Yak", Bottoms(game, 3));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(1)]
    public void Legion_Loyalist_gives_first_strike_trample_and_no_blocks_by_tokens(int others)
    {
        var game = Start();
        var it = Play(game, "Legion Loyalist", "{R}");
        var friends = new[] { Mine(game), Mine(game) };
        var (token, foe) = (Put(game, Creature("Token") with { IsToken = true }, P1), Foe(game));
        Declare(game, [it, .. friends.Take(others)]);
        var battalion = others == 2;
        Assert.Equal(battalion ? "1/1 FirstStrike,Haste,Trample; 2/2 FirstStrike,Trample; 2/2" : "1/1 Haste; 2/2; 2/2", Is(game, it, friends[0], foe));
        Assert.Equal(battalion ? "Foe" : "Foe,Token", string.Join(",", Blocks(game, (token, friends[0]), (foe, it)).Split(',').Order()));
        Turn(game, P1);
        Assert.Equal("1/1 Haste; 2/2", Is(game, it, friends[0]));
    }

    [Theory]
    [InlineData("{4}", 0)]
    [InlineData("{5}", 1)]
    public void Prismari_Apprentice_cant_be_blocked_and_grows_for_costly_spells(string cost, int counters)
    {
        var game = Start();
        var it = Play(game, "Prismari Apprentice", "{U}{R}");
        var (mine, foe) = (Mine(game), Foe(game));
        Spell(game, "{7}", by: P1);
        Spell(game, "{7}", "Artifact");
        Assert.Equal(0, Counters(game, it));
        Spell(game, cost);
        Assert.Equal(counters, Counters(game, it));
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        Turn(game, P1);
        Turn(game, P0, Step.Untap, Step.Main1);
        Declare(game, it, mine);
        Assert.Equal("Foe", Blocks(game, (foe, it)));
    }

    [Fact]
    public void Scythecat_Cub_puts_a_counter_and_the_second_time_in_a_turn_doubles_them()
    {
        var game = Start();
        var it = Play(game, "Scythecat Cub", "{1}{G}");
        var mine = Mine(game);
        Foe(game);
        Count(game, mine, "+1/+1", 3);
        Say(game, "Scythecat Cub", "Mine");
        PlayLand(game, "Forest");
        Field(game, P1);
        Assert.Equal((4, "Mine,Scythecat Cub"), (Counters(game, mine), Offer(game, "Scythecat Cub")));
        Field(game);
        Assert.Equal(8, Counters(game, mine));
        Field(game);
        Assert.Equal((9, "2/2 Trample"), (Counters(game, mine), Is(game, it)));
        Turn(game, P0);
        Field(game);
        Assert.Equal(10, Counters(game, mine));
    }

    [Fact]
    public void Venom_Connoisseur_gains_deathtouch_and_the_second_time_all_your_creatures_do()
    {
        var game = Start();
        var it = Play(game, "Venom Connoisseur", "{1}{G}");
        var (mine, foe) = (Mine(game), Foe(game));
        Settle(game);
        Turn(game, P0);
        Come(game, Bear, P1);
        Assert.Equal("2/2", Is(game, it));
        Come(game, Bear);
        Assert.Equal("2/2 Deathtouch; 2/2; 2/2", Is(game, it, mine, foe));
        Come(game, Bear);
        Assert.Equal("2/2 Deathtouch; 2/2 Deathtouch; 2/2", Is(game, it, mine, foe));
        Turn(game, P1);
        Assert.Equal("2/2; 2/2", Is(game, it, mine));
    }

    [Fact]
    public void Nissa_Leyline_Tamer_draws_for_each_land_and_the_first_time_finds_a_creature()
    {
        var game = Start();
        var it = Play(game, "Nissa, Leyline Tamer", "{3}{W}{U}{B}{R}");
        var cards = Deck(game, "Elk:2 Rune:1:Instant Mountain Ox:9 Yak:1 Ape:1");
        Field(game, P1);
        Assert.Equal(0, Hand(game));
        PlayLand(game, "Forest");
        Assert.Equal(("Elk", "Battlefield 0", "Yak", "Mountain,Rune", "5/5 Deathtouch,Vigilance"), (HandOf(game), On(game, cards[3]), Tops(game, 1), Bottoms(game, 2), Is(game, it)));
        Field(game);
        Assert.Equal(("Elk,Yak", "Ape"), (HandOf(game), Tops(game, 1)));
    }

    [Theory]
    [InlineData(2, "Elk", "Elk,Ape", "Ox", 0)]
    [InlineData(2, "", "Ape,Yak", "Elk,Ox", 0)]
    [InlineData(5, "Elk", "Sixth,Forest", "Ape,Fifth,Ox,Yak", 1)]
    public void Nael_Avizoa_Aeronaut_sorts_the_top_by_your_land_types_and_draws_with_all_five(int types, string keep, string top, string bottom, int drawn)
    {
        var game = Start();
        Ground(game, P0, [.. new[] { "Forest", "Mountain", "Island", "Swamp", "Plains" }.Take(types)]);
        Ground(game, P0, "Forest");
        Ground(game, P1, "Plains");
        var it = Play(game, "Nael, Avizoa Aeronaut", "{2}{G}{U}");
        Deck(game, "Ox:3 Elk:2 Ape:6 Yak:1 Fifth:5 Sixth:6");
        Say(game, "Choose", keep);
        Say(game, "on top", keep == "" ? "no" : keep);
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal("Ox", Tops(game, 1));
        Fight(game, [it]);
        Assert.Equal((top, bottom, drawn, "2/4 Flying"), (Tops(game, 2), Bottoms(game, bottom.Split(',').Length), Hand(game), Is(game, it)));
        if (drawn == 1) Assert.Equal(keep, HandOf(game));
    }

    [Theory]
    [InlineData("{4}", 0, 20)]
    [InlineData("{5}", 1, 20)]
    [InlineData("{9}", 1, 20)]
    [InlineData("{10}", 1, 10)]
    public void Zaffai_Thunder_Conductor_does_more_for_costlier_spells(string cost, int tokens, int life)
    {
        var game = Start();
        Play(game, "Zaffai, Thunder Conductor", "{2}{U}{R}");
        Spell(game, "{10}", by: P1);
        Spell(game, "{10}", "Artifact");
        Assert.Equal(("", 20), (Scried(game), Life(game, P1)));
        Spell(game, cost, "Sorcery");
        Assert.Equal(("1", tokens == 1 ? "4/4 Blue Red Creature Elemental" : "", $"20:{life}"), (Scried(game), Made(game), Lives(game)));
    }

    [Theory]
    [InlineData(3, "4/4 FirstStrike")]
    [InlineData(2, "3/3")]
    public void Strider_Ranger_of_the_North_strengthens_and_gives_first_strike_from_power_4(int size, string after)
    {
        var game = Start();
        var it = Play(game, "Strider, Ranger of the North", "{2}{R}{G}");
        var mine = Mine(game, size, size);
        Foe(game);
        Say(game, "Strider, Ranger of the North", "Mine");
        PlayLand(game, "Forest");
        Field(game, P1);
        Assert.Equal(($"{after}; 4/4", "Foe,Mine,Strider, Ranger of the North"), (Is(game, mine, it), Offer(game, "Strider, Ranger of the North")));
        Turn(game, P1);
        Assert.Equal($"{size}/{size}", Is(game, mine));
    }

    [Fact]
    public void Omnath_Locus_of_the_Roil_deals_damage_and_with_eight_lands_draws()
    {
        var game = Start();
        var friend = Mine(game, name: "Friend", type: "Elemental");
        Foe(game, type: "Elemental");
        Mine(game);
        Say(game, "Omnath, Locus of the Roil", "P1");
        var it = Play(game, "Omnath, Locus of the Roil", "{1}{G}{U}{R}");
        Assert.Equal("20:18", Lives(game));
        Say(game, "Omnath, Locus of the Roil", "Friend");
        Ground(game, P1, "Plains", "Plains");
        Ground(game, P0, "Forest", "Forest", "Forest", "Forest", "Forest", "Forest");
        game.CheckStateAndTriggers();
        // Six triggers wait, and there are six lands as they resolve.
        Settle(game);
        Assert.Equal(("6,0", 0, "Friend,Omnath, Locus of the Roil"), (Counted(game, "+1/+1", friend, it), Hand(game), Offer(game, "Omnath, Locus of the Roil")));
        PlayLand(game, "Forest");
        Assert.Equal((7, 0), (Counters(game, friend), Hand(game)));
        Field(game);
        Assert.Equal((8, 1), (Counters(game, friend), Hand(game)));
    }

    [Fact]
    public void Omnath_Locus_of_the_Roil_draws_nothing_if_its_target_is_gone()
    {
        var game = Start();
        Ground(game, P0, "Forest", "Forest", "Forest", "Forest", "Forest", "Forest", "Forest");
        Enter(game, "Omnath, Locus of the Roil");
        var friend = Mine(game, name: "Friend", type: "Elemental");
        Say(game, "Omnath, Locus of the Roil", "Friend");
        Put(game, "Forest");
        game.CheckStateAndTriggers();
        game.MoveToZone(friend, Zone.Graveyard);
        Settle(game);
        Assert.Equal(0, Hand(game));
    }

    [Theory]
    [InlineData(4, false, "1/1 Green Creature Insect", "Insect")]
    [InlineData(5, false, "1/1 Green Creature Insect", "Scute Swarm")]
    [InlineData(5, true, "1/1 Green Creature Insect", "Scute Swarm")]
    public void Scute_Swarm_makes_an_insect_or_with_six_lands_a_copy_of_itself(int lands, bool gone, string token, string name)
    {
        var game = Start();
        Ground(game, P0, [.. Enumerable.Repeat("Forest", lands)]);
        Ground(game, P1, "Plains", "Plains");
        var it = Play(game, "Scute Swarm", "{2}{G}");
        Count(game, it, "+1/+1", 1);
        Put(game, "Forest");
        game.CheckStateAndTriggers();
        if (gone) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((token, name), (Made(game), Tokens(game).Single().Card.Name));
        if (name != "Scute Swarm" || gone) return;
        Field(game);
        Assert.Equal(4, On(game, "Scute Swarm"));
    }

    /// <summary>What was counted as the ability resolved stays so, whatever changes later in the turn.</summary>
    [Theory]
    [InlineData("Strength from the Fallen", "{1}{G}", "4/4")]
    [InlineData("Chupacabra Echo", "{2}{B}{B}", "7/7")]
    [InlineData("Glister Bairn", "{2}{G}{U}{G}", "5/5")]
    [InlineData("Heartlash Cinder", "{1}{R}", "3/1")]
    [InlineData("Kraul Harpooner", "{1}{G}", "5/2")]
    public void Strength_Chupacabra_Glister_Heartlash_and_Kraul_Harpooner_count_once(string name, string mana, string size)
    {
        var game = Start();
        Deep(game);
        var (rite, red, mine, foe) = (Rite(game), Mine(game, name: "Red", cost: "{R}{R}"), Mine(game), Foe(game, 10, 10));
        Say(game, name, name == "Kraul Harpooner" ? "" : "Mine|Foe");
        if (name == "Glister Bairn") game.MoveToZone(red, Zone.Hand);
        var it = Play(game, name, mana);
        if (name == "Glister Bairn") Go(game, Step.BeginCombat);
        var on = name switch { "Chupacabra Echo" => foe, "Heartlash Cinder" or "Kraul Harpooner" => it, _ => mine };
        if (name == "Chupacabra Echo") Assert.Equal("7/7", PT(game, foe));
        foreach (var card in game.P0().Graveyard.ToList()) game.MoveToZone(card, Zone.Exile);
        foreach (var gone in new[] { rite, red }) game.MoveToZone(gone, Zone.Exile);
        Settle(game);
        Assert.Equal(name == "Heartlash Cinder" ? "4/1" : size, PT(game, on));
    }

    [Theory]
    [InlineData("Doomwake Giant", "1/1", "2/2")]
    [InlineData("Leonin Lightscribe", "3/3", "2/2")]
    [InlineData("Tajuru Beastmaster", "3/3", "2/2")]
    [InlineData("Flowerfoot Swordmaster", "3/2", "2/2")]
    public void Doomwake_Leonin_Tajuru_and_Flowerfoot_change_no_creature_that_comes_later(string name, string there, string later)
    {
        var game = Start();
        var whose = name == "Doomwake Giant" ? P1 : P0;
        var first = Put(game, Body("First", type: "Mouse"), whose);
        Enter(game, name);
        if (name == "Leonin Lightscribe") Spell(game, "{1}");
        if (name == "Flowerfoot Swordmaster") Aim(game, name);
        var second = Come(game, Body("Second", type: "Mouse"), whose);
        Assert.Equal($"{there} {later}", PTs(game, first, second));
    }

    [Fact]
    public void Osgood_Operation_Double_countered_still_leaves_its_copy()
    {
        var game = Start();
        var it = Play(game, "Osgood, Operation Double", "{2}{U}{U}", settle: false);
        game.CheckStateAndTriggers();
        Aim(game, "Osgood, Operation Double", P1, "Counterspell", "{U}{U}");
        Assert.Equal((Zone.Graveyard, "2/2 Blue Creature Alien Human Shapeshifter"), (In(game, it), Made(game)));
    }

    [Fact]
    public void Summoners_Egg_hatches_for_the_player_who_controlled_it()
    {
        var game = Start();
        var ogre = Held(game, Creature("Ogre", 5, 5));
        var it = Enter(game, "Summoner's Egg");
        Turn(game, P1);
        Aim(game, "Summoner's Egg", P1, "Act of Treason", "{2}{R}");
        Dies(game, it);
        Assert.Equal("Battlefield 1", On(game, ogre));
    }

    [Fact]
    public void Eternity_Vessel_gone_by_then_still_gives_the_life_its_counters_said()
    {
        var game = Start();
        var it = Enter(game, "Eternity Vessel");
        game.ChangeLife(P0, -9, "test");
        Put(game, "Forest");
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal("20:20", Lives(game));
    }

    [Theory]
    [InlineData("Cosi's Ravager", "20:19")]
    [InlineData("Lotleth Giant", "20:18")]
    public void Cosis_Ravager_and_Lotleth_Giant_deal_their_damage_though_gone(string name, string lives)
    {
        var game = Start();
        Deep(game);
        Say(game, name, "P1");
        var it = Put(game, name);
        if (name == "Cosi's Ravager") Put(game, "Forest");
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Exile);
        Settle(game);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Flowerfoot_Swordmaster_gone_before_its_offspring_resolves_still_has_it()
    {
        var game = Start();
        var it = As(game, "Flowerfoot Swordmaster", "{2}{W}", settle: false);
        Top1(game);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal("1/1 White Creature Mouse Soldier", Made(game));
    }

    [Theory]
    [InlineData("Rehearsed Debater")]
    [InlineData("Scolding Administrator")]
    [InlineData("Graduation Day")]
    [InlineData("Stirring Hopesinger")]
    public void Rehearsed_Debater_and_the_other_repartees_want_a_creature_not_a_creature_card(string name)
    {
        var game = Start();
        var dead = Grave(game, Creature("Dead"));
        var it = Enter(game, name);
        var mine = Mine(game);
        Say(game, name, "Mine");
        Aim(game, "Dead", spell: "Raise Dead", cost: "{B}");
        Assert.Equal((Zone.Hand, "2/2"), (In(game, dead), PT(game, mine)));
        if (name != "Graduation Day") Assert.Equal(0, Counters(game, it));
        if (name == "Rehearsed Debater") Assert.Equal("3/3", PT(game, it));
        Say(game, "Giant Growth", "Mine");
        As(game, "Giant Growth", "{G}", settle: false);
        Top1(game);
        Assert.Equal(name == "Rehearsed Debater" ? "4/4" : "3/3", PT(game, name is "Rehearsed Debater" or "Scolding Administrator" ? it : mine));
    }

    [Fact]
    public void Scolding_Administrator_killed_by_counters_leaves_those_too()
    {
        var game = Start();
        var it = Enter(game, "Scolding Administrator");
        var foe = Foe(game, 5, 5);
        Count(game, it, "+1/+1", 1);
        Say(game, "Scolding Administrator", "Foe");
        Count(game, it, "-1/-1", 3);
        Assert.Equal((Zone.Graveyard, "3/3"), (In(game, it), PT(game, foe)));
    }

    [Theory]
    [InlineData("Scythecat Cub")]
    [InlineData("Venom Connoisseur")]
    public void Scythecat_Cub_and_Venom_Connoisseur_count_each_ones_own_resolutions(string name)
    {
        var game = Start();
        var (one, two) = (Put(game, name), Put(game, name));
        Settle(game);
        Turn(game, P0);
        var mine = Mine(game);
        game.CheckStateAndTriggers();
        if (name == "Venom Connoisseur")
        {
            Settle(game);
            Assert.Equal("2/2 Deathtouch; 2/2 Deathtouch; 2/2", Is(game, one, two, mine));
            return;
        }
        Count(game, mine, "+1/+1", 5);
        Say(game, name, "Mine");
        Field(game);
        Assert.Equal(7, Counters(game, mine));
    }

    [Fact]
    public void Prismari_Apprentice_looks_at_the_mana_value_of_copies_and_of_x()
    {
        var game = Start();
        var it = Enter(game, "Prismari Apprentice");
        Spell(game, "{5}", settle: false);
        Say(game, "Twincast", "Trick");
        As(game, "Twincast", "{U}{U}");
        Assert.Equal(2, Counters(game, it));
        Aim(game, "P1", spell: "Fireball", cost: "{3}{R}");
        Assert.Equal(2, Counters(game, it));
        Aim(game, "P1", spell: "Fireball", cost: "{4}{R}");
        Assert.Equal((3, 13), (Counters(game, it), Life(game, P1)));
    }

    [Fact]
    public void Zaffai_Thunder_Conductor_looks_at_the_mana_value_of_copies_too()
    {
        var game = Start();
        Enter(game, "Zaffai, Thunder Conductor");
        Spell(game, "{10}", settle: false);
        Say(game, "Twincast", "Trick");
        As(game, "Twincast", "{U}{U}");
        Assert.Equal((0, 2, "1,1,1"), (Life(game, P1), Tokens(game).Count, Scried(game)));
    }

    [Fact]
    public void Nettle_Guard_is_a_target_of_a_copy_or_a_changed_target_too()
    {
        var game = Start();
        var (it, mine) = (Enter(game, "Nettle Guard"), Mine(game));
        Aim(game, "Mine", settle: false);
        Say(game, "Twincast", "Giant Growth");
        Say(game, "Giant Growth", "Nettle Guard");
        As(game, "Twincast", "{U}{U}");
        Assert.Equal("6/6 5/5", PTs(game, it, mine));
    }

    [Fact]
    public void Imperial_Ceratops_hurt_by_two_at_once_gains_life_once()
    {
        var game = Start();
        var it = Enter(game, "Imperial Ceratops");
        var (one, two) = (Foe(game), Foe(game));
        Fight(game, [it], (one, it), (two, it));
        Assert.Equal((22, 4), (Life(game), Damage(game, it)));
    }

    [Fact]
    public void Calcite_Snapper_hurt_and_switched_dies()
    {
        var game = Start();
        var it = Enter(game, "Calcite Snapper");
        Hit(game, Foe(game), it, 1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Field(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Setessan_Battle_Priest_counts_an_aura_and_a_spell_with_two_targets_once()
    {
        var game = Start();
        Enter(game, "Setessan Battle Priest");
        Mine(game);
        Aim(game, "Setessan Battle Priest", spell: "Holy Strength", cost: "{W}");
        Assert.Equal(22, Life(game));
        Aim(game, "Setessan Battle Priest|Mine", spell: "Seeds of Strength", cost: "{G}{W}");
        Assert.Equal(24, Life(game));
    }

    [Fact]
    public void Artisan_of_Forms_copied_while_it_is_a_copy_gives_its_ability_along()
    {
        var game = Start();
        Enter(game, "Artisan of Forms");
        Foe(game, 3, 5, "Ox", "Ox");
        Mine(game, 1, 4, "Elk", "Elk");
        Say(game, "Artisan of Forms", "Ox");
        Aim(game, "Artisan of Forms");
        game.MoveToZone(game.State.Battlefield.Single(x => x.Card.Name == "Ox" && x.Controller == P1).Id, Zone.Exile);
        Say(game, "Clone", "Ox");
        Say(game, "copy", "Ox");
        var clone = As(game, "Clone", "{3}{U}");
        Assert.Equal("3/5", PT(game, clone));
        game.MoveToZone(game.State.Battlefield.First(x => x.Card.Name == "Ox" && x.Id != clone).Id, Zone.Exile);
        Say(game, "Ox", "Elk");
        Aim(game, "Ox");
        Assert.Equal("4/7", PT(game, clone));
    }

    [Fact]
    public void Roil_Elemental_taken_before_its_ability_resolves_gains_nothing()
    {
        var game = Start();
        var it = Enter(game, "Roil Elemental");
        var foe = Foe(game);
        Say(game, "Roil Elemental", "Foe");
        Put(game, "Forest");
        game.CheckStateAndTriggers();
        game.Emit(new ControlChanged(it, P1));
        Settle(game);
        Assert.Equal("Battlefield 1", On(game, foe));
    }

    [Fact]
    public void Ranging_Raptors_finds_nothing_and_goes_on()
    {
        var game = Start();
        var it = Enter(game, "Ranging Raptors");
        foreach (var card in game.P0().Library.ToList()) game.MoveToZone(card, Zone.Exile);
        Deck(game, "Ox:3 Tundra");
        Hit(game, Foe(game), it, 1);
        Assert.Equal((2, 0), (Library(game), game.State.Battlefield.Count(x => x.Controller == P0 && x.Id != it)));
    }

    [Fact]
    public void Strongbox_Raider_lets_you_play_a_land_it_exiled()
    {
        var game = Start();
        Fight(game, [Mine(game)]);
        Combat(game, Step.Main2, []);
        var cards = Deck(game, "Island Mountain");
        Say(game, "Choose", "Mountain");
        Enter(game, "Strongbox Raider");
        Assert.Equal((false, true), (Playable(game, cards[0]), Playable(game, cards[1])));
        Land(game, cards[1]);
        Assert.Equal("Battlefield 0", On(game, cards[1]));
    }

    [Fact]
    public void Nissa_Leyline_Tamer_without_a_creature_in_the_library_reveals_it_all()
    {
        var game = Start();
        Enter(game, "Nissa, Leyline Tamer");
        Deck(game, "Elk:2 Rune:1:Instant");
        Field(game);
        Assert.Equal(("Elk", 41), (HandOf(game), Library(game)));
    }

    [Fact]
    public void Mindreaver_reads_the_names_of_cards_exiled_in_two_turns()
    {
        var game = Start();
        var it = Enter(game, "Mindreaver");
        Deck(game, "Shock Ox:3 Elk:2 Murder Yak:1 Ape:1", P1);
        Say(game, "Mindreaver", "P1");
        Aim(game, "Mindreaver");
        Turn(game, P0);
        Aim(game, "Mindreaver");
        Assert.Equal(6, game.P1().Exile.Count);
        foreach (var (spell, cost) in new[] { ("Shock", "{R}"), ("Murder", "{1}{B}{B}") })
        {
            Aim(game, "Mindreaver", P1, spell, cost, settle: false);
            Assert.True(Offered(game, it, "{U}{U}"));
            game.MoveToZone(game.Find(spell, Zone.Stack).Id, Zone.Graveyard);
            Settle(game);
        }
    }

    [Fact]
    public void Evolution_Sage_gives_another_of_each_kind_a_player_has()
    {
        var game = Start();
        Enter(game, "Evolution Sage");
        Venom(game, P1, 2);
        game.Emit(new EnergyChanged(P1, 3));
        Say(game, "Proliferate", "P1");
        Field(game);
        Assert.Equal((3, 4), (game.P1().Poison, game.P1().Energy));
    }

    [Fact]
    public void Anthousa_Setessan_Hero_leaves_a_land_that_came_this_turn_summoning_sick()
    {
        var game = Start();
        Enter(game, "Anthousa, Setessan Hero");
        var old = Put(game, "Forest");
        Say(game, "Anthousa, Setessan Hero", "Forest|Island");
        Say(game, "Giant Growth", "Anthousa, Setessan Hero");
        var (growth, land) = (Held(game, "Giant Growth"), Held(game, "Island"));
        game.MoveToZone(land, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal("U", TapsFor(game, land));
        As(game, growth, "{G}");
        Assert.Equal(("2/2", "", "G"), (PT(game, land), TapsFor(game, land), TapsFor(game, old)));
    }

    [Fact]
    public void Oreskos_Sun_Guide_untapped_by_the_player_who_takes_it_gains_life_for_them()
    {
        var game = Start();
        var it = Enter(game, "Oreskos Sun Guide");
        Tire(game, it);
        Turn(game, P1);
        Aim(game, "Oreskos Sun Guide", P1, "Act of Treason", "{2}{R}");
        Assert.Equal(("20:22", false), (Lives(game), Tapped(game, it)));
    }

    [Fact]
    public void Jeskai_Devotee_counts_the_spells_of_the_opponents_turn_too()
    {
        var game = Start();
        var it = Enter(game, "Jeskai Devotee");
        Spell(game, "{1}");
        Turn(game, P1);
        Spell(game, "{1}");
        Assert.Equal("2/2", PT(game, it));
        Spell(game, "{1}");
        Assert.Equal("3/3", PT(game, it));
    }

    [Theory]
    [InlineData("Boros Mastiff")]
    [InlineData("Makeshift Battalion")]
    public void Boros_Mastiff_and_Makeshift_Battalion_triggered_dont_mind_who_still_attacks(string name)
    {
        var game = Start();
        var (it, one, two) = (Enter(game, name), Mine(game), Mine(game));
        Charge(game, it, one, two);
        game.MoveToZone(one, Zone.Graveyard);
        game.MoveToZone(two, Zone.Graveyard);
        Settle(game);
        Assert.Equal(name == "Boros Mastiff" ? "2/2 Lifelink" : "4/3", Is(game, it));
    }

    [Fact]
    public void Kraul_Harpooner_gone_by_then_fights_nothing()
    {
        var game = Start();
        var bird = Foe(game, 1, 9, "Bird", keywords: "Flying");
        var it = Put(game, "Kraul Harpooner");
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(0, Damage(game, bird));
    }

    [Theory]
    [InlineData("Fireball", 1)]
    [InlineData("Fire // Ice", 4)]
    public void Pain_Seer_counts_x_as_0_and_both_halves(string card, int lost)
    {
        var game = Start();
        var it = Enter(game, "Pain Seer");
        Top(game, card);
        Awake(game, it);
        Assert.Equal((20 - lost, 1), (Life(game), Hand(game)));
    }

    [Fact]
    public void Radiant_Epicure_entering_as_a_copy_counts_the_mana_of_the_spell_it_was()
    {
        var game = Start();
        As(game, "Radiant Epicure", "{W}{U}{R}{G}{B}");
        Say(game, "cop", "Radiant Epicure");
        As(game, "Clone", "{3}{U}");
        Assert.Equal((2, "26:14"), (On(game, "Radiant Epicure"), Lives(game)));
    }

    [Fact]
    public void Trapjaw_Tyrant_keeps_each_creature_it_exiled_until_it_leaves()
    {
        var game = Start();
        var it = Enter(game, "Trapjaw Tyrant");
        var (one, two, mine) = (Foe(game), Foe(game, name: "Two"), Mine(game));
        Hit(game, mine, it, 1);
        Hit(game, mine, it, 1);
        Assert.Equal("Exile,Exile", Zones(game, one, two));
        Dies(game, it);
        Assert.Equal("Battlefield,Battlefield", Zones(game, one, two));
    }

    [Fact]
    public void Summoners_Egg_returned_to_the_hand_leaves_the_card_exiled()
    {
        var game = Start();
        var ogre = Held(game, Creature("Ogre", 5, 5));
        var it = Enter(game, "Summoner's Egg");
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Say(game, "Summoner's Egg", "no");
        game.MoveToZone(it, Zone.Battlefield);
        Settle(game);
        Dies(game, it);
        Assert.Equal((Zone.Exile, true), (In(game, ogre), game.State.Object(ogre).FaceDown));
    }
}
