using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 080: "you may …. If you do, …", where a card, a life or a control is had for what was sacrificed, discarded, paid or returned.</summary>
public sealed class Parcel080Tests : CardPlay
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

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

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

    static void Unmask(Game game, ObjectId id, string mana)
    {
        foreach (var less in TooLittle(mana))
        {
            Pool(game, less);
            game.Emit(new PriorityGiven(P0));
            Assert.Empty(game.LegalActions(P0).OfType<TurnFaceUp>());
        }
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == id), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
    }

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Emerge" or "Disguise" or "Mayhem" or "Mutate" or "Backup" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle")).Order());

    /// <summary>"4/4 Flying,Trample": size and every keyword but those that say how it is cast or cycled.</summary>
    static string Is(Game game, params ObjectId[] ids) => string.Join("; ", ids.Select(x => $"{PT(game, x)} {Kw(game, x)}".Trim()));

    static string Turned(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? "T" : "U"));

    static string Counted(Game game, string kind, params ObjectId[] ids) => string.Join(",", ids.Select(x => Counters(game, x, kind)));

    static void Top1(Game game)
    {
        game.CheckStateAndTriggers();
        ResolveTop(game);
    }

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

    /// <summary>The next turn of player 0, untapped.</summary>
    static void Fresh(Game game) => Turn(game, P0, Step.Untap, Step.Main1);

    static ObjectId Junk(Game game, PlayerId? of = null, string name = "Junk") => Held(game, Trick(name: name), of);

    /// <summary>What has triggered waits on the stack while this happens, and then resolves.</summary>
    static void Before(Game game, Action happens)
    {
        game.CheckStateAndTriggers();
        Assert.NotEmpty(game.State.Stack);
        happens();
        Settle(game);
    }

    static void Smite(Game game, ObjectId source) => game.DealDamage(source, TargetRef.Of(P1), Now(game, source).Power, true);

    static void Bounce(Game game, ObjectId id) => game.MoveToZone(id, Zone.Hand);

    /// <summary>Attacks and isn't blocked, or is, as far as the declaration of blockers and what it triggers.</summary>
    static void Charge(Game game, ObjectId attacker, params ObjectId[] blockers)
    {
        Declare(game, attacker);
        Blocks(game, [.. blockers.Select(x => (x, attacker))]);
    }

    /// <summary>The next coin comes up as told.</summary>
    static void Toss(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next();
    }

    static void Lands(Game game, string name, int count, PlayerId? of = null)
    {
        for (var i = 0; i < count; i++) Put(game, name, of);
    }

    static void Tap(Game game, ObjectId id)
    {
        game.Emit(new Tapped(id));
        Settle(game);
    }

    static ObjectId Dwarf(Game game, string type, PlayerId? of = null) => Come(game, type == "Equipment" ? Thing("Gear", "{1}", "Artifact") with { Subtypes = ["Equipment"] } : type is "Artifact" or "Enchantment" ? Thing("Goods", "{1}", type) : Body("Comer", type: type), of);

    [Theory]
    [InlineData(true, "4/2 Haste", Zone.Graveyard)]
    [InlineData(false, "2/2", Zone.Battlefield)]
    public void Hazorets_Favor_lends_strength_for_a_turn_and_takes_the_creature(bool yes, string looks, Zone after)
    {
        var game = Start(new Do("Mine", yes: yes));
        Play(game, "Hazoret's Favor", "{2}{R}");
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        Go(game, Step.BeginCombat);
        Assert.Equal((looks, "Mine,Other"), (Is(game, mine), Offer(game)));
        Go(game, Step.End);
        Assert.Equal((after, Zone.Battlefield), (In(game, mine), In(game, other)));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("2/2; 2/2", Is(game, other, foe));
    }

    [Theory]
    [InlineData("A|B", "Graveyard,Graveyard,Battlefield")]
    [InlineData("nobody", "Battlefield,Battlefield,Battlefield")]
    public void Deadly_Designs_strikes_two_at_five_plots_whoever_made_them(string wants, string zones)
    {
        var game = Start(new Do(wants, few: wants == "nobody"));
        var it = Play(game, "Deadly Designs", "{1}{B}");
        ObjectId[] creatures = [Mine(game, name: "A"), Foe(game, name: "B"), Foe(game, name: "C")];
        Stone(game, P1);
        for (var i = 1; i <= 4; i++)
        {
            Pay(game, it, "{2}", by: i % 2 == 0 ? P0 : P1);
            Assert.Equal((i, Zone.Battlefield), (Counters(game, it, "plot"), In(game, it)));
        }
        Pay(game, it, "{2}", by: P1);
        Assert.Equal((Zone.Graveyard, zones, "A,B,C"), (In(game, it), Zones(game, creatures), Offer(game)));
    }

    [Fact]
    public void Deadly_Designs_gone_before_its_last_ability_destroys_nothing()
    {
        var game = Start();
        var it = Put(game, "Deadly Designs");
        var foe = Foe(game);
        game.Emit(new CountersChanged(it, "plot", 5));
        Before(game, () => Bounce(game, it));
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData(true, "Graveyard,Graveyard,Battlefield")]
    [InlineData(false, "Battlefield,Battlefield,Battlefield")]
    public void Blind_Zealot_may_be_sacrificed_to_destroy_a_creature_of_the_player_it_hit(bool yes, string zones)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Blind Zealot", "{1}{B}{B}");
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.True(Has(game, it, "Intimidate"));
        Fight(game, [it], (foe, it));
        Assert.Equal((18, zones, "Foe"), (Life(game, P1), Zones(game, it, foe, mine), Offer(game)));
    }

    [Fact]
    public void Blind_Zealot_gone_in_response_destroys_nothing()
    {
        var game = Start();
        var (it, foe) = (Put(game, "Blind Zealot"), Foe(game));
        Smite(game, it);
        Before(game, () => Bounce(game, it));
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData(true, "Graveyard,Graveyard,Battlefield", "2/2")]
    [InlineData(false, "Battlefield,Battlefield,Battlefield", "3/3")]
    public void Flamespeakers_Will_may_be_sacrificed_to_destroy_an_artifact(bool yes, string zones, string size)
    {
        var game = Start(new Do("Theirs|Mine", yes: yes));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Flamespeaker's Will", "{R}");
        Assert.Equal(("Mine", "3/3; 2/2"), (Offer(game), Is(game, mine, foe)));
        var (theirs, own) = (Stone(game, P1, "Theirs"), Stone(game, name: "Own"));
        Fight(game, [mine]);
        Assert.Equal((17, zones, size, "Own,Theirs"), (Life(game, P1), Zones(game, it, theirs, own), PT(game, mine), Offer(game)));
    }

    [Fact]
    public void Flamespeakers_Will_gone_in_response_destroys_nothing_and_falls_off_a_creature_taken()
    {
        var game = Start();
        var (mine, stone) = (Mine(game), Stone(game, P1));
        var it = Wear(game, "Flamespeaker's Will", mine);
        Smite(game, mine);
        Before(game, () => Bounce(game, it));
        Assert.Equal(Zone.Battlefield, In(game, stone));
        it = Wear(game, "Flamespeaker's Will", mine);
        game.Emit(new ControlChanged(mine, P1));
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Nicol Bolas, Planeswalker", "{4}{U}{B}{B}{R}", true, "Graveyard,Graveyard")]
    [InlineData("Nicol Bolas, Planeswalker", "{4}{U}{B}{B}{R}", false, "Battlefield,Battlefield")]
    [InlineData("Jace Beleren", "{1}{U}{U}", true, "Battlefield,Battlefield")]
    public void Wasp_of_the_Bitter_End_dies_for_Bolas_and_takes_one_along(string spell, string mana, bool yes, string zones)
    {
        var game = Start(new Do("Foe", yes: yes));
        var it = Play(game, "Wasp of the Bitter End", "{1}{B}");
        var foe = Foe(game);
        Assert.True(Has(game, it, "Flying"));
        var cast = As(game, spell, mana, settle: false);
        game.CheckStateAndTriggers();
        if (spell != "Jace Beleren") ResolveTop(game);
        Assert.Equal((Zone.Stack, zones), (In(game, cast), Zones(game, it, foe)));
    }

    [Fact]
    public void Plague_Boiler_gathers_three_counters_and_sweeps_the_board()
    {
        var game = Start();
        var it = Play(game, "Plague Boiler", "{3}");
        ObjectId[] things = [Mine(game), Foe(game), Stone(game), Charm(game, P1)];
        var land = Put(game, "Forest");
        Tire(game, land);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "plague"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(1, Counters(game, it, "plague"));
        Say(game, "", "put");
        Pay(game, it, "{1}{B}{G}");
        Assert.Equal(2, Counters(game, it, "plague"));
        Say(game, "", "remove");
        Pay(game, it, "{1}{B}{G}");
        Assert.Equal(1, Counters(game, it, "plague"));
        Say(game, "", "put");
        Pay(game, it, "{1}{B}{G}");
        Assert.Equal((2, "Battlefield,Battlefield,Battlefield,Battlefield"), (Counters(game, it, "plague"), Zones(game, things)));
        Turn(game, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, "Graveyard,Graveyard,Graveyard,Graveyard", Zone.Battlefield), (In(game, it), Zones(game, things), In(game, land)));
    }

    [Fact]
    public void Plague_Boiler_gone_in_response_destroys_nothing()
    {
        var game = Start();
        var (it, foe) = (Put(game, "Plague Boiler"), Foe(game));
        game.Emit(new CountersChanged(it, "plague", 4));
        Before(game, () => Bounce(game, it));
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData(true, "Battlefield,Graveyard")]
    [InlineData(false, "Battlefield,Battlefield")]
    public void Creepy_Doll_destroys_what_it_hits_on_a_won_flip(bool won, string zones)
    {
        var game = Start();
        var it = Play(game, "Creepy Doll", "{5}");
        var foe = Foe(game, 5, 5);
        Toss(game, won);
        Fight(game, [it], (foe, it));
        Assert.Equal((zones, 20), (Zones(game, it, foe), Life(game, P1)));
        var flips = game.Log.OfType<Core.ChoiceMade>().Count(x => x.Prompt == "flip");
        Fresh(game);
        Fight(game, [it]);
        Assert.Equal((1, 1, 19), (flips, game.Log.OfType<Core.ChoiceMade>().Count(x => x.Prompt == "flip"), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, false, "Graveyard,Graveyard,Graveyard")]
    [InlineData(false, false, "Battlefield,Battlefield,Battlefield")]
    [InlineData(true, true, "Graveyard,Battlefield,Battlefield")]
    public void Goblin_Grenadiers_unblocked_may_take_a_creature_and_a_land(bool yes, bool blocked, string zones)
    {
        var game = Start(new Do("Foe|Plains", yes: yes));
        var it = Play(game, "Goblin Grenadiers", "{3}{R}");
        var (foe, land, wall) = (Foe(game), Put(game, "Plains", P1), Foe(game, 3, 3, "Wall"));
        Charge(game, it, blocked ? [wall] : []);
        if (blocked) Strike(game);
        Assert.Equal((zones, Zone.Battlefield), (Zones(game, it, foe, land), In(game, wall)));
    }

    [Theory]
    [InlineData("{1}{B}", true, 1)]
    [InlineData("{1}{B}", false, 0)]
    [InlineData("{B}", true, 0)]
    public void Insidious_Bookworms_dying_makes_a_player_discard_at_random(string mana, bool yes, int discarded)
    {
        var game = Start(new Do("P1", yes: yes));
        var it = Play(game, "Insidious Bookworms", "{B}");
        Junk(game, P1);
        Junk(game, P1, "Other");
        Pool(game, mana);
        Dies(game, it);
        Assert.Equal((2 - discarded, $"0-{discarded}", 0, "P0,P1"), (Hand(game, P1), Flow(game, P1), Times(game, "discard", P1), Offer(game)));
        Assert.Equal(discarded == 1 ? 0 : Symbols(mana).Count, game.P0().Pool.Total);
    }

    [Theory]
    [InlineData(true, false, Zone.Graveyard, 1)]
    [InlineData(false, false, Zone.Battlefield, 4)]
    [InlineData(true, true, Zone.Battlefield, 4)]
    public void Dauthi_Mindripper_unblocked_may_cost_the_defender_three_cards(bool yes, bool blocked, Zone zone, int held)
    {
        var game = Start(new Do(yes: yes), new Do("B|C|D"));
        var it = Play(game, "Dauthi Mindripper", "{3}{B}");
        var (plain, shade) = (Foe(game), Foe(game, 0, 3, "Shade", keywords: "Shadow"));
        foreach (var name in new[] { "A", "B", "C", "D" }) Junk(game, P1, name);
        Charge(game, it, blocked ? [plain, shade] : [plain]);
        Assert.Equal((zone, held, 0), (In(game, it), Hand(game, P1), Hand(game)));
        Assert.Equal(held == 1 ? "B,C,D" : "", GraveOf(game, P1));
    }

    [Theory]
    [InlineData(true, 1, 0, 1)]
    [InlineData(false, 1, 1, 2)]
    [InlineData(true, 0, 0, 2)]
    public void Green_Goblin_trades_a_card_for_each_opponents(bool yes, int held, int left, int theirs)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Green Goblin, Back for More", "{3}{B}{B}");
        Assert.Equal("4/4 Flying,Menace", Is(game, it));
        for (var i = 0; i < held; i++) Junk(game);
        Junk(game, P1);
        Junk(game, P1);
        Go(game, Step.BeginCombat);
        Assert.Equal((left, theirs), (Hand(game), Hand(game, P1)));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal((left, theirs), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Green_Goblin_comes_back_by_mayhem_in_the_turn_it_was_discarded()
    {
        var game = Start();
        var old = Grave(game, "Green Goblin, Back for More");
        var it = Held(game, "Green Goblin, Back for More");
        game.Discard(P0, it);
        Settle(game);
        Assert.False(For(game, old, "{3}{B}{B}"));
        foreach (var less in TooLittle("{3}{B}{B}")) Assert.False(For(game, it, less, "with mayhem"));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Assert.False(For(game, it, "{3}{B}{B}", "with mayhem"));
        game.Emit(new StepBegan(Step.Main1, P0));
        As(game, it, "{3}{B}{B}", "with mayhem");
        Assert.Equal(Zone.Battlefield, In(game, it));
        var second = Held(game, "Green Goblin, Back for More");
        game.Discard(P0, second);
        Turn(game, P0);
        Assert.False(For(game, second, "{3}{B}{B}"));
    }

    [Theory]
    [InlineData(true, "Dream Seizer", "2/1 Flying; 2/2", 1)]
    [InlineData(true, "Mine", "3/2 Flying; 1/1", 1)]
    [InlineData(false, "Mine", "3/2 Flying; 2/2", 2)]
    public void Dream_Seizer_blights_for_an_opponents_card(bool yes, string who, string all, int theirs)
    {
        var game = Start(new Do(who, yes: yes));
        var (mine, foe) = (Mine(game), Foe(game));
        Junk(game, P1);
        Junk(game, P1);
        var it = Play(game, "Dream Seizer", "{3}{B}");
        Assert.Equal((all, "2/2", theirs), (Is(game, it, mine), PT(game, foe), Hand(game, P1)));
    }

    [Fact]
    public void Dream_Seizer_with_no_creature_left_to_blight_costs_nothing()
    {
        var game = Start();
        Junk(game, P1);
        var it = Put(game, "Dream Seizer");
        Before(game, () => Bounce(game, it));
        Assert.Equal(1, Hand(game, P1));
    }

    [Theory]
    [InlineData("{B}", true, "Junk")]
    [InlineData("{B}", false, "")]
    [InlineData("{1}", true, "")]
    public void Drainpipe_Vermin_dying_makes_a_player_discard_their_choice(string mana, bool yes, string gone)
    {
        var game = Start(new Do("P1", yes: yes), new Do("Junk"));
        var it = Play(game, "Drainpipe Vermin", "{B}");
        Junk(game, P1, "Good");
        Junk(game, P1);
        Pool(game, mana);
        Dies(game, it);
        Assert.Equal((gone, "P0,P1"), (GraveOf(game, P1), Offer(game)));
    }

    [Fact]
    public void Titan_of_Littjara_draws_for_each_creature_of_its_types()
    {
        var game = Start(new Do("Junk", says: "Bear"));
        Mine(game);
        Mine(game, name: "Both", type: "Bear Illusion");
        Mine(game, name: "Shade", type: "Illusion");
        Mine(game, name: "Elf", type: "Elf");
        Foe(game);
        Junk(game);
        var it = Play(game, "Titan of Littjara", "{4}{U}{U}");
        Assert.Equal(("6/6 Blue Creature Bear Illusion", "3-1", "Junk", 3), (Looks(game, it), Flow(game), GraveOf(game), Hand(game)));
        Declare(game, it);
        Assert.Equal("6-2", Flow(game));
        Say(game, "", "no");
        Fresh(game);
        Declare(game, it);
        Assert.Equal("6-2", Flow(game));
    }

    [Theory]
    [InlineData(true, "2-1")]
    [InlineData(false, "0-0")]
    public void Katara_learns_from_spells_in_an_opponents_turn_and_draws_as_she_attacks(bool yes, string flow)
    {
        var game = Start(new Do("Junk", yes: yes));
        var it = Play(game, "Katara, Waterbending Master", "{1}{U}");
        int Experience() => game.P0().CountersOf("experience");
        Spell(game, "{1}");
        Assert.Equal(0, Experience());
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        Assert.Equal(0, Experience());
        Spell(game, "{1}");
        Spell(game, "{2}");
        Assert.Equal((2, 0), (Experience(), game.P1().CountersOf("experience")));
        Turn(game, P0);
        Junk(game);
        Declare(game, it);
        Assert.Equal((flow, yes, 2), (Flow(game), GraveOf(game).Contains("Junk"), Experience()));
    }

    [Theory]
    [InlineData("{3}", "Artifact", true, "3-2")]
    [InlineData("{1}{U}", "Instant", true, "2-2")]
    [InlineData("{3}", "Artifact", false, "0-0")]
    [InlineData("{3}", "Creature", true, "0-0")]
    public void Uncover_the_Moon_Letters_draws_the_mana_spent(string mana, string type, bool yes, string flow)
    {
        var game = Start(new Do("Junk", yes: yes));
        Play(game, "Uncover the Moon-Letters", "{3}{U}");
        Spell(game, "{2}", by: P1);
        Junk(game);
        Junk(game);
        Spell(game, mana, type);
        Assert.Equal(flow, Flow(game));
    }

    [Fact]
    public void Uncover_the_Moon_Letters_counts_what_was_spent_not_the_mana_value()
    {
        var game = Start();
        Play(game, "Uncover the Moon-Letters", "{3}{U}");
        var thought = Grave(game, "Think Twice");
        As(game, thought, "{2}{U}", "with flashback", settle: false);
        Top1(game);
        Assert.Equal((Zone.Stack, "3-2"), (In(game, thought), Flow(game)));
    }

    [Fact]
    public void Champion_of_Wits_draws_its_power_and_discards_two()
    {
        var game = Start(new Do("Junk|Other"));
        Junk(game);
        Junk(game, name: "Other");
        var it = Play(game, "Champion of Wits", "{2}{U}");
        Assert.Equal(("2-2", "Junk,Other", "2/1"), (Flow(game), GraveOf(game), PT(game, it)));
        var second = Put(game, "Champion of Wits");
        Before(game, () =>
        {
            game.Emit(new CountersChanged(second, "+1/+1", 3));
            Bounce(game, second);
        });
        Assert.Equal("7-4", Flow(game));
        Say(game, "", "no");
        Play(game, "Champion of Wits", "{2}{U}");
        Assert.Equal("7-4", Flow(game));
    }

    [Fact]
    public void Champion_of_Wits_eternalized_draws_four()
    {
        var game = Start();
        var it = Grave(game, "Champion of Wits");
        OnlyAsASorcery(game, it, "{5}{U}{U}");
        Pay(game, it, "{5}{U}{U}");
        Assert.Equal((Zone.Exile, "4/4 Black Creature Snake Wizard Zombie", "4-2"), (In(game, it), Made(game), Flow(game)));
    }

    [Fact]
    public void Projektor_Inspector_loots_for_detectives_entering_or_turned_up()
    {
        var game = Start();
        Play(game, "Projektor Inspector", "{2}{U}");
        Assert.Equal("1-1", Flow(game));
        Come(game, Body("Sleuth", type: "Detective"));
        Assert.Equal("2-2", Flow(game));
        Come(game, Body("Sleuth", type: "Detective"), P1);
        Come(game, Bear);
        Assert.Equal("2-2", Flow(game));
        var spy = Way(game, "Mistway Spy", "{3}", "face down");
        Assert.Equal("2-2", Flow(game));
        Unmask(game, spy, "{1}{U}");
        Assert.Equal("3-3", Flow(game));
        Say(game, "", "no");
        Come(game, Body("Sleuth", type: "Detective"));
        Assert.Equal("3-3", Flow(game));
    }

    [Theory]
    [InlineData(true, "1-1", "2-2")]
    [InlineData(false, "0-0", "0-0")]
    public void Stadium_Tidalmage_loots_as_it_enters_and_attacks(bool yes, string first, string then)
    {
        var game = Start(new Do("Junk", yes: yes));
        Junk(game);
        var it = Play(game, "Stadium Tidalmage", "{2}{U}{R}");
        Assert.Equal((first, yes ? "Junk" : ""), (Flow(game), GraveOf(game)));
        Declare(game, it);
        Assert.Equal(then, Flow(game));
    }

    [Theory]
    [InlineData(true, "2-1")]
    [InlineData(false, "0-0")]
    public void Mask_of_Memory_draws_two_and_discards_one(bool yes, string flow)
    {
        var game = Start(new Do("Mine", yes: yes));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Mask of Memory", "{2}");
        OnlyAsASorcery(game, it, "{1}", "equip");
        Pay(game, it, "{1}", "equip");
        Assert.Equal(("Mine", (ObjectId?)mine), (Offer(game), game.State.Object(it).AttachedTo));
        Fight(game, [mine], (foe, mine));
        Assert.Equal("0-0", Flow(game));
        var (wearer, other) = (Mine(game, name: "Wearer"), Mine(game, name: "Plain"));
        Fight(game, [other]);
        Assert.Equal("0-0", Flow(game));
        game.Emit(new Attached(it, wearer));
        Fresh(game);
        Fight(game, [wearer]);
        Assert.Equal(flow, Flow(game));
    }

    [Fact]
    public void Surge_Mare_loots_for_any_damage_to_an_opponent_and_slips_past_green()
    {
        var game = Start();
        var it = Play(game, "Surge Mare", "{U}{U}");
        var (green, blue) = (Foe(game), Foe(game, name: "Blue", cost: "{U}"));
        Pay(game, it, "{1}{U}");
        Assert.Equal("2/3", PT(game, it));
        Declare(game, it);
        Assert.Equal("", Blocks(game, (green, it)));
        Strike(game);
        Assert.Equal((18, "1-1"), (Life(game, P1), Flow(game)));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal("2-2", Flow(game));
        Hit(game, it, P0, 1, combat: false);
        Hit(game, it, blue, 1);
        Assert.Equal("2-2", Flow(game));
        Fresh(game);
        Assert.Equal("0/5", PT(game, it));
        Declare(game, it);
        Assert.Equal("Blue", Blocks(game, (blue, it)));
    }

    [Fact]
    public void Murder_of_Crows_loots_for_every_other_creature_dying()
    {
        var game = Start(new Do("Junk"));
        Junk(game);
        var it = Play(game, "Murder of Crows", "{3}{U}{U}");
        Assert.Equal("4/4 Flying", Is(game, it));
        Dies(game, Mine(game));
        Assert.Equal(("1-1", "Junk,Mine"), (Flow(game), GraveOf(game)));
        Dies(game, Foe(game));
        Assert.Equal("2-2", Flow(game));
        Dies(game, Stone(game));
        Dies(game, it);
        Assert.Equal("2-2", Flow(game));
        Put(game, "Murder of Crows");
        Say(game, "", "no");
        Dies(game, Foe(game));
        Assert.Equal("2-2", Flow(game));
    }

    [Theory]
    [InlineData(true, "1-1")]
    [InlineData(false, "0-0")]
    public void Salvage_Drone_ingests_and_loots_as_it_dies(bool yes, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Salvage Drone", "{U}");
        Assert.Equal("1/1 Colorless Creature Drone Eldrazi", Looks(game, it));
        var top = Top(game, "Island", P1);
        Fight(game, [it]);
        Assert.Equal((Zone.Exile, 40), (In(game, top), Library(game, P1)));
        Dies(game, it);
        Assert.Equal(flow, Flow(game));
    }

    [Theory]
    [InlineData("Rook Turret", "{3}{U}", "3/3 Flying", "Artifact", "0-0", "Enchantment")]
    [InlineData("Skyswimmer Koi", "{3}{U}", "3/3 Flying", "Artifact", "0-0", "Enchantment")]
    [InlineData("Transplant Theorist", "{3}{U}", "2/4", "Artifact", "1-1", "Enchantment")]
    [InlineData("Sage of the Falls", "{4}{U}", "2/5", "Elf", "1-1", "Human")]
    public void Rook_Turret_Skyswimmer_Koi_Transplant_Theorist_and_Sage_of_the_Falls_loot_for_what_enters(string card, string mana, string looks, string type, string self, string not)
    {
        var game = Start(new Do("Junk"));
        Junk(game);
        var it = Play(game, card, mana);
        Assert.Equal((looks, self), (Is(game, it), Flow(game)));
        var before = self == "1-1" ? 1 : 0;
        Dwarf(game, type);
        Assert.Equal(($"{before + 1}-{before + 1}", "Junk"), (Flow(game), GraveOf(game).Split(',')[^1]));
        Dwarf(game, type, P1);
        Dwarf(game, not);
        Say(game, "", "no");
        Dwarf(game, type);
        Assert.Equal($"{before + 1}-{before + 1}", Flow(game));
    }

    [Fact]
    public void Transplant_Theorist_puts_a_card_of_your_graveyard_on_the_bottom()
    {
        var game = Start();
        var it = Put(game, "Transplant Theorist");
        Settle(game);
        var card = Grave(game, Trick(name: "Old"));
        Grave(game, Trick(name: "Theirs"), P1);
        Say(game, "", "Old");
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Library, "Old", false), (In(game, card), Bottoms(game, 1), Offer(game).Contains("Theirs")));
    }

    [Fact]
    public void Duelist_of_the_Mind_grows_with_cards_drawn_and_loots_for_the_first_crime()
    {
        var game = Start();
        var it = Play(game, "Duelist of the Mind", "{1}{U}");
        Assert.Equal("0/3 Flying,Vigilance", Is(game, it));
        Draws(game, 2);
        Draws(game, 1, P1);
        Assert.Equal("2/3", PT(game, it));
        Say(game, "", "P0");
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal("2-0", Flow(game));
        Say(game, "", "P1");
        As(game, "Lightning Bolt", "{R}", settle: false);
        Top1(game);
        Assert.Equal(("3-1", "3/3", 20), (Flow(game), PT(game, it), Life(game, P1)));
        Settle(game);
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal("3-1", Flow(game));
        Turn(game, P1);
        Assert.Equal("0/3", PT(game, it));
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal(("4-2", "1/3"), (Flow(game), PT(game, it)));
    }

    [Theory]
    [InlineData("Instant", true, "1-1", "3/3; 2/2", "UT")]
    [InlineData("Artifact", false, "0-0", "3/3; 2/2", "UT")]
    [InlineData("Creature", true, "0-0", "2/2; 2/2", "TT")]
    public void Jeskai_Ascendancy_strengthens_untaps_and_loots(string type, bool yes, string flow, string all, string taps)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Jeskai Ascendancy", "{U}{R}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        Tire(game, mine, foe);
        Spell(game, "{1}", by: P1);
        Assert.Equal("TT", Turned(game, mine, foe));
        Spell(game, "{1}", type);
        Assert.Equal((flow, all, taps), (Flow(game), Is(game, mine, foe), Turned(game, mine, foe)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Riddlesmith_loots_for_each_artifact_spell()
    {
        var game = Start(new Do("Junk"));
        Junk(game);
        Play(game, "Riddlesmith", "{1}{U}");
        var spell = Spell(game, "{1}", "Artifact", settle: false);
        Top1(game);
        Assert.Equal((Zone.Stack, "1-1", "Junk"), (In(game, spell), Flow(game), GraveOf(game)));
        Settle(game);
        Spell(game, "{1}", "Artifact");
        Assert.Equal("2-2", Flow(game));
        Spell(game, "{1}");
        Theirs(game, () => Spell(game, "{1}", "Artifact", P1));
        Say(game, "", "no");
        Spell(game, "{1}", "Artifact");
        Assert.Equal("2-2", Flow(game));
    }

    [Fact]
    public void Academy_Wall_loots_for_the_first_instant_or_sorcery_each_turn()
    {
        var game = Start();
        var it = Play(game, "Academy Wall", "{2}{U}");
        Assert.Equal("0/5 Defender", Is(game, it));
        Spell(game, "{1}", "Artifact");
        Spell(game, "{1}", by: P1);
        Assert.Equal("0-0", Flow(game));
        Spell(game, "{1}");
        Assert.Equal("1-1", Flow(game));
        Spell(game, "{1}", "Sorcery");
        Assert.Equal("1-1", Flow(game));
        Turn(game, P0);
        Spell(game, "{1}", "Sorcery");
        Assert.Equal("2-2", Flow(game));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard, 1)]
    [InlineData(false, Zone.Battlefield, 4)]
    public void Haunted_Cadaver_turned_up_may_cost_the_player_three_cards(bool yes, Zone zone, int held)
    {
        var game = Start(new Do(yes: yes), new Do("B|C|D"));
        Assert.Equal("2/2", Is(game, Play(game, "Haunted Cadaver", "{3}{B}")).Split(' ')[0]);
        foreach (var name in new[] { "A", "B", "C", "D" }) Junk(game, P1, name);
        var it = Way(game, "Haunted Cadaver", "{3}", "face down");
        Smite(game, it);
        Settle(game);
        Assert.Equal(4, Hand(game, P1));
        Unmask(game, it, "{1}{B}");
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [it]);
        Assert.Equal((zone, held, held == 1 ? "B,C,D" : ""), (In(game, it), Hand(game, P1), GraveOf(game, P1)));
    }

    [Fact]
    public void Thought_Gorger_eats_your_hand_and_gives_it_back()
    {
        var game = Start();
        for (var i = 0; i < 3; i++) Junk(game);
        Junk(game, P1);
        var it = Play(game, "Thought Gorger", "{2}{B}{B}");
        Assert.Equal(("5/5 Trample", "0-3", 0, 1), (Is(game, it), Flow(game), Hand(game), Hand(game, P1)));
        Count(game, it, "+1/+1", 1);
        Bounce(game, it);
        Settle(game);
        Assert.Equal(("4-3", "0-0"), (Flow(game), Flow(game, P1)));
    }

    [Theory]
    [InlineData(true, "Battlefield,Battlefield,Graveyard", "0-1")]
    [InlineData(false, "Hand,Hand,Hand", "0-0")]
    public void Manabond_lays_down_all_your_lands_and_discards_the_rest(bool yes, string zones, string flow)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Manabond", "{G}");
        ObjectId[] held = [Held(game, "Forest"), Held(game, "Island"), Junk(game)];
        Turn(game, P1, Step.End);
        Assert.Equal("Hand,Hand,Hand", Zones(game, held));
        Turn(game, P0, Step.End);
        Assert.Equal((zones, flow, 0), (Zones(game, held), Flow(game), game.P0().LandsPlayedThisTurn));
    }

    [Theory]
    [InlineData(true, 0, "2-2")]
    [InlineData(true, 2, "4-4")]
    [InlineData(false, 2, "0-0")]
    public void Horrid_Shadowspinner_turns_over_as_many_cards_as_its_power(bool yes, int counters, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Horrid Shadowspinner", "{1}{U}{B}");
        Assert.Equal("2/3 Lifelink", Is(game, it));
        Count(game, it, "+1/+1", counters);
        Junk(game);
        Declare(game, it);
        Assert.Equal((flow, 1), (Flow(game), Hand(game)));
    }

    [Theory]
    [InlineData("{5}", false, true)]
    [InlineData("{1}", false, false)]
    [InlineData("{5}", true, true)]
    [InlineData("{1}", true, false)]
    public void Entangling_Trap_taps_a_creature_at_each_clash_and_holds_it_if_you_won(string mine, bool theirs, bool held)
    {
        var game = Start(new Do("Foe"));
        Play(game, "Entangling Trap", "{1}{W}");
        Mine(game);
        var foe = Foe(game);
        Top(game, Creature("Ours", cost: mine));
        Top(game, Creature("Yours", cost: "{2}"), P1);
        if (theirs) Theirs(game, () => As(game, "Pulling Teeth", "{1}{B}", by: P1));
        else As(game, "Pulling Teeth", "{1}{B}");
        Assert.Equal(("T", "Foe"), (Turned(game, foe), Offer(game, "target")));
        Turn(game, P1, Step.Untap);
        Assert.Equal(held ? "T" : "U", Turned(game, foe));
        Turn(game, P0);
        Turn(game, P1, Step.Untap);
        Assert.Equal("U", Turned(game, foe));
    }

    [Theory]
    [InlineData(true, 1, "2-1")]
    [InlineData(true, 0, "2-0")]
    [InlineData(false, 1, "0-0")]
    public void Smellerbee_trades_your_hand_for_a_card_per_attacker(bool yes, int held, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Smellerbee, Rebel Fighter", "{3}{R}");
        var (mine, home, foe) = (Mine(game), Mine(game, name: "Home"), Foe(game));
        Assert.Equal("3/3 FirstStrike; 2/2 Haste; 2/2", Is(game, it, mine, foe));
        for (var i = 0; i < held; i++) Junk(game);
        Declare(game, it, mine);
        Assert.Equal(flow, Flow(game));
    }

    [Theory]
    [InlineData(true, 2, "3-2")]
    [InlineData(true, 0, "3-0")]
    [InlineData(false, 2, "0-0")]
    public void Narset_trades_your_hand_for_a_card_per_spell_this_turn(bool yes, int held, string flow)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Narset, Jeskai Waymaster", "{U}{R}{W}");
        Spell(game, "{1}");
        Spell(game, "{1}", "Creature");
        Spell(game, "{1}", by: P1);
        for (var i = 0; i < held; i++) Junk(game);
        Go(game, Step.End);
        Assert.Equal(flow, Flow(game));
        Turn(game, P1, Step.End);
        Assert.Equal(flow, Flow(game));
    }

    [Fact]
    public void Hakbal_lets_each_merfolk_explore_in_your_combat()
    {
        var game = Start();
        var it = Play(game, "Hakbal of the Surging Soul", "{2}{G}{U}");
        var (fish, bear, foe) = (Mine(game, type: "Merfolk"), Mine(game), Foe(game, type: "Merfolk"));
        var cards = Deck(game, "Island Ox:3");
        Go(game, Step.BeginCombat);
        Assert.Equal((Zone.Hand, 1, "0,0"), (In(game, cards[0]), Counters(game, it) + Counters(game, fish), Counted(game, "+1/+1", bear, foe)));
        var counters = Counters(game, it) + Counters(game, fish);
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(counters, Counters(game, it) + Counters(game, fish));
    }

    [Theory]
    [InlineData("Island", true, Zone.Battlefield, "0-0")]
    [InlineData("Island", false, Zone.Hand, "1-0")]
    [InlineData("Manabond", true, Zone.Hand, "1-0")]
    public void Hakbal_attacking_lays_a_land_or_draws(string held, bool yes, Zone zone, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Put(game, "Hakbal of the Surging Soul");
        var card = Held(game, held);
        Attack(game, it);
        Assert.Equal((zone, flow), (In(game, card), Flow(game)));
    }

    [Theory]
    [InlineData("artifact", true, true, "Hand,Graveyard", "1-0")]
    [InlineData("discard", true, true, "Graveyard,Battlefield", "1-1")]
    [InlineData("", false, true, "Battlefield,Graveyard", "1-0")]
    [InlineData("", true, false, "Graveyard,Battlefield", "1-1")]
    [InlineData("", false, false, "Battlefield,Battlefield", "0-0")]
    public void KunLun_Warrior_gives_an_artifact_or_a_card_for_a_card(string choice, bool held, bool stone, string zones, string flow)
    {
        var game = Start();
        var card = held ? Junk(game) : Stone(game, P1);
        var rock = stone ? Stone(game) : Charm(game);
        if (choice != "") Say(game, "", choice);
        Play(game, "K'un-Lun Warrior", "{1}{R}");
        Assert.Equal((zones, flow), (Zones(game, card, rock), Flow(game)));
    }

    [Theory]
    [InlineData(true, true, 2, "1-0")]
    [InlineData(true, false, 0, "0-0")]
    [InlineData(false, true, 0, "0-0")]
    public void Wicked_Guardian_hurts_another_of_yours_for_a_card(bool mine, bool yes, int damage, string flow)
    {
        var game = Start(new Do(yes: yes));
        var (other, foe) = (mine ? Mine(game, 3, 3) : Foe(game, 3, 3), Foe(game, 3, 3));
        var it = Play(game, "Wicked Guardian", "{3}{B}");
        Assert.Equal((damage, 0, 0, flow), (Damage(game, other), Damage(game, foe), Damage(game, it), Flow(game)));
    }

    [Theory]
    [InlineData(3, 2, true, "2-1")]
    [InlineData(2, 2, true, "0-0")]
    [InlineData(3, 2, false, "0-0")]
    [InlineData(3, 0, true, "0-0")]
    public void Gallia_risks_a_random_card_for_two_when_three_attack(int attackers, int held, bool yes, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Gallia of the Endless Dance", "{R}{G}");
        ObjectId[] team = [it, Mine(game, type: "Satyr"), Mine(game), Mine(game)];
        Assert.Equal("2/2 Haste; 3/3 Haste; 2/2; 2/2", Is(game, it, team[1], team[2], Foe(game, type: "Satyr")));
        for (var i = 0; i < held; i++) Junk(game);
        Declare(game, team[..attackers]);
        Assert.Equal((flow, 0), (Flow(game), Of(game).Asked.OfType<ChooseTargets>().Count()));
    }

    [Fact]
    public void Battlefield_Scavenger_trades_a_card_for_each_creature_exerted()
    {
        var game = Start(new Do("Junk"));
        var it = Play(game, "Battlefield Scavenger", "{1}{R}");
        var other = Put(game, "Ahn-Crop Crasher");
        Junk(game);
        Junk(game);
        Declare(game, it, other);
        Assert.Equal(("2-2", "Junk,Junk"), (Flow(game), GraveOf(game)));
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Assert.Equal("TT", Turned(game, it, other));
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Assert.Equal("UU", Turned(game, it, other));
        Say(game, "exert", "no");
        Junk(game);
        Declare(game, it);
        Assert.Equal("2-2", Flow(game));
    }

    [Fact]
    public void Giott_trades_a_card_for_each_Dwarf_or_Equipment()
    {
        var game = Start(new Do("Junk"));
        Junk(game);
        var it = Play(game, "Giott, King of the Dwarves", "{R}{W}");
        Assert.Equal(("1/1 DoubleStrike", "1-1", "Junk", "Forest"), (Is(game, it), Flow(game), GraveOf(game), HandOf(game)));
        Dwarf(game, "Dwarf");
        Assert.Equal("2-2", Flow(game));
        Dwarf(game, "Equipment");
        Assert.Equal("3-3", Flow(game));
        Dwarf(game, "Artifact");
        Dwarf(game, "Dwarf", P1);
        Dwarf(game, "Equipment", P1);
        Say(game, "", "no");
        Dwarf(game, "Dwarf");
        Assert.Equal("3-3", Flow(game));
    }

    [Fact]
    public void Flaring_Cinder_trades_a_card_as_it_enters_and_for_big_spells()
    {
        var game = Start(new Do("Junk"));
        Junk(game);
        As(game, "Flaring Cinder", "{1}{U}{R}");
        Assert.Equal(("1-1", "Junk"), (Flow(game), GraveOf(game)));
        Spell(game, "{3}{U}");
        Assert.Equal("2-2", Flow(game));
        Spell(game, "{2}{U}");
        Spell(game, "{4}", by: P1);
        Assert.Equal("2-2", Flow(game));
        foreach (var card in game.P0().Hand) game.MoveToZone(card, Zone.Exile);
        Spell(game, "{5}", "Creature");
        Assert.Equal("2-2", Flow(game));
    }

    [Theory]
    [InlineData(true, "1-1", "2-2")]
    [InlineData(false, "0-0", "0-0")]
    public void Ecstatic_Electromancer_trades_a_card_as_it_enters_and_attacks(bool yes, string first, string then)
    {
        var game = Start(new Do("Junk", yes: yes));
        Junk(game);
        var it = As(game, "Ecstatic Electromancer", "{1}{U}{U}");
        Assert.Equal(first, Flow(game));
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, it);
        Assert.Equal(then, Flow(game));
        Spell(game, "{1}");
        Assert.Equal("3/4", PT(game, it));
    }

    [Theory]
    [InlineData("Samurai", false, "1-1")]
    [InlineData("Warrior", false, "1-1")]
    [InlineData("Bear", false, "0-0")]
    [InlineData("Warrior", true, "0-0")]
    public void Akki_Ronin_trades_a_card_for_a_lone_Samurai_or_Warrior(string type, bool both, string flow)
    {
        var game = Start();
        var it = Play(game, "Akki Ronin", "{1}{R}");
        Assert.Equal("1/3", PT(game, it));
        var mine = Mine(game, type: type);
        Junk(game);
        Declare(game, both ? [mine, it] : [mine]);
        Assert.Equal(flow, Flow(game));
    }

    [Fact]
    public void Hangar_Scrounger_trades_a_card_when_tapped_and_lends_that_for_a_turn()
    {
        var game = Start(new Do("Mine|Junk"));
        Junk(game);
        var mine = Mine(game);
        var it = Play(game, "Hangar Scrounger", "{2}{R}");
        Assert.Equal("2/1; 3/3", Is(game, it, mine));
        Tap(game, mine);
        Assert.Equal(("1-1", "Junk"), (Flow(game), GraveOf(game)));
        Tap(game, it);
        Assert.Equal("2-2", Flow(game));
        Turn(game, P1);
        game.Untap(mine);
        Tap(game, mine);
        Assert.Equal("2-2", Flow(game));
        Turn(game, P0);
        game.MoveToZone(it, Zone.Exile);
        Say(game, "", "Hangar Scrounger");
        var second = Play(game, "Hangar Scrounger", "{2}{R}");
        Assert.Equal("3/2", PT(game, second));
        Tap(game, second);
        Assert.Equal("3-3", Flow(game));
    }

    [Theory]
    [InlineData(true, "1-1")]
    [InlineData(false, "0-0")]
    public void Academy_Raider_trades_a_card_for_its_hit(bool yes, string flow)
    {
        var game = Start(new Do("Junk", yes: yes));
        var it = Play(game, "Academy Raider", "{2}{R}");
        var (green, red) = (Foe(game), Foe(game, 0, 1, "Red", cost: "{R}"));
        Junk(game);
        Declare(game, it);
        Assert.Equal("", Blocks(game, (green, it)));
        Strike(game);
        Assert.Equal((19, flow, yes ? "Junk" : ""), (Life(game, P1), Flow(game), GraveOf(game)));
        Fresh(game);
        Fight(game, [it], (red, it));
        Assert.Equal((19, flow), (Life(game, P1), Flow(game)));
    }

    [Fact]
    public void Quicksmith_Genius_trades_a_card_for_each_artifact()
    {
        var game = Start(new Do("Junk"));
        Junk(game);
        Play(game, "Quicksmith Genius", "{2}{R}");
        Dwarf(game, "Enchantment");
        Dwarf(game, "Artifact", P1);
        Assert.Equal("0-0", Flow(game));
        Dwarf(game, "Artifact");
        Assert.Equal(("1-1", "Junk"), (Flow(game), GraveOf(game)));
        Say(game, "", "no");
        Dwarf(game, "Artifact");
        Assert.Equal("1-1", Flow(game));
    }

    [Fact]
    public void Cloudpiercer_mutating_trades_a_card()
    {
        var game = Start(new Do("Mine|Junk"));
        var (mine, human) = (Mine(game), Mine(game, name: "Man", type: "Human"));
        Junk(game);
        Way(game, "Cloudpiercer", "{3}{R}", "with mutate");
        Assert.Equal(("1-1", "Junk", true, 1), (Flow(game), GraveOf(game), Has(game, mine, "Reach"), game.Log.OfType<Mutated>().Count()));
        Assert.False(Offer(game, "mutate")?.Contains("Man") ?? false);
        var it = Play(game, "Cloudpiercer", "{4}{R}");
        Assert.Equal(("5/4 Reach", "1-1"), (Is(game, it), Flow(game)));
    }

    [Theory]
    [InlineData("{U}", "T", "0-0")]
    [InlineData("{R}", "U", "1-1")]
    [InlineData("{U}{R}", "T", "1-1")]
    [InlineData("{G}", "U", "0-0")]
    public void Iceman_and_Firestar_tap_for_blue_and_trade_a_card_for_red(string mana, string taps, string flow)
    {
        var game = Start(new Do("Foe|Junk"));
        var it = As(game, "Iceman and Firestar", "{2}{U}{R}");
        Assert.Equal("3/3 Flying", Is(game, it));
        var (foe, mine) = (Foe(game), Mine(game));
        Junk(game);
        Spell(game, mana);
        Assert.Equal((taps, "U", flow), (Turned(game, foe), Turned(game, mine), Flow(game)));
        Spell(game, "{U}{R}", by: P1);
        Assert.Equal((taps, flow), (Turned(game, foe), Flow(game)));
    }

    [Fact]
    public void Sauron_amasses_an_Army_whose_hit_brings_the_ring_and_four_cards()
    {
        var game = Start();
        var it = Play(game, "Sauron, the Dark Lord", "{3}{U}{B}{R}");
        Assert.Equal("7/6", PT(game, it));
        Spell(game, "{1}");
        Assert.Empty(Tokens(game));
        Spell(game, "{1}", by: P1);
        Assert.Equal("1/1 Black Creature Army Orc", Made(game));
        Spell(game, "{1}", by: P1);
        Assert.Equal("2/2 Black Creature Army Orc", Made(game));
        Junk(game);
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [it]);
        Assert.Equal((0, "0-0"), (game.P0().RingTempted, Flow(game)));
        Fresh(game);
        Fight(game, [Tokens(game)[0].Id]);
        Assert.Equal((1, "4-1", 4), (game.P0().RingTempted, Flow(game), Hand(game)));
        Say(game, "", "no");
        Fresh(game);
        Fight(game, [Tokens(game)[0].Id]);
        Assert.Equal((2, 4), (game.P0().RingTempted, Hand(game)));
    }

    [Theory]
    [InlineData("Artifact", true, Zone.Graveyard, Zone.Graveyard)]
    [InlineData("Creature", true, Zone.Graveyard, Zone.Graveyard)]
    [InlineData("Creature", false, Zone.Battlefield, Zone.Battlefield)]
    [InlineData("Enchantment", true, Zone.Battlefield, Zone.Battlefield)]
    public void Sauron_is_warded_by_a_legendary_artifact_or_creature(string type, bool legendary, Zone sauron, Zone price)
    {
        var game = Start(second: new Do("Sauron, the Dark Lord"));
        var it = Put(game, "Sauron, the Dark Lord");
        var paid = Put(game, Thing("Price", "{1}", type) with { Supertypes = legendary ? ["Legendary"] : [] }, P1);
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal((sauron, price), (In(game, it), In(game, paid)));
    }

    [Theory]
    [InlineData("{1}", true, "1-0", 19, 0)]
    [InlineData("{1}", false, "0-0", 20, 1)]
    [InlineData("", true, "0-0", 20, 0)]
    public void Miara_asks_a_mana_and_a_life_for_each_Elf_that_dies(string mana, bool yes, string flow, int life, int left)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Miara, Thorn of the Glade", "{1}{B}");
        Pool(game, mana);
        Dies(game, Mine(game));
        Dies(game, Foe(game, type: "Elf"));
        Assert.Equal(("0-0", 20), (Flow(game), Life(game)));
        Dies(game, Mine(game, type: "Elf"));
        Assert.Equal((flow, life, left), (Flow(game), Life(game), game.P0().Pool.Total));
        Pool(game, mana);
        Dies(game, it);
        Assert.Equal((flow == "1-0" ? "2-0" : "0-0", 2 * life - 20), (Flow(game), Life(game)));
    }

    [Theory]
    [InlineData(true, true, "1-0", 18)]
    [InlineData(true, false, "0-0", 20)]
    [InlineData(false, true, "0-0", 20)]
    public void Call_of_the_Ring_tempts_each_upkeep_and_sells_a_card_for_a_bearer(bool creature, bool yes, string flow, int life)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Call of the Ring", "{1}{B}");
        ObjectId? mine = creature ? Mine(game) : null;
        Foe(game);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, game.P0().RingTempted);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, 0, mine, flow, life), (game.P0().RingTempted, game.P1().RingTempted, Game.RingBearerOf(game.State, P0)?.Id, Flow(game), Life(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((2, flow == "1-0" ? "2-0" : "0-0"), (game.P0().RingTempted, Flow(game)));
    }

    [Theory]
    [InlineData("Warrior", true, "1-0", 19)]
    [InlineData("Warrior", false, "0-0", 20)]
    [InlineData("Bear", true, "0-0", 20)]
    public void Raiders_Spoils_sells_a_card_for_a_Warriors_hit(string type, bool yes, string flow, int life)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Raiders' Spoils", "{3}{B}");
        var (mine, foe) = (Mine(game, type: type), Foe(game, type: "Warrior"));
        Assert.Equal("3/2; 2/2", Is(game, mine, foe));
        Fight(game, [mine]);
        Assert.Equal((17, flow, life), (Life(game, P1), Flow(game), Life(game)));
        Smite(game, foe);
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal((flow, life), (Flow(game), Life(game)));
    }

    [Theory]
    [InlineData(20, true, "1-0", 18)]
    [InlineData(20, false, "0-0", 20)]
    [InlineData(1, true, "0-0", 1)]
    public void Erebos_sells_a_card_for_each_other_creature_of_yours_dying(int life, bool yes, string flow, int left)
    {
        var game = Start(new Do("Foe|Fodder", yes: yes));
        var it = Play(game, "Erebos, Bleak-Hearted", "{3}{B}");
        game.ChangeLife(P0, life - 20, "test");
        Dies(game, Foe(game));
        Assert.Equal("0-0", Flow(game));
        Dies(game, Mine(game));
        Assert.Equal((flow, left), (Flow(game), Life(game)));
    }

    [Fact]
    public void Erebos_is_a_creature_by_devotion_and_shrinks_one_for_another()
    {
        var game = Start(new Do("Foe|Fodder", yes: false));
        var it = Play(game, "Erebos, Bleak-Hearted", "{3}{B}");
        Put(game, Thing("Altar", "{B}{B}{B}", "Enchantment"), P0);
        Assert.Equal((false, true), (Now(game, it).IsCreature, Has(game, it, "Indestructible")));
        Put(game, Thing("Altar", "{B}", "Enchantment"), P0);
        Assert.Equal("5/6 Indestructible", Is(game, it));
        var foe = Foe(game, 3, 3);
        Assert.False(Offered(game, it, "{1}{B}"));
        var fodder = Mine(game, name: "Fodder");
        Pay(game, it, "{1}{B}");
        Assert.Equal(("1/2", "Graveyard,Battlefield"), (PT(game, foe), Zones(game, fodder, it)));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, foe));
    }

    [Theory]
    [InlineData(true, "1-0", 18)]
    [InlineData(false, "0-0", 20)]
    public void Crossway_Troublemakers_sell_a_card_for_each_Vampire_dying(bool yes, string flow, int life)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Crossway Troublemakers", "{5}{B}");
        var (vampire, bear, foe) = (Mine(game, type: "Vampire"), Mine(game), Foe(game, type: "Vampire"));
        Assert.Equal("5/5; 2/2", Is(game, it, vampire));
        Declare(game, vampire, bear);
        Assert.Equal("5/5; 2/2 Deathtouch,Lifelink; 2/2", Is(game, it, vampire, bear));
        game.Emit(new CombatEnded());
        Dies(game, bear);
        Dies(game, foe);
        Assert.Equal("0-0", Flow(game));
        Dies(game, vampire);
        Assert.Equal((flow, life), (Flow(game), Life(game)));
        Dies(game, it);
        Assert.Equal((flow == "1-0" ? "2-0" : "0-0", 2 * life - 20), (Flow(game), Life(game)));
    }

    [Theory]
    [InlineData(true, "1-0", 19)]
    [InlineData(false, "0-0", 20)]
    public void Voracious_Tome_Skimmer_sells_a_card_for_a_spell_in_an_opponents_turn(bool yes, string flow, int life)
    {
        var game = Start(new Do(yes: yes));
        var it = As(game, "Voracious Tome-Skimmer", "{U}{B}{U}");
        Assert.Equal("2/3 Flying", Is(game, it));
        Spell(game, "{1}");
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        Assert.Equal(("0-0", 20), (Flow(game), Life(game)));
        Spell(game, "{1}");
        Assert.Equal((flow, life), (Flow(game), Life(game)));
    }

    [Fact]
    public void Kels_sells_a_card_for_each_creature_you_sacrifice()
    {
        var game = Start(new Do("Fodder|Stone"));
        var it = Play(game, "Kels, Fight Fixer", "{2}{B}{B}");
        for (var i = 0; i < 3; i++) Mine(game, name: "Fodder");
        Pay(game, it, "{1}");
        Assert.Equal((2, "4/3 Indestructible,Menace", "0-0"), (On(game, "Fodder"), Is(game, it), Flow(game)));
        Turn(game, P1);
        Assert.Equal("4/3 Menace", Is(game, it));
        foreach (var color in new[] { "{U}", "{B}" })
        {
            Pool(game, color);
            game.Sacrifice(P0, Mine(game, name: "Fodder"));
            Settle(game);
        }
        Assert.Equal(("2-0", 0), (Flow(game), game.P0().Pool.Total));
        Pool(game, "{R}{U}");
        game.Sacrifice(P0, Stone(game));
        game.Sacrifice(P1, Foe(game));
        Dies(game, Mine(game));
        Settle(game);
        Say(game, "", "no");
        game.Sacrifice(P0, Mine(game));
        Settle(game);
        Assert.Equal(("2-0", 2), (Flow(game), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData(2, true, "1-0", 0)]
    [InlineData(2, false, "0-0", 3)]
    [InlineData(1, true, "0-0", 2)]
    public void Robobrain_gathers_energy_for_artifact_creatures_and_spends_three_on_a_card(int golems, bool yes, string flow, int left)
    {
        var game = Start(new Do(yes: yes));
        for (var i = 0; i < golems; i++) Put(game, Creature("Golem", cost: "{2}") with { Types = ["Artifact", "Creature"] }, P0);
        Put(game, Creature("Golem", cost: "{2}") with { Types = ["Artifact", "Creature"] }, P1);
        Mine(game);
        Stone(game);
        Junk(game);
        Junk(game);
        var it = Play(game, "Robobrain War Mind", "{3}{U}");
        Assert.Equal((golems + 1, "2/5"), (game.P0().Energy, PT(game, it)));
        Declare(game, it);
        Assert.Equal((flow, left, flow == "1-0" ? "3/5" : "2/5"), (Flow(game), game.P0().Energy, PT(game, it)));
    }

    [Theory]
    [InlineData("{2}", true, "1-0", 0)]
    [InlineData("{2}", false, "0-0", 2)]
    [InlineData("{1}", true, "0-0", 1)]
    public void Ghostly_Pilferer_sells_a_card_as_it_untaps(string mana, bool yes, string flow, int left)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Ghostly Pilferer", "{1}{U}");
        Tire(game, it);
        Pool(game, mana);
        game.Untap(it);
        Settle(game);
        Assert.Equal((flow, left), (Flow(game), game.P0().Pool.Total));
    }

    [Fact]
    public void Ghostly_Pilferer_pays_in_the_untap_steps_wake_sees_odd_spells_and_slips_past_for_a_card()
    {
        var game = Start();
        var it = Put(game, "Ghostly Pilferer");
        Lands(game, "Island", 2);
        Tire(game, it);
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal("1-0", Flow(game));
        Spell(game, "{1}", by: P1);
        As(game, Grave(game, "Think Twice"), "{2}{U}", "with flashback");
        Assert.Equal("2-0", Flow(game));
        var drawn = Flow(game);
        As(game, Grave(game, "Think Twice", P1), "{2}{U}", "with flashback", P1);
        Assert.Equal("3-0", Flow(game));
        var foe = Foe(game);
        Pay(game, it);
        Assert.Equal("3-1", Flow(game));
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        foreach (var card in game.P0().Hand) game.MoveToZone(card, Zone.Exile);
        Assert.False(Offered(game, it));
        Fresh(game);
        Declare(game, it);
        Assert.Equal("Foe", Blocks(game, (foe, it)));
    }

    [Theory]
    [InlineData("+1/+1", "{U}", true, "1-0")]
    [InlineData("charge", "{U}", true, "1-0")]
    [InlineData("", "{U}", true, "0-0")]
    [InlineData("charge", "{U}", false, "0-0")]
    [InlineData("charge", "{1}", true, "0-0")]
    public void Venus_sells_a_card_for_a_hit_by_a_creature_with_a_counter(string counter, string mana, bool yes, string flow)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Venus, Torn Between Worlds", "{4}{G}");
        var (mine, foe) = (Mine(game), Foe(game));
        if (counter != "") Count(game, mine, counter, 1);
        Count(game, foe, "+1/+1", 1);
        Pool(game, mana);
        Hit(game, mine, P1, 2);
        Assert.Equal(flow, Flow(game));
        Hit(game, foe, P0, 2);
        Assert.Equal(flow, Flow(game));
    }

    [Theory]
    [InlineData(3, Zone.Battlefield, 3)]
    [InlineData(5, Zone.Graveyard, 0)]
    public void Venus_grows_by_the_damage_she_survives(int damage, Zone zone, int counters)
    {
        var game = Start();
        var (it, foe) = (Put(game, "Venus, Torn Between Worlds"), Foe(game));
        Hit(game, foe, it, damage);
        Assert.Equal((zone, counters), (In(game, it), zone == Zone.Graveyard ? 0 : Counters(game, it)));
    }

    [Theory]
    [InlineData("Archer", 2, true, "1-0")]
    [InlineData("Archer", 2, false, "0-0")]
    [InlineData("Archer", 1, true, "0-0")]
    [InlineData("Bear", 2, true, "0-0")]
    public void Ohabi_Caleria_sells_a_card_for_an_Archers_damage_to_a_creature(string type, int lands, bool yes, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Ohabi Caleria", "{1}{G}{W}");
        Assert.Equal("1/3 Reach", Is(game, it));
        var (mine, foe) = (Mine(game, type: type), Foe(game, 1, 4, type: "Archer"));
        Lands(game, "Forest", lands);
        Fight(game, [mine], (foe, mine));
        Assert.Equal((flow, 2), (Flow(game), Damage(game, foe)));
        Hit(game, mine, P1, 1);
        Assert.Equal(flow, Flow(game));
    }

    [Fact]
    public void Ohabi_Caleria_untaps_your_Archers_in_the_other_players_untap_step()
    {
        var game = Start();
        var it = Play(game, "Ohabi Caleria", "{1}{G}{W}");
        var (archer, bear, foe) = (Mine(game, type: "Archer"), Mine(game), Foe(game, type: "Archer"));
        Tire(game, it, archer, bear, foe);
        Turn(game, P1);
        game.Emit(new Tapped(foe));
        Turn(game, P1, Step.Untap);
        Assert.Equal("UUTU", Turned(game, it, archer, bear, foe));
    }

    [Theory]
    [InlineData("{3}", true, "1-0")]
    [InlineData("{3}", false, "0-0")]
    [InlineData("{2}", true, "0-0")]
    public void Inheritance_sells_a_card_for_any_creatures_death(string mana, bool yes, string flow)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Inheritance", "{W}");
        Pool(game, mana);
        Dies(game, Stone(game));
        Assert.Equal("0-0", Flow(game));
        Dies(game, Foe(game));
        Assert.Equal(flow, Flow(game));
        Pool(game, mana);
        Dies(game, Mine(game));
        Assert.Equal(flow == "1-0" ? "2-0" : "0-0", Flow(game));
    }

    [Theory]
    [InlineData("{1}{U}", true, "1-0")]
    [InlineData("{1}{U}", false, "0-0")]
    [InlineData("{2}", true, "0-0")]
    public void Merfolk_Seer_sells_a_card_as_it_dies(string mana, bool yes, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Merfolk Seer", "{2}{U}");
        Dies(game, Mine(game));
        Pool(game, mana);
        Dies(game, it);
        Assert.Equal((flow, yes && flow == "1-0" ? 0 : 2), (Flow(game), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData(2, false, "{1}", true, "1-0")]
    [InlineData(0, false, "{1}", true, "1-0")]
    [InlineData(3, false, "{1}", true, "0-0")]
    [InlineData(2, true, "{1}", true, "0-0")]
    [InlineData(2, false, "{1}", false, "0-0")]
    [InlineData(2, false, "", true, "0-0")]
    public void Mentor_of_the_Meek_sells_a_card_for_each_small_creature(int power, bool theirs, string mana, bool yes, string flow)
    {
        var game = Start(new Do(yes: yes));
        Pool(game, "{1}");
        Play(game, "Mentor of the Meek", "{2}{W}");
        Pool(game, mana);
        Come(game, Body("Comer", power, 4), theirs ? P1 : P0);
        Assert.Equal(flow, Flow(game));
    }

    [Theory]
    [InlineData(2, 2, false, false, "{1}", true, "1-0")]
    [InlineData(2, 3, false, false, "{1}", true, "0-0")]
    [InlineData(2, 3, true, false, "{1}", true, "1-0")]
    [InlineData(2, 2, true, false, "{1}", true, "0-0")]
    [InlineData(2, 2, false, true, "{1}", true, "0-0")]
    [InlineData(2, 2, false, false, "{1}", false, "0-0")]
    [InlineData(2, 2, false, false, "", true, "0-0")]
    public void Symmetry_Matrix_sells_a_card_for_each_square_creature(int power, int toughness, bool spoils, bool theirs, string mana, bool yes, string flow)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Symmetry Matrix", "{4}");
        if (spoils) Put(game, "Raiders' Spoils");
        Pool(game, mana);
        Come(game, Body("Comer", power, toughness), theirs ? P1 : P0);
        Assert.Equal(flow, Flow(game));
    }

    [Theory]
    [InlineData("{U}", true, "1-0")]
    [InlineData("{U}", false, "0-0")]
    [InlineData("{1}", true, "0-0")]
    public void Flight_Spellbomb_lifts_a_creature_and_sells_a_card(string mana, bool yes, string flow)
    {
        var game = Start(new Do("Mine", yes: yes));
        var mine = Mine(game);
        var it = Play(game, "Flight Spellbomb", "{1}");
        Pay(game, it, "{T}", settle: false);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Pool(game, mana);
        Settle(game);
        Assert.Equal((flow, "2/2 Flying"), (Flow(game), Is(game, mine)));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Theory]
    [InlineData(Zone.Hand, "{2}", true, "1-0")]
    [InlineData(Zone.Exile, "{2}", true, "1-0")]
    [InlineData(Zone.Graveyard, "{2}", false, "0-0")]
    [InlineData(Zone.Graveyard, "{1}", true, "0-0")]
    public void Papercraft_Decoy_sells_a_card_wherever_it_goes(Zone to, string mana, bool yes, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Papercraft Decoy", "{2}");
        Pool(game, mana);
        game.MoveToZone(it, to);
        Settle(game);
        Assert.Equal(flow, Flow(game));
    }

    [Theory]
    [InlineData(2, true, "2-1")]
    [InlineData(1, true, "1-1")]
    [InlineData(2, false, "0-1")]
    public void Pedantic_Learning_sells_a_card_for_each_land_milled(int lands, bool yes, string flow)
    {
        var game = Start(new Do("P0", yes: yes));
        Play(game, "Pedantic Learning", "{U}{U}");
        Lands(game, "Island", lands);
        game.Discard(P0, Held(game, "Forest"));
        Settle(game);
        Assert.Equal("0-1", Flow(game));
        Deck(game, "Forest Ox:1 Ox:2 Swamp Ox:3");
        As(game, "Tome Scour", "{U}");
        Assert.Equal((flow, 5), (Flow(game), game.Log.OfType<Milled>().Count()));
        Say(game, "", "P1");
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand).ToList()) game.Untap(land.Id);
        As(game, "Tome Scour", "{U}");
        Assert.Equal(flow, Flow(game));
    }

    [Theory]
    [InlineData("{2}", true, "1-0")]
    [InlineData("{2}", false, "0-0")]
    [InlineData("{1}", true, "0-0")]
    public void Dawn_of_Hope_sells_a_card_for_life_gained(string mana, bool yes, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Dawn of Hope", "{1}{W}");
        Pool(game, mana);
        Gain(game, 3, P1);
        Assert.Equal("0-0", Flow(game));
        Gain(game, 3);
        Assert.Equal(flow, Flow(game));
        Pay(game, it, "{3}{W}");
        Assert.Equal(("1/1 White Creature Soldier", true), (Made(game), Has(game, Tokens(game)[0].Id, "Lifelink")));
    }

    [Theory]
    [InlineData("{B}", "{G}{G}", true, "1-0")]
    [InlineData("{B}{G}", "{G}{G}", true, "1-0")]
    [InlineData("{G}", "{G}{G}", true, "0-0")]
    [InlineData("{B}", "{G}{G}", false, "0-0")]
    [InlineData("{B}", "{G}{1}", true, "0-0")]
    public void Freyalises_Charm_sells_a_card_for_an_opponents_black_spell(string spell, string mana, bool yes, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Freyalise's Charm", "{G}{G}");
        Spell(game, "{B}");
        Pool(game, mana);
        Spell(game, spell, by: P1);
        Assert.Equal(flow, Flow(game));
        Pay(game, it, "{G}{G}");
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Theory]
    [InlineData("Elf", 1, true, "1-0")]
    [InlineData("Bear", 1, true, "0-0")]
    [InlineData("Elf", 1, false, "0-0")]
    [InlineData("Elf", 0, true, "0-0")]
    public void Leaf_Crowned_Visionary_sells_a_card_for_an_Elf_spell(string type, int lands, bool yes, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Leaf-Crowned Visionary", "{G}{G}");
        Assert.Equal("1/1; 3/3; 2/2; 2/2", Is(game, it, Mine(game, type: "Elf"), Mine(game), Foe(game, type: "Elf")));
        Lands(game, "Forest", lands);
        Theirs(game, () => As(game, Body("Spell", type: "Elf", cost: "{G}"), "{G}", by: P1));
        Come(game, Body("Comer", type: "Elf"));
        Assert.Equal("0-0", Flow(game));
        var spell = As(game, Body("Spell", type: type, cost: "{1}"), "{1}", settle: false);
        if (flow == "1-0") Top1(game);
        Assert.Equal((Zone.Stack, flow), (In(game, spell), Flow(game)));
    }

    [Theory]
    [InlineData(true, "1-0")]
    [InlineData(false, "0-0")]
    public void Tribute_to_Horobi_lends_rats_that_Echo_takes_and_eats(bool yes, string flow)
    {
        var game = Start(new Do("Rat", yes: yes));
        var it = Play(game, "Tribute to Horobi // Echo of Death's Wail", "{1}{B}");
        Assert.Equal((1, "", "1/1 Black Creature Rat Rogue"), (Counters(game, it, "lore"), Made(game), Made(game, P1)));
        var (foe, mine) = (Foe(game, type: "Rat"), Mine(game));
        Use(game, Put(game, "Dawn of Hope", P1), "create", P1);
        Turn(game, P1, Step.Upkeep, Step.Draw, Step.Main1);
        Assert.Equal(1, Counters(game, it, "lore"));
        Turn(game, P0, Step.Upkeep, Step.Draw, Step.Main1);
        Assert.Equal(2, Tokens(game, P1).Count(x => x.Card.Subtypes.Contains("Rat")));
        Turn(game, P0, Step.Upkeep, Step.Draw, Step.Main1);
        Assert.Equal(("3/3 Flying,Haste", "Echo of Death's Wail"), (Is(game, it), game.State.Object(it).Card.Name));
        Assert.Equal(("1/1 Black Creature Rat Rogue, 1/1 Black Creature Rat Rogue", 1, P1), (Made(game), Tokens(game, P1).Count, game.State.Object(foe).Controller));
        var before = game.Log.OfType<Drew>().Count(x => x.Player == P0);
        Declare(game, it);
        Assert.Equal(yes ? (1, 1) : (0, 2), (game.Log.OfType<Drew>().Count(x => x.Player == P0) - before, Tokens(game).Count));
        Assert.Equal((Zone.Battlefield, flow), (In(game, mine), yes ? "1-0" : "0-0"));
    }

    [Fact]
    public void Echo_of_Deaths_Wail_cannot_eat_itself()
    {
        var game = Start();
        var it = Put(game, "Tribute to Horobi // Echo of Death's Wail");
        game.Emit(new Transformed(it));
        Settle(game);
        Foe(game);
        Stone(game);
        Attack(game, it);
        Assert.Equal((Zone.Battlefield, "0-0"), (In(game, it), Flow(game)));
    }

    [Theory]
    [InlineData("Mine", true, "Graveyard,Battlefield", "1-0")]
    [InlineData("Stone", true, "Battlefield,Graveyard", "1-0")]
    [InlineData("Mine", false, "Battlefield,Battlefield", "0-0")]
    public void Swarm_Culler_tapped_may_eat_a_creature_or_artifact_for_a_card(string wants, bool yes, string zones, string flow)
    {
        var game = Start(new Do(wants, yes: yes));
        var it = Play(game, "Swarm Culler", "{3}{B}");
        Assert.Equal("2/4 Flying", Is(game, it));
        var (mine, stone) = (Mine(game), Stone(game));
        Charm(game);
        Declare(game, it);
        Assert.Equal((zones, flow), (Zones(game, mine, stone), Flow(game)));
        if (yes) Assert.Equal("Mine,Stone", Offer(game, "sacrifice"));
    }

    [Fact]
    public void Swarm_Culler_alone_has_nothing_to_eat()
    {
        var game = Start();
        var it = Put(game, "Swarm Culler");
        Foe(game);
        Charm(game);
        Tap(game, it);
        Assert.Equal((Zone.Battlefield, "0-0"), (In(game, it), Flow(game)));
    }

    [Theory]
    [InlineData(0, "{5}{R}{G}{W}")]
    [InlineData(2, "{3}{R}{G}{W}")]
    [InlineData(7, "{R}{G}{W}")]
    public void Yuma_costs_less_for_lands_in_your_graveyard(int lands, string mana)
    {
        var game = Start(new Do(yes: false));
        for (var i = 0; i < lands; i++) Grave(game, "Forest");
        Grave(game, "Forest", P1);
        Grave(game, Trick());
        Assert.Equal("6/6", PT(game, Play(game, "Yuma, Proud Protector", mana)));
    }

    [Theory]
    [InlineData("Forest", true, "1-0", "")]
    [InlineData("Desert", true, "1-0", "4/2 Green Creature Plant Warrior")]
    [InlineData("Desert", false, "0-0", "")]
    public void Yuma_eats_a_land_for_a_card_and_a_Desert_makes_a_plant(string land, bool yes, string flow, string made)
    {
        var game = Start(new Do(yes: yes));
        var mine = Put(game, land);
        Put(game, "Plains", P1);
        var it = Cast(game, "Yuma, Proud Protector");
        Assert.Equal((yes ? Zone.Graveyard : Zone.Battlefield, flow, made), (In(game, mine), Flow(game), Made(game)));
        if (made != "") Assert.True(Has(game, Tokens(game)[0].Id, "Reach"));
        Put(game, "Forest");
        Attack(game, it);
        Assert.Equal(yes ? "2-0" : "0-0", Flow(game));
        Attack(game, it);
        Assert.Equal(yes ? "2-0" : "0-0", Flow(game));
    }

    [Fact]
    public void Yuma_sees_Deserts_from_anywhere_but_not_an_opponents()
    {
        var game = Start();
        Put(game, "Yuma, Proud Protector");
        Settle(game);
        Assert.Empty(Tokens(game));
        game.Discard(P0, Held(game, "Desert"));
        Settle(game);
        Assert.Single(Tokens(game));
        game.Discard(P0, Held(game, "Forest"));
        game.Discard(P1, Held(game, "Desert", P1));
        Settle(game);
        Assert.Single(Tokens(game));
        game.MoveToZone(Top(game, "Desert"), Zone.Graveyard);
        Settle(game);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData("Mine", true, "Graveyard,Battlefield", "1-0")]
    [InlineData("Stone", true, "Battlefield,Graveyard", "1-0")]
    [InlineData("Mine", false, "Battlefield,Battlefield", "0-0")]
    public void Buzzard_Wasp_Colony_eats_a_creature_or_artifact_for_a_card(string wants, bool yes, string zones, string flow)
    {
        var game = Start(new Do(wants, yes: yes));
        var (mine, stone) = (Mine(game), Stone(game));
        Foe(game);
        var it = Play(game, "Buzzard-Wasp Colony", "{3}{B}");
        Assert.Equal((zones, flow, "2/2 Flying"), (Zones(game, mine, stone), Flow(game), Is(game, it)));
    }

    [Fact]
    public void Buzzard_Wasp_Colony_inherits_every_kind_of_counter()
    {
        var game = Start(new Do(yes: false));
        var it = Put(game, "Buzzard-Wasp Colony");
        Settle(game);
        var (mine, foe) = (Mine(game), Foe(game));
        Count(game, foe, "+1/+1", 5);
        Count(game, mine, "+1/+1", 2);
        Count(game, mine, "charge", 3);
        Dies(game, Mine(game));
        Dies(game, foe);
        Assert.Equal("2/2 Flying", Is(game, it));
        Dies(game, mine);
        Assert.Equal((2, 3, "4/4"), (Counters(game, it), Counters(game, it, "charge"), PT(game, it)));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard, "3-0")]
    [InlineData(false, Zone.Battlefield, "0-0")]
    public void Impaler_Shrike_may_be_sacrificed_for_three_cards(bool yes, Zone zone, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Impaler Shrike", "{2}{U}{U}");
        Assert.Equal("3/1 Flying", Is(game, it));
        Fight(game, [it]);
        Assert.Equal((zone, flow, 17), (In(game, it), Flow(game), Life(game, P1)));
        var second = Put(game, "Impaler Shrike");
        Smite(game, second);
        Before(game, () => Bounce(game, second));
        Assert.Equal(flow, Flow(game));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard, "1-0")]
    [InlineData(false, Zone.Battlefield, "0-0")]
    public void Curse_of_Silence_taxes_the_named_spell_and_sells_a_card(bool yes, Zone zone, string flow)
    {
        var game = Start(new Do("P1", yes: yes, says: "Secret"));
        var (held, other) = (Held(game, Trick("{1}", name: "Secret"), P1), Held(game, Trick("{1}", name: "Open"), P1));
        game.Emit(new Revealed([held, other]));
        var it = Play(game, "Curse of Silence", "{W}");
        Assert.Equal(P1, game.State.Object(it).AttachedToPlayer);
        Turn(game, P1);
        Assert.False(For(game, held, "{2}", by: P1));
        As(game, other, "{1}", by: P1);
        Assert.Equal((Zone.Battlefield, "0-0"), (In(game, it), Flow(game)));
        Turn(game, P0);
        As(game, Trick("{1}", name: "Secret"), "{1}");
        Assert.Equal((Zone.Battlefield, "0-0"), (In(game, it), Flow(game)));
        Turn(game, P1);
        As(game, held, "{3}", by: P1, settle: false);
        Top1(game);
        Assert.Equal((zone, flow, Zone.Stack), (In(game, it), Flow(game), In(game, held)));
    }

    [Theory]
    [InlineData("Instant", "Arcane", true, Zone.Graveyard, "1-0")]
    [InlineData("Creature", "Spirit", true, Zone.Graveyard, "1-0")]
    [InlineData("Creature", "Spirit", false, Zone.Battlefield, "0-0")]
    [InlineData("Creature", "Bear", true, Zone.Battlefield, "0-0")]
    public void Dreamcatcher_may_be_sacrificed_for_a_Spirit_or_Arcane_spell(string type, string subtype, bool yes, Zone zone, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Dreamcatcher", "{U}");
        Theirs(game, () => As(game, Trick("{1}", type) with { Subtypes = [subtype] }, "{1}", by: P1));
        Assert.Equal((Zone.Battlefield, "1/1"), (In(game, it), PT(game, it)));
        As(game, Trick("{1}", type) with { Subtypes = [subtype] }, "{1}");
        Assert.Equal((zone, flow), (In(game, it), Flow(game)));
    }

    [Fact]
    public void Mystery_Key_opens_for_three_cards_and_must()
    {
        var game = Start(new Do("Mine", yes: false));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Mystery Key", "{1}{U}");
        OnlyAsASorcery(game, it, "{1}", "equip");
        Pay(game, it, "{1}", "equip");
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal((Zone.Battlefield, "0-0"), (In(game, it), Flow(game)));
        Fight(game, [mine]);
        Assert.Equal((Zone.Graveyard, "3-0"), (In(game, it), Flow(game)));
        it = Wear(game, "Mystery Key", mine);
        Smite(game, mine);
        Before(game, () => Bounce(game, it));
        Assert.Equal("3-0", Flow(game));
    }

    [Theory]
    [InlineData(true, 3, "3-3")]
    [InlineData(false, 3, "0-0")]
    [InlineData(true, 0, "0-0")]
    public void Book_Devourer_turns_over_your_hand(bool yes, int held, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Book Devourer", "{5}{R}");
        Assert.Equal("4/5 Trample", Is(game, it));
        for (var i = 0; i < held; i++) Junk(game);
        Fight(game, [it]);
        Assert.Equal((flow, held, yes ? held : 0), (Flow(game), Hand(game), GraveOf(game).Split(',').Count(x => x == "Junk")));
    }

    [Theory]
    [InlineData(true, 3, "3-3")]
    [InlineData(false, 3, "0-0")]
    [InlineData(true, 0, "0-0")]
    public void Forgotten_Creation_turns_over_your_hand_each_upkeep(bool yes, int held, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Forgotten Creation", "{3}{U}");
        var big = Foe(game, 4, 4);
        for (var i = 0; i < held; i++) Junk(game);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("0-0", Flow(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((flow, held), (Flow(game), Hand(game)));
        game.Emit(new StepBegan(Step.Main1, P0));
        Declare(game, it);
        Assert.Equal("", Blocks(game, (big, it)));
    }

    [Theory]
    [InlineData(7, "7-0", 13)]
    [InlineData(0, "0-0", 20)]
    public void Necrodominance_sells_any_number_of_cards_for_life(int pays, string flow, int life)
    {
        var game = Start(new Do(number: pays));
        Play(game, "Necrodominance", "{B}{B}{B}");
        Turn(game, P1, Step.End);
        Assert.Equal("0-0", Flow(game));
        Turn(game, P0, Step.Draw);
        Assert.Equal("0-0", Flow(game));
        Go(game, Step.End);
        Assert.Equal((flow, life), (Flow(game), Life(game)));
        Go(game, Step.Cleanup);
        Assert.Equal((Math.Min(5, pays), 0), (Hand(game), Buried(game)));
    }

    [Fact]
    public void Necrodominance_exiles_what_would_reach_your_graveyard()
    {
        var game = Start();
        Put(game, "Necrodominance");
        var (mine, foe, token, top) = (Mine(game), Foe(game), Mine(game), Top(game, "Forest"));
        game.MoveToZone(top, Zone.Graveyard);
        Dies(game, mine);
        Dies(game, foe);
        Assert.Equal("Exile,Exile,Graveyard", Zones(game, top, mine, foe));
        Assert.Equal(Zone.Exile, In(game, Spell(game, "{1}")));
        Turn(game, P1, Step.Draw);
        Assert.Equal("1-0", Flow(game, P1));
    }

    [Theory]
    [InlineData("{3}", 3, "3-0", "5/5", 0)]
    [InlineData("{3}", 2, "2-0", "4/4", 1)]
    [InlineData("{3}", 0, "0-0", "2/2", 3)]
    [InlineData("", 3, "0-0", "2/2", 0)]
    public void Starks_Ingenuity_sells_x_cards_each_of_which_strengthens(string mana, int pays, string flow, string size, int left)
    {
        var game = Start(new Do("Mine", number: pays));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Stark's Ingenuity", "{2}{U}", settle: false);
        Assert.Equal("Mine", Offer(game));
        ResolveTop(game);
        Pool(game, mana);
        Settle(game);
        Assert.Equal((flow, size, left), (Flow(game), PT(game, mine), game.P0().Pool.Total));
        Draws(game, 1, P1);
        Assert.Equal(size, PT(game, mine));
        Draws(game, 1);
        Assert.Equal((int.Parse(size[..1]) + 1, "2/2"), (Now(game, mine).Power, PT(game, foe)));
    }

    [Theory]
    [InlineData(true, true, "Graveyard,Graveyard")]
    [InlineData(true, false, "Battlefield,Battlefield")]
    [InlineData(false, true, "Battlefield,Battlefield")]
    public void Skyfisher_Spider_eats_another_to_destroy_a_nonland(bool fodder, bool yes, string zones)
    {
        var game = Start(new Do("Fodder|Stone", yes: yes));
        var food = fodder ? Mine(game, name: "Fodder") : Stone(game, name: "Rock");
        var stone = Stone(game, P1);
        Put(game, "Plains", P1);
        var it = Play(game, "Skyfisher Spider", "{2}{B}{G}");
        Assert.Equal(("3/3 Reach", zones), (Is(game, it), Zones(game, food, stone)));
        if (fodder && yes) Assert.Equal("Skyfisher Spider,Stone", Offer(game));
        else Assert.DoesNotContain(Of(game).Asked.OfType<ChooseTargets>(), x => x.Prompt.Contains("target"));
    }

    [Theory]
    [InlineData(true, 23, Zone.Exile)]
    [InlineData(false, 20, Zone.Graveyard)]
    public void Skyfisher_Spider_dying_gains_a_life_per_creature_card_and_is_exiled(bool yes, int life, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Put(game, "Skyfisher Spider");
        Settle(game);
        Grave(game, Bear);
        Grave(game, Bear);
        Grave(game, Trick());
        Grave(game, Bear, P1);
        Dies(game, it);
        Assert.Equal((life, zone), (Life(game), In(game, it)));
    }

    [Theory]
    [InlineData(true, true, "Exile,Exile,Battlefield")]
    [InlineData(true, false, "Graveyard,Battlefield,Battlefield")]
    [InlineData(false, true, "Graveyard,Battlefield,Battlefield")]
    public void Masked_Vandal_trades_a_dead_creature_for_an_artifact_or_enchantment(bool creature, bool yes, string zones)
    {
        var game = Start(new Do("Dead|Theirs", yes: yes));
        var dead = Grave(game, creature ? Creature("Dead") : Trick(name: "Dead"));
        Grave(game, Creature("Yours"), P1);
        var (theirs, stone) = (Charm(game, P1, "Theirs"), Stone(game));
        Foe(game);
        var it = Play(game, "Masked Vandal", "{1}{G}");
        Assert.Equal((zones, true, "1/3"), (Zones(game, dead, theirs, stone), Now(game, it).Subtypes.Contains("Goat") || Has(game, it, "Changeling"), PT(game, it)));
        Assert.Equal("Theirs", Offer(game, "target"));
    }

    [Theory]
    [InlineData(true, "Exile,Hand,Hand", "4/4 White Creature Spirit")]
    [InlineData(false, "Hand,Hand,Hand", "")]
    public void Severance_Priest_exiles_a_card_and_leaves_a_Spirit_for_it(bool yes, string zones, string made)
    {
        var game = Start(new Do("Big|P1", yes: yes));
        ObjectId[] held = [Held(game, Creature("Big", cost: "{3}{G}"), P1), Held(game, Trick("{1}", name: "Small"), P1), Held(game, "Plains", P1)];
        var it = Play(game, "Severance Priest", "{W}{B}{G}");
        Assert.Equal(("3/3 Deathtouch", zones), (Is(game, it), Zones(game, held)));
        if (yes) Assert.Equal("Big,Small", Offer(game));
        Bounce(game, it);
        Settle(game);
        Assert.Equal((made, "", yes ? Zone.Exile : Zone.Hand), (Made(game, P1), Made(game), In(game, held[0])));
    }

    [Fact]
    public void Severance_Priest_gone_first_exiles_for_good_without_a_Spirit()
    {
        var game = Start(new Do("Big"));
        var big = Held(game, Creature("Big", cost: "{3}{G}"), P1);
        var it = Put(game, "Severance Priest");
        game.CheckStateAndTriggers();
        Bounce(game, it);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Settle(game);
        Assert.Equal((Zone.Exile, ""), (In(game, big), Made(game, P1)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Wanderwine_Prophets_trade_a_Merfolk_for_another_turn(bool yes, int turns)
    {
        var game = Start(new Do("Fish|Other"));
        var (fish, bear) = (Mine(game, name: "Fish", type: "Merfolk"), Mine(game));
        var it = Play(game, "Wanderwine Prophets", "{4}{U}{U}");
        Assert.Equal(("4/4", "Exile,Battlefield"), (PT(game, it), Zones(game, fish, bear)));
        var other = Mine(game, name: "Other", type: "Merfolk");
        if (!yes) Say(game, "", "no");
        Fight(game, [it]);
        Assert.Equal((turns, yes ? Zone.Graveyard : Zone.Battlefield, Zone.Battlefield), (game.ExtraTurns.Count, In(game, other), In(game, it)));
        if (yes) Assert.Equal((P0, "Other,Wanderwine Prophets"), (game.ExtraTurns.Peek(), Offer(game)));
        Dies(game, it);
        Assert.Equal(Zone.Battlefield, In(game, fish));
    }

    [Fact]
    public void Wanderwine_Prophets_without_a_Merfolk_are_sacrificed()
    {
        var game = Start();
        Mine(game);
        Foe(game, type: "Merfolk");
        Assert.Equal(Zone.Graveyard, In(game, Play(game, "Wanderwine Prophets", "{4}{U}{U}")));
    }

    [Theory]
    [InlineData(true, 2, "3-2")]
    [InlineData(true, 0, "3-0")]
    [InlineData(false, 2, "0-0")]
    public void Jackdaw_trades_your_hand_for_a_card_per_artifact(bool yes, int held, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Jackdaw", "{1}{U}{R}");
        Stone(game);
        Stone(game);
        Stone(game, P1);
        Assert.False(Offered(game, it, text: "crew"));
        Mine(game);
        Assert.False(Offered(game, it, text: "crew"));
        var crew = Mine(game, 3, 3, "Crew");
        Pay(game, it, text: "crew");
        Assert.Equal(("4/4", true), (PT(game, it), Tapped(game, crew)));
        for (var i = 0; i < held; i++) Junk(game);
        Fight(game, [it]);
        Assert.Equal((flow, 16), (Flow(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 2, "3-3")]
    [InlineData(true, 0, "1-1")]
    [InlineData(false, 2, "0-1")]
    public void Astonishing_Spider_Man_trades_your_hand_for_a_card_per_discard_this_turn(bool yes, int held, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = As(game, "Astonishing Spider-Man", "{2}{U}{R}");
        Assert.Equal("4/4 Reach", Is(game, it));
        game.Discard(P0, Junk(game));
        game.Discard(P1, Junk(game, P1));
        for (var i = 0; i < held; i++) Junk(game);
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, it);
        Assert.Equal(flow, Flow(game));
    }

    [Theory]
    [InlineData("{U}{R}", true, 1, "2-1")]
    [InlineData("{U}{U}", true, 0, "1-0")]
    [InlineData("{2}", true, 1, "0-1")]
    [InlineData("{U}{R}", false, 1, "0-0")]
    public void Moonveil_Regent_trades_your_hand_for_a_card_per_color(string mana, bool yes, int held, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Moonveil Regent", "{3}{R}");
        Assert.Equal("4/4 Flying", Is(game, it));
        for (var i = 0; i < held; i++) Junk(game);
        Spell(game, mana);
        Assert.Equal(flow, Flow(game));
        Spell(game, "{U}", by: P1);
        Assert.Equal(flow, Flow(game));
    }

    [Theory]
    [InlineData("{G}{W}", 17)]
    [InlineData("", 19)]
    public void Moonveil_Regent_dying_burns_for_your_colors_left(string cost, int life)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Moonveil Regent");
        Put(game, Thing("Banner", cost == "" ? "{U}" : "{U}{W}", "Enchantment"), P0);
        if (cost != "") Mine(game, cost: cost);
        Foe(game, cost: "{B}");
        Dies(game, it);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData("{3}", true, "2-0", 3)]
    [InlineData("{3}", false, "0-0", 1)]
    [InlineData("{2}", true, "0-0", 1)]
    public void Ezuri_proliferates_twice_for_three_and_draws_each_time(string mana, bool yes, string flow, int counters)
    {
        var game = Start(new Do("Mine|P1", yes: yes));
        var (mine, foe) = (Mine(game), Foe(game));
        Count(game, mine, "+1/+1", 1);
        var it = Play(game, "Ezuri, Stalker of Spheres", "{2}{G}{U}", settle: false);
        ResolveTop(game);
        Pool(game, mana);
        Settle(game);
        Assert.Equal((flow, counters, 0, "3/3"), (Flow(game), Counters(game, mine), Counters(game, foe), PT(game, it)));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard, 0)]
    [InlineData(false, Zone.Battlefield, 1)]
    public void Riptide_Entrancer_trades_itself_for_a_creature_of_the_player_it_hit(bool yes, Zone zone, int owner)
    {
        var game = Start(new Do(yes: yes));
        Assert.Equal("1/1", PT(game, Play(game, "Riptide Entrancer", "{1}{U}{U}")));
        var it = Way(game, "Riptide Entrancer", "{3}", "face down");
        Unmask(game, it, "{U}{U}");
        game.Emit(new SummoningSicknessCleared(P0));
        var foe = Foe(game);
        Fight(game, [it]);
        Assert.Equal((zone, owner, "Foe"), (In(game, it), game.State.Object(foe).Controller.Value, Offer(game)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(owner, game.State.Object(foe).Controller.Value);
    }

    [Theory]
    [InlineData(true, false, Zone.Graveyard, 0)]
    [InlineData(false, false, Zone.Battlefield, 1)]
    [InlineData(true, true, Zone.Battlefield, 1)]
    public void Thalakos_Deceiver_unblocked_trades_itself_for_a_creature(bool yes, bool blocked, Zone zone, int owner)
    {
        var game = Start(new Do("Foe", yes: yes));
        var it = Play(game, "Thalakos Deceiver", "{3}{U}");
        var (foe, shade) = (Foe(game), Foe(game, 0, 3, "Shade", keywords: "Shadow"));
        Charge(game, it, blocked ? [foe, shade] : [foe]);
        Assert.Equal((zone, owner), (In(game, it), game.State.Object(foe).Controller.Value));
        Turn(game, P1);
        Assert.Equal(owner, game.State.Object(foe).Controller.Value);
    }

    [Theory]
    [InlineData("{5}", "{1}", true, 0)]
    [InlineData("{5}", "{1}", false, 0)]
    [InlineData("{1}", "{1}", false, 1)]
    [InlineData("{1}", "{1}", true, 1)]
    public void Captivating_Glance_gives_the_creature_to_who_won_or_else_the_opponent(string ours, string yours, bool theirs, int owner)
    {
        var game = Start(new Do("Held"));
        var held = theirs ? Foe(game, name: "Held") : Mine(game, name: "Held");
        var it = Play(game, "Captivating Glance", "{2}{U}");
        Top(game, Creature("Ours", cost: ours));
        Top(game, Creature("Yours", cost: yours), P1);
        Turn(game, P1, Step.End);
        Assert.Equal(theirs ? 1 : 0, game.State.Object(held).Controller.Value);
        Turn(game, P0, Step.End);
        Assert.Equal((owner, P0), (game.State.Object(held).Controller.Value, game.State.Object(it).Controller));
        Dies(game, it);
        Turn(game, P1);
        Assert.Equal(owner, game.State.Object(held).Controller.Value);
    }

    [Theory]
    [InlineData(true, Zone.Exile, 1)]
    [InlineData(false, Zone.Battlefield, 0)]
    public void Act_of_Authority_exiles_again_and_passes_to_that_things_controller(bool yes, Zone zone, int owner)
    {
        var game = Start(new Do("First|Second"));
        var first = Stone(game, P1, "First");
        var it = Play(game, "Act of Authority", "{1}{W}{W}");
        Assert.Equal(Zone.Exile, In(game, first));
        var second = Charm(game, P1, "Second");
        if (!yes) Say(game, "", "no");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, second));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zone, Zone.Battlefield, owner), (In(game, second), In(game, it), game.State.Object(it).Controller.Value));
    }

    [Fact]
    public void Act_of_Authority_aimed_at_your_own_stays_yours()
    {
        var game = Start(new Do("Own"));
        Stone(game, P1);
        var it = Put(game, "Act of Authority");
        Settle(game);
        var own = Stone(game, name: "Own");
        Stone(game, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Exile, P0), (In(game, own), game.State.Object(it).Controller));
    }

    [Theory]
    [InlineData(true, Zone.Hand, 24)]
    [InlineData(false, Zone.Battlefield, 20)]
    public void Niambi_saves_another_creature_for_its_mana_value_in_life(bool yes, Zone zone, int life)
    {
        var game = Start(new Do("Mine", yes: yes));
        var (mine, foe) = (Mine(game, cost: "{3}{G}"), Foe(game));
        Turn(game, P1, Step.Upkeep);
        var it = Play(game, "Niambi, Esteemed Speaker", "{W}{U}");
        Assert.Equal((zone, life, "2/1", "Mine"), (In(game, mine), Life(game), PT(game, it), Offer(game)));
    }

    [Fact]
    public void Niambi_gains_nothing_when_the_creature_is_gone_and_trades_legends_for_cards()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, cost: "{3}{G}");
        var it = Put(game, "Niambi, Esteemed Speaker");
        Before(game, () => game.MoveToZone(mine, Zone.Graveyard));
        Assert.Equal((Zone.Graveyard, 20), (In(game, mine), Life(game)));
        Junk(game);
        Assert.False(Offered(game, it, "{1}{W}{U}"));
        var legend = Held(game, "Niambi, Esteemed Speaker");
        Pay(game, it, "{1}{W}{U}{T}");
        Assert.Equal((Zone.Graveyard, "2-1"), (In(game, legend), Flow(game)));
    }

    [Fact]
    public void Spinal_Embrace_borrows_a_creature_for_a_combat_and_then_its_life()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe) = (Mine(game), Foe(game, 3, 4));
        Tire(game, foe);
        var it = Held(game, "Spinal Embrace");
        Assert.False(For(game, it, "{3}{U}{U}{B}"));
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        foreach (var less in TooLittle("{3}{U}{U}{B}")) Assert.False(For(game, it, less));
        As(game, it, "{3}{U}{U}{B}");
        Assert.Equal(("Foe", P0, "U", "3/4 Haste"), (Offer(game), game.State.Object(foe).Controller, Turned(game, foe), Is(game, foe)));
        Go(game, Step.End);
        Assert.Equal((Zone.Graveyard, P1, 24), (In(game, foe), game.State.Object(foe).Owner, Life(game)));
    }

    [Fact]
    public void Spinal_Embrace_gains_nothing_when_the_creature_is_gone_by_then()
    {
        var game = Start(new Do("Foe"), new Do("Foe"));
        var foe = Foe(game, 3, 4);
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        As(game, "Spinal Embrace", "{3}{U}{U}{B}");
        As(game, "Ray of Command", "{3}{U}", by: P1);
        Assert.Equal(P1, game.State.Object(foe).Controller);
        Go(game, Step.End);
        Assert.Equal((Zone.Battlefield, 20), (In(game, foe), Life(game)));
    }

    [Fact]
    public void Mazemind_Tome_scries_and_draws_until_its_fourth_page()
    {
        var game = Start();
        var it = Play(game, "Mazemind Tome", "{2}");
        Pay(game, it, "{T}", "scry");
        Assert.Equal(("1", 1, "0-0"), (Scried(game), Counters(game, it, "page"), Flow(game)));
        game.Untap(it);
        Pay(game, it, "{2}{T}", "draw");
        Assert.Equal((2, "1-0"), (Counters(game, it, "page"), Flow(game)));
        game.Untap(it);
        Pay(game, it, "{2}{T}", "draw");
        Assert.Equal((Zone.Battlefield, 20), (In(game, it), Life(game)));
        game.Untap(it);
        Pay(game, it, "{2}{T}", "draw");
        Assert.Equal((Zone.Exile, 24, "3-0"), (In(game, it), Life(game), Flow(game)));
    }

    [Fact]
    public void Mazemind_Tome_gone_in_response_gives_no_life()
    {
        var game = Start();
        var it = Put(game, "Mazemind Tome");
        game.Emit(new CountersChanged(it, "page", 4));
        Before(game, () => game.MoveToZone(it, Zone.Graveyard));
        Assert.Equal((Zone.Graveyard, 20), (In(game, it), Life(game)));
    }

    [Theory]
    [InlineData(true, true, Zone.Graveyard, 25)]
    [InlineData(true, false, Zone.Exile, 20)]
    [InlineData(false, true, Zone.Exile, 20)]
    public void Ruin_Processor_processes_an_opponents_card_as_it_is_cast(bool theirs, bool yes, Zone zone, int life)
    {
        var game = Start(new Do("Gone", yes: yes));
        var gone = Put(game, Trick(name: "Gone"), theirs ? P1 : P0, Zone.Exile);
        var it = Play(game, "Ruin Processor", "{7}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((zone, life), (In(game, gone), Life(game)));
        Settle(game);
        Assert.Equal("7/8", PT(game, it));
    }

    [Theory]
    [InlineData(true, false, Zone.Hand, 23)]
    [InlineData(false, false, Zone.Battlefield, 20)]
    [InlineData(true, true, Zone.Battlefield, 20)]
    public void Geothermal_Kami_returns_an_enchantment_of_yours_for_life(bool yes, bool theirs, Zone zone, int life)
    {
        var game = Start(new Do(yes: yes));
        var charm = Charm(game, theirs ? P1 : P0);
        Stone(game);
        var it = Play(game, "Geothermal Kami", "{3}{G}");
        Assert.Equal((zone, life, "4/3"), (In(game, charm), Life(game), PT(game, it)));
    }

    [Theory]
    [InlineData("Carrion Imp", "{3}{B}", "2/3 Flying", true, 22)]
    [InlineData("Carrion Imp", "{3}{B}", "2/3 Flying", false, 20)]
    [InlineData("Mardu Woe-Reaper", "{W}", "2/1", true, 21)]
    [InlineData("Mardu Woe-Reaper", "{W}", "2/1", false, 20)]
    public void Carrion_Imp_and_Mardu_Woe_Reaper_exile_a_dead_creature_for_life(string card, string mana, string looks, bool yes, int life)
    {
        var game = Start(new Do("Dead", yes: yes));
        var dead = Grave(game, Creature("Dead"), P1);
        Grave(game, Trick());
        Grave(game, Creature("Ours"));
        var it = Play(game, card, mana);
        Assert.Equal((looks, yes ? Zone.Exile : Zone.Graveyard, life, "Dead,Ours"), (Is(game, it), In(game, dead), Life(game), Offer(game)));
    }

    [Theory]
    [InlineData("Carrion Imp")]
    [InlineData("Mardu Woe-Reaper")]
    public void Carrion_Imp_and_Mardu_Woe_Reaper_gain_nothing_for_a_card_already_gone(string card)
    {
        var game = Start(new Do("Dead"));
        var dead = Grave(game, Creature("Dead"), P1);
        Put(game, card);
        Before(game, () => Bounce(game, dead));
        Assert.Equal((Zone.Hand, 20), (In(game, dead), Life(game)));
    }

    [Fact]
    public void Mardu_Woe_Reaper_sees_your_other_Warriors()
    {
        var game = Start(new Do("Dead"));
        Put(game, "Mardu Woe-Reaper");
        Settle(game);
        Grave(game, Creature("Dead"), P1);
        Dwarf(game, "Bear");
        Dwarf(game, "Warrior", P1);
        Assert.Equal((20, 1), (Life(game), Buried(game, P1)));
        Dwarf(game, "Warrior");
        Assert.Equal((21, 0), (Life(game), Buried(game, P1)));
    }

    [Theory]
    [InlineData("Soul Net", "{1}", "creature", "{1}", true, 21)]
    [InlineData("Soul Net", "{1}", "their creature", "{1}", true, 21)]
    [InlineData("Soul Net", "{1}", "creature", "{1}", false, 20)]
    [InlineData("Soul Net", "{1}", "creature", "", true, 20)]
    [InlineData("Soul Net", "{1}", "artifact", "{1}", true, 20)]
    [InlineData("Tablet of Epityr", "{1}", "artifact", "{1}", true, 21)]
    [InlineData("Tablet of Epityr", "{1}", "artifact", "{1}", false, 20)]
    [InlineData("Tablet of Epityr", "{1}", "artifact", "", true, 20)]
    [InlineData("Tablet of Epityr", "{1}", "their artifact", "{1}", true, 20)]
    [InlineData("Tablet of Epityr", "{1}", "creature", "{1}", true, 20)]
    public void Soul_Net_and_Tablet_of_Epityr_sell_a_life_for_what_dies(string card, string cost, string what, string mana, bool yes, int life)
    {
        var game = Start(new Do(yes: yes));
        Play(game, card, cost);
        var id = what switch { "creature" => Mine(game), "their creature" => Foe(game), "artifact" => Stone(game), _ => Stone(game, P1) };
        Pool(game, mana);
        Dies(game, id);
        Assert.Equal((life, life == 21 ? 0 : Symbols(mana).Count), (Life(game), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("Apothecary Initiate", "{W}", "{W}", "{1}", true, 21)]
    [InlineData("Apothecary Initiate", "{W}", "{W}{G}", "{1}", true, 21)]
    [InlineData("Apothecary Initiate", "{W}", "{G}", "{1}", true, 20)]
    [InlineData("Apothecary Initiate", "{W}", "{W}", "{1}", false, 20)]
    [InlineData("Apothecary Initiate", "{W}", "{W}", "", true, 20)]
    [InlineData("Jeweled Torque", "{2}", "{R}", "{2}", true, 22)]
    [InlineData("Jeweled Torque", "{2}", "{W}", "{2}", true, 20)]
    [InlineData("Jeweled Torque", "{2}", "{R}", "{2}", false, 20)]
    [InlineData("Jeweled Torque", "{2}", "{R}", "{1}", true, 20)]
    public void Apothecary_Initiate_and_Jeweled_Torque_sell_life_for_any_players_spell_of_a_color(string card, string cost, string spell, string mana, bool yes, int life)
    {
        foreach (var by in new[] { P0, P1 })
        {
            var game = Start(new Do(yes: yes, says: "Red"));
            var it = Play(game, card, cost);
            if (card[0] == 'A') Assert.Equal("1/1", PT(game, it));
            As(game, Trick(spell, "Instant"), spell, by: by, settle: false);
            Pool(game, mana);
            Settle(game);
            Assert.Equal((life, 20), (Life(game), Life(game, P1)));
        }
    }

    [Theory]
    [InlineData("Artifact", "{1}", true, 23)]
    [InlineData("Artifact", "{1}", false, 20)]
    [InlineData("Artifact", "", true, 20)]
    [InlineData("Enchantment", "{1}", true, 20)]
    public void Lifesmith_sells_three_life_for_an_artifact_spell(string type, string mana, bool yes, int life)
    {
        var game = Start(new Do(yes: yes));
        Assert.Equal("2/1", PT(game, Play(game, "Lifesmith", "{1}{G}")));
        Theirs(game, () => Spell(game, "{1}", "Artifact", P1));
        Spell(game, "{1}", type, settle: false);
        Pool(game, mana);
        Settle(game);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Living_Artifact_stores_your_damage_and_gives_back_a_life_each_upkeep()
    {
        var game = Start(new Do("Stone"));
        var (stone, foe) = (Stone(game, P1), Foe(game));
        var it = Play(game, "Living Artifact", "{G}");
        Assert.Equal(((ObjectId?)stone, "Stone"), (game.State.Object(it).AttachedTo, Offer(game)));
        Hit(game, foe, P0, 2);
        Hit(game, foe, P0, 1, combat: false);
        Hit(game, foe, P1, 4);
        Gain(game, -5);
        Assert.Equal((3, 12), (Counters(game, it, "vitality"), Life(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((3, 12), (Counters(game, it, "vitality"), Life(game)));
        for (var i = 1; i <= 3; i++)
        {
            Turn(game, P0, Step.Upkeep);
            Assert.Equal((3 - i, 12 + i), (Counters(game, it, "vitality"), Life(game)));
        }
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((0, 15), (Counters(game, it, "vitality"), Life(game)));
        Hit(game, foe, P0, 1);
        Say(game, "", "no");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, 14), (Counters(game, it, "vitality"), Life(game)));
    }

    [Theory]
    [InlineData("Dinosaur", true, 22)]
    [InlineData("Dinosaur", false, 20)]
    [InlineData("Bear", true, 20)]
    public void Priest_of_the_Wakening_Sun_gains_life_for_a_Dinosaur_shown(string type, bool yes, int life)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Priest of the Wakening Sun", "{W}");
        var card = Held(game, Body("Beast", type: type));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(20, Life(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((life, Zone.Hand, life == 22), (Life(game), In(game, card), game.State.Object(card).IsKnownTo(P1)));
    }

    [Fact]
    public void Priest_of_the_Wakening_Sun_finds_a_Dinosaur()
    {
        var game = Start(new Do("Dino|Ox"));
        var it = Put(game, "Priest of the Wakening Sun");
        Deck(game, "Ox:1 Ox:2");
        var dino = Top(game, Body("Dino", type: "Dinosaur"));
        Pay(game, it, "{3}{W}{W}");
        Assert.Equal((Zone.Graveyard, "Dino", true, 1), (In(game, it), HandOf(game), game.State.Object(dino).IsKnownTo(P1), game.Log.OfType<LibraryShuffled>().Count(x => x.EffectOf is not null)));
    }

    [Fact]
    public void Exemplar_of_Strength_sheds_a_counter_for_a_life_with_each_attack()
    {
        var game = Start(new Do("Exemplar of Strength"));
        Foe(game);
        var it = Play(game, "Exemplar of Strength", "{1}{G}");
        Assert.Equal(("1/1", "Exemplar of Strength"), (PT(game, it), Offer(game)));
        for (var i = 1; i <= 4; i++)
        {
            Fresh(game);
            Declare(game, it);
            Assert.Equal((Math.Max(0, 3 - i), Math.Min(23, 20 + i)), (Counters(game, it, "-1/-1"), Life(game)));
        }
        var mine = Mine(game, 4, 4);
        Say(game, "", "Mine");
        game.Emit(new CombatEnded());
        game.Emit(new StepBegan(Step.Main2, P0));
        var second = Play(game, "Exemplar of Strength", "{1}{G}");
        Assert.Equal("1/1; 4/4", Is(game, mine, second));
        Declare(game, second);
        Assert.Equal((23, 3), (Life(game), Counters(game, mine, "-1/-1")));
    }

    [Theory]
    [InlineData("Artifact", "{1}", true, 2)]
    [InlineData("Artificer", "{1}", true, 2)]
    [InlineData("Artifact", "{1}", false, 0)]
    [InlineData("Artifact", "", true, 0)]
    [InlineData("Bear", "{1}", true, 0)]
    public void Era_of_Innovation_sells_energy_for_artifacts_and_Artificers(string type, string mana, bool yes, int energy)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Era of Innovation", "{1}{U}");
        Pool(game, mana);
        Dwarf(game, type, P1);
        Assert.Equal(0, game.P0().Energy);
        Dwarf(game, type);
        Assert.Equal((energy, energy == 2 ? 0 : Symbols(mana).Count), (game.P0().Energy, game.P0().Pool.Total));
    }

    [Fact]
    public void Era_of_Innovation_counts_an_artifact_Artificer_once_and_turns_six_energy_into_three_cards()
    {
        var game = Start();
        var it = Put(game, "Era of Innovation");
        Pool(game, "{2}");
        Come(game, Body("Both", type: "Artificer") with { Types = ["Artifact", "Creature"] });
        Assert.Equal(2, game.P0().Energy);
        game.Emit(new EnergyChanged(P0, 3));
        Assert.False(Offered(game, it));
        game.Emit(new EnergyChanged(P0, 2));
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, 1, "3-0"), (In(game, it), game.P0().Energy, Flow(game)));
    }

    [Theory]
    [InlineData("Mine", true, "Hand,Battlefield", "2")]
    [InlineData("Stone", true, "Battlefield,Hand", "2")]
    [InlineData("Mine", false, "Battlefield,Battlefield", "")]
    public void Stockpiling_Celebrant_returns_another_permanent_to_scry(string wants, bool yes, string zones, string scried)
    {
        var game = Start(new Do(wants, yes: yes));
        var (mine, stone) = (Mine(game), Stone(game));
        Foe(game);
        game.Emit(new Tapped(Put(game, "Forest")));
        var it = Play(game, "Stockpiling Celebrant", "{2}{W}");
        Assert.Equal((zones, scried, "3/2", "Mine,Stone"), (Zones(game, mine, stone), Scried(game), PT(game, it), Offer(game, "target")));
    }

    [Theory]
    [InlineData("counter", 2, true, "3/2", "")]
    [InlineData("token", 2, true, "2/1", "1/1 White Creature Spirit")]
    [InlineData("counter", 2, false, "2/1", "")]
    [InlineData("counter", 1, true, "2/1", "")]
    public void Descendant_of_Storms_may_pay_to_endure(string how, int lands, bool yes, string size, string made)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Descendant of Storms", "{W}");
        Lands(game, "Plains", lands);
        if (how == "token") Say(game, "Endure", "token");
        Declare(game, it);
        Assert.Equal((size, made), (PT(game, it), Made(game)));
    }

    [Theory]
    [InlineData("{5}", "TU")]
    [InlineData("{2}", "UU")]
    public void Pollen_Lullaby_holds_the_other_players_creatures_after_a_clash_won(string ours, string taps)
    {
        var game = Start();
        var (foe, mine) = (Foe(game), Mine(game));
        Tire(game, foe, mine);
        Top(game, Creature("Ours", cost: ours));
        Top(game, Creature("Yours", cost: "{2}"), P1);
        As(game, "Pollen Lullaby", "{1}{W}");
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.Equal(taps, Turned(game, foe, mine));
        Turn(game, P1, Step.Untap);
        Assert.Equal("U", Turned(game, foe));
    }

    [Theory]
    [InlineData(2, 2, "2-2")]
    [InlineData(2, 0, "2-0")]
    [InlineData(1, 2, "0-0")]
    public void Vaultguard_Trooper_trades_your_hand_even_an_empty_one_for_two_cards(int tapped, int held, string flow)
    {
        var game = Start();
        Play(game, "Vaultguard Trooper", "{4}{R}");
        for (var i = 0; i < tapped; i++) Tire(game, Mine(game));
        for (var i = 0; i < held; i++) Junk(game);
        Go(game, Step.End);
        Assert.Equal(flow, Flow(game));
    }

    [Fact]
    public void Forgotten_Creation_asks_nothing_of_an_empty_hand()
    {
        var game = Start();
        Put(game, "Forgotten Creation");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(0, Times(game, "discard"));
        Junk(game);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(1, Times(game, "discard"));
    }
}
