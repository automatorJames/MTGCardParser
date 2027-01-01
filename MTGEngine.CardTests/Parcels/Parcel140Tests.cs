using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 140: a hundred and thirty-six cards, each with an ability that no other card has.</summary>
public sealed class Parcel140Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("none", "yes", "no", a number); keeps what was asked and the names offered then.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        public readonly List<(string Prompt, string Names)> Offers = [];

        public readonly Dictionary<string, string> Picks = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseTargets offer) Offers.Add((offer.Prompt, string.Join(",", offer.Candidates.Select(x => Name(state, x)).Order())));
            foreach (var (part, pick) in Picks.OrderByDescending(x => x.Key.Length))
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                    switch (decision)
                    {
                        case ChooseTargets targets when pick is not ("yes" or "no") && !int.TryParse(pick, out _):
                            var names = pick.Split('|').ToList();
                            return DecisionResponse.Of(targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => names.IndexOf(Name(state, x))).Take(targets.Max));
                        case YesNo when pick is "yes" or "no": return new DecisionResponse(Yes: pick != "no");
                        case ChooseNumber when int.TryParse(pick, out var number): return new DecisionResponse(Number: number);
                        case ChooseOne one when one.Options.FindIndex(x => x.Contains(pick, StringComparison.OrdinalIgnoreCase)) is >= 0 and var at: return DecisionResponse.Choose(at);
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
    static string Offer(Game game, string part = "", PlayerId? who = null) => Of(game, who).Offers.LastOrDefault(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase)).Names;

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

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Emerge" or "Evoke" or "Devoid" or "Disguise" or "Mayhem" or "Mutate" or "Backup" or "Suspend" or "Nightbound" or "Daybound" or "Kicker" or "Devour" or "Undying" or "Melee" or "Equip" or "Ward" or "Improvise" or "Convoke" or "Delve" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle" or "Plot" or "Escape" or "Typecycling" or "Crew" or "WebSlinging" or "StartYourEngines")).Order());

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

    static ObjectId Junk(Game game, PlayerId? of = null, string name = "Junk") => Held(game, Trick(name: name), of);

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

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static ObjectId Token(Game game, PlayerId? of = null, string name = "Tok", string cost = "", int power = 1, int toughness = 1) => Put(game, Body(name, power, toughness, "Goblin", cost) with { IsToken = true }, of ?? P0);

    /// <summary>The names of a player's permanents.</summary>
    static string Board(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Card.Name).Order());

    static string ExileOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Exile.Select(x => game.State.Object(x).Card.Name).Order());

    static bool Shuffled(Game game, PlayerId? of = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (of ?? P0) && x.EffectOf is not null);

    static CardDefinition Legend(string name, string cost, int power = 2, int toughness = 2, string type = "Bear") => Body(name, power, toughness, type, cost) with { Supertypes = ["Legendary"] };

    /// <summary>Has the next coin be won or lost by who flips it.</summary>
    static void Coin(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next(2);
    }

    /// <summary>Has the next d20 come up as said.</summary>
    static void Roll(Game game, int number)
    {
        while (game.Rng.Copy().Next(1, 21) != number) game.Rng.Next(1, 21);
    }

    static string Tops(Game game, int count, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.Take(count).Select(x => game.State.Object(x).Card.Name));

    static int Energy(Game game) => game.P0().Energy;

    static bool Playable(Game game, ObjectId card, string mana = "", PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    static void Land(Game game, ObjectId card)
    {
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == card), P0);
        Settle(game);
    }

    static void Fresh(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Untapped(id));
    }

    static ObjectId Outside(Game game, string name)
    {
        var id = new ObjectId(GameState.OutsideIds + game.State.OutsideOf(P0).Count() + game.State.OutsideOf(P1).Count());
        game.Emit(new ObjectCreated(new GameObject(id, Named(name), P0, P0, Zone.Outside)));
        return id;
    }

    static bool Phased(Game game, ObjectId id) => game.State.Object(id).PhasedOut;

    static CardDefinition Walker(string name, string type = "Jace") => Thing(name, "{3}", "Planeswalker") with { Subtypes = [type] };

    static ObjectId Walks(Game game, string name, string type = "Jace", int loyalty = 3, PlayerId? of = null)
    {
        var id = Put(game, Walker(name, type), of ?? P0);
        game.Emit(new CountersChanged(id, "loyalty", loyalty));
        return id;
    }

    static void Sacrifices(Game game, ObjectId id, PlayerId? who = null)
    {
        game.Sacrifice(who ?? P0, id);
        Settle(game);
    }

    /// <summary>Has the next coins come up as said: 'W' for one that is heads, or won by who flips it.</summary>
    static void Coins(Game game, string wanted)
    {
        string Coming()
        {
            var rng = game.Rng.Copy();
            return string.Concat(wanted.Select(_ => rng.Next(2) == 0 ? 'W' : 'L'));
        }
        while (Coming() != wanted) game.Rng.Next(2);
    }

    static bool Marked(Game game, ObjectId id, string what) => game.State.Temporary.Any(x => x.Target == id && x.Restrictions?.Contains(what) == true && x.ActiveIn(game.State));

    static bool Suspected(Game game, ObjectId id) => Marked(game, id, "Suspected");

    static bool Ever(Game game, string part, PlayerId? who = null) => Of(game, who).Asked.Any(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase));

    [Theory]
    [InlineData("Small", "Hand,Library,Library", "Small", 1)]
    [InlineData("none", "Library,Library,Library", "", 0)]
    public void Living_Phone_dying_finds_a_creature_card_of_power_2_or_less_among_five(string pick, string zones, string hand, int count)
    {
        var game = Start(new Do(yes: pick != "none"));
        Say(game, "", pick == "none" ? "no" : pick);
        var it = Play(game, "Living Phone", "{2}{W}");
        var sixth = Top(game, Body("Sixth", 1));
        Deck(game, "Rune:1:Instant Forest");
        var (big, small, tiny) = (Top(game, Body("Big", 3)), Top(game, Body("Small", 2)), Top(game, Body("Tiny", 0)));
        Dies(game, it);
        Assert.Equal((zones, hand, count, count == 0 ? null : "Small,Tiny"), (Zones(game, small, big, tiny), HandOf(game), Hand(game), Offer(game)));
        Assert.Equal(("Sixth", pick == "none" ? "Big,Forest,Rune,Small,Tiny" : "Big,Forest,Rune,Tiny"), (Tops(game, 1), Bottoms(game, 5 - count)));
        Assert.Equal(sixth, game.P0().Library[0]);
    }

    [Theory]
    [InlineData("Forest Plains", 1, 18)]
    [InlineData("Plains Island", 2, 16)]
    [InlineData("Plains Bayou", 1, 18)]
    public void Lost_in_the_Woods_takes_one_attacker_out_of_combat_for_each_Forest_revealed(string deck, int attacking, int life)
    {
        var game = Start();
        Play(game, "Lost in the Woods", "{3}{G}{G}");
        var (one, two) = (Foe(game, name: "One"), Foe(game, name: "Two"));
        var cards = Deck(game, deck);
        Turn(game, P1);
        Declare(game, one, two);
        Assert.Equal((attacking, "TT"), (game.State.Battlefield.Count(x => x.Attacking), Turned(game, one, two)));
        Assert.Equal(string.Join(",", deck.Split(' ').Order()), Bottoms(game, 2));
        Blocks(game);
        Strike(game);
        Assert.Equal(life, Life(game));
    }

    [Theory]
    [InlineData(false, "Hand")]
    [InlineData(true, "Battlefield")]
    public void Shepherd_of_the_Clouds_returns_a_cheap_permanent_card_and_beside_a_Mount_puts_it_down(bool mount, string zone)
    {
        var game = Start();
        Mine(game, name: "Steed", type: mount ? "Horse Mount" : "Horse");
        if (!mount) Foe(game, type: "Mount");
        var three = Grave(game, Thing("Three", "{3}", "Enchantment"));
        Grave(game, Thing("Four", "{4}", "Artifact"));
        Grave(game, Trick());
        Grave(game, Thing("Theirs", "{1}", "Artifact"), P1);
        var it = Play(game, "Shepherd of the Clouds", "{4}{W}");
        Assert.Equal((zone, "4/3 Flying,Vigilance"), (Zones(game, three), Is(game, it)));
        Assert.DoesNotContain(Of(game).Offers, x => x.Names.Contains("Four") || x.Names.Contains("Trick") || x.Names.Contains("Theirs"));
    }

    [Theory]
    [InlineData("{U}{U}{U}", true, "Hand,Hand")]
    [InlineData("{U}{U}{U}", false, "Hand,Graveyard")]
    [InlineData("{U}{U}{2}", true, "Hand,Graveyard")]
    public void Puppet_Master_returns_the_dead_creature_and_for_three_blue_mana_itself(string mana, bool pays, string zones)
    {
        var game = Start(new Do("Foe", yes: pays));
        var foe = Foe(game);
        var it = Play(game, "Puppet Master", "{U}{U}{U}");
        Pool(game, mana);
        Dies(game, foe);
        Assert.Equal((zones, "Foe", zones == "Hand,Hand" ? "Puppet Master" : ""), (Zones(game, foe, it), HandOf(game, P1), HandOf(game)));
    }

    [Fact]
    public void Puppet_Master_stays_dead_when_the_creature_card_was_gone_from_the_graveyard()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Puppet Master", "{U}{U}{U}");
        Pool(game, "{U}{U}{U}");
        game.MoveToZone(foe, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.MoveToZone(foe, Zone.Exile);
        Settle(game);
        Assert.Equal(("Exile,Graveyard", 3), (Zones(game, foe, it), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData(false, "4-2", "Battlefield")]
    [InlineData(true, "4-0", "gone")]
    public void Vanish_into_Memory_draws_for_the_power_it_had_and_discards_for_the_toughness_it_comes_back_with(bool token, string flow, string where)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Body("Foe") with { IsToken = token }, P1);
        Count(game, foe, "+1/+1", 2);
        Play(game, "Vanish into Memory", "{2}{W}{U}");
        Assert.Equal(("4-0", 0), (Flow(game), On(game, "Foe", P1)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, On(game, "Foe", P1));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((flow, where == "gone" ? 0 : 1), (Flow(game), On(game, "Foe", P1)));
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(flow, Flow(game));
    }

    [Theory]
    [InlineData("", "Battlefield", "Battlefield", 1)]
    [InlineData("gone", "Exile", "Graveyard", 0)]
    public void Gift_of_Immortality_brings_the_creature_back_to_its_owner_and_itself_onto_it_at_the_end_step(string but, string foes, string its, int worn)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Gift of Immortality", "{2}{W}");
        Assert.Equal(foe, game.State.Object(it).AttachedTo);
        game.Emit(new ControlChanged(foe, P0));
        Dies(game, foe);
        Assert.Equal(("Battlefield,Graveyard", P1), (Zones(game, foe, it), Whose(game, foe)));
        if (but == "gone") game.MoveToZone(foe, Zone.Exile);
        Go(game, Step.End);
        Assert.Equal((foes, its), (Zones(game, foe), Zones(game, it)));
        Assert.Equal(worn, game.State.Battlefield.Count(x => x.AttachedTo == foe));
        if (worn == 1) Assert.Equal(P0, Whose(game, it));
    }

    [Fact]
    public void Gift_of_Immortality_does_not_bring_back_a_token_nor_itself()
    {
        var game = Start(new Do("Tok"));
        var token = Token(game);
        var it = Play(game, "Gift of Immortality", "{2}{W}");
        Dies(game, token);
        Go(game, Step.End);
        Assert.Equal((0, "Graveyard"), (On(game, "Tok"), Zones(game, it)));
    }

    [Theory]
    [InlineData(3, true, "Hand", 1)]
    [InlineData(3, false, "Hand", 0)]
    [InlineData(2, true, "Battlefield", 0)]
    public void Cartographers_Hawk_returns_after_hitting_a_player_with_more_lands_and_finds_a_Plains(int theirs, bool finds, string zone, int plains)
    {
        var game = Start(new Do(yes: finds));
        for (var i = 0; i < 2; i++) Tire(game, Put(game, "Forest"));
        for (var i = 0; i < theirs; i++) Put(game, "Plains", P1);
        var it = Play(game, "Cartographer's Hawk", "{1}{W}");
        Assert.Equal("2/1 Flying", Is(game, it));
        var land = Put(game, "Plains", P0, Zone.Library);
        Put(game, "Island", P0, Zone.Library);
        Fight(game, [it]);
        Assert.Equal((18, zone, plains), (Life(game, P1), Zones(game, it), On(game, "Plains")));
        if (plains == 1) Assert.Equal(("T", true, "Plains"), (Turned(game, land), Shuffled(game), Offer(game, "")));
    }

    [Theory]
    [InlineData("discard", 0, "Hand")]
    [InlineData("battlefield", 1, "Battlefield")]
    public void Dr_Eggman_draws_and_has_the_opponent_choose_between_a_discard_and_a_Robot_for_you(string choice, int theirs, string robot)
    {
        var game = Start(new Do("Robo"), new Do(says: choice == "discard" ? "discard" : "onto the battlefield"));
        var it = Play(game, "Dr. Eggman", "{2}{U}{B}{R}");
        var (robo, other) = (Held(game, Body("Robo", type: "Robot")), Held(game, Body("Other")));
        Junk(game, P1);
        Go(game, Step.End);
        Assert.Equal((theirs, robot, "Hand", "1-0"), (Hand(game, P1), Zones(game, robo), Zones(game, other), Flow(game)));
        Assert.Equal("3/6 Flying", Is(game, it));
        Assert.DoesNotContain(Of(game).Offers, x => x.Names.Contains("Other"));
        Turn(game, P1, Step.End);
        Assert.Equal("1-0", Flow(game));
    }

    [Theory]
    [InlineData("Construct", true, "Battlefield")]
    [InlineData("Vehicle", true, "Battlefield")]
    [InlineData("Robot", false, "Hand")]
    public void Dr_Eggman_may_put_down_a_Construct_or_a_Vehicle_or_nothing(string type, bool does, string zone)
    {
        var game = Start(new Do(yes: does), new Do(says: "onto the battlefield"));
        Put(game, "Dr. Eggman");
        if (!does) Say(game, "", "none");
        var card = Held(game, Thing("Thing", "{9}", "Artifact") with { Subtypes = [type] });
        Go(game, Step.End);
        Assert.Equal((zone, "1-0", "0-0"), (Zones(game, card), Flow(game), Flow(game, P1)));
    }

    [Theory]
    [InlineData(true, "Battlefield,Graveyard,Graveyard,Battlefield", "B,X")]
    [InlineData(false, "Graveyard,Graveyard,Graveyard,Graveyard", "")]
    public void Dawnbreak_Reclaimer_returns_the_creature_you_chose_of_theirs_and_the_one_they_chose_of_yours(bool does, string zones, string back)
    {
        var game = Start(new Do("X", yes: does), new Do("B"));
        var it = Play(game, "Dawnbreak Reclaimer", "{4}{W}{W}");
        var (x, y) = (Grave(game, Body("X"), P1), Grave(game, Body("Y"), P1));
        var (a, b) = (Grave(game, Body("A")), Grave(game, Body("B")));
        Grave(game, Trick());
        Go(game, Step.End);
        Assert.Equal((zones, "5/5 Flying"), (Zones(game, x, y, a, b), Is(game, it)));
        Assert.Equal((does ? 1 : 0, does ? 1 : 0), (On(game, "X", P1), On(game, "B")));
        Assert.Equal((("X,Y"), "A,B"), (Offer(game), Offer(game, who: P1)));
        Assert.Equal(back.Length > 0, does);
    }

    [Theory]
    [InlineData("mine", 1, 0)]
    [InlineData("theirs", 0, 1)]
    public void Dawnbreak_Reclaimer_returns_the_one_there_is_when_the_other_graveyard_has_none(string whose, int mine, int theirs)
    {
        var game = Start();
        Put(game, "Dawnbreak Reclaimer");
        Grave(game, Body("Lone"), whose == "mine" ? P0 : P1);
        Go(game, Step.End);
        Assert.Equal((mine, theirs), (On(game, "Lone"), On(game, "Lone", P1)));
    }

    [Fact]
    public void Stand_or_Fall_lets_only_the_pile_they_choose_block()
    {
        var game = Start(new Do("One|Two"));
        Play(game, "Stand or Fall", "{3}{R}");
        var (a, b) = (Mine(game, name: "A"), Mine(game, name: "B"));
        var (one, two, three) = (Foe(game, name: "One"), Foe(game, name: "Two"), Foe(game, name: "Three"));
        Say(game, "", "One|Two");
        Declare(game, a, b);
        Blocks(game, (one, a), (two, b), (three, b));
        var blocking = string.Join(",", game.State.Battlefield.Where(x => x.Blocking is not null).Select(x => x.Card.Name));
        Assert.Contains(blocking, new[] { "One,Two", "Three" });
        Assert.Contains(Of(game, P1).Asked, x => x is ChooseOne or ChooseTargets or YesNo);
        Dies(game, game.State.Battlefield.First(x => x.Card.Name == "Stand or Fall").Id);
        Turn(game, P0, Step.Untap);
        Declare(game, a, b);
        Assert.Equal("One,Two,Three", Blocks(game, (one, a), (two, b), (three, b)));
    }

    [Fact]
    public void Disciple_of_Caelus_Nin_phases_out_all_but_five_of_each_player_until_it_is_gone()
    {
        var game = Start(new Do("M1|M2|M3|M4|M5"), new Do("F2|F3|F4|F5|F6"));
        var mine = Enumerable.Range(1, 6).Select(i => Mine(game, name: "M" + i)).ToArray();
        var foes = Enumerable.Range(1, 6).Select(i => Foe(game, name: "F" + i)).ToArray();
        var it = Play(game, "Disciple of Caelus Nin", "{4}{W}");
        Assert.Equal([mine[5], foes[0]], mine.Concat(foes).Where(x => Phased(game, x)));
        Assert.False(Phased(game, it));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.Equal([mine[5], foes[0]], mine.Concat(foes).Where(x => Phased(game, x)));
        Dies(game, it);
        Turn(game, P1, Step.Untap);
        Assert.Equal([mine[5]], mine.Concat(foes).Where(x => Phased(game, x)));
        Turn(game, P0, Step.Untap);
        Assert.DoesNotContain(mine, x => Phased(game, x));
    }

    [Theory]
    [InlineData("W U B R G", "1,1,1,1,1", true)]
    [InlineData("WU B R G", "2,1,1,1", false)]
    [InlineData("W U B R", "1,1,1,1", false)]
    public void Call_the_Spirit_Dragons_wins_when_each_of_five_Dragons_got_a_counter_for_its_color(string dragons, string counters, bool wins)
    {
        var game = Start();
        Play(game, "Call the Spirit Dragons", "{W}{U}{B}{R}{G}");
        var ids = dragons.Split(' ').Select(x => Mine(game, name: "D" + x, type: "Dragon", cost: string.Concat(x.Select(c => $"{{{c}}}")))).ToArray();
        var (bear, theirs) = (Mine(game, cost: "{W}"), Foe(game, type: "Dragon", cost: "{W}{U}{B}{R}{G}"));
        Assert.True(Has(game, ids[0], "Indestructible") && !Has(game, bear, "Indestructible") && !Has(game, theirs, "Indestructible"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((counters, "0,0"), (Counted(game, "+1/+1", ids), Counted(game, "+1/+1", bear, theirs)));
        Assert.Equal(wins ? P0 : null, game.State.Winner);
    }

    [Fact]
    public void Atomic_Microsizer_shrinks_a_creature_to_1_1_and_makes_it_unblockable_for_the_turn()
    {
        var game = Start(new Do("Mine|Big"));
        var (mine, big, foe) = (Mine(game), Mine(game, 5, 5, "Big"), Foe(game));
        Count(game, big, "+1/+1", 1);
        var it = Play(game, "Atomic Microsizer", "{U}");
        Pay(game, it, "{2}", "equip");
        Assert.Equal(("3/2", mine), (Is(game, mine), game.State.Object(it).AttachedTo));
        Say(game, "", "Big");
        Assert.Equal("Mine,Big", Declare(game, mine, big));
        Assert.Equal(("3/2", "2/2"), (PT(game, mine), PT(game, big)));
        Assert.Equal("", Blocks(game, (foe, big)));
        Turn(game, P0, Step.Untap);
        Say(game, "", "none");
        Declare(game, big);
        Assert.Equal(("6/6", "Foe"), (PT(game, big), Blocks(game, (foe, big))));
    }

    [Fact]
    public void Agrus_Kos_Spirit_of_Justice_suspects_what_is_not_suspected_and_exiles_what_is()
    {
        var game = Start(new Do("One"));
        var (one, two) = (Foe(game, name: "One"), Foe(game, name: "Two"));
        var it = Play(game, "Agrus Kos, Spirit of Justice", "{2}{R}{W}");
        Assert.Equal((true, false, "2/2 Menace", "2/4 DoubleStrike,Vigilance"), (Suspected(game, one), Suspected(game, two), Is(game, one), Is(game, it)));
        Say(game, "", "Two");
        Declare(game, it);
        Assert.Equal((true, "Battlefield,Battlefield"), (Suspected(game, two), Zones(game, one, two)));
        Assert.Equal("", Blocks(game, (one, it), (two, it)));
        Turn(game, P0);
        Say(game, "", "One");
        Declare(game, it);
        Assert.Equal("Exile,Battlefield", Zones(game, one, two));
        Turn(game, P0);
        Say(game, "", "none");
        Declare(game, it);
        Assert.Equal("Exile,Battlefield", Zones(game, one, two));
    }

    [Theory]
    [InlineData(0, -5, "A", 1)]
    [InlineData(-5, 0, "B", 0)]
    [InlineData(0, 0, "B", 1)]
    [InlineData(0, 0, "A", 0)]
    public void Loxodon_Peacekeeper_goes_to_who_has_the_least_life_and_you_choose_in_a_tie(int mine, int theirs, string pick, int whose)
    {
        var game = Start(second: new Do(says: "A"));
        var it = Play(game, "Loxodon Peacekeeper", "{1}{W}");
        Say(game, "", pick);
        Gain(game, mine);
        Gain(game, theirs, P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(P0, Whose(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((new PlayerId(whose), "4/4"), (Whose(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Subtlety_has_the_owner_put_a_creature_spell_on_the_top_or_bottom_of_their_library(bool top, bool evoked)
    {
        var game = Start(new Do("Spell"), new Do(says: top ? "top" : "bottom"));
        Say(game, top ? "bottom" : "top", "no", P1);
        Say(game, "", top ? "top" : "bottom", P1);
        Turn(game, P1);
        Foe(game, name: "There");
        var spell = Cast(game, Body("Spell"), P1, settle: false);
        var it = Held(game, "Subtlety");
        var (blue, red) = (Held(game, Trick("{U}", name: "Blue")), Held(game, Trick("{R}", name: "Red")));
        Say(game, "", "Blue|Spell");
        if (evoked) As(game, it, "", "with evoke", settle: false);
        else As(game, it, "{2}{U}{U}", settle: false);
        ResolveTop(game);
        if (!evoked) Assert.Equal("3/3 Flash,Flying", Is(game, it));
        Settle(game);
        Assert.Equal((evoked ? "Graveyard,Exile,Hand" : "Battlefield,Hand,Hand", "Library"), (Zones(game, it, blue, red), Zones(game, spell)));
        Assert.Equal(spell, top ? game.State.Player(P1).Library[0] : game.State.Player(P1).Library[^1]);
        Assert.Equal("Spell", Offer(game, "target"));
    }

    [Theory]
    [InlineData("creature", 9, 1, 0)]
    [InlineData("land", 9, 0, 1)]
    public void Deadbridge_Chant_mills_ten_and_returns_a_random_card_each_upkeep(string kind, int left, int down, int hand)
    {
        var game = Start();
        for (var i = 0; i < 10; i++)
            if (kind == "creature") Top(game, Body("Ox"));
        Play(game, "Deadbridge Chant", "{4}{B}{G}");
        Assert.Equal((10, 40 - (kind == "land" ? 10 : 0)), (game.P0().Graveyard.Count, Library(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(10, game.P0().Graveyard.Count);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((left, down, hand), (game.P0().Graveyard.Count, On(game, "Ox"), Hand(game)));
        Assert.DoesNotContain(Of(game).Asked, x => x is ChooseTargets);
    }

    [Fact]
    public void Power_Struggle_trades_random_permanents_of_the_same_type_in_each_upkeep()
    {
        var game = Start();
        Play(game, "Power Struggle", "{2}{U}{U}{U}");
        var (mine, foe, charm, stone) = (Mine(game), Foe(game), Charm(game, P1), Stone(game, P1));
        Turn(game, P1, Step.Upkeep);
        var after = (Whose(game, mine), Whose(game, foe), Whose(game, stone), Whose(game, charm));
        Assert.Contains(after, new[] { (P1, P0, P1, P1), (P0, P1, P1, P1) });
        game.MoveToZone(stone, Zone.Exile);
        var before = Whose(game, mine);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((before == P0 ? P1 : P0, before), (Whose(game, mine), Whose(game, foe)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((before, P1, P0), (Whose(game, mine), Whose(game, charm), Whose(game, game.State.Battlefield.First(x => x.Card.Name == "Power Struggle").Id)));
    }

    [Theory]
    [InlineData(2, false, 0)]
    [InlineData(3, false, 1)]
    [InlineData(3, true, 0)]
    public void Reptilian_Recruiter_takes_a_weak_creature_or_beside_another_Lizard_any(int power, bool lizard, int whose)
    {
        var game = Start(new Do("Foe"));
        if (lizard) Mine(game, type: "Lizard"); else Foe(game, type: "Lizard", name: "Skink");
        var foe = Foe(game, power, 5);
        Tire(game, foe);
        var it = Play(game, "Reptilian Recruiter", "{3}{R}{R}");
        Assert.Equal((new PlayerId(whose), whose == 1 ? "T" : "U", whose == 0, "4/2 Trample"), (Whose(game, foe), Turned(game, foe), Has(game, foe, "Haste"), Is(game, it)));
        Turn(game, P1);
        Assert.Equal((P1, false), (Whose(game, foe), Has(game, foe, "Haste")));
    }

    [Theory]
    [InlineData(-2, 0, true, "18:19", "18:19")]
    [InlineData(-2, 0, false, "18:20", "18:20")]
    [InlineData(0, -2, true, "20:18", "19:18")]
    [InlineData(0, 0, true, "20:20", "20:20")]
    public void Oath_of_Mages_lets_the_player_with_less_life_deal_1_damage_to_the_other_in_their_own_upkeep(int mine, int theirs, bool does, string first, string second)
    {
        var game = Start(new Do(yes: does), new Do(yes: does));
        Play(game, "Oath of Mages", "{1}{R}");
        Gain(game, mine);
        Gain(game, theirs, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(first, Lives(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(second, Lives(game));
    }

    [Fact]
    public void Zuko_Conflicted_goes_through_his_four_modes_once_each_for_2_life_and_changes_sides()
    {
        var game = Start();
        var it = Play(game, "Zuko, Conflicted", "{B}{R}");
        Say(game, "mode", "draw");
        Turn(game, P0, Step.Main1);
        Assert.Equal(("18:20", "1-0", 0), (Lives(game), Flow(game), Counters(game, it)));
        Go(game, Step.Main2);
        Say(game, "mode", "counter");
        Turn(game, P1, Step.Main1);
        Assert.Equal("18:20", Lives(game));
        Turn(game, P0, Step.Main1);
        Assert.Equal(("16:20", "1-0", 1, "3/4"), (Lives(game), Flow(game), Counters(game, it), PT(game, it)));
        Say(game, "mode", "draw");
        Turn(game, P0, Step.Main1);
        var red = game.Log.OfType<ManaAdded>().Count(x => x.Player == P0 && x.Color == Color.Red);
        Assert.Equal(("14:20", "1-0", 1), (Lives(game), Flow(game), Counters(game, it)));
        Turn(game, P0, Step.Main1);
        Assert.Equal(("12:20", P1, 0), (Lives(game), Whose(game, it), Counters(game, it)));
        Assert.True(red >= 1);
        Say(game, "mode", "draw", P1);
        Turn(game, P1, Step.Main1);
        Assert.Equal(("12:18", "1-0"), (Lives(game), Flow(game, P1)));
    }

    [Fact]
    public void Possession_Engine_holds_a_creature_that_cannot_fight_but_may_crew_it()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe, attacker) = (Mine(game), Foe(game, 3, 3), Foe(game, name: "Attacker"));
        var it = Play(game, "Possession Engine", "{3}{U}{U}");
        Assert.Equal((P0, "Attacker,Foe"), (Whose(game, foe), Offer(game, "target")));
        Use(game, it, "crew");
        Assert.Equal(("5/5", "T"), (PT(game, it), Turned(game, foe)));
        Fresh(game, foe);
        Assert.Equal("Possession Engine", Declare(game, foe, it));
        Turn(game, P1);
        Fresh(game, foe, it, mine);
        Declare(game, attacker);
        Assert.Equal("", Blocks(game, (foe, attacker)));
        Dies(game, it);
        Assert.Equal(P1, Whose(game, foe));
        Turn(game, P1);
        Assert.Equal("Foe", Declare(game, foe));
    }

    [Fact]
    public void Possession_Engine_gone_before_its_trigger_resolves_takes_nothing()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Possession Engine", "{3}{U}{U}", settle: false);
        ResolveTop(game);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(P1, Whose(game, foe));
        Turn(game, P1);
        Assert.Equal("Foe", Declare(game, foe));
    }

    [Theory]
    [InlineData(6, "1/1 Black Green Creature Insect")]
    [InlineData(5, "1/1 Black Creature Insect")]
    public void Scouring_Swarm_makes_an_Insect_for_a_land_sacrificed_or_with_seven_lands_dead_a_copy_of_itself(int dead, string made)
    {
        var game = Start();
        var it = Play(game, "Scouring Swarm", "{1}{B}{G}");
        for (var i = 0; i < dead; i++) Grave(game, "Forest");
        Settle(game);
        Assert.Equal("", Made(game));
        Sacrifices(game, Stone(game));
        Sacrifices(game, Put(game, "Plains", P1), P1);
        Assert.Equal("", Made(game));
        Sacrifices(game, Put(game, "Swamp"));
        var token = Assert.Single(Tokens(game));
        Assert.Equal((made, "1/1 Flying", "T", "1/1 Flying"), (Made(game), Is(game, token.Id), Turned(game, token.Id), Is(game, it)));
        Assert.Equal(dead == 6, token.Card.Name == "Scouring Swarm");
        Sacrifices(game, Put(game, "Swamp"));
        Assert.Equal(dead == 6 ? 3 : 2, Tokens(game).Count);
    }

    [Theory]
    [InlineData("Attacker", true, "Exile")]
    [InlineData("Attacker", false, "Battlefield")]
    [InlineData("Idle", true, "Battlefield")]
    [InlineData("Blocker", true, "Exile")]
    public void Vizier_of_Deferment_exiles_what_fought_this_turn_until_the_end_step(string target, bool does, string zone)
    {
        var game = Start(new Do(target, yes: does));
        if (!does) Say(game, "", "no");
        var (attacker, idle, blocker) = (Foe(game, 1, 9, "Attacker"), Foe(game, 1, 9, "Idle"), Mine(game, 1, 9, "Blocker"));
        Turn(game, P1);
        Declare(game, attacker);
        Blocks(game, (blocker, attacker));
        Strike(game);
        Go(game, Step.Main2);
        Say(game, "target", target);
        var it = Play(game, "Vizier of Deferment", "{2}{W}");
        var hit = target == "Attacker" ? attacker : target == "Idle" ? idle : blocker;
        Assert.Equal((zone, "2/2 Flash"), (Zones(game, hit), Is(game, it)));
        Go(game, Step.End);
        Assert.Equal(("Battlefield", target == "Blocker" ? P0 : P1), (Zones(game, hit), Whose(game, hit)));
    }

    [Theory]
    [InlineData("WW", "4/4 DoubleStrike")]
    [InlineData("LL", "4/4 Menace")]
    [InlineData("WL", "4/4")]
    [InlineData("LW", "4/4")]
    public void Two_Headed_Giant_gains_double_strike_for_two_heads_and_menace_for_two_tails(string coins, string now)
    {
        var game = Start();
        var it = Play(game, "Two-Headed Giant", "{2}{R}{R}");
        Coins(game, coins);
        Declare(game, it);
        Assert.Equal(now, Is(game, it));
        Turn(game, P1);
        Assert.Equal("4/4", Is(game, it));
    }

    [Theory]
    [InlineData("Plains", "Battlefield")]
    [InlineData("Ox", "Battlefield")]
    [InlineData("Counterspell", "Hand")]
    [InlineData("Lava Spike", "Graveyard")]
    public void Wild_Evocation_has_each_player_play_a_random_card_of_their_hand_in_their_upkeep(string card, string zone)
    {
        var game = Start(new Do(yes: false), new Do("P0", yes: false));
        Play(game, "Wild Evocation", "{5}{R}");
        var theirs = card == "Ox" ? Held(game, Body("Ox", cost: "{7}{G}"), P1) : Held(game, card, P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((zone, card == "Lava Spike" ? 17 : 20), (Zones(game, theirs), Life(game)));
        if (zone == "Battlefield") Assert.Equal(P1, Whose(game, theirs));
        Assert.Equal(0, game.State.Player(P1).LandsPlayedThisTurn);
        var mine = Held(game, Body("Elk", cost: "{7}{G}"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("Battlefield", Zones(game, mine));
    }

    [Theory]
    [InlineData("above", true, "Hand")]
    [InlineData("above", false, "Graveyard")]
    [InlineData("below", true, "Graveyard")]
    [InlineData("not directly", true, "Graveyard")]
    [InlineData("no creature", true, "Graveyard")]
    public void Death_Spark_returns_for_1_with_a_creature_card_directly_above_it(string where, bool pays, string zone)
    {
        var game = Start(new Do("P1", yes: pays));
        if (where == "below") Grave(game, Body("Ox"));
        var it = Play(game, "Death Spark", "{R}");
        Assert.Equal(19, Life(game, P1));
        if (where is "not directly" or "no creature") Grave(game, Trick());
        if (where is "not directly" or "above") Grave(game, Body("Ox"));
        game.Emit(new TurnBegan(2, P0));
        Pool(game, "{1}");
        Combat(game, Step.Upkeep, []);
        Assert.Equal(zone, Zones(game, it));
        Assert.Equal(where == "above", Ever(game, "{1}"));
    }

    [Fact]
    public void Frodo_Adventurous_Hobbit_tempts_after_3_life_gained_and_draws_from_the_second_time_on()
    {
        var game = Start(new Do("Frodo, Adventurous Hobbit|Sam, Loyal Attendant"));
        Put(game, "Sam, Loyal Attendant", P0, Zone.Library);
        var it = Play(game, "Frodo, Adventurous Hobbit", "{W}{B}");
        Assert.Equal(("Sam, Loyal Attendant", "1/3 Vigilance"), (HandOf(game), Is(game, it)));
        Gain(game, 2);
        Declare(game, it);
        Assert.Equal(0, game.P0().RingTempted);
        Turn(game, P0);
        Gain(game, 2);
        Gain(game, 1);
        Declare(game, it);
        Assert.Equal(((ObjectId?)it, "0-0"), (game.P0().RingBearer, Flow(game)));
        Turn(game, P0);
        Gain(game, 3);
        Declare(game, it);
        Assert.Equal(((ObjectId?)it, "1-0"), (game.P0().RingBearer, Flow(game)));
    }

    [Theory]
    [InlineData("{W}", 1)]
    [InlineData("{U}", 1)]
    [InlineData("{W} {U}", 3)]
    [InlineData("{W}{U}", 3)]
    [InlineData("{R}", 0)]
    public void Raka_Sanctuary_deals_1_or_with_both_colors_3(string colors, int damage)
    {
        var game = Start(new Do("Foe"));
        Play(game, "Raka Sanctuary", "{2}{R}");
        foreach (var cost in colors.Split(' ')) Charm(game, cost: cost);
        Charm(game, P1, cost: "{W}{U}");
        var foe = Foe(game, 2, 9);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Damage(game, foe));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(damage, Damage(game, foe));
    }

    [Theory]
    [InlineData("{B}", "3/3")]
    [InlineData("{U}", "3/3")]
    [InlineData("{U} {B}", "7/7")]
    [InlineData("{U}{B}", "7/7")]
    [InlineData("{G}", "2/2")]
    public void Ana_Sanctuary_gives_1_1_or_with_both_colors_5_5(string colors, string now)
    {
        var game = Start(new Do("Mine"));
        Play(game, "Ana Sanctuary", "{2}{G}");
        foreach (var cost in colors.Split(' ')) Charm(game, cost: cost);
        Charm(game, P1, cost: "{U}{B}");
        var mine = Mine(game);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(now, PT(game, mine));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("{R}", "1-1")]
    [InlineData("{G}", "1-1")]
    [InlineData("{R} {G}", "2-1")]
    [InlineData("{R}{G}", "2-1")]
    [InlineData("{U}", "0-0")]
    public void Ceta_Sanctuary_draws_one_or_with_both_colors_two_and_discards_one(string colors, string flow)
    {
        var game = Start();
        Play(game, "Ceta Sanctuary", "{2}{U}");
        foreach (var cost in colors.Split(' ')) Charm(game, cost: cost);
        Charm(game, P1, cost: "{R}{G}");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(flow, Flow(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(flow, Flow(game));
    }

    [Theory]
    [InlineData(true, false, "Mine", "U")]
    [InlineData(false, false, "Johan,Mine", "TT")]
    [InlineData(true, true, "Mine", "T")]
    public void Johan_stays_home_untapped_so_that_your_attackers_do_not_tap(bool does, bool tapped, string attack, string turned)
    {
        var game = Start(new Do(yes: does));
        var mine = Mine(game);
        var it = Play(game, "Johan", "{3}{R}{G}{W}");
        if (tapped) Tire(game, it);
        Assert.Equal(attack, string.Join(",", Declare(game, it, mine).Split(',').Order()));
        Assert.Equal(turned, does ? Turned(game, mine) : Turned(game, it, mine));
        Strike(game);
        Go(game, Step.Main2);
        Assert.False(Has(game, mine, "Vigilance"));
        if (tapped) return;
        Fresh(game, it, mine);
        Say(game, "", "no");
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, [it, mine]);
        Assert.Equal("TT", Turned(game, it, mine));
    }

    [Fact]
    public void Johan_tapped_before_the_attack_no_longer_keeps_your_attackers_untapped()
    {
        var game = Start();
        var it = Put(game, "Johan");
        var mine = Mine(game);
        Combat(game, Step.BeginCombat, [mine]);
        Tire(game, it);
        Combat(game, Step.DeclareAttackers, [mine]);
        Assert.Equal("T", Turned(game, mine));
    }

    [Theory]
    [InlineData("{4}", "Creature", 2, 20, 0)]
    [InlineData("{5}", "Creature", 2, 18, 0)]
    [InlineData("{5}", "Creature", 2, 15, 3)]
    [InlineData("{5}", "Sorcery", 0, 20, 0)]
    public void Herald_of_Ilharg_grows_with_creature_spells_and_deals_its_counters_for_a_large_one(string cost, string type, int counters, int life, int charge)
    {
        var game = Start();
        var it = Play(game, "Herald of Ilharg", "{2}{R}{G}");
        Count(game, it, "charge", charge);
        var spell = type == "Creature" ? As(game, Body("Ox", cost: cost), cost, settle: false) : As(game, Trick(cost), cost, settle: false);
        game.CheckStateAndTriggers();
        if (counters > 0) ResolveTop(game);
        Assert.Equal((counters, life, "Stack", true), (Counters(game, it), Life(game, P1), Zones(game, spell), Has(game, it, "Trample")));
    }

    [Fact]
    public void Herald_of_Ilharg_that_left_deals_the_counters_it_last_had()
    {
        var game = Start();
        var it = Put(game, "Herald of Ilharg");
        Count(game, it, "+1/+1", 3);
        As(game, Body("Ox", cost: "{5}"), "{5}", settle: false);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(17, Life(game, P1));
    }

    [Theory]
    [InlineData(1, "2-0", 0)]
    [InlineData(4, "2-0", 2)]
    public void Cloud_Ex_SOLDIER_takes_up_an_Equipment_and_draws_for_each_equipped_attacker(int power, string flow, int treasures)
    {
        var game = Start(new Do("Blade"));
        static CardDefinition Gear(string name, int power) => Thing(name, "{1}", "Artifact") with { Subtypes = ["Equipment"] };
        var blade = Put(game, Gear("Blade", 1), P0);
        var theirs = Put(game, Gear("Axe", 1), P1);
        var (mine, bare, home) = (Mine(game), Mine(game, name: "Bare"), Mine(game, name: "Home"));
        foreach (var on in new[] { mine, mine, home })
            game.MoveToZone(Put(game, Gear("Knife", 1), P0, Zone.Hand), Zone.Battlefield, P0, attachTo: on);
        Say(game, "", "Blade");
        var it = Play(game, "Cloud, Ex-SOLDIER", "{2}{R}{G}{W}");
        Assert.Equal((it, "4/4 Haste", "Blade,Knife,Knife,Knife"), (game.State.Object(blade).AttachedTo, Is(game, it), Offer(game, "target")));
        Assert.Null(game.State.Object(theirs).AttachedTo);
        Count(game, it, "+1/+1", power - 1);
        Declare(game, it, mine, bare);
        Assert.Equal((flow, treasures, treasures), (Flow(game), On(game, "Treasure"), Tokens(game).Count));
    }

    [Theory]
    [InlineData(6, "Graveyard", 1)]
    [InlineData(5, "Battlefield", 0)]
    public void Vraska_the_Cutting_Glare_destroys_for_a_Treasure_with_six_lands(int lands, string zone, int treasures)
    {
        var game = Start(new Do("Foe"));
        for (var i = 0; i < lands; i++) Tire(game, Put(game, "Forest"));
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Vraska, the Cutting Glare", "{B}{B}{G}");
        Assert.Equal((zone, treasures, 0, "4/4 Deathtouch", "Battlefield"), (Zones(game, foe), On(game, "Treasure", P1), On(game, "Treasure"), Is(game, it), Zones(game, mine)));
    }

    static void Lands(Game game, string names, PlayerId? of = null)
    {
        foreach (var name in names.Split(' ')) Put(game, name, of);
    }

    static ObjectId Flipped(Game game, ObjectId id, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        game.Take(game.LegalActions(by ?? P0).OfType<TurnFaceUp>().Single(x => x.Permanent == id), by ?? P0);
        Settle(game);
        return id;
    }

    /// <summary>These attack, with this mana in your pool for what triggers then.</summary>
    static void Paying(Game game, string mana, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Pool(game, mana);
        Combat(game, Step.DeclareAttackers, attackers);
    }

    [Theory]
    [InlineData("Assassin", "Hand", "Forest")]
    [InlineData("Rogue", "Library", "Gear")]
    public void Loyal_Inventor_finds_an_artifact_for_the_top_or_beside_an_Assassin_for_the_hand(string type, string zone, string top)
    {
        var game = Start();
        Mine(game, type: type);
        Foe(game, type: "Assassin");
        var gear = Put(game, Thing("Gear", "{5}", "Artifact"), P0, Zone.Library);
        Put(game, Trick(), P0, Zone.Library);
        var it = Play(game, "Loyal Inventor", "{2}{U}");
        Assert.Equal((zone, top, true, "2/3 Vigilance", "Gear"), (Zones(game, gear), Tops(game, 1), Shuffled(game), Is(game, it), Offer(game)));
    }

    [Theory]
    [InlineData(true, true, "Battlefield", "T")]
    [InlineData(false, true, "Library", "U")]
    [InlineData(true, false, "Library", "U")]
    public void Embermouth_Sentinel_finds_a_basic_land_for_the_top_or_beside_a_Dragon_for_the_battlefield(bool dragon, bool does, string zone, string turned)
    {
        var game = Start(new Do(yes: does));
        if (!does) Say(game, "", "no");
        if (dragon) Mine(game, type: "Dragon"); else Foe(game, type: "Dragon");
        game.Emit(new LibraryShuffled(P0, game.P0().Library));
        foreach (var id in game.P0().Library.ToList()) game.MoveToZone(id, Zone.Exile);
        var land = Put(game, "Island", P0, Zone.Library);
        foreach (var other in new[] { "Steam Vents", "Bayou", "Lava Spike" }) Put(game, other, P0, Zone.Library);
        Play(game, "Embermouth Sentinel", "{2}");
        Assert.Equal((zone, turned), (Zones(game, land), Turned(game, land)));
        if (does) Assert.Equal((true, "Island"), (Shuffled(game), Offer(game)));
        if (does && !dragon) Assert.Equal("Island", Tops(game, 1));
    }

    [Theory]
    [InlineData("Foe", "TU", 1)]
    [InlineData("Mine", "UT", 0)]
    [InlineData("none", "UU", 0)]
    public void Fear_of_Immobility_taps_a_creature_and_stuns_an_opponents(string target, string turned, int stun)
    {
        var game = Start();
        var (foe, mine) = (Foe(game), Mine(game));
        Say(game, "", target);
        Play(game, "Fear of Immobility", "{4}{W}");
        Assert.Equal((turned, $"{stun},0"), (Turned(game, foe, mine), Counted(game, "stun", foe, mine)));
        Turn(game, P1, Step.Untap);
        Assert.Equal((stun == 1 ? "T" : "U", 0), (Turned(game, foe), Counters(game, foe, "stun")));
    }

    [Theory]
    [InlineData("", "1-1")]
    [InlineData("declined", "0-0")]
    [InlineData("entered", "1-0")]
    [InlineData("turned up", "1-0")]
    [InlineData("theirs", "1-1")]
    [InlineData("last turn", "1-1")]
    public void Oblivious_Bookworm_draws_and_discards_unless_something_of_yours_was_face_down_this_turn(string but, string flow)
    {
        var game = Start(new Do(yes: but != "declined"));
        if (but == "declined") Say(game, "", "no");
        var it = Play(game, "Oblivious Bookworm", "{G}{U}");
        if (but is "entered" or "last turn" or "turned up") As(game, "Battering Craghorn", "{3}", "face down");
        if (but != "entered") Turn(game, P1);
        if (but == "theirs") As(game, "Battering Craghorn", "{3}", "face down", P1);
        if (but != "entered") Turn(game, P0);
        if (but is "turned up" or "theirs")
        {
            var whose = but == "theirs" ? P1 : P0;
            Pool(game, "{1}{R}{R}", whose);
            Flipped(game, game.State.Battlefield.First(x => x.FaceDown).Id, whose);
        }
        Go(game, Step.End);
        Assert.Equal((flow, "2/3"), (Flow(game), PT(game, it)));
        Turn(game, P1, Step.End);
        Assert.Equal(flow, Flow(game));
    }

    [Theory]
    [InlineData(1, 1, 0, 0)]
    [InlineData(2, 1, 1, 0)]
    [InlineData(1, 2, 0, 1)]
    [InlineData(3, 3, 1, 1)]
    public void Smugglers_Share_draws_for_two_cards_an_opponent_drew_and_makes_a_Treasure_for_two_lands(int drawn, int lands, int cards, int treasures)
    {
        var game = Start();
        Play(game, "Smuggler's Share", "{2}{W}");
        game.Draw(P0, 2);
        for (var i = 0; i < 2; i++) Put(game, "Forest");
        game.Draw(P1, drawn);
        for (var i = 0; i < lands; i++) Put(game, "Plains", P1);
        Go(game, Step.End);
        Assert.Equal((2 + cards, treasures, 0), (Hand(game), On(game, "Treasure"), On(game, "Treasure", P1)));
        Turn(game, P1, Step.End);
        Assert.Equal((2 + cards, treasures), (Hand(game), On(game, "Treasure")));
        game.Draw(P1, 2);
        Turn(game, P1);
        game.Draw(P1, 2);
        Go(game, Step.End);
        Assert.Equal(3 + cards, Hand(game));
    }

    [Theory]
    [InlineData(true, 3, true, 20, 1)]
    [InlineData(true, 3, false, 14, 3)]
    [InlineData(true, 1, true, 14, 1)]
    [InlineData(false, 3, true, 20, 2)]
    [InlineData(false, 1, false, 17, 1)]
    [InlineData(false, 0, true, 17, 0)]
    public void Court_of_Ambition_takes_3_life_or_a_card_and_twice_that_from_the_monarch(bool monarch, int held, bool pays, int life, int left)
    {
        var game = Start(second: new Do(yes: pays));
        Play(game, "Court of Ambition", "{2}{B}{B}");
        Assert.Equal(P0, game.State.Monarch);
        if (!monarch) game.Emit(new BecameMonarch(P1));
        Assert.Equal(monarch ? P0 : P1, game.State.Monarch);
        for (var i = 0; i < held; i++) Junk(game, P1, "J" + i);
        Junk(game);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((life, left, 1), (Life(game, P1), Hand(game, P1), Hand(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(3, 5, "22:20", "Hand")]
    [InlineData(4, 1, "17:20", "Hand")]
    [InlineData(-1, 0, "20:20", "Library")]
    public void Sapling_of_Colfenor_turns_a_revealed_creature_into_life_and_a_card(int power, int toughness, string lives, string zone)
    {
        var game = Start();
        var it = As(game, "Sapling of Colfenor", "{3}{B}{G}");
        game.Emit(new SummoningSicknessCleared(P0));
        var card = Top(game, power < 0 ? Trick() : Body("Ox", power, toughness));
        Assert.Equal("2/5 Indestructible", Is(game, it));
        Declare(game, it);
        Assert.Equal((lives, zone), (Lives(game), Zones(game, card)));
        if (zone == "Library") Assert.Equal("Trick", Tops(game, 1));
    }

    [Theory]
    [InlineData("Treefolk", true, "Battlefield")]
    [InlineData("Shaman", true, "Battlefield")]
    [InlineData("Bear", true, "Library")]
    [InlineData("Treefolk", false, "Library")]
    public void Leaf_Crowned_Elder_may_play_its_kin_from_the_top_for_nothing(string type, bool does, string zone)
    {
        var game = Start(new Do(no: does ? null : "play"));
        Play(game, "Leaf-Crowned Elder", "{2}{G}{G}");
        var card = Top(game, Body("Kin", type: type, cost: "{9}{G}"));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("Library", Zones(game, card));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zone, 40), (Zones(game, card), Library(game) - (zone == "Library" ? 1 : 0)));
    }

    [Theory]
    [InlineData("Elf", true, "4/3")]
    [InlineData("Human Warrior", true, "4/3")]
    [InlineData("Shaman", true, "3/2")]
    [InlineData("Elf", false, "3/2")]
    public void Winnower_Patrol_grows_when_its_kin_is_revealed_on_top(string type, bool does, string now)
    {
        var game = Start(new Do(yes: does));
        if (!does) Say(game, "", "no");
        var it = Play(game, "Winnower Patrol", "{2}{G}");
        var card = Top(game, Body("Kin", type: type));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((now, "Kin"), (PT(game, it), Tops(game, 1)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((now, "Library"), (PT(game, it), Zones(game, card)));
    }

    [Theory]
    [InlineData("Forest", "Battlefield", "5/5")]
    [InlineData("Plains", "Graveyard", "")]
    public void Paroxysm_kills_or_swells_the_creature_as_its_controllers_top_card_is_a_land_or_not(string top, string zone, string now)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Play(game, "Paroxysm", "{1}{R}");
        Top(game, "Forest");
        if (top == "Plains") Top(game, "Plains", P1); else Top(game, Trick(), P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("2/2", PT(game, foe));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((zone, top == "Plains" ? "Plains" : "Trick"), (Zones(game, foe), Tops(game, 1, P1)));
        if (now == "") return;
        Assert.Equal(now, PT(game, foe));
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Theory]
    [InlineData(true, "7/9")]
    [InlineData(false, "4/4")]
    public void Bioplasm_eats_the_top_card_and_gains_the_size_of_a_creature_card(bool creature, string now)
    {
        var game = Start();
        var it = Play(game, "Bioplasm", "{3}{G}{G}");
        var card = Top(game, creature ? Body("Ox", 3, 5) : Trick());
        Declare(game, it);
        Assert.Equal((now, "Exile"), (PT(game, it), Zones(game, card)));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, it));
    }

    [Theory]
    [InlineData("Ox:2", "{3}", true, "Battlefield")]
    [InlineData("Ox:2", "{3}", false, "Hand")]
    [InlineData("Ox:3", "{3}", true, "Hand")]
    [InlineData("Forest", "{3}", true, "Hand")]
    public void Rashmi_casts_the_top_card_of_lesser_mana_value_with_your_first_spell_or_draws_it(string top, string cost, bool does, string zone)
    {
        var game = Start(new Do(yes: does));
        var it = Put(game, "Rashmi, Eternities Crafter");
        var cards = Deck(game, top + " Elk:1");
        var first = As(game, Trick(cost), cost, settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((zone == "Battlefield" ? "Stack" : "Hand", "Stack"), (Zones(game, cards[0]), Zones(game, first)));
        Settle(game);
        Spell(game, "{4}");
        Assert.Equal((zone, "Library"), (Zones(game, cards[0]), Zones(game, cards[1])));
        Turn(game, P1);
        Spell(game, "{4}");
        Assert.Equal(does ? "Battlefield" : "Hand", Zones(game, cards[1]));
        Assert.Equal("2/3", PT(game, it));
    }

    [Fact]
    public void Rashmi_cast_as_your_first_spell_does_not_see_itself_and_counts_the_x_of_a_later_one()
    {
        var game = Start(new Do("P1", number: 3));
        var ox = Top(game, Body("Ox", cost: "{3}"));
        Play(game, "Rashmi, Eternities Crafter", "{2}{G}{U}");
        Assert.Equal("Library", Zones(game, ox));
        Turn(game, P0);
        var blaze = Held(game, "Blaze");
        As(game, blaze, "{3}{R}");
        Assert.Equal(("Battlefield", 17), (Zones(game, ox), Life(game, P1)));
    }

    [Theory]
    [InlineData("itself", "Goblin", true)]
    [InlineData("another", "Goblin", true)]
    [InlineData("another", "Elf", false)]
    [InlineData("theirs", "Goblin", null)]
    [InlineData("a Bear", "Goblin", null)]
    public void Rundvelt_Hordemaster_exiles_the_top_card_for_a_dead_Goblin_and_you_may_cast_a_Goblin(string who, string type, bool? castable)
    {
        var game = Start();
        var it = Play(game, "Rundvelt Hordemaster", "{1}{R}");
        var (other, foe, bear) = (Mine(game, type: "Goblin", name: "Gob"), Foe(game, type: "Goblin"), Mine(game));
        Assert.Equal("1/1; 3/3; 2/2; 2/2", Is(game, it, other, foe, bear));
        var card = Top(game, Body("Next", type: type, cost: "{1}{R}"));
        Dies(game, who switch { "itself" => it, "another" => other, "theirs" => foe, _ => bear });
        Assert.Equal(castable is null ? "Library" : "Exile", Zones(game, card));
        if (castable is null) return;
        Assert.Equal((castable.Value, false), (For(game, card, "{1}{R}"), For(game, card, "{1}{G}")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(castable.Value, For(game, card, "{1}{R}"));
        if (castable.Value) As(game, card, "{1}{R}", settle: false);
        else return;
        Settle(game);
        Assert.Equal("Battlefield", Zones(game, card));
    }

    [Fact]
    public void Rundvelt_Hordemasters_card_can_no_longer_be_cast_after_your_next_turn()
    {
        var game = Start();
        var it = Put(game, "Rundvelt Hordemaster");
        var card = Top(game, Body("Next", type: "Goblin", cost: "{1}{R}"));
        Dies(game, it);
        Turn(game, P1);
        Turn(game, P0);
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, card, "{1}{R}"));
    }

    [Fact]
    public void Charging_Cinderhorn_burns_each_player_whose_turn_passed_without_an_attack()
    {
        var game = Start();
        var it = Play(game, "Charging Cinderhorn", "{3}{R}");
        Assert.Equal("4/2 Haste", Is(game, it));
        Go(game, Step.End);
        Assert.Equal(("19:20", 1), (Lives(game), Counters(game, it, "fury")));
        var foe = Foe(game);
        Turn(game, P1);
        Declare(game, foe);
        Strike(game);
        Go(game, Step.End);
        Assert.Equal(("17:20", 1), (Lives(game), Counters(game, it, "fury")));
        Turn(game, P0);
        Turn(game, P1, Step.End);
        Assert.Equal(("17:18", 2), (Lives(game), Counters(game, it, "fury")));
    }

    [Fact]
    public void Charging_Cinderhorn_that_left_still_deals_the_counters_it_had()
    {
        var game = Start();
        var it = Put(game, "Charging Cinderhorn");
        Count(game, it, "fury", 3);
        game.Emit(new StepBegan(Step.End, P0));
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(17, Life(game));
    }

    [Theory]
    [InlineData("{2}", "2/2 Colorless Artifact Creature Robot Villain", 2)]
    [InlineData("{1}", "", 1)]
    public void Ultron_copies_an_artifact_that_enters_as_a_Robot_Villain(string mana, string made, int stones)
    {
        var game = Start();
        var it = Play(game, "Ultron, Artificial Malevolence", "{3}");
        Assert.Equal("", Made(game));
        Pool(game, mana);
        var stone = Stone(game);
        Settle(game);
        Assert.Equal((made, stones, "Colorless Artifact"), (Made(game), On(game, "Stone"), Looks(game, stone)));
        Pool(game, "{6}");
        Stone(game, P1, "Theirs");
        Mine(game);
        Settle(game);
        Assert.Equal((stones, 0, "2/4"), (On(game, "Stone"), On(game, "Theirs"), PT(game, it)));
    }

    [Fact]
    public void Ultron_leaves_the_copy_of_an_artifact_creature_as_it_is()
    {
        var game = Start();
        Put(game, "Ultron, Artificial Malevolence");
        Pool(game, "{2}");
        Put(game, Golem(power: 5, toughness: 4), P0);
        Settle(game);
        Assert.Equal("5/4 Colorless Artifact Creature Golem", Made(game));
    }

    [Theory]
    [InlineData("Ox:3", "Elk:4", 1, 1)]
    [InlineData("Ox:3", "Plains", 0, 0)]
    [InlineData("Forest", "Elk:4", 0, 0)]
    public void Game_Preserve_puts_both_revealed_cards_down_when_all_are_creatures(string mine, string theirs, int ox, int elk)
    {
        var game = Start();
        Play(game, "Game Preserve", "{2}{G}");
        Deck(game, mine);
        Deck(game, theirs, P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, On(game, "Ox"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((ox, elk), (On(game, "Ox"), On(game, "Elk", P1)));
        if (ox == 0) Assert.Equal((mine.Split(':')[0], theirs.Split(':')[0]), (Tops(game, 1), Tops(game, 1, P1)));
    }

    [Fact]
    public void Airtight_Alibi_untaps_clears_and_protects_its_creature()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Say(game, "", "Mine");
        Cast(game, "Agrus Kos, Spirit of Justice");
        Assert.True(Suspected(game, mine));
        Turn(game, P1);
        Tire(game, mine);
        Play(game, "Airtight Alibi", "{2}{G}");
        Assert.Equal((false, "4/4 Hexproof", "U"), (Suspected(game, mine), Is(game, mine), Turned(game, mine)));
        Turn(game, P0);
        Assert.Equal("4/4", Is(game, mine));
        game.MoveToZone(game.State.Battlefield.First(x => x.Card.Name.StartsWith("Agrus")).Id, Zone.Graveyard);
        Cast(game, "Agrus Kos, Spirit of Justice");
        Assert.Equal((false, "4/4", "Battlefield"), (Suspected(game, mine), Is(game, mine), Zones(game, mine)));
    }

    [Theory]
    [InlineData("Mine", "3/4 Flying,Haste", "Graveyard")]
    [InlineData("none", "2/3 Flying", "Battlefield")]
    public void Silumgar_Scavenger_grows_for_each_other_dead_creature_and_gains_haste_for_the_one_it_exploited(string exploited, string now, string zone)
    {
        var game = Start(new Do("Mine", yes: exploited != "none"));
        var mine = Mine(game);
        var it = Play(game, "Silumgar Scavenger", "{4}{B}");
        Assert.Equal((now.Replace("Flying", "Exploit,Flying"), zone), (string.Join(" ", PT(game, it), All(game, it, "Exploit", "Flying", "Haste")), Zones(game, mine)));
        Turn(game, P0);
        var size = PT(game, it);
        Dies(game, Foe(game));
        Assert.Equal(size, PT(game, it));
        Dies(game, Mine(game, name: "Other"));
        Assert.Equal((size == "3/4" ? "4/5" : "3/4", false), (PT(game, it), Has(game, it, "Haste")));
    }

    [Theory]
    [InlineData(true, true, 1, 1, "")]
    [InlineData(true, false, 1, 0, "Foe,Late")]
    [InlineData(false, true, 0, 1, "")]
    public void Zagorka_gives_each_player_a_Sanctum_and_the_opponent_who_takes_it_cannot_attack_you_next_turn(bool mine, bool theirs, int one, int two, string attack)
    {
        var game = Start(new Do(yes: mine), new Do(yes: theirs));
        var it = Play(game, "Zagorka, Mother of Sanctum", "{1}{G}{U}{R}");
        var foe = Foe(game);
        Go(game, Step.End);
        Assert.Equal((one, two, "4/2 Trample,Vigilance"), (On(game, "Sanctum"), On(game, "Sanctum", P1), Is(game, it)));
        foreach (var token in Tokens(game).Concat(Tokens(game, P1))) Assert.Equal(("Colorless Land", "T"), (Looks(game, token.Id), Turned(game, token.Id)));
        Turn(game, P1);
        var late = Foe(game, name: "Late");
        Assert.Equal(attack, Declare(game, foe, late));
        if (one == 1) Assert.Equal("BGRUW", TapsFor(game, Tokens(game)[0].Id));
        game.Emit(new CombatEnded());
        game.MoveToZone(it, Zone.Graveyard);
        Turn(game, P0);
        Turn(game, P1, Step.Untap);
        Assert.Equal("Foe,Late", Declare(game, foe, late));
    }

    [Theory]
    [InlineData(true, 1, "")]
    [InlineData(false, 0, "Foe,Late")]
    public void Willie_Lumpkin_draws_and_the_opponent_who_draws_too_cannot_attack_you_next_turn(bool does, int theirs, string attack)
    {
        var game = Start(new Do(), new Do(yes: does));
        var it = Play(game, "Willie Lumpkin, Postman", "{W}{U}");
        var foe = Foe(game);
        Assert.Equal("Willie Lumpkin, Postman", Declare(game, it));
        Assert.Equal("", Blocks(game, (foe, it)));
        Strike(game);
        Assert.Equal((1, theirs, "20:19"), (Hand(game), Hand(game, P1), Lives(game)));
        Turn(game, P1);
        var late = Foe(game, name: "Late");
        Assert.Equal(attack, Declare(game, foe, late));
        Turn(game, P0);
        Turn(game, P1, Step.Untap);
        Assert.Equal("Foe,Late", Declare(game, foe, late));
    }

    [Theory]
    [InlineData(true, "4/4", "4/4", "")]
    [InlineData(false, "4/4", "2/2", "Foe,Late")]
    public void Orzhov_Advokist_offers_each_player_two_counters_and_keeps_who_takes_them_from_attacking_you(bool does, string mine, string theirs, string attack)
    {
        var game = Start(new Do("Mine"), new Do("Foe", yes: does));
        if (!does) Say(game, "", "no", P1);
        var (one, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Orzhov Advokist", "{2}{W}");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((mine, theirs, "1/4"), (PT(game, one), PT(game, foe), PT(game, it)));
        game.MoveToZone(it, Zone.Graveyard);
        Turn(game, P1);
        var late = Foe(game, name: "Late");
        Assert.Equal(attack, Declare(game, foe, late));
        Turn(game, P0, Step.Upkeep);
        Turn(game, P1, Step.Untap);
        Assert.Equal("Foe,Late", Declare(game, foe, late));
    }

    [Theory]
    [InlineData("", true, "Graveyard,Battlefield,Graveyard", 20)]
    [InlineData("", false, "Graveyard,Graveyard,Graveyard", 18)]
    [InlineData("blocked", true, "Graveyard,Graveyard,Graveyard", 20)]
    [InlineData("none there", true, "Graveyard", 18)]
    public void Bone_Dancer_raises_the_topmost_creature_card_of_the_defender_instead_of_its_damage(string but, bool does, string zones, int life)
    {
        var game = Start(new Do(yes: does));
        var it = Play(game, "Bone Dancer", "{1}{B}{B}");
        var foe = Foe(game);
        Grave(game, Body("Mine"));
        ObjectId[] dead = but == "none there" ? [Grave(game, Trick(), P1)] : [Grave(game, Body("Old"), P1), Grave(game, Body("New"), P1), Grave(game, Trick(), P1)];
        Declare(game, it);
        Blocks(game, but == "blocked" ? [(foe, it)] : []);
        Strike(game);
        Assert.Equal((zones, life), (Zones(game, dead), Life(game, P1)));
        Assert.Equal(zones.Contains("Battlefield") ? 1 : 0, On(game, "New"));
    }

    [Theory]
    [InlineData("", true, 0, 20)]
    [InlineData("", false, 1, 18)]
    [InlineData("blocked", true, 1, 20)]
    public void Orcish_Squatters_take_a_land_of_the_defender_instead_of_dealing_damage(string but, bool does, int whose, int life)
    {
        var game = Start(new Do("Swamp", yes: does));
        var (mine, land, other) = (Put(game, "Forest"), Put(game, "Swamp", P1), Put(game, "Plains", P1));
        Tire(game, mine);
        var it = Play(game, "Orcish Squatters", "{4}{R}");
        var foe = Foe(game);
        Declare(game, it);
        Blocks(game, but == "blocked" ? [(foe, it)] : []);
        Strike(game);
        Assert.Equal((new PlayerId(whose), P1, life), (Whose(game, land), Whose(game, other), Life(game, P1)));
        Turn(game, P1);
        Assert.Equal(new PlayerId(whose), Whose(game, land));
        game.Emit(new ControlChanged(it, P1));
        Settle(game);
        Assert.Equal(P1, Whose(game, land));
    }

    [Theory]
    [InlineData("Ox", "5/5 Green Creature Bear", "Exile,Graveyard")]
    [InlineData("Elk", "7/7 Green Creature Bear", "Graveyard,Exile")]
    [InlineData("none", "2/2 Blue Creature Shapeshifter", "Graveyard,Graveyard")]
    public void Shadow_Kin_becomes_a_creature_card_milled_and_keeps_its_ability(string pick, string looks, string zones)
    {
        var game = Start(new Do(pick, yes: pick != "none"));
        var it = Play(game, "Shadow Kin", "{3}{U}");
        Assert.Equal("2/2 Flash", Is(game, it));
        Grave(game, Body("Old", 9, 9));
        Deck(game, "Forest Forest Forest Forest Forest");
        var (ox, elk) = (Top(game, Body("Ox", 5, 5)), Top(game, Body("Elk", 7, 7), P1));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(40, Library(game, P1) - 1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((looks, zones, 38, pick != "none" ? "Elk,Ox" : null), (Looks(game, it), Zones(game, ox, elk), Library(game, P1), pick != "none" ? Offer(game) : null));
        if (pick == "none") return;
        Top(game, Body("Yak", 4, 4));
        Say(game, "", "Yak");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("4/4 Green Creature Bear", Looks(game, it));
    }

    [Theory]
    [InlineData(true, "2/1 White Artifact Creature Construct", "Flying,Ward")]
    [InlineData(false, "White Artifact Equipment", "")]
    public void Dancing_Sword_comes_alive_when_its_bearer_dies(bool does, string looks, string keywords)
    {
        var game = Start(new Do("Mine", yes: does));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var it = Play(game, "Dancing Sword", "{1}{W}");
        Dies(game, other);
        Pay(game, it, "{1}", "equip");
        Assert.Equal("4/3", PT(game, mine));
        Dies(game, mine);
        Assert.Equal((looks, keywords), (Looks(game, it), All(game, it, "Flying", "Ward")));
        if (!does) return;
        Turn(game, P1);
        Assert.Equal(looks, Looks(game, it));
        Say(game, "", "no", P1);
        Cast(game, "Murder", P1, each: 2);
        Assert.Equal("Battlefield", Zones(game, it));
    }

    [Fact]
    public void Nightmare_Shepherd_returns_a_dead_creature_as_a_1_1_Nightmare()
    {
        var game = Start();
        var it = Play(game, "Nightmare Shepherd", "{2}{B}{B}");
        var (ox, foe, token, maro) = (Mine(game, 5, 5, "Ox"), Foe(game), Token(game), Put(game, "Maro"));
        Junk(game);
        Count(game, ox, "+1/+1", 1);
        Dies(game, ox);
        Assert.Equal(("Exile", "1/1 Green Creature Bear Nightmare", "4/4 Flying"), (Zones(game, ox), string.Join(",", Tokens(game).Where(x => x.Card.Name == "Ox").Select(x => Looks(game, x.Id))), Is(game, it)));
        Dies(game, foe);
        Dies(game, token);
        Assert.Equal(("Graveyard", 1), (Zones(game, foe), Tokens(game).Count));
        Dies(game, maro);
        Junk(game);
        Assert.Equal("1/1", PT(game, Tokens(game).First(x => x.Card.Name == "Maro").Id));
        Say(game, "", "no");
        var last = Mine(game, name: "Last");
        Dies(game, last);
        Assert.Equal(("Graveyard", 2), (Zones(game, last), Tokens(game).Count));
    }

    [Theory]
    [InlineData(2, true, 3)]
    [InlineData(1, true, 0)]
    [InlineData(2, false, 0)]
    public void Blight_Herder_processes_two_of_their_exiled_cards_into_three_Scions(int exiled, bool does, int scions)
    {
        var game = Start(new Do(yes: does));
        if (!does) Say(game, "", "no");
        var mine = Put(game, Trick(name: "Own"), P0, Zone.Exile);
        var theirs = Enumerable.Range(0, exiled).Select(i => Put(game, Trick(name: "X" + i), P1, Zone.Exile)).ToArray();
        var it = Play(game, "Blight Herder", "{5}", settle: false);
        game.CheckStateAndTriggers();
        if (exiled == 2) ResolveTop(game);
        Assert.Equal((scions, "Exile", scions > 0 ? "Graveyard" : "Exile", "Stack"), (Tokens(game).Count, Zones(game, mine), Zones(game, theirs[0]), Zones(game, it)));
        Assert.Equal(scions / 3 * 2, game.State.Player(P1).Graveyard.Count);
        if (scions == 0) return;
        Assert.All(Tokens(game), x => Assert.Equal("1/1 Colorless Creature Eldrazi Scion", Looks(game, x.Id)));
        Assert.Equal("C", Makes(game, Tokens(game)[0].Id));
        Assert.Equal(2, Tokens(game).Count);
        Settle(game);
        Assert.Equal("4/5", PT(game, it));
    }

    [Fact]
    public void Unscythe_makes_a_Zombie_of_a_creature_its_bearer_hurt()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe, other, token) = (Mine(game), Foe(game, 2, 9), Foe(game, name: "Other"), Token(game, P1));
        var it = Play(game, "Unscythe, Killer of Kings", "{U}{B}{B}{R}");
        Pay(game, it, "{2}", "equip");
        Assert.Equal("5/5 FirstStrike", Is(game, mine));
        Hit(game, mine, foe, 1);
        Dies(game, other);
        Assert.Equal("", Made(game));
        Dies(game, foe);
        Assert.Equal(("Graveyard,Exile", "2/2 Black Creature Zombie"), (Zones(game, other, foe), Made(game)));
        Hit(game, mine, token, 1);
        Assert.Single(Tokens(game));
        var next = Foe(game, 2, 9, "Next");
        Hit(game, mine, next, 1);
        Say(game, "", "no");
        Dies(game, next);
        Assert.Equal(("Graveyard", 1), (Zones(game, next), Tokens(game).Count));
    }

    [Fact]
    public void Decree_of_Justice_makes_Angels_or_cycled_for_x_Soldiers()
    {
        var game = Start(new Do(number: 2));
        var it = Held(game, "Decree of Justice");
        Assert.False(For(game, it, "{5}{W}"));
        As(game, it, "{6}{W}{W}");
        Assert.Equal("4/4 White Creature Angel, 4/4 White Creature Angel", Made(game));
        Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
        var second = Held(game, "Decree of Justice");
        Pool(game, "{5}{W}");
        game.Take(Abilities(game, second)[0], P0);
        Settle(game);
        Assert.Equal((2, "1-1", 1), (Tokens(game).Count(x => Looks(game, x.Id) == "1/1 White Creature Soldier"), Flow(game), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData(true, "20:11")]
    [InlineData(false, "20:14")]
    public void Najal_copies_your_next_instant_or_sorcery_for_2_when_he_attacked(bool pays, string lives)
    {
        var game = Start(new Do("P1", yes: pays));
        var it = Play(game, "Najal, the Storm Runner", "{2}{U}{U}{R}");
        Paying(game, "{2}", it);
        As(game, Trick("{1}", "Instant"), "{1}", by: P1);
        var (spike, bolt) = (Held(game, "Lava Spike"), Held(game, "Lightning Bolt"));
        As(game, spike, "{R}");
        As(game, bolt, "{R}");
        Assert.Equal(lives, Lives(game));
        Turn(game, P1);
        Assert.True(For(game, Held(game, "Lava Spike"), "{R}"));
        Assert.False(For(game, Held(game, Body("Ox")), "{1}{G}"));
    }

    [Theory]
    [InlineData("another", "{2}", 1)]
    [InlineData("another", "{1}", 0)]
    [InlineData("itself", "{2}", 1)]
    public void Esoteric_Duplicator_makes_a_copy_of_a_sacrificed_artifact_at_the_next_end_step(string what, string mana, int copies)
    {
        var game = Start();
        var it = Play(game, "Esoteric Duplicator", "{2}{U}");
        var name = what == "itself" ? "Esoteric Duplicator" : "Stone";
        if (what == "itself")
        {
            Pay(game, it, "{2}", "draw a card", settle: false);
            Pool(game, mana);
            Settle(game);
            Assert.Equal((1, 0), (Hand(game), On(game, name)));
        }
        else
        {
            var stone = Stone(game);
            Pool(game, mana);
            Sacrifices(game, stone);
            Sacrifices(game, Mine(game));
        }
        Assert.Empty(Tokens(game));
        Turn(game, P1, Step.End);
        Assert.Equal((copies, copies), (Tokens(game).Count, Tokens(game).Count(x => x.Card.Name == name)));
        Turn(game, P0, Step.End);
        Assert.Equal(copies, Tokens(game).Count);
    }

    [Fact]
    public void Irreverent_Gremlin_rummages_once_each_turn_for_a_small_creature()
    {
        var game = Start();
        var it = Play(game, "Irreverent Gremlin", "{1}{R}");
        for (var i = 0; i < 4; i++) Junk(game, name: "J" + i);
        void Comes(int power, PlayerId who)
        {
            Put(game, Body("Comer", power, 3), who);
            Settle(game);
        }
        Comes(3, P0);
        Comes(1, P1);
        Assert.Equal(("0-0", "2/2 Menace"), (Flow(game), Is(game, it)));
        Say(game, "", "no");
        Comes(2, P0);
        Assert.Equal("0-0", Flow(game));
        Say(game, "", "yes");
        Comes(2, P0);
        Assert.Equal("1-1", Flow(game));
        Comes(2, P0);
        Assert.Equal("1-1", Flow(game));
        Turn(game, P1);
        Comes(2, P0);
        Assert.Equal("2-2", Flow(game));
    }

    [Theory]
    [InlineData("Instant", false, "TT", 1)]
    [InlineData("Instant", true, "UT", 0)]
    [InlineData("Artifact", false, "UU", 0)]
    public void Raff_taps_two_creatures_to_draw_with_an_instant_or_sorcery(string type, bool tapped, string turned, int cards)
    {
        var game = Start();
        var mine = Mine(game);
        var it = Play(game, "Raff, Weatherlight Stalwart", "{W}{U}");
        Foe(game);
        if (tapped) Tire(game, mine);
        Spell(game, "{1}", type);
        Assert.Equal((turned, cards), (Turned(game, it, mine), Hand(game)));
    }

    [Fact]
    public void Raff_strengthens_your_creatures_for_five_mana()
    {
        var game = Start();
        var it = Put(game, "Raff, Weatherlight Stalwart");
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it, "{3}{W}{W}");
        Assert.Equal("2/4 Vigilance; 3/3 Vigilance; 2/2", Is(game, it, mine, foe));
        Turn(game, P1);
        Assert.Equal("1/3; 2/2; 2/2", Is(game, it, mine, foe));
    }

    [Theory]
    [InlineData(3, "Four", true, "Battlefield", "")]
    [InlineData(3, "Four", false, "Hand", "1")]
    [InlineData(4, "", true, "Hand", "1")]
    [InlineData(0, "One", true, "Hand", "")]
    public void In_Search_of_Greatness_casts_a_permanent_spell_one_dearer_than_all_else_or_scries(int greatest, string offer, bool does, string four, string scried)
    {
        var game = Start(new Do(yes: does));
        if (!does) Say(game, "", "no");
        Play(game, "In Search of Greatness", "{G}{G}");
        Tire(game, Put(game, "Forest"));
        if (greatest > 0) Mine(game, cost: $"{{{greatest}}}");
        Foe(game, cost: "{7}");
        var (one, card, three) = (Held(game, Thing("One", "{1}", "Artifact")), Held(game, Body("Four", cost: "{3}{W}")), Held(game, Thing("Three", "{3}", "Artifact")));
        Held(game, Trick("{4}", name: "Spell"));
        Held(game, Trick("{1}", name: "Cheap"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((four, scried, "Hand"), (Zones(game, card), Scried(game), Zones(game, three)));
        Assert.Equal(offer == "One" ? "Battlefield" : "Hand", Zones(game, one));
    }

    [Fact]
    public void The_Meep_makes_your_creatures_as_large_as_the_mana_value_it_ate()
    {
        var game = Start(new Do("Ox"));
        var (ox, mine, foe) = (Mine(game, 1, 1, "Ox", cost: "{5}{G}"), Mine(game), Foe(game));
        var it = Play(game, "The Meep", "{2}{B}");
        Count(game, mine, "+1/+1", 1);
        Declare(game, it);
        Assert.Equal(("Graveyard", "6/6 7/7 2/2"), (Zones(game, ox), $"{PT(game, it)} {PT(game, mine)} {PT(game, foe)}"));
        Turn(game, P1);
        Assert.Equal("0/4 3/3", $"{PT(game, it)} {PT(game, mine)}");
        Turn(game, P0, Step.Untap);
        Say(game, "", "no");
        Declare(game, it);
        Assert.Equal(("0/4", "Battlefield"), (PT(game, it), Zones(game, mine)));
    }

    [Theory]
    [InlineData(true, "Graveyard", 17)]
    [InlineData(false, "Battlefield", 20)]
    public void The_Meep_costs_3_life_to_target(bool pays, string zone, int life)
    {
        var game = Start(second: new Do("The Meep", yes: pays));
        var it = Put(game, "The Meep");
        Cast(game, "Murder", P1);
        Assert.Equal((zone, life), (Zones(game, it), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, "2-0", 18)]
    [InlineData(false, "0-0", 20)]
    public void Fetid_Gargantua_adapts_and_draws_two_for_2_life(bool does, string flow, int life)
    {
        var game = Start(new Do(yes: does));
        var it = Play(game, "Fetid Gargantua", "{4}{B}");
        Pay(game, it, "{2}{B}");
        Assert.Equal(("6/6", flow, life), (PT(game, it), Flow(game), Life(game)));
        Pay(game, it, "{2}{B}");
        Count(game, it, "charge", 1);
        Assert.Equal(("6/6", flow, life), (PT(game, it), Flow(game), Life(game)));
        Count(game, it, "+1/+1", 1);
        Assert.Equal(does ? "4-0" : "0-0", Flow(game));
    }

    [Theory]
    [InlineData(true, 1, 0)]
    [InlineData(false, 0, 1)]
    public void Perplexing_Chimera_trades_itself_for_their_creature_spell(bool does, int mine, int theirs)
    {
        var game = Start(new Do(yes: does));
        var it = Play(game, "Perplexing Chimera", "{4}{U}");
        As(game, Body("Own"), "{1}{G}");
        Assert.Equal(P0, Whose(game, it));
        Turn(game, P1);
        As(game, Body("Ox"), "{1}{G}", by: P1);
        Assert.Equal((mine, theirs, new PlayerId(does ? 1 : 0)), (On(game, "Ox"), On(game, "Ox", P1), Whose(game, it)));
    }

    [Fact]
    public void Perplexing_Chimera_turns_a_bolt_against_its_caster()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Play(game, "Perplexing Chimera", "{4}{U}");
        var bolt = As(game, "Lightning Bolt", "{R}", by: P1);
        Assert.Equal(("20:17", P1, "Graveyard", 1), (Lives(game), Whose(game, it), Zones(game, bolt), game.State.Player(P1).Graveyard.Count));
    }

    [Fact]
    public void Roar_of_Resistance_hastens_tokens_and_strengthens_who_attacks_your_opponents()
    {
        var game = Start();
        Play(game, "Roar of Resistance", "{1}{R}");
        var (token, mine, home, foe) = (Token(game), Mine(game), Mine(game, name: "Home"), Foe(game));
        var theirs = Token(game, P1);
        Assert.Equal("1/1 Haste; 2/2; 1/1", Is(game, token, mine, theirs));
        Paying(game, "{1}{R}", token, mine);
        Assert.Equal((0, "3/1 Haste; 4/2; 2/2; 2/2"), (game.P0().Pool.Total, Is(game, token, mine, home, foe)));
        Turn(game, P1);
        Assert.Equal("1/1 Haste; 2/2", Is(game, token, mine));
        Paying(game, "{1}{R}", foe);
        Assert.Equal((true, "2/2"), (Ever(game, "{1}{r}"), PT(game, foe)));
        Turn(game, P0, Step.Untap);
        Paying(game, "{2}", mine);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(true, true, 4)]
    [InlineData(false, true, 2)]
    [InlineData(true, false, 3)]
    public void Chaotic_Goo_grows_or_shrinks_with_a_coin(bool won, bool does, int size)
    {
        var game = Start(new Do(yes: does));
        var it = Play(game, "Chaotic Goo", "{2}{R}{R}");
        Assert.Equal("3/3", PT(game, it));
        game.Emit(new TurnBegan(2, P0));
        Coin(game, won);
        Go(game, Step.Upkeep);
        Assert.Equal($"{size}/{size}", PT(game, it));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(size, Counters(game, it));
    }

    [Fact]
    public void Hei_Bai_eats_a_creature_or_artifact_and_leaves_its_counters_to_another()
    {
        var game = Start(new Do("Stone|Ox|Mine"));
        var (stone, ox, mine) = (Stone(game), Mine(game, name: "Ox"), Mine(game));
        var it = As(game, "Hei Bai, Spirit of Balance", "{2}{W}{B}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("Graveyard", "5/5"), (Zones(game, stone), PT(game, it)));
        Declare(game, it);
        Assert.Equal(("Graveyard", "7/7"), (Zones(game, ox), PT(game, it)));
        Turn(game, P0, Step.Untap);
        Say(game, "", "no");
        Declare(game, it);
        Count(game, it, "flying", 1);
        Assert.Equal("7/7 Flying", Is(game, it));
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal((4, 1, "6/6 Flying"), (Counters(game, mine), Counters(game, mine, "flying"), Is(game, mine)));
    }

    [Theory]
    [InlineData(3, 1, "7/7")]
    [InlineData(4, 0, "8/8")]
    [InlineData(0, 4, "4/4")]
    public void Rampaging_Aetherhood_gains_energy_and_turns_it_into_counters(int paid, int left, string now)
    {
        var game = Start(new Do(number: paid, yes: paid > 0));
        var it = Play(game, "Rampaging Aetherhood", "{4}{G}");
        Assert.Equal("Trample,Ward", All(game, it, "Trample", "Ward"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((left, now), (Energy(game), PT(game, it)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(left, Energy(game));
    }

    [Theory]
    [InlineData(true, "Battlefield,Battlefield,Graveyard,Battlefield")]
    [InlineData(false, "Graveyard,Battlefield,Battlefield,Battlefield")]
    public void Tide_of_War_has_a_coin_kill_the_blockers_or_the_blocked(bool won, string zones)
    {
        var game = Start();
        Play(game, "Tide of War", "{4}{R}{R}");
        var (blocked, free, blocker, home) = (Mine(game, 1, 9, "Blocked"), Mine(game, 1, 9, "Free"), Foe(game, 1, 9, "Blocker"), Foe(game, name: "Home"));
        Declare(game, blocked, free);
        Coin(game, won);
        Blocks(game, (blocker, blocked));
        Assert.Equal(zones, Zones(game, blocked, free, blocker, home));
    }

    [Theory]
    [InlineData(true, "no", 20, "Old,One", "Three,Two")]
    [InlineData(true, "yes", 12, "Old,One,Three,Two", "Four,Forest")]
    [InlineData(false, "", 20, "Old,One", "Two,Three")]
    public void Sylvan_Library_draws_two_more_and_has_two_put_back_or_paid_for(bool does, string pay, int life, string held, string top)
    {
        var game = Start(new Do("Two|Three", yes: does));
        if (!does) Say(game, "", "no");
        if (does) Say(game, "pay", pay);
        Play(game, "Sylvan Library", "{1}{G}");
        Junk(game, name: "Old");
        Deck(game, "One:1 Two:1 Three:1 Four:1");
        Turn(game, P0, Step.Draw);
        Assert.Equal((life, held), (Life(game), HandOf(game)));
        Assert.Equal(string.Join(",", top.Split(',').Order()), string.Join(",", Tops(game, 2).Split(',').Order()));
        Assert.DoesNotContain(Of(game).Offers, x => x.Names.Contains("Old"));
    }

    [Theory]
    [InlineData("itself", "Goblin", "Battlefield")]
    [InlineData("theirs", "Goblin", "Battlefield")]
    [InlineData("itself", "Elf", "Graveyard")]
    [InlineData("a Bear", "Goblin", "Library")]
    [InlineData("declined", "Goblin", "Library")]
    public void Skirk_Drill_Sergeant_digs_for_a_Goblin_when_one_dies(string who, string type, string zone)
    {
        var game = Start(new Do(yes: who != "declined"));
        var it = Play(game, "Skirk Drill Sergeant", "{1}{R}");
        var (foe, bear) = (Foe(game, type: "Goblin"), Mine(game));
        var card = Top(game, Body("Next", type: type));
        Pool(game, "{2}{R}");
        Dies(game, who switch { "theirs" => foe, "a Bear" => bear, _ => it });
        Assert.Equal((zone, zone == "Library" ? 3 : 0), (Zones(game, card), game.P0().Pool.Total));
    }

    [Fact]
    public void Flameshadow_Conjuring_copies_a_creature_with_haste_until_the_end_step()
    {
        var game = Start();
        Play(game, "Flameshadow Conjuring", "{3}{R}");
        Pool(game, "{1}");
        Mine(game, 4, 5, "Ox");
        Settle(game);
        Assert.Empty(Tokens(game));
        Pool(game, "{R}{R}{R}");
        Token(game);
        Foe(game);
        Settle(game);
        Assert.Equal((3, 1), (game.P0().Pool.Total, Tokens(game).Count));
        var elk = Mine(game, 4, 5, "Elk");
        Settle(game);
        var copy = Tokens(game).Single(x => x.Card.Name == "Elk").Id;
        Assert.Equal(("4/5 Haste", "4/5", 2), (Is(game, copy), Is(game, elk), game.P0().Pool.Total));
        Go(game, Step.End);
        Assert.Equal((1, 1), (Tokens(game).Count, On(game, "Elk")));
    }

    [Theory]
    [InlineData(2, "Island Ox:1 Elk:1 Forest", true, 3)]
    [InlineData(1, "Ox:1 Elk:1 Forest", true, 1)]
    [InlineData(1, "Forest", false, 0)]
    public void Cultivator_Colossus_puts_lands_down_tapped_and_draws_as_often_as_you_like(int held, string deck, bool does, int down)
    {
        var game = Start(new Do(yes: does));
        if (!does) Say(game, "", "no");
        for (var i = 0; i < 2; i++) Tire(game, Put(game, "Plains"));
        for (var i = 0; i < held; i++) Held(game, "Swamp");
        Deck(game, deck);
        var it = Play(game, "Cultivator Colossus", "{4}{G}{G}{G}");
        Assert.Equal((down, $"{down}-0", $"{2 + down}/{2 + down}", true), (On(game, "Swamp") + On(game, "Island"), Flow(game), PT(game, it), Has(game, it, "Trample")));
        Assert.All(game.State.Battlefield.Where(x => x.Card.Types.Contains("Land")), x => Assert.True(x.Tapped));
    }

    [Fact]
    public void Aven_Mimeomancer_makes_a_creature_a_3_1_flyer_while_it_has_a_feather()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Aven Mimeomancer", "{1}{W}{U}");
        var (foe, other) = (Foe(game, 6, 6), Foe(game, name: "Other"));
        Count(game, foe, "+1/+1", 1);
        Say(game, "may", "no");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("7/7", 0), (Is(game, foe), Counters(game, foe, "feather")));
        Say(game, "may", "yes");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("4/2 Flying; 2/2; 3/1 Flying", 1), (Is(game, foe, other, it), Counters(game, foe, "feather")));
        Dies(game, it);
        Turn(game, P1);
        Assert.Equal("4/2 Flying", Is(game, foe));
        Count(game, foe, "feather", -1);
        Assert.Equal("7/7", Is(game, foe));
        Count(game, other, "feather", 1);
        Assert.Equal("2/2", Is(game, other));
    }

    [Theory]
    [InlineData("Gear", 23, "Hand,Graveyard")]
    [InlineData("Ox", 20, "Graveyard,Hand")]
    public void Chrome_Courier_keeps_one_of_two_and_gains_life_for_an_artifact(string pick, int life, string zones)
    {
        var game = Start(new Do(pick));
        var (gear, ox) = (Top(game, Thing("Gear", "{5}", "Artifact")), Top(game, Body("Ox")));
        var it = Play(game, "Chrome Courier", "{1}{W}{U}");
        Assert.Equal((zones, life, "1/1 Flying"), (Zones(game, gear, ox), Life(game), Is(game, it)));
    }

    /// <summary>Has the next six-sided die come up as said.</summary>
    static void Six(Game game, int number)
    {
        while (game.Rng.Copy().Next(1, 7) != number) game.Rng.Next(1, 7);
    }

    static ObjectId The(Game game, string name, PlayerId? of = null) => game.State.Battlefield.Last(x => x.Card.Name == name && x.Controller == (of ?? P0)).Id;

    [Theory]
    [InlineData("", "Battlefield", 1)]
    [InlineData("declined", "Exile", 0)]
    [InlineData("put down", "Battlefield", 0)]
    public void Transcendent_Dragon_steals_the_spell_it_counters_when_it_was_cast(string but, string zone, int mine)
    {
        var game = Start(new Do("Ox", yes: but != "declined"));
        Turn(game, P1);
        var ox = As(game, Body("Ox"), "{1}{G}", by: P1, settle: false);
        if (but == "put down") Enter(game, "Transcendent Dragon");
        else Assert.Equal("4/3 Flash,Flying", Is(game, Play(game, "Transcendent Dragon", "{4}{U}{U}", settle: false)));
        Settle(game);
        Assert.Equal((zone, mine), (Zones(game, ox), On(game, "Ox")));
        Assert.Equal(but == "put down" ? 1 : 0, On(game, "Ox", P1));
    }

    [Fact]
    public void Transcendent_Dragon_does_nothing_to_a_spell_that_cannot_be_countered()
    {
        var game = Start(new Do("Gaea's Revenge"));
        Turn(game, P1);
        var it = As(game, "Gaea's Revenge", "{5}{G}{G}", by: P1, settle: false);
        Play(game, "Transcendent Dragon", "{4}{U}{U}");
        Assert.Equal(("Battlefield", P1), (Zones(game, it), Whose(game, it)));
    }

    [Fact]
    public void Eye_of_the_Storm_exiles_each_spell_and_has_its_caster_cast_copies_of_all()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var eye = Play(game, "Eye of the Storm", "{5}{U}{U}");
        var bolt = As(game, "Lightning Bolt", "{R}");
        Assert.Equal(("20:17", "Exile"), (Lives(game), Zones(game, bolt)));
        var shock = As(game, "Shock", "{R}", by: P1);
        Assert.Equal(("15:17", "Exile", "Exile"), (Lives(game), Zones(game, bolt), Zones(game, shock)));
        As(game, Body("Ox"), "{1}{G}");
        Assert.Equal("15:17", Lives(game));
        Say(game, "", "no");
        Of(game).Picks["copies"] = "none";
        Dies(game, eye);
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal("15:14", Lives(game));
    }

    [Theory]
    [InlineData("Ox", 3, "{1}")]
    [InlineData("P1", 2, "{2}")]
    [InlineData("none", 0, "{4}")]
    public void Mutated_Cultist_takes_all_counters_off_one_thing_and_cheapens_your_next_spell(string target, int taken, string enough)
    {
        var game = Start();
        var ox = Foe(game, 5, 5, "Ox");
        Count(game, ox, "+1/+1", 2);
        Count(game, ox, "charge", 1);
        game.Emit(new PlayerCountersChanged(P1, "poison", 2));
        Say(game, "", target);
        var it = Play(game, "Mutated Cultist", "{2}{B}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal("Stack", Zones(game, it));
        Settle(game);
        Assert.Equal((target == "Ox" ? 0 : 3, "1/3 Deathtouch", "1/3 Colorless Creature Eldrazi Horror"), (Counters(game, ox) + Counters(game, ox, "charge"), Is(game, it), Looks(game, it)));
        var big = Held(game, Body("Big", cost: "{4}"));
        if (taken > 0) Assert.False(For(game, big, $"{{{3 - taken}}}"));
        else Assert.False(For(game, big, "{3}"));
        As(game, big, enough);
        Assert.False(For(game, Held(game, Body("Next", cost: "{4}")), "{3}"));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(0, 0)]
    public void Voracious_Fell_Beast_has_the_opponent_sacrifice_a_creature_for_a_Food(int foes, int food)
    {
        var game = Start(second: new Do("F0"));
        for (var i = 0; i < foes; i++) Foe(game, name: "F" + i);
        var mine = Mine(game);
        var it = Play(game, "Voracious Fell Beast", "{4}{B}{B}");
        Assert.Equal((foes == 2 ? "F1" : "", food, "4/4 Flying", "Battlefield"), (Board(game, P1), On(game, "Food"), Is(game, it), Zones(game, mine)));
        if (food == 0) return;
        Pay(game, The(game, "Food"), "{2}{T}");
        Assert.Equal((23, 0), (Life(game), On(game, "Food")));
    }

    [Fact]
    public void Faerie_Artisans_keeps_one_artifact_copy_of_the_opponents_last_creature()
    {
        var game = Start();
        var it = Play(game, "Faerie Artisans", "{3}{U}");
        var own = Token(game);
        Foe(game, 5, 5, "Ox");
        Settle(game);
        Mine(game);
        Token(game, P1);
        Settle(game);
        Assert.Equal(("5/5 Green Artifact Creature Bear", "2/2 Flying"), (Looks(game, The(game, "Ox")), Is(game, it)));
        Foe(game, 3, 4, "Elk");
        Settle(game);
        Assert.Equal((0, "3/4 Green Artifact Creature Bear", "Battlefield", 2), (On(game, "Ox"), Looks(game, The(game, "Elk")), Zones(game, own), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Stangg")]
    [InlineData("Stangg Twin")]
    public void Stangg_and_his_Twin_leave_together(string leaves)
    {
        var game = Start();
        var it = Play(game, "Stangg", "{4}{R}{G}");
        var twin = The(game, "Stangg Twin");
        Assert.Equal(("3/4 Red Green Creature Human Warrior", "3/4", true), (Looks(game, twin), PT(game, it), Now(game, twin).Supertypes.Contains("Legendary")));
        game.MoveToZone(leaves == "Stangg" ? it : twin, Zone.Hand);
        Settle(game);
        Assert.Equal(("", leaves == "Stangg" ? "Hand" : "Graveyard"), (Board(game), Zones(game, it)));
    }

    [Theory]
    [InlineData("Forest", "Plains", "20:18", 0, 0)]
    [InlineData("Plains", "", "18:20", 0, 1)]
    [InlineData("", "", "20:20", 1, 1)]
    public void Desolation_takes_a_land_of_each_who_tapped_one_for_mana_and_hurts_for_a_Plains(string mine, string theirs, string lives, int left, int right)
    {
        var game = Start();
        Play(game, "Desolation", "{1}{B}{B}");
        var (one, two) = (Put(game, mine == "" ? "Forest" : mine), Put(game, "Plains", P1));
        if (mine != "") As(game, Trick("{1}", "Instant"), "");
        if (theirs != "") As(game, Trick("{1}", "Instant"), "", by: P1);
        Go(game, Step.End);
        Assert.Equal((lives, left, right), (Lives(game), In(game, one) == Zone.Battlefield ? 1 : 0, In(game, two) == Zone.Battlefield ? 1 : 0));
        Turn(game, P1, Step.End);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(1)]
    public void Maddening_Hex_rolls_damage_for_the_cursed_players_noncreature_spells(int roll)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Maddening Hex", "{1}{R}{R}");
        Spell(game, "{1}");
        Turn(game, P1);
        As(game, Body("Ox"), "{1}{G}", by: P1);
        Assert.Equal("20:20", Lives(game));
        Six(game, roll);
        Spell(game, "{1}", by: P1);
        Assert.Equal(($"20:{20 - roll}", "Battlefield"), (Lives(game), Zones(game, it)));
        Six(game, 2);
        Spell(game, "{1}", "Artifact", P1);
        Assert.Equal($"20:{18 - roll}", Lives(game));
    }

    [Theory]
    [InlineData("theirs", 22, "Hand")]
    [InlineData("mine", 20, "Graveyard")]
    [InlineData("gone", 22, "Exile")]
    public void Mangaras_Blessing_gives_2_life_and_comes_back_when_an_opponent_makes_you_discard_it(string how, int life, string zone)
    {
        var game = Start(new Do("P0"), new Do("P0"));
        Play(game, "Mangara's Blessing", "{2}{W}");
        Assert.Equal(25, Life(game));
        Gain(game, -5);
        var it = Held(game, "Mangara's Blessing");
        var by = how == "mine" ? P0 : P1;
        if (by == P1) Turn(game, P1);
        As(game, "Raven's Crime", "{B}", by: by);
        Assert.Equal((life, "Graveyard"), (Life(game), Zones(game, it)));
        if (how == "gone") game.MoveToZone(it, Zone.Exile);
        Go(game, Step.End);
        Assert.Equal((life, zone), (Life(game), Zones(game, it)));
    }

    [Theory]
    [InlineData("Held", "Hand", "Graveyard")]
    [InlineData("Dead", "Hand", "Hand")]
    [InlineData("none", "Hand", "Graveyard")]
    public void Swift_Warkite_lends_a_cheap_creature_haste_until_the_end_step(string pick, string held, string dead)
    {
        var game = Start(new Do(pick, yes: pick != "none"));
        var (one, two) = (Held(game, Body("Held", cost: "{3}")), Grave(game, Body("Dead", cost: "{3}")));
        Held(game, Body("Dear", cost: "{4}"));
        Grave(game, Trick());
        var it = Play(game, "Swift Warkite", "{4}{B}{R}");
        Assert.Equal(pick == "none" ? "4/4 Flying" : "4/4 Flying; 2/2 Haste", pick == "none" ? Is(game, it) : Is(game, it, pick == "Held" ? one : two));
        Assert.Equal(pick == "none" ? 0 : 1, game.State.Battlefield.Count(x => x.Card.Name is "Held" or "Dead"));
        if (pick != "none") Assert.DoesNotContain(Of(game).Offers, x => x.Names.Contains("Dear") || x.Names.Contains("Trick"));
        if (pick != "none") Dies(game, it);
        Go(game, Step.End);
        Assert.Equal((held, dead, pick == "none" ? 1 : 0), (Zones(game, one), Zones(game, two), On(game, "Swift Warkite")));
    }

    [Fact]
    public void Valduk_makes_an_Elemental_for_each_Aura_and_Equipment_on_him_until_the_end_step()
    {
        var game = Start();
        var it = Play(game, "Valduk, Keeper of the Flame", "{2}{R}");
        Go(game, Step.BeginCombat);
        Assert.Empty(Tokens(game));
        Wear(game, "Unholy Strength", it);
        Wear(game, "Unholy Strength", it, P1);
        Wear(game, "Leonin Scimitar", it);
        Wear(game, "Leonin Scimitar", Mine(game));
        Turn(game, P1, Step.BeginCombat);
        Assert.Empty(Tokens(game));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(3, Tokens(game).Count);
        Assert.All(Tokens(game), x => Assert.Equal(("3/1 Red Creature Elemental", "3/1 Haste,Trample"), (Looks(game, x.Id), Is(game, x.Id))));
        Assert.Equal(3, Declare(game, [.. Tokens(game).Select(x => x.Id)]).Split(',').Length);
        Assert.Equal(6, Tokens(game).Count);
        game.Emit(new CombatEnded());
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData("WWL", 2)]
    [InlineData("L", 0)]
    public void Mirror_March_copies_your_creature_for_each_flip_won(string coins, int copies)
    {
        var game = Start();
        Play(game, "Mirror March", "{5}{R}");
        Coins(game, coins);
        Foe(game);
        Token(game);
        Settle(game);
        var ox = Mine(game, 4, 5, "Ox");
        Settle(game);
        Assert.Equal(copies + 1, On(game, "Ox"));
        Assert.All(Tokens(game).Where(x => x.Card.Name == "Ox"), x => Assert.Equal("4/5 Haste", Is(game, x.Id)));
        Assert.Equal("4/5", Is(game, ox));
        Go(game, Step.End);
        Assert.Equal((1, "Battlefield", 1), (On(game, "Ox"), Zones(game, ox), On(game, "Tok")));
    }

    [Fact]
    public void Redoubled_Stormsinger_doubles_the_creature_tokens_of_this_turn_in_the_attack()
    {
        var game = Start();
        Token(game, name: "Old");
        Turn(game, P0);
        var it = Play(game, "Redoubled Stormsinger", "{2}{R}");
        Token(game, name: "New", power: 2);
        Token(game, name: "Newer", power: 3);
        Token(game, P1, "Theirs");
        Mine(game);
        Put(game, Thing("Gem", "", "Artifact") with { IsToken = true }, P0);
        Assert.Equal("3/3 FirstStrike", Is(game, it));
        Declare(game, it);
        Assert.Equal((2, 2, 1, 1, 0), (On(game, "New"), On(game, "Newer"), On(game, "Old"), On(game, "Gem"), On(game, "Theirs")));
        Assert.Equal("New T,Newer T,Redoubled Stormsinger T", string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => $"{x.Card.Name} {Turned(game, x.Id)}").Order()));
        Blocks(game);
        Strike(game);
        Assert.Equal(12, Life(game, P1));
        Go(game, Step.End);
        Assert.Equal((1, 1, 1), (On(game, "New"), On(game, "Newer"), On(game, "Old")));
    }

    [Fact]
    public void Determined_Iteration_populates_with_haste_each_combat_and_sacrifices_the_copy()
    {
        var game = Start(new Do("Big"));
        Play(game, "Determined Iteration", "{1}{R}");
        Go(game, Step.BeginCombat);
        Assert.Empty(Tokens(game));
        Token(game, name: "Big", power: 4);
        Token(game);
        Mine(game);
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(1, On(game, "Big"));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal((2, 1, 1), (On(game, "Big"), On(game, "Tok"), Tokens(game).Count(x => Has(game, x.Id, "Haste"))));
        Go(game, Step.End);
        Assert.Equal((1, 1, 0), (On(game, "Big"), On(game, "Tok"), Tokens(game).Count(x => Has(game, x.Id, "Haste"))));
    }

    [Fact]
    public void Lagrella_takes_one_creature_of_each_player_and_gives_yours_back_with_two_counters()
    {
        var game = Start(new Do("Mine|Foe|Other"));
        var (mine, second, foe, other) = (Mine(game), Mine(game, name: "Second"), Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Lagrella, the Magpie", "{G}{W}{U}");
        Assert.Equal("Exile,Battlefield,Exile,Battlefield", Zones(game, mine, second, foe, other));
        Dies(game, it);
        Assert.Equal(("4/4", "2/2", P1), (PT(game, mine), PT(game, foe), Whose(game, foe)));
    }

    [Fact]
    public void Lagrella_gone_before_her_ability_resolves_exiles_nothing()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Lagrella, the Magpie", "{G}{W}{U}", settle: false);
        ResolveTop(game);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal("Battlefield", Zones(game, foe));
    }

    [Theory]
    [InlineData("", "Battlefield")]
    [InlineData("{3}{B}", "Exile")]
    [InlineData("{4}", "Battlefield")]
    public void Koya_returns_what_she_took_at_the_end_step_unless_you_pay(string mana, string zone)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Koya, Death from Above", "{2}{W}");
        Assert.Equal(("Exile", "2/1 Flying"), (Zones(game, foe), Is(game, it)));
        Dies(game, it);
        Pool(game, mana);
        Go(game, Step.End);
        Assert.Equal(zone, Zones(game, foe));
        if (zone == "Battlefield") Assert.Equal(P1, Whose(game, foe));
        Turn(game, P1, Step.End);
        Assert.Equal(zone, Zones(game, foe));
    }

    [Theory]
    [InlineData("{4}{G}", 11, 0)]
    [InlineData("", 16, 0)]
    [InlineData("none", 16, 0)]
    public void Scythe_Specter_takes_a_card_and_its_mana_value_in_life(string cost, int life, int held)
    {
        var game = Start();
        var it = Play(game, "Scythe Specter", "{4}{B}{B}");
        if (cost != "none") Held(game, cost == "" ? Named("Forest") : Body("Ox", cost: cost), P1);
        Junk(game);
        Fight(game, [it]);
        Assert.Equal((life, 20, held, 1, "4/4 Flying"), (Life(game, P1), Life(game), Hand(game, P1), Hand(game), Is(game, it)));
    }

    [Theory]
    [InlineData("Creature", "Creature", 17)]
    [InlineData("Creature", "Artifact+Creature", 17)]
    [InlineData("Creature", "Sorcery", 20)]
    [InlineData("", "Creature", 20)]
    [InlineData("Creature", "", 20)]
    public void Creeping_Dread_hurts_who_discards_a_card_of_the_type_you_discard(string mine, string theirs, int life)
    {
        var game = Start();
        Play(game, "Creeping Dread", "{3}{B}");
        if (mine != "") Held(game, Thing("A", "{1}", mine.Split('+')));
        if (theirs != "") Held(game, Thing("B", "{1}", theirs.Split('+')), P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(mine == "" ? 0 : 1, Hand(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((0, 0, life, 20), (Hand(game), Hand(game, P1), Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(false, "T,T")]
    [InlineData(true, "U,U")]
    public void Jovens_Ferrets_tire_out_what_blocked_them(bool dies, string turned)
    {
        var game = Start();
        var it = Play(game, "Joven's Ferrets", "{G}");
        var (wall, second, home) = (Foe(game, 0, 4, "Wall"), Foe(game, 0, 4, "Second"), Foe(game, 0, 4, "Home"));
        Declare(game, it);
        Assert.Equal("1/3", PT(game, it));
        Blocks(game, (wall, it), (second, it));
        if (dies) game.MoveToZone(it, Zone.Graveyard);
        Strike(game);
        Assert.Equal((turned, "U"), ($"{Turned(game, wall)},{Turned(game, second)}", Turned(game, home)));
        if (dies) return;
        Tire(game, home);
        Turn(game, P1, Step.Untap);
        Assert.Equal("TTU", Turned(game, wall, second, home));
        Turn(game, P0, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.Equal("UUU", Turned(game, wall, second, home));
    }

    [Fact]
    public void Love_on_the_Battlefield_rewards_an_attack_with_exactly_two()
    {
        var game = Start();
        Play(game, "Love on the Battlefield", "{1}{U}{R}");
        var (a, b, c, wall) = (Mine(game, name: "A"), Mine(game, name: "B"), Mine(game, name: "C"), Foe(game, 0, 9));
        Declare(game, a, b, c);
        Assert.Equal((0, "2/2; 2/2; 2/2"), (Hand(game), Is(game, a, b, c)));
        Strike(game);
        Turn(game, P0, Step.Untap);
        Declare(game, a, b);
        Assert.Equal((1, "2/2 FirstStrike; 2/2 FirstStrike; 2/2"), (Hand(game), Is(game, a, b, c)));
        Blocks(game, (wall, b));
        Strike(game);
        Assert.Equal("3/3 2/2", $"{PT(game, a)} {PT(game, b)}");
        Hit(game, b, P1, 1);
        Assert.Equal("2/2", PT(game, b));
    }

    [Theory]
    [InlineData(3, "Ox", "18:1")]
    [InlineData(5, "Ox", "18:1")]
    [InlineData(4, "Ox", "18:1")]
    [InlineData(2, "Ox", "20:0")]
    public void Talion_punishes_spells_with_the_chosen_number(int number, string name, string after)
    {
        var game = Start(new Do(number: number));
        var it = Play(game, "Talion, the Kindly Lord", "{2}{U}{B}");
        Assert.Equal("3/4 Flying", Is(game, it));
        As(game, Body(name, 3, 4, cost: "{4}{G}"), "{4}{G}");
        Assert.Equal("20:20 0", $"{Lives(game)} {Hand(game)}");
        Turn(game, P1);
        As(game, Body(name, 3, 4, cost: "{4}{G}"), "{4}{G}", by: P1);
        Assert.Equal(after, $"{Life(game, P1)}:{Hand(game)}");
    }

    [Fact]
    public void Mirelurk_Queen_gives_rad_counters_and_draws_once_a_turn_for_milled_nonland_cards()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Mirelurk Queen", "{4}{U}");
        Assert.Equal((2, "4/4 Vigilance"), (game.State.Player(P1).CountersOf("rad"), Is(game, it)));
        Mills(game, "Forest Forest", P1);
        Assert.Equal((0, 0), (Hand(game), Counters(game, it)));
        Mills(game, "Ox:1 Elk:1", P1);
        Assert.Equal((1, 1), (Hand(game), Counters(game, it)));
        Mills(game, "Ox:1 Elk:1", P0);
        Assert.Equal((1, 1), (Hand(game), Counters(game, it)));
        Turn(game, P1);
        Mills(game, "Ox:1 Forest", P0);
        Assert.Equal((2, 2), (Hand(game), Counters(game, it)));
    }

    /// <summary>A Tome Scour of whose turn it is mills these two cards and three lands.</summary>
    static void Mills(Game game, string cards, PlayerId whose)
    {
        Deck(game, cards + " Forest Forest Forest", whose);
        Say(game, "target", whose == P0 ? "P0" : "P1", game.State.ActivePlayer);
        Cast(game, "Tome Scour", game.State.ActivePlayer);
    }

    [Theory]
    [InlineData("A|B", 2, "Graveyard,Graveyard,Battlefield")]
    [InlineData("none", 0, "Battlefield,Battlefield,Battlefield")]
    public void God_Eternal_Bontu_turns_permanents_into_cards_and_goes_third_from_the_top(string eaten, int cards, string zones)
    {
        var game = Start();
        var (a, b, c, foe) = (Mine(game, name: "A"), Stone(game, name: "B"), Charm(game, name: "C"), Foe(game));
        Say(game, "", eaten);
        var it = Play(game, "God-Eternal Bontu", "{3}{B}{B}");
        Assert.Equal((cards, zones, "Battlefield", "5/6 Menace"), (Hand(game), Zones(game, a, b, c), Zones(game, foe), Is(game, it)));
        Say(game, "", "yes");
        if (eaten == "none") game.MoveToZone(it, Zone.Exile); else game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(it, game.P0().Library[2]);
    }

    [Fact]
    public void Hoarding_Broodlord_hides_a_card_to_play_from_exile_with_convoke()
    {
        var game = Start(new Do("Ox"));
        var ox = Put(game, Body("Ox", cost: "{3}"), P0, Zone.Library);
        var it = Play(game, "Hoarding Broodlord", "{5}{B}{B}{B}");
        Assert.Equal(("Exile", true, true, "Convoke,Flying"), (Zones(game, ox), game.State.Object(ox).FaceDown, Shuffled(game), All(game, it, "Convoke", "Flying")));
        Tire(game, it);
        var (held, a, b) = (Held(game, Body("Elk", cost: "{3}")), Mine(game, name: "A"), Mine(game, name: "B"));
        Assert.Equal((false, true, false), (For(game, held, "{1}"), For(game, ox, "{1}"), For(game, ox, "")));
        Dies(game, it);
        Assert.Equal((false, true), (For(game, ox, "{1}"), For(game, ox, "{3}")));
        Put(game, "Hoarding Broodlord");
        Tire(game, The(game, "Hoarding Broodlord"));
        As(game, ox, "{1}");
        Assert.Equal(("Battlefield", "TT"), (Zones(game, ox), Turned(game, a, b)));
    }

    [Fact]
    public void Hoarding_Broodlord_is_cast_with_convoke()
    {
        var game = Start(new Do("Forest"));
        for (var i = 0; i < 2; i++) Mine(game, name: "M" + i, cost: "{B}");
        var it = Held(game, "Hoarding Broodlord");
        Assert.False(For(game, it, "{4}{B}"));
        As(game, it, "{5}{B}");
        Assert.Equal("Battlefield", Zones(game, it));
    }

    [Theory]
    [InlineData("Ox", false)]
    [InlineData("Forest", false)]
    [InlineData("Ox", true)]
    public void Lightning_Security_Sergeant_lets_you_play_the_exiled_card_while_you_control_her(string top, bool lost)
    {
        var game = Start();
        var it = Play(game, "Lightning, Security Sergeant", "{2}{R}");
        var card = top == "Ox" ? Top(game, Body("Ox", cost: "{R}")) : Top(game, top);
        Assert.Equal("2/3 Menace", Is(game, it));
        Fight(game, [it]);
        Assert.Equal("Exile", Zones(game, card));
        if (lost) game.Emit(new ControlChanged(it, P1));
        Turn(game, P1);
        Turn(game, P0);
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(!lost, Playable(game, card, "{R}"));
        if (lost)
        {
            game.Emit(new ControlChanged(it, P0));
            Assert.False(Playable(game, card, "{R}"));
        }
        else if (top == "Ox") Assert.False(Playable(game, card, "{G}"));
    }

    [Theory]
    [InlineData("Lava Spike", true)]
    [InlineData("none", false)]
    public void Scholar_of_Combustion_lends_you_an_instant_or_sorcery_until_the_end_of_your_next_turn(string pick, bool castable)
    {
        var game = Start(new Do("P1"));
        var (spike, theirs) = (Grave(game, "Lava Spike"), Grave(game, "Shock", P1));
        Grave(game, Body("Ox"));
        Grave(game, "Shock");
        Say(game, "", pick);
        var it = Play(game, "Scholar of Combustion", "{3}{R}");
        Assert.Equal((castable ? "Exile" : "Graveyard", "3/2", "Graveyard", "Lava Spike,Shock"), (Zones(game, spike), PT(game, it), Zones(game, theirs), Offer(game)));
        Say(game, "", "P1");
        Turn(game, P1);
        Assert.False(For(game, spike, "{R}"));
        Turn(game, P0);
        Assert.Equal((castable, false), (For(game, spike, "{R}"), For(game, spike, "{G}")));
        if (!castable) return;
        As(game, spike, "{R}");
        Assert.Equal((17, "Graveyard"), (Life(game, P1), Zones(game, spike)));
    }

    [Fact]
    public void Scholar_of_Combustions_card_is_lost_after_your_next_turn()
    {
        var game = Start(new Do("Shock"));
        var shock = Grave(game, "Shock");
        Play(game, "Scholar of Combustion", "{3}{R}");
        Turn(game, P1);
        Assert.True(For(game, shock, "{R}"));
        Turn(game, P0);
        Turn(game, P1);
        Assert.False(For(game, shock, "{R}"));
    }

    [Fact]
    public void Hostage_Taker_casts_its_hostage_with_any_mana()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game, cost: "{G}{G}"), Stone(game));
        Foe(game, name: "Other");
        Charm(game, P1);
        var it = Play(game, "Hostage Taker", "{2}{U}{B}");
        Assert.Equal(("Exile", "2/3", "Foe,Other,Stone"), (Zones(game, foe), PT(game, it), Offer(game)));
        Assert.False(For(game, foe, "{U}"));
        As(game, foe, "{U}{B}");
        Dies(game, it);
        Assert.Equal(("Battlefield", P0, "Battlefield"), (Zones(game, foe), Whose(game, foe), Zones(game, mine)));
    }

    [Theory]
    [InlineData(false, "Battlefield")]
    [InlineData(true, "Battlefield")]
    public void Hostage_Taker_gives_back_what_was_not_cast_when_it_leaves(bool before, string zone)
    {
        var game = Start(new Do("Stone"));
        var stone = Stone(game, P1);
        var it = Play(game, "Hostage Taker", "{2}{U}{B}", settle: false);
        ResolveTop(game);
        if (!before)
        {
            Settle(game);
            Assert.Equal("Exile", Zones(game, stone));
        }
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((zone, P1, false), (Zones(game, stone), Whose(game, stone), For(game, stone, "{2}")));
    }

    [Theory]
    [InlineData("Ox", true, "20:20", 1)]
    [InlineData("Lightning Bolt", true, "20:17", 0)]
    [InlineData("Lightning Bolt", false, "20:20", 0)]
    public void Shiko_casts_a_copy_of_a_cheap_card_in_your_graveyard(string name, bool does, string lives, int tokens)
    {
        var game = Start(new Do(name + "|P1", yes: does));
        var card = name == "Ox" ? Grave(game, Body("Ox", 3, 3, cost: "{2}{G}")) : Grave(game, name);
        Grave(game, Body("Dear", cost: "{4}"));
        Grave(game, "Forest");
        Grave(game, Body("Theirs"), P1);
        var it = Play(game, "Shiko, Paragon of the Way", "{2}{U}{R}{W}");
        Assert.Equal(("Exile", lives, tokens, "4/5 Flying,Vigilance"), (Zones(game, card), Lives(game), Tokens(game).Count(x => x.Card.Name == "Ox"), Is(game, it)));
        Assert.Equal(tokens, game.State.Battlefield.Count(x => x.Card.Name == "Ox"));
        Assert.Equal(3, game.P0().Graveyard.Count + game.State.Player(P1).Graveyard.Count);
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(0, 0)]
    public void Lobelia_turns_their_freshly_dead_creature_into_Treasures(int power, int treasures)
    {
        var game = Start();
        var old = Grave(game, Body("Old", 5), P1);
        Turn(game, P1);
        var (foe, milled, mine) = (Foe(game, power), Grave(game, Body("Milled", 6), P1), Mine(game));
        Dies(game, foe);
        Dies(game, mine);
        var it = Play(game, "Lobelia Sackville-Baggins", "{2}{B}");
        Assert.Equal(("Exile,Graveyard,Graveyard,Graveyard", treasures, "2/3 Flash,Menace"), (Zones(game, foe, old, milled, mine), On(game, "Treasure"), Is(game, it)));
    }

    [Fact]
    public void Coalition_Relic_turns_its_charge_counters_into_mana_in_the_first_main_phase()
    {
        var game = Start();
        var it = Play(game, "Coalition Relic", "{3}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        Pay(game, it, "{T}", "charge");
        Count(game, it, "charge", 1);
        Count(game, it, "+1/+1", 1);
        Go(game, Step.Main2);
        Assert.Equal(2, Counters(game, it, "charge"));
        var before = game.Log.OfType<ManaAdded>().Where(x => x.Player == P0).Sum(x => x.Amount);
        Say(game, "color", "blue");
        Turn(game, P0, Step.Main1);
        var made = game.Log.OfType<ManaAdded>().Where(x => x.Player == P0).ToList();
        Assert.Equal((0, 1, 2), (Counters(game, it, "charge"), Counters(game, it), made.Sum(x => x.Amount) - before));
        Assert.Equal(Color.Blue, made[^1].Color);
    }

    [Fact]
    public void Mist_of_Stagnation_keeps_all_tapped_but_as_many_as_there_are_cards_in_your_graveyard()
    {
        var game = Start(new Do("A|B"));
        Play(game, "Mist of Stagnation", "{3}{U}{U}");
        var (a, b, c, foe) = (Mine(game, name: "A"), Stone(game, name: "B"), Mine(game, name: "C"), Foe(game));
        Grave(game, Trick());
        Grave(game, Trick());
        Grave(game, Trick(), P1);
        Tire(game, a, b, c, foe);
        Turn(game, P0, Step.Untap);
        Assert.Equal("TTTT", Turned(game, a, b, c, foe));
        Go(game, Step.Upkeep);
        Assert.Equal("UUTT", Turned(game, a, b, c, foe));
        Say(game, "", "Foe", P1);
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.Equal("UUTU", Turned(game, a, b, c, foe));
    }

    [Fact]
    public void Blood_Tyrant_grows_by_the_life_each_player_loses()
    {
        var game = Start();
        var it = Play(game, "Blood Tyrant", "{4}{U}{B}{R}");
        Assert.Equal("5/5 Flying,Trample", Is(game, it));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("20:20", 0), (Lives(game), Counters(game, it)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("19:19", 2), (Lives(game), Counters(game, it)));
    }

    [Fact]
    public void Blim_gives_a_permanent_away_and_charges_each_player_for_what_they_do_not_own()
    {
        var game = Start(new Do("Stone"));
        var it = Play(game, "Blim, Comedic Genius", "{2}{B}{R}");
        var (stone, foe, other) = (Stone(game), Foe(game), Foe(game, name: "Other"));
        game.Emit(new ControlChanged(foe, P0));
        game.Emit(new ControlChanged(other, P0));
        for (var i = 0; i < 3; i++) { Junk(game, name: "J" + i); Junk(game, P1, "K" + i); }
        Assert.Equal("4/3 Flying", Is(game, it));
        Fight(game, [it]);
        Assert.Equal((P1, "18:15", 1, 2), (Whose(game, stone), Lives(game), Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("{3}{B}", "with emerge")]
    [InlineData("{8}", null)]
    public void Abundant_Maw_drains_three_as_it_is_cast(string mana, string way)
    {
        var game = Start(new Do("Ox|P1"));
        var ox = Mine(game, name: "Ox", cost: "{2}{G}");
        var it = Held(game, "Abundant Maw");
        if (way is not null) Assert.False(For(game, it, "{2}{B}", way));
        As(game, it, mana, way, settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(("23:17", "Stack", way is null ? "Battlefield" : "Graveyard"), (Lives(game), Zones(game, it), Zones(game, ox)));
        Settle(game);
        Assert.Equal("6/4", PT(game, it));
    }

    [Theory]
    [InlineData("Ox", 5)]
    [InlineData("none", 0)]
    public void Havoc_Eater_goads_a_creature_and_grows_by_its_power(string pick, int counters)
    {
        var game = Start();
        var (ox, other) = (Foe(game, 5, 5, "Ox"), Foe(game, 1, 1, "Other"));
        Say(game, "", pick);
        var it = Play(game, "Havoc Eater", "{5}{R}{R}");
        Assert.Equal((counters, "Flying"), (Counters(game, it), Kw(game, it)));
        Assert.Equal((pick == "Ox", false), (Marked(game, ox, "Goaded"), Marked(game, other, "Goaded")));
    }

    [Fact]
    public void Naya_Soulbeast_enters_with_the_mana_value_of_both_top_cards()
    {
        var game = Start();
        Deck(game, "Ox:5");
        Deck(game, "Elk:2", P1);
        var it = Play(game, "Naya Soulbeast", "{6}{G}{G}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal("Stack", Zones(game, it));
        Top(game, Body("Late", cost: "{9}"));
        Settle(game);
        Assert.Equal(("7/7 Trample", 7, "Elk"), (Is(game, it), Counters(game, it), Tops(game, 1, P1)));
    }

    [Theory]
    [InlineData(true, false, "Forest", "Junk")]
    [InlineData(false, true, "Junk", "Plains")]
    [InlineData(true, true, "Forest", "Plains")]
    public void Borderland_Explorer_lets_each_player_trade_a_card_for_a_basic_land(bool mine, bool theirs, string hand, string other)
    {
        var game = Start(new Do(yes: mine), new Do(yes: theirs));
        Junk(game);
        Junk(game, P1);
        var it = Play(game, "Borderland Explorer", "{1}{G}");
        Assert.Equal((hand, other, "3/1"), (HandOf(game), HandOf(game, P1), PT(game, it)));
        Assert.Equal((mine, theirs), (Shuffled(game), Shuffled(game, P1)));
    }

    [Theory]
    [InlineData("Ox", "7/6")]
    [InlineData("none", "3/3")]
    public void Spirit_of_Resilience_grows_and_may_copy_a_card_that_left_your_graveyard(string pick, string now)
    {
        var game = Start(new Do(pick, yes: pick != "none"));
        var it = Play(game, "Spirit of Resilience", "{2}{R}");
        var (ox, rune, theirs) = (Grave(game, Body("Ox", 6, 5)), Grave(game, Trick()), Grave(game, Body("Theirs"), P1));
        game.MoveToZone(theirs, Zone.Exile);
        Settle(game);
        Assert.Equal("2/2", PT(game, it));
        game.MoveToZone(ox, Zone.Exile);
        Settle(game);
        Assert.Equal((now, pick == "none" ? "Spirit of Resilience" : "Ox"), (PT(game, it), Characteristics.AsCopied(game.State, game.State.Object(it)).Card.Name));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, it));
        game.MoveToZone(rune, Zone.Exile);
        Settle(game);
        Assert.Equal("4/4", PT(game, it));
    }

    [Theory]
    [InlineData("{G}{G}{G}", "Exile", 0, 24)]
    [InlineData("{G}", "Graveyard", 1, 20)]
    [InlineData("{R}{R}", "Battlefield", 1, 20)]
    public void Tranquil_Frillback_does_as_many_things_as_green_mana_is_paid(string mana, string stone, int grave, int life)
    {
        var game = Start(new Do("Stone|P1"));
        var (rock, mine) = (Stone(game, P1), Stone(game, name: "Own"));
        Grave(game, Trick(), P1);
        Grave(game, Trick());
        var it = Play(game, "Tranquil Frillback", "{2}{G}", settle: false);
        ResolveTop(game);
        Pool(game, mana);
        Settle(game);
        Assert.Equal((stone, grave + (stone == "Graveyard" ? grave : 0), life, "Battlefield"), (Zones(game, rock), game.State.Player(P1).Graveyard.Count, Life(game), Zones(game, mine)));
        Assert.Equal(("3/3", 1), (PT(game, it), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData(true, 1, "Battlefield", "Junk")]
    [InlineData(true, 0, "Exile", "")]
    [InlineData(false, 1, "Exile", "")]
    public void The_Infamous_Cruelclaw_casts_the_first_nonland_card_for_a_discard(bool does, int held, string zone, string dead)
    {
        var game = Start(new Do(yes: does));
        var it = Play(game, "The Infamous Cruelclaw", "{1}{B}{R}");
        for (var i = 0; i < held; i++) Junk(game);
        var cards = Deck(game, "Forest Swamp Ox:9 Elk:1");
        Assert.Equal("3/3 Menace", Is(game, it));
        Fight(game, [it]);
        Assert.Equal(("Exile,Exile", zone, "Library", dead), (Zones(game, cards[0], cards[1]), Zones(game, cards[2]), Zones(game, cards[3]), GraveOf(game)));
    }

    [Theory]
    [InlineData("Plains")]
    [InlineData("Ox")]
    public void Lightstall_Inquisitor_has_the_opponent_exile_a_card_they_may_play_dearer_or_tapped(string pick)
    {
        var game = Start(second: new Do(pick));
        Held(game, "Plains", P1);
        Held(game, Body("Ox"), P1);
        var mine = Junk(game);
        var it = Play(game, "Lightstall Inquisitor", "{W}");
        var card = game.State.Player(P1).Exile.Single();
        Assert.Equal((pick, 1, "Hand", "2/1 Vigilance"), (game.State.Object(card).Card.Name, Hand(game, P1), Zones(game, mine), Is(game, it)));
        Dies(game, it);
        Turn(game, P1);
        Assert.False(pick == "Ox" && For(game, card, "{1}{G}", by: P1));
        if (pick == "Ox") As(game, card, "{2}{G}", by: P1);
        else
        {
            game.Emit(new PriorityGiven(P1));
            game.Take(game.LegalActions(P1).OfType<PlayLand>().First(x => x.Card == card), P1);
        }
        Assert.Equal(("Battlefield", pick == "Ox" ? "U" : "T"), (Zones(game, card), Turned(game, card)));
    }

    [Fact]
    public void Descent_into_Madness_exiles_more_each_turn_from_board_and_hand()
    {
        var game = Start(new Do("Mine|Junk|Stolen"), new Do("Foe|Junk|Given"));
        var it = Play(game, "Descent into Madness", "{3}{B}{B}");
        var (mine, stolen, foe, other) = (Mine(game), Foe(game, name: "Stolen"), Foe(game), Foe(game, name: "Other"));
        game.Emit(new ControlChanged(stolen, P0));
        Junk(game);
        Junk(game, P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "despair"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, "Exile,Battlefield,Exile,Battlefield", 1, 1), (Counters(game, it, "despair"), Zones(game, mine, stolen, foe, other), Hand(game), Hand(game, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((2, "Exile,Exile,Exile,Exile", 0, 0), (Counters(game, it, "despair"), Zones(game, mine, stolen, foe, other), Hand(game), Hand(game, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("Exile", Zones(game, it));
    }

    [Theory]
    [InlineData("Trick", "Trick", 2)]
    [InlineData("Forest", "Trick", 1)]
    [InlineData("Forest", "Plains", 0)]
    [InlineData("", "Trick", 1)]
    public void Augusta_turns_each_nonland_card_exiled_from_graveyards_into_a_counter(string mine, string theirs, int counters)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Augusta, Order Returned", "{2}{W}");
        var (attacker, home) = (Mine(game), Mine(game, name: "Home"));
        foreach (var (name, who) in new[] { (mine, P0), (theirs, P1) })
            if (name == "Trick") Grave(game, Trick(), who);
            else if (name != "") Grave(game, name, who);
        Assert.Equal("1/3 Flying,Vigilance", Is(game, it));
        Declare(game, it, attacker);
        Assert.Equal((counters, 0, 0), (Counters(game, attacker), Counters(game, it), Counters(game, home)));
        Assert.Equal((0, 0), (game.P0().Graveyard.Count, game.State.Player(P1).Graveyard.Count));
    }

    [Fact]
    public void Wand_of_Orcus_gives_its_bearer_and_Zombies_deathtouch_and_raises_Zombies_for_damage()
    {
        var game = Start(new Do("Mine"));
        var (mine, zombie, foe) = (Mine(game), Mine(game, type: "Zombie", name: "Zed"), Foe(game, type: "Zombie"));
        var it = Play(game, "Wand of Orcus", "{2}{B}");
        Pay(game, it, "{3}", "equip");
        Declare(game, mine);
        Assert.Equal("2/2 Deathtouch; 2/2 Deathtouch; 2/2", Is(game, mine, zombie, foe));
        Blocks(game);
        Strike(game);
        Assert.Equal((2, "2/2 Black Creature Zombie, 2/2 Black Creature Zombie"), (Tokens(game).Count, Made(game)));
        Turn(game, P1);
        Fresh(game, mine);
        Assert.Equal("2/2; 2/2", Is(game, mine, zombie));
        Declare(game, foe);
        Blocks(game, (mine, foe));
        Assert.Equal("2/2 Deathtouch; 2/2 Deathtouch; 2/2", Is(game, mine, zombie, foe));
    }

    [Fact]
    public void Tamiyo_stuns_the_creatures_that_hit_you_while_you_are_the_monarch()
    {
        var game = Start();
        var it = Play(game, "Tamiyo, Upriser Crowned", "{4}{R}{W}");
        Assert.Equal((P0, "3/5 DoubleStrike,Flying,Haste"), (game.State.Monarch, Is(game, it)));
        var (one, two, blocked) = (Foe(game, name: "One", keywords: "Vigilance"), Foe(game, name: "Two", keywords: "Vigilance"), Foe(game, name: "Blocked", keywords: "Vigilance"));
        Turn(game, P1);
        Declare(game, one, two, blocked);
        Assert.Equal("UUU", Turned(game, one, two, blocked));
        Blocks(game, (it, blocked));
        Strike(game);
        Assert.Equal((P1, "TT", "1,1", 16), (game.State.Monarch, Turned(game, one, two), Counted(game, "stun", one, two), Life(game)));
        Fresh(game, one, two);
        Turn(game, P1);
        Declare(game, one);
        Blocks(game);
        Strike(game);
        Assert.Equal(1, Counters(game, one, "stun"));
    }

    [Fact]
    public void Concerted_Effort_shares_the_keywords_of_your_creatures_in_each_upkeep()
    {
        var game = Start();
        Play(game, "Concerted Effort", "{2}{W}{W}");
        var (plain, flyer, foe) = (Mine(game), Mine(game, name: "Flyer", keywords: "Flying Trample"), Foe(game));
        var (walker, knight) = (Put(game, "Bog Raiders"), Put(game, "White Knight"));
        Foe(game, name: "Vigilant", keywords: "Vigilance");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("Flying,FirstStrike,Trample", "", "Flying,FirstStrike,Trample"), (All(game, plain, "Flying", "FirstStrike", "Trample", "Vigilance", "DoubleStrike", "Fear"), All(game, foe, "Flying", "FirstStrike", "Trample"), All(game, walker, "Flying", "FirstStrike", "Trample", "Vigilance")));
        var said = string.Join(",", Now(game, plain).Keywords.Order());
        Assert.Contains("swamp", said.ToLowerInvariant());
        Cast(game, "Murder", P1);
        Dies(game, knight);
        Assert.True(Has(game, plain, "FirstStrike"));
        Turn(game, P0);
        Assert.Equal("2/2", Is(game, plain));
        Assert.Empty(Now(game, plain).Keywords);
        Assert.Equal("Flying,Trample", Kw(game, flyer));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Concerted_Effort_shares_protection(bool shared)
    {
        var game = Start();
        Put(game, "Concerted Effort");
        Put(game, "White Knight");
        Mine(game);
        Turn(game, P1);
        if (shared) Go(game, Step.Upkeep);
        Assert.Equal(!shared, For(game, Held(game, "Murder", P1), "{1}{B}{B}", by: P1));
    }

    [Fact]
    public void Sands_of_Time_turns_untapped_into_tapped_and_back_in_each_upkeep()
    {
        var game = Start();
        var it = Play(game, "Sands of Time", "{4}");
        var (a, b, land, charm, foe) = (Mine(game), Mine(game, name: "B"), Put(game, "Forest"), Charm(game), Foe(game));
        Tire(game, a, charm);
        Turn(game, P0, Step.Untap);
        Assert.Equal("TUUTU", Turned(game, a, b, land, charm, foe));
        Go(game, Step.Upkeep);
        Assert.Equal(("UTTTU", "T"), (Turned(game, a, b, land, charm, foe), Turned(game, it)));
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.Equal(("UTTTT", "T"), (Turned(game, a, b, land, charm, foe), Turned(game, it)));
    }

    [Theory]
    [InlineData(true, "Graveyard", 17)]
    [InlineData(false, "Hand", 20)]
    public void Athreos_returns_your_dead_unless_the_opponent_pays_3_life(bool pays, string zone, int life)
    {
        var game = Start(second: new Do(yes: pays));
        var it = Play(game, "Athreos, God of Passage", "{1}{W}{B}");
        Assert.Equal("White Black Enchantment", Looks(game, it));
        Assert.True(Has(game, it, "Indestructible"));
        var (mine, foe) = (Mine(game), Foe(game));
        game.Emit(new ControlChanged(mine, P1));
        game.Emit(new ControlChanged(foe, P0));
        Dies(game, mine);
        Assert.Equal((zone, life), (Zones(game, mine), Life(game, P1)));
        Dies(game, foe);
        Assert.Equal(("Graveyard", life), (Zones(game, foe), Life(game, P1)));
        Charm(game, cost: "{W}{W}{B}{B}");
        Assert.Equal("White Black Enchantment", Looks(game, it));
        Charm(game, cost: "{W}");
        Assert.Equal("5/4 White Black Creature Enchantment God", Looks(game, it));
    }

    [Theory]
    [InlineData("{R}", "P0", 20, "Graveyard")]
    [InlineData("{R}{1}", "P0", 17, "Graveyard")]
    [InlineData("{R}", "Mine", 20, "Graveyard")]
    [InlineData("{R}", "Foe", 20, "Graveyard")]
    public void Unsettled_Mariner_taxes_what_the_opponent_aims_at_you_or_yours(string mana, string target, int life, string zone)
    {
        var game = Start(second: new Do(target));
        var it = Play(game, "Unsettled Mariner", "{W}{U}");
        var (mine, foe) = (Mine(game, 2, 3), Foe(game, 2, 3));
        Assert.True(Now(game, it).Subtypes.Contains("Goblin") || Has(game, it, "Changeling"));
        var bolt = Held(game, "Lightning Bolt", P1);
        As(game, bolt, mana, by: P1, settle: false, left: Symbols(mana).Count - 1);
        Settle(game);
        Assert.Equal((life, zone, "Battlefield", target == "Foe" ? "Graveyard" : "Battlefield"), (Life(game), Zones(game, bolt), Zones(game, mine), Zones(game, foe)));
    }

    [Fact]
    public void Unsettled_Mariner_counters_an_ability_and_taxes_a_spell_with_two_targets_twice()
    {
        var game = Start(second: new Do("P0|Mine"));
        Put(game, "Unsettled Mariner");
        var mine = Mine(game, 2, 1);
        var pinger = Put(game, "Prodigal Sorcerer", P1);
        Pool(game, "", P1);
        game.Take(Abilities(game, pinger, P1)[0], P1);
        Settle(game);
        Assert.Equal(20, Life(game));
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        As(game, Held(game, "Arc Trail", P1), "{1}{R}{1}", by: P1, settle: false, left: 1);
        Settle(game);
        Assert.Equal((20, "Battlefield"), (Life(game), Zones(game, mine)));
        As(game, Held(game, "Arc Trail", P1), "{1}{R}{2}", by: P1, settle: false, left: 2);
        Settle(game);
        Assert.Equal((18, "Graveyard"), (Life(game), Zones(game, mine)));
    }

    [Theory]
    [InlineData(true, true, 20, "Battlefield,Graveyard")]
    [InlineData(false, true, 17, "Battlefield,Battlefield")]
    [InlineData(true, false, 17, "Battlefield")]
    public void Unnatural_Hunger_eats_another_creature_or_hurts_its_controller(bool pays, bool other, int life, string zones)
    {
        var game = Start(new Do("Foe"), new Do(yes: pays));
        var foe = Foe(game, 3, 3);
        ObjectId[] all = other ? [foe, Foe(game, name: "Other")] : [foe];
        Mine(game);
        Play(game, "Unnatural Hunger", "{3}{B}{B}");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(20, Life(game, P1));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((life, zones, 20), (Life(game, P1), Zones(game, all), Life(game)));
    }

    [Theory]
    [InlineData(true, 1, 20, 0)]
    [InlineData(false, 1, 18, 1)]
    [InlineData(true, 0, 18, 0)]
    public void Mogis_wants_a_creature_or_2_life_in_the_opponents_upkeep(bool pays, int foes, int life, int left)
    {
        var game = Start(second: new Do(yes: pays));
        var it = Play(game, "Mogis, God of Slaughter", "{2}{B}{R}");
        if (foes == 1) Foe(game);
        Assert.Equal(("Black Red Enchantment", true), (Looks(game, it), Has(game, it, "Indestructible")));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(20, Life(game, P1));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((life, left, 20), (Life(game, P1), On(game, "Foe", P1), Life(game)));
        Charm(game, cost: "{B}{R}{B}{R}{B}");
        Assert.Equal("7/5 Black Red Creature Enchantment God", Looks(game, it));
    }

    [Theory]
    [InlineData(2, true, "Battlefield", "Battlefield", 2)]
    [InlineData(2, false, "Graveyard", "Hand", 0)]
    [InlineData(1, true, "Graveyard", "Hand", 0)]
    public void Slow_Motion_costs_2_each_upkeep_or_the_creature_and_comes_back(int lands, bool pays, string foes, string its, int tapped)
    {
        var game = Start(new Do("Foe"), new Do(yes: pays));
        var foe = Foe(game);
        var it = Play(game, "Slow Motion", "{2}{U}");
        for (var i = 0; i < lands; i++) Put(game, "Plains", P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("Battlefield", Zones(game, foe));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((foes, its, tapped), (Zones(game, foe), Zones(game, it), game.State.Battlefield.Count(x => x.Tapped)));
        Assert.Equal(its == "Hand" ? "Slow Motion" : "", HandOf(game));
    }

    [Theory]
    [InlineData(true, true, "Battlefield,Exile", "Battlefield")]
    [InlineData(false, true, "Graveyard,Battlefield", "Battlefield")]
    [InlineData(true, false, "Graveyard", "")]
    public void Wormfang_Drake_swallows_another_creature_of_yours_and_gives_it_back(bool does, bool other, string zones, string after)
    {
        var game = Start(new Do("Mine", yes: does));
        ObjectId? mine = other ? Foe(game, name: "Mine") : null;
        if (mine is { } taken) game.Emit(new ControlChanged(taken, P0));
        Foe(game);
        var it = Play(game, "Wormfang Drake", "{2}{U}");
        Assert.Equal(zones, mine is { } one ? Zones(game, it, one) : Zones(game, it));
        Assert.Equal(1, On(game, "Foe", P1));
        if (mine is not { } swallowed) return;
        if (does) Assert.Equal("3/4 Flying", Is(game, it));
        Dies(game, it);
        Assert.Equal((after, does ? P1 : P0), (Zones(game, swallowed), Whose(game, swallowed)));
    }

    [Theory]
    [InlineData("Sneak Attack", "{R}", false, "Battlefield")]
    [InlineData("Sneak Attack", "{R}", true, "Battlefield")]
    [InlineData("Incandescent Soulstoke", "{1}{R}{T}", false, "Battlefield")]
    [InlineData("Incandescent Soulstoke", "{1}{R}{T}", true, "Battlefield")]
    public void Sneak_Attack_and_Incandescent_Soulstoke_that_put_nothing_down_keep_themselves(string name, string mana, bool held, string zone)
    {
        var game = Start(new Do(yes: false));
        Say(game, "", "no");
        if (held) Held(game, Body("Ox", type: "Elemental"));
        var it = Put(game, name);
        Pay(game, it, mana);
        Assert.False(Has(game, it, "Haste"));
        Go(game, Step.End);
        Assert.Equal((zone, held ? 1 : 0), (Zones(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(true, "", "Mine")]
    [InlineData(false, "Foe", "Mine")]
    public void Papalymo_Totolymo_has_only_an_opponent_who_lost_life_sacrifice(bool lost, string theirs, string mine)
    {
        var game = Start();
        var it = Put(game, "Papalymo Totolymo");
        Mine(game);
        Foe(game);
        if (lost) Gain(game, -1, P1);
        Pay(game, it, "{4}{T}");
        Assert.Equal((theirs, mine), (Board(game, P1), Board(game)));
    }

    [Theory]
    [InlineData("Haven", 22, "Hand,Graveyard")]
    [InlineData("Field", 20, "Graveyard,Hand")]
    [InlineData("none", 20, "Graveyard,Graveyard")]
    public void Town_Greeter_gains_life_only_for_a_Town_card_put_into_your_hand(string pick, int life, string zones)
    {
        var game = Start(new Do(pick, yes: pick != "none"));
        var (town, field) = (Top(game, Thing("Haven", "", "Land") with { Subtypes = ["Town"] }), Top(game, Thing("Field", "", "Land")));
        Top(game, Body("Ox"));
        Play(game, "Town Greeter", "{1}{G}");
        Assert.Equal((zones, life), (Zones(game, town, field), Life(game)));
    }
}
