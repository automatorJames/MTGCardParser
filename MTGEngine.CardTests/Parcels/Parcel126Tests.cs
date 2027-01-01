using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 126: a hundred and two cards, each with an ability that no other card has.</summary>
public sealed class Parcel126Tests : CardPlay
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

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Emerge" or "Disguise" or "Mayhem" or "Mutate" or "Backup" or "Suspend" or "Nightbound" or "Daybound" or "Kicker" or "Devour" or "Undying" or "Melee" or "Equip" or "Ward" or "Improvise" or "Convoke" or "Delve" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle" or "Plot" or "Escape" or "Typecycling" or "Crew" or "WebSlinging" or "StartYourEngines")).Order());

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

    [Theory]
    [InlineData("fights", "7/7", 2, 7)]
    [InlineData("trample", "7/7 Haste,Trample", 0, 0)]
    public void Kogla_and_Yidaro_fights_their_creature_or_gains_trample_and_haste(string mode, string now, int hurt, int foes)
    {
        var game = Start(new Do("Mine|Foe"));
        var (foe, mine) = (Foe(game, 2, 9), Mine(game));
        Say(game, "mode", mode);
        var it = Play(game, "Kogla and Yidaro", "{2}{R}{R}{G}{G}");
        Assert.Equal((now, hurt, foes, 0), (Is(game, it), Damage(game, it), Damage(game, foe), Damage(game, mine)));
        Turn(game, P1);
        Assert.Equal("7/7", Is(game, it));
    }

    [Theory]
    [InlineData("Stone", false, "Graveyard,Battlefield", 40, 1)]
    [InlineData("Charm", false, "Battlefield,Graveyard", 40, 1)]
    [InlineData("none", false, "Battlefield,Battlefield", 40, 1)]
    [InlineData("Stone", true, "Hand,Battlefield", 40, 0)]
    public void Kogla_and_Yidaro_discarded_shuffles_itself_away_and_draws_unless_its_target_is_gone(string target, bool gone, string zones, int library, int hand)
    {
        var game = Start();
        Say(game, "", target);
        var (stone, charm) = (Stone(game, P1), Charm(game, P1));
        var it = Held(game, "Kogla and Yidaro");
        Pay(game, it, "{2}{R}{G}", settle: false);
        Assert.Equal(Zone.Graveyard, In(game, it));
        if (gone) game.MoveToZone(stone, Zone.Hand);
        Settle(game);
        Assert.Equal((zones, library, hand, !gone), (Zones(game, stone, charm), Library(game), Hand(game), Shuffled(game)));
        Assert.Equal(gone, In(game, it) == Zone.Graveyard);
    }

    [Theory]
    [InlineData("Mine", 1, true, true, "19:18", 1, 0)]
    [InlineData("Mine", 1, true, false, "20:18", 0, 0)]
    [InlineData("Mine", 1, false, true, "20:18", 0, 0)]
    [InlineData("Foe", 1, true, true, "20:17", 0, 1)]
    [InlineData("Foe", 0, true, true, "18:20", 0, 0)]
    public void Gix_Yawgmoth_Praetor_has_the_controller_of_what_hits_an_opponent_pay_1_life_to_draw(string who, int whom, bool combat, bool pays, string lives, int mine, int theirs)
    {
        var game = Start(new Do(yes: pays), new Do(yes: pays));
        Play(game, "Gix, Yawgmoth Praetor", "{1}{B}{B}");
        var hitter = who == "Mine" ? Mine(game) : Foe(game);
        Hit(game, hitter, new PlayerId(whom), 2, combat);
        Assert.Equal((lives, mine, theirs), (Lives(game), Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("", "Battlefield,Battlefield,Library")]
    [InlineData("land played", "Battlefield,Exile,Library")]
    [InlineData("their turn", "Battlefield,Exile,Library")]
    [InlineData("declined", "Exile,Exile,Library")]
    public void Gix_Yawgmoth_Praetor_plays_what_it_takes_off_their_library_free_and_at_once(string but, string zones)
    {
        var game = Start(new Do(number: 2, yes: but != "declined", few: but == "declined"));
        var it = Put(game, "Gix, Yawgmoth Praetor");
        var deck = Deck(game, "Ox:3 Plains Rune:1:Artifact", P1);
        for (var i = 0; i < 3; i++) Junk(game, name: "J" + i);
        if (but == "land played") Tire(game, PlayLand(game, "Forest"));
        if (but == "their turn") Turn(game, P1);
        Pay(game, it, "{4}{B}{B}{B}", "discard");
        Assert.Equal((zones, 1), (Zones(game, deck), Hand(game)));
        Tire(game, [.. game.State.Battlefield.Select(x => x.Id)]);
        Assert.All(deck.Where(x => In(game, x) == Zone.Battlefield), x => Assert.Equal(P0, Whose(game, x)));
        Assert.Equal(but is "" or "land played" ? 1 : 0, game.P0().LandsPlayedThisTurn);
        Assert.False(Playable(game, deck[0], "{W}{U}{B}{R}{G}{9}") || Playable(game, deck[1], ""));
    }

    [Fact]
    public void Coin_of_Fate_returns_the_creature_card_the_opponent_did_not_choose_tapped_and_makes_you_the_monarch()
    {
        var game = Start(new Do("Good|Bad"), new Do("Bad"));
        var it = Play(game, "Coin of Fate", "{1}{W}");
        Assert.Equal("1", Scried(game, surveil: true));
        var (good, rune, theirs) = (Grave(game, Creature("Good")), Grave(game, Trick()), Grave(game, Creature("Theirs"), P1));
        Assert.False(Offered(game, it, "{3}{W}"));
        var (bad, third) = (Grave(game, Creature("Bad")), Grave(game, Creature("Third")));
        Pay(game, it, "{3}{W}{T}");
        Assert.Equal("Battlefield,Graveyard,Graveyard,Library,Graveyard,Graveyard", Zones(game, good, rune, theirs, bad, third, it));
        Assert.Equal((true, "Bad", (PlayerId?)P0), (Tapped(game, good), Bottoms(game, 1), game.State.Monarch));
    }

    [Fact]
    public void Fabrication_Foundry_makes_white_mana_for_artifact_spells_and_abilities_of_artifacts()
    {
        var game = Start();
        var it = Play(game, "Fabrication Foundry", "{1}{W}");
        var (bomb, panther) = (Put(game, "Origin Spellbomb"), Put(game, "Noble Panther"));
        Assert.True(Offered(game, bomb, "", "myr"));
        Assert.False(Offered(game, panther, "", "first strike"));
        Assert.True(Castable(game, Held(game, Golem(cost: "{W}")), ""));
        Assert.False(Castable(game, Held(game, Body("Monk", cost: "{W}")), ""));
    }

    [Theory]
    [InlineData("A|B", "Exile,Exile,Battlefield,Graveyard,Graveyard", "One,Three")]
    [InlineData("A", "Exile,Battlefield,Graveyard,Graveyard,Battlefield", "One")]
    public void Fabrication_Foundry_returns_an_artifact_card_worth_no_more_than_all_it_exiled(string exiled, string zones, string offer)
    {
        var game = Start(new Do(exiled + "|Three|One"));
        var (a, b) = (Put(game, Thing("A", "{1}", "Artifact"), P0), Put(game, Thing("B", "{2}", "Artifact"), P0));
        var it = Put(game, "Fabrication Foundry");
        var theirs = Stone(game, P1);
        var (three, four, one) = (Grave(game, Thing("Three", "{3}", "Artifact")), Grave(game, Thing("Four", "{4}", "Artifact")), Grave(game, Thing("One", "{1}", "Artifact")));
        Grave(game, Thing("Not", "{1}", "Enchantment"));
        Say(game, "choose x", exiled == "A" ? "1" : exiled == "Scrap" ? "0" : "3");
        OnlyAsASorcery(game, it, "{2}{W}", "exile");
        Pay(game, it, "{2}{W}{T}", "exile");
        Assert.Equal((zones, offer), (Zones(game, a, b, three, four, one), Offer(game, "target")));
        Assert.Equal("Battlefield,Battlefield", Zones(game, it, theirs));
    }

    [Fact]
    public void Fabrication_Foundry_exiles_a_worthless_token_for_an_artifact_card_worth_nothing()
    {
        var game = Start(new Do("Scrap|Free"));
        var scrap = Put(game, Golem("Scrap", cost: "") with { IsToken = true }, P0);
        var it = Put(game, "Fabrication Foundry");
        var (free, one) = (Grave(game, Thing("Free", "{0}", "Artifact")), Grave(game, Thing("One", "{1}", "Artifact")));
        Pay(game, it, "{2}{W}{T}", "exile");
        Assert.Equal("Battlefield,Graveyard", Zones(game, free, one));
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData("Ox", true, Zone.Battlefield, "2/2 Haste")]
    [InlineData("Ox", false, Zone.Exile, "2/2")]
    [InlineData("Rift Bolt", true, Zone.Graveyard, "")]
    public void Jhoira_of_the_Ghitu_suspends_a_nonland_card_for_four_turns(string card, bool cast, Zone zone, string looks)
    {
        var game = Start(new Do(card + "|P1", yes: cast));
        var it = Play(game, "Jhoira of the Ghitu", "{1}{U}{R}");
        Held(game, "Forest");
        Assert.False(Offered(game, it, "{2}"));
        var held = Held(game, card == "Ox" ? Creature("Ox", cost: "{5}") : Named(card));
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Exile, 4, "Forest"), (In(game, held), Counters(game, held, "time"), HandOf(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(4, Counters(game, held, "time"));
        for (var left = 3; left >= 1; left--)
        {
            Turn(game, P0, Step.Upkeep);
            Assert.Equal((Zone.Exile, left), (In(game, held), Counters(game, held, "time")));
        }
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((zone, 0), (In(game, held), Counters(game, held, "time")));
        if (looks != "") Assert.Equal(looks, Is(game, held));
        Assert.Equal(card == "Ox" ? 20 : 17, Life(game, P1));
        if (cast) return;
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal((Zone.Exile, false), (In(game, held), Playable(game, held, "{5}")));
    }

    [Fact]
    public void Melira_the_Living_Cure_lets_you_get_one_poison_counter_a_turn()
    {
        var game = Start();
        Play(game, "Melira, the Living Cure", "{G}{W}");
        var (foe, mine) = (Put(game, "Phyrexian Crusader", P1), Put(game, "Phyrexian Crusader"));
        Hit(game, foe, P0, 3);
        Assert.Equal((1, 20), (game.P0().Poison, Life(game)));
        Hit(game, foe, P0, 2);
        Hit(game, mine, P1, 3);
        Assert.Equal((1, 3), (game.P0().Poison, game.P1().Poison));
        Turn(game, P1);
        Hit(game, foe, P0, 2);
        Assert.Equal(2, game.P0().Poison);
    }

    [Theory]
    [InlineData("Foe", false, Zone.Battlefield)]
    [InlineData("Stone", false, Zone.Battlefield)]
    [InlineData("Foe", true, Zone.Graveyard)]
    [InlineData("Stone", true, Zone.Graveyard)]
    public void Melira_the_Living_Cure_exiles_herself_and_returns_what_dies_this_turn_to_its_owner(string target, bool late, Zone zone)
    {
        var game = Start(new Do(target));
        var (foe, stone) = (Foe(game), Stone(game, P1));
        Charm(game);
        var other = Mine(game);
        foreach (var id in new[] { foe, stone }) game.Emit(new ControlChanged(id, P0));
        var it = Put(game, "Melira, the Living Cure");
        Pay(game, it, "");
        Assert.Equal((Zone.Exile, "Foe,Mine,Stone"), (In(game, it), Offer(game)));
        if (late) Turn(game, P1);
        var chosen = target == "Foe" ? foe : stone;
        Dies(game, other);
        Dies(game, chosen);
        Assert.Equal((zone, Zone.Graveyard), (In(game, chosen), In(game, other)));
        if (late) return;
        Assert.Equal(P1, Whose(game, chosen));
        Dies(game, chosen);
        Assert.Equal(Zone.Graveyard, In(game, chosen));
    }

    [Theory]
    [InlineData("hand")]
    [InlineData("battlefield")]
    [InlineData("stolen")]
    public void Champion_of_the_Weird_exiles_a_goblin_until_it_leaves(string from)
    {
        var game = Start();
        Mine(game);
        Assert.False(Castable(game, Held(game, "Champion of the Weird"), "{3}{B}"));
        game.MoveToZone(game.P0().Hand[0], Zone.Library);
        var runt = Put(game, Body("Runt", type: "Goblin"), from == "stolen" ? P1 : P0, from == "hand" ? Zone.Hand : Zone.Battlefield);
        if (from == "stolen") game.Emit(new ControlChanged(runt, P0));
        var it = Play(game, "Champion of the Weird", "{3}{B}");
        Assert.Equal((Zone.Battlefield, Zone.Exile), (In(game, it), In(game, runt)));
        Dies(game, it);
        Assert.Equal((Zone.Hand, from == "stolen" ? "" : "Runt"), (In(game, runt), HandOf(game)));
    }

    [Fact]
    public void Champion_of_the_Weird_pays_a_life_and_blights_to_blight_the_opponent()
    {
        var game = Start(new Do("Mine"), new Do("Big"));
        var (mine, foe, big) = (Mine(game, 2, 5), Foe(game, 3, 3), Foe(game, 1, 6, "Big"));
        var it = Put(game, "Champion of the Weird");
        OnlyAsASorcery(game, it, "");
        Pay(game, it);
        Assert.Equal(("2,0,0,2", "19:20"), (Counted(game, "-1/-1", mine, it, foe, big), Lives(game)));
        game.MoveToZone(foe, Zone.Hand);
        game.MoveToZone(big, Zone.Hand);
        Pay(game, it);
        Assert.Equal(("4,0", "18:20"), (Counted(game, "-1/-1", mine, it), Lives(game)));
    }

    [Fact]
    public void Unstable_Amulet_lets_you_play_the_card_it_exiled_until_it_exiles_another()
    {
        var game = Start();
        var it = Play(game, "Unstable Amulet", "{1}{R}");
        Assert.Equal(2, Energy(game));
        var deck = Deck(game, "Ox:3 Forest Elk:2");
        Pay(game, it, "{T}");
        Assert.Equal((0, Zone.Exile), (Energy(game), In(game, deck[0])));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((true, false), (Playable(game, deck[0], "{3}"), Playable(game, deck[0], "{2}")));
        Fresh(game, it);
        Assert.False(Offered(game, it));
        game.Emit(new EnergyChanged(P0, 4));
        Pay(game, it, "{T}");
        Assert.Equal((false, true), (Playable(game, deck[0], "{3}"), Playable(game, deck[1])));
        Fresh(game, it);
        Pay(game, it, "{T}");
        Assert.False(Playable(game, deck[1]));
        Spell(game, "{1}");
        Assert.Equal("20:20", Lives(game));
        As(game, deck[2], "{2}");
        Assert.Equal(("20:19", Zone.Battlefield), (Lives(game), In(game, deck[2])));
    }

    [Fact]
    public void Unstable_Amulet_gone_leaves_the_last_card_playable()
    {
        var game = Start();
        var it = Enter(game, "Unstable Amulet");
        var ox = Deck(game, "Ox:3")[0];
        Pay(game, it, "{T}");
        Dies(game, it);
        Assert.True(Playable(game, ox, "{3}"));
    }

    [Theory]
    [InlineData(1, "Mine", "3/3")]
    [InlineData(2, "Mine", "4/4")]
    [InlineData(2, "both", "2/2")]
    [InlineData(2, "other", "2/2")]
    public void Emissary_of_Soulfire_puts_exalted_counters_that_each_strengthen_a_lone_attacker(int counters, string attack, string size)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Foe(game);
        var it = Play(game, "Emissary of Soulfire", "{1}{W}{U}");
        Assert.Equal(3, Energy(game));
        OnlyAsASorcery(game, it, "");
        for (var i = 0; i < counters; i++)
        {
            Pay(game, it);
            Assert.Equal((1, i + 1), (Energy(game), Counters(game, mine, "exalted")));
            game.Emit(new EnergyChanged(P0, 2));
        }
        Assert.Equal("Emissary of Soulfire,Mine", Offer(game));
        Declare(game, attack == "Mine" ? [mine] : attack == "other" ? [it] : [it, mine]);
        Assert.Equal((size, attack == "other" ? "3/6" : "1/4"), (PT(game, mine), PT(game, it)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(true, Zone.Exile, 0)]
    [InlineData(false, Zone.Battlefield, 1)]
    public void Plasma_Caster_flips_for_what_blocks_its_bearer(bool won, Zone zone, int damage)
    {
        var game = Start();
        var (mine, other, foe, idle) = (Mine(game), Mine(game, name: "Other"), Foe(game, 1, 4), Foe(game, 1, 4, "Idle"));
        Say(game, "", "Mine");
        var it = Play(game, "Plasma Caster", "{1}{R}");
        Pay(game, it, "{2}", "equip");
        Say(game, "", "Foe");
        Assert.Equal(("3/3", 0), (PT(game, mine), Energy(game)));
        Declare(game, mine, other);
        Assert.Equal(2, Energy(game));
        Assert.False(Offered(game, it, "", "flip"));
        Blocks(game, (foe, mine), (idle, other));
        Coin(game, won);
        Pay(game, it, "", "flip");
        Assert.Equal(("Foe", zone, 0), (Offer(game), In(game, foe), Energy(game)));
        if (!won) Assert.Equal(damage, Damage(game, foe));
        Assert.Equal((Zone.Battlefield, 0), (In(game, idle), Damage(game, idle)));
    }

    [Fact]
    public void Reckoner_Bankbuster_draws_three_times_and_then_leaves_a_treasure_and_a_pilot_who_crews_it_alone()
    {
        var game = Start();
        var it = Play(game, "Reckoner Bankbuster", "{2}");
        Assert.Equal(3, Counters(game, it, "charge"));
        for (var left = 2; left >= 0; left--)
        {
            Pay(game, it, "{2}{T}", "draw");
            Assert.Equal((left, 3 - left, left == 0 ? 2 : 0), (Counters(game, it, "charge"), Hand(game), Tokens(game).Count));
            Fresh(game, it);
        }
        Assert.False(Offered(game, it, "{2}", "draw"));
        Assert.Equal("1/1 Colorless Creature Pilot, Colorless Artifact Treasure", Made(game));
        Assert.True(Offered(game, it, "", "crew"));
        Use(game, it, "crew");
        Assert.Equal(("4/4 Colorless Artifact Creature Vehicle", true), (Looks(game, it), Tapped(game, Tokens(game).Single(x => x.Card.Subtypes.Contains("Pilot")).Id)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Arwen_Mortal_Queen_gives_up_her_indestructible_counter_for_another_and_both_grow(bool gone)
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Arwen, Mortal Queen", "{1}{G}{W}");
        Assert.Equal((1, "2/2 Indestructible"), (Counters(game, it, "indestructible"), Is(game, it)));
        Pay(game, it, "{1}", settle: false);
        Assert.Equal((0, "2/2", "Foe,Mine"), (Counters(game, it, "indestructible"), Is(game, it), Offer(game)));
        if (gone) game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal(gone ? "2/2" : "3/3 Lifelink", Is(game, it));
        Assert.Equal("2/2", Is(game, mine));
        Assert.False(Offered(game, it, "{1}"));
        if (gone) return;
        Assert.Equal("3/3 Indestructible,Lifelink", Is(game, foe));
        Turn(game, P1);
        Assert.Equal(("3/3 Lifelink", "1,1"), (Is(game, foe), $"{Counters(game, foe)},{Counters(game, foe, "lifelink")}"));
    }

    [Fact]
    public void Felothar_the_Steadfast_has_your_creatures_hit_with_their_toughness_even_defenders()
    {
        var game = Start();
        var wall = Mine(game, 0, 4, "Wall", keywords: "Defender");
        var foe = Foe(game, 3, 1);
        var it = Play(game, "Felothar the Steadfast", "{1}{W}{B}{G}");
        Fight(game, [it, wall]);
        Assert.Equal(("20:11", "0/5", "0/4 Defender"), (Lives(game), PT(game, it), Is(game, wall)));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal("17:11", Lives(game));
    }

    [Fact]
    public void Felothar_the_Steadfast_sacrifices_another_to_draw_its_toughness_and_discard_its_power()
    {
        var game = Start(new Do("Wall"));
        var it = Put(game, "Felothar the Steadfast");
        Assert.False(Offered(game, it, "{3}"));
        var wall = Mine(game, 1, 4, "Wall");
        Count(game, wall, "+1/+1", 1);
        Pay(game, it, "{3}{T}");
        Assert.Equal((Zone.Graveyard, "5-2", 3), (In(game, wall), Flow(game), Hand(game)));
    }

    [Fact]
    public void Raiding_Party_cannot_be_the_target_of_what_is_white()
    {
        var game = Start();
        var it = Play(game, "Raiding Party", "{2}{R}");
        Assert.False(For(game, Held(game, "Disenchant", P1), "{1}{W}", by: P1));
        Assert.True(For(game, Held(game, "Naturalize", P1), "{1}{G}", by: P1));
        var unicorn = Put(game, "Capashen Unicorn", P1);
        Assert.False(Offered(game, unicorn, "{1}{W}", by: P1));
        Charm(game);
        Assert.True(Offered(game, unicorn, "{1}{W}", by: P1));
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Raiding_Party_destroys_the_Plains_that_white_creatures_tapped_for_them_did_not_save()
    {
        var game = Start(new Do("Grunt|Priest|PA"), new Do("Monk|Tired|Foe|PB|PC|PD"));
        ObjectId Field(string name, PlayerId whose) => Put(game, Named("Plains") with { Name = name }, whose);
        var it = Put(game, "Raiding Party");
        var (monk, tired, foe) = (Foe(game, name: "Monk", cost: "{W}"), Foe(game, name: "Tired", cost: "{W}"), Foe(game));
        Tire(game, tired);
        var priest = Mine(game, name: "Priest", cost: "{W}");
        Mine(game);
        Assert.False(Offered(game, it));
        var grunt = Mine(game, name: "Grunt", type: "Orc");
        var (a, b, c, d, e, f) = (Field("PA", P0), Field("PB", P1), Field("PC", P1), Field("PD", P1), Field("PE", P0), Put(game, "Forest", P1));
        Pay(game, it);
        Assert.Equal("Battlefield,Battlefield,Battlefield,Graveyard,Graveyard,Battlefield", Zones(game, a, b, c, d, e, f));
        Assert.Equal(("TTTU", Zone.Graveyard, Zone.Battlefield), (Turned(game, priest, monk, tired, foe), In(game, grunt), In(game, it)));
    }

    [Fact]
    public void Raiding_Party_destroys_every_Plains_when_no_creature_is_tapped()
    {
        var game = Start(new Do("Grunt"), new Do("Plains", few: true));
        var it = Put(game, "Raiding Party");
        Say(game, "", "none", P1);
        Foe(game, name: "Monk", cost: "{W}");
        Mine(game, name: "Grunt", type: "Orc");
        var (a, b) = (Put(game, "Plains", P0), Put(game, "Plains", P1));
        Pay(game, it);
        Assert.Equal("Graveyard,Graveyard", Zones(game, a, b));
    }

    [Theory]
    [InlineData("killed", 4, Zone.Exile)]
    [InlineData("later this turn", 6, Zone.Exile)]
    [InlineData("troll gone", 6, Zone.Exile)]
    [InlineData("next turn", 6, Zone.Graveyard)]
    public void Faunsbane_Troll_gives_up_its_role_to_fight_what_is_exiled_if_it_dies_this_turn(string how, int toughness, Zone zone)
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game, 3, toughness), Mine(game));
        Wear(game, "Pacifism", mine);
        var it = Play(game, "Faunsbane Troll", "{2}{B}{G}");
        Assert.Equal("5/5 Trample", Is(game, it));
        OnlyAsASorcery(game, it, "{1}");
        Pay(game, it, "{1}", settle: false);
        Assert.Equal(("4/4", "Foe"), (Is(game, it), Offer(game)));
        if (how == "troll gone") game.MoveToZone(it, Zone.Hand);
        Settle(game);
        if (how != "troll gone") Assert.Equal(3, Damage(game, it));
        if (how == "next turn") Turn(game, P1);
        if (how != "killed")
        {
            Assert.Equal(Zone.Battlefield, In(game, foe));
            Dies(game, foe);
        }
        Assert.Equal(zone, In(game, foe));
        if (how != "troll gone") Assert.False(Offered(game, it, "{1}"));
    }

    [Fact]
    public void Rod_of_Absorption_keeps_what_resolves_and_lets_you_cast_it_up_to_X_in_all()
    {
        var game = Start(new Do("Doomed|Shock|Two|P1", number: 3), new Do("P0"));
        var it = Play(game, "Rod of Absorption", "{2}{U}");
        var shock = Cast(game, "Shock", P1);
        var (two, three) = (As(game, Trick("{2}", name: "Two"), "{2}"), As(game, Trick("{3}", name: "Three"), "{3}"));
        var doomed = As(game, Trick("{2}", "Instant", "Doomed"), "{2}", by: P1, settle: false);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 1) ResolveTop(game);
        var counter = Cast(game, "Counterspell");
        Assert.Equal(("Exile,Exile,Exile,Graveyard,Exile", "18:20"), (Zones(game, shock, two, three, doomed, counter), Lives(game)));
        Say(game, "", "Shock|Two|P1");
        Pay(game, it, "{3}{T}", x: true);
        Assert.Equal(("Graveyard,Graveyard,Exile,Graveyard", "18:18"), (Zones(game, shock, two, three, it), Lives(game)));
        Assert.False(Playable(game, three, "{9}"));
    }

    [Fact]
    public void Ghost_Vacuum_lets_out_the_creature_cards_it_took_as_small_flying_Spirits()
    {
        var game = Start(new Do("Ogre|Rune|Imp"));
        var ogre = Grave(game, Body("Ogre", 4, 4, "Ogre", "{2}{R}", "Trample"), P1);
        var (rune, imp) = (Grave(game, Trick(name: "Rune"), P1), Grave(game, Body("Imp", type: "Imp", cost: "{B}")));
        var other = Put(game, Creature("Other"), P1, Zone.Exile);
        var it = Play(game, "Ghost Vacuum", "{1}");
        foreach (var card in new[] { ogre, rune, imp })
        {
            Pay(game, it, "{T}", "exile");
            Assert.Equal(Zone.Exile, In(game, card));
            Fresh(game, it);
        }
        OnlyAsASorcery(game, it, "{6}", "sacrifice");
        Pay(game, it, "{6}{T}", "sacrifice");
        Assert.Equal("Battlefield,Exile,Battlefield,Exile,Graveyard", Zones(game, ogre, rune, imp, other, it));
        Assert.Equal(("1/1 Red Creature Ogre Spirit", "1/1 Flying,Trample", P0, 1), (Looks(game, ogre), Is(game, ogre), Whose(game, ogre), Counters(game, ogre, "flying")));
        Assert.Equal("1/1 Black Creature Imp Spirit", Looks(game, imp));
        Turn(game, P1);
        Assert.Equal("1/1 Flying,Trample", Is(game, ogre));
    }

    [Theory]
    [InlineData("Ox", true)]
    [InlineData("Ox", false)]
    [InlineData("Island", true)]
    public void Grinning_Totem_takes_a_card_from_their_library_that_you_may_play_until_your_next_upkeep(string card, bool play)
    {
        var game = Start(new Do(card));
        var deck = Deck(game, "Elk:1 Island Ox:3", P1);
        var it = Play(game, "Grinning Totem", "{4}");
        Pay(game, it, "{2}{T}");
        var taken = deck[card == "Ox" ? 2 : 1];
        Assert.Equal((Zone.Graveyard, Zone.Exile, card, true, 42), (In(game, it), In(game, taken), ExileOf(game, P1), Shuffled(game, P1), Library(game, P1)));
        if (card == "Ox") Assert.Equal((true, false, false), (Playable(game, taken, "{3}"), Playable(game, taken, "{2}"), Playable(game, taken, "{3}", P1)));
        if (play && card == "Ox") As(game, taken, "{3}");
        else if (play) Land(game, taken);
        if (play) Assert.Equal((Zone.Battlefield, P0), (In(game, taken), Whose(game, taken)));
        Turn(game, P1, Step.Untap, Step.Upkeep, Step.Main1);
        Assert.Equal(play ? Zone.Battlefield : Zone.Exile, In(game, taken));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((play ? Zone.Battlefield : Zone.Graveyard, play ? "" : "Ox"), (In(game, taken), GraveOf(game, P1)));
        Go(game, Step.Main1);
        Assert.False(Playable(game, taken, "{3}"));
    }

    [Fact]
    public void Grinning_Totem_lets_you_cast_an_instant_in_their_turn()
    {
        var game = Start(new Do("Rune"));
        var rune = Deck(game, "Rune:1:Instant", P1)[0];
        Pay(game, Put(game, "Grinning Totem"), "{2}{T}");
        Turn(game, P1);
        As(game, rune, "{1}");
        Assert.Equal("Rune", GraveOf(game, P1));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal("Rune", GraveOf(game, P1));
    }

    [Theory]
    [InlineData(2, "{3}{B}")]
    [InlineData(0, "{5}{B}")]
    [InlineData(7, "{B}")]
    public void Quest_for_the_Necropolis_raises_a_creature_card_from_any_graveyard_for_less_by_each_counter(int counters, string cost)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Quest for the Necropolis", "{B}");
        if (counters > 0) Tire(game, PlayLand(game, "Forest"));
        Put(game, "Plains", P1);
        Settle(game);
        Assert.Equal(counters > 0 ? 1 : 0, Counters(game, it, "quest"));
        if (counters > 1) Count(game, it, "quest", counters - 1);
        var (foe, rune) = (Grave(game, Creature("Foe"), P1), Grave(game, Trick(), P1));
        Grave(game, Creature("Mine"));
        OnlyAsASorcery(game, it, cost);
        Pay(game, it, cost);
        Assert.Equal(("Battlefield,Graveyard,Graveyard", P0, "Foe,Mine"), (Zones(game, foe, rune, it), Whose(game, foe), Offer(game)));
    }

    [Theory]
    [InlineData(true, 0, "U")]
    [InlineData(false, 2, "T")]
    public void Nivea_Beloved_Battlemage_pulls_a_blocked_creature_back(bool yes, int damage, string turned)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Nivea, Beloved Battlemage", "{2}{W}");
        var (mine, free, foe) = (Mine(game, 2, 3), Mine(game, 1, 1, "Free"), Foe(game, 2, 3));
        Declare(game, mine, free);
        Blocks(game, (foe, mine));
        Assert.Equal((!yes, true, turned), (game.State.Object(mine).Attacking, game.State.Object(free).Attacking, Turned(game, mine)));
        Strike(game);
        Assert.Equal((damage, damage, "20:19"), (Damage(game, mine), Damage(game, foe), Lives(game)));
        Assert.Equal("3/1", PT(game, it));
    }

    [Fact]
    public void Nivea_Beloved_Battlemage_gives_way_to_Akroma()
    {
        var game = Start();
        var it = Put(game, "Nivea, Beloved Battlemage");
        Pay(game, it, "{5}{W}{W}{W}");
        var akroma = Assert.Single(Tokens(game));
        Assert.Equal((Zone.Graveyard, "Akroma, Angel of Wrath", 8), (In(game, it), akroma.Card.Name, akroma.Card.ManaCost.ManaValue));
        Assert.Equal(("6/6 White Creature Angel", "Flying,FirstStrike,Vigilance,Trample,Haste", true), (Looks(game, akroma.Id), All(game, akroma.Id, "Flying", "FirstStrike", "Vigilance", "Trample", "Haste"), Now(game, akroma.Id).Supertypes.Contains("Legendary")));
        Mine(game);
        string Aims(string card)
        {
            Say(game, "", "Mine", P1);
            Cast(game, card, P1);
            return Offer(game, who: P1);
        }
        Assert.DoesNotContain("Akroma", Aims("Shock"));
        Mine(game);
        Assert.DoesNotContain("Akroma", Aims("Murder"));
        Mine(game);
        Assert.Contains("Akroma", Aims("Unsummon"));
    }

    [Fact]
    public void Found_Footage_shows_you_their_face_down_creatures_while_you_have_it()
    {
        var game = Start();
        ObjectId Hidden(PlayerId whose)
        {
            var id = Top(game, "Shock", whose);
            game.Manifest(id, whose);
            Settle(game);
            return id;
        }
        var (theirs, mine) = (Hidden(P1), Hidden(P0));
        Assert.False(game.State.Object(theirs).IsKnownTo(P0));
        var it = Play(game, "Found Footage", "{1}");
        Assert.Equal((true, false), (game.State.Object(theirs).IsKnownTo(P0), game.State.Object(mine).IsKnownTo(P1)));
        Assert.Equal("Colorless Artifact Clue", Looks(game, it));
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        var late = Hidden(P1);
        Assert.False(game.State.Object(late).IsKnownTo(P0));
    }

    [Fact]
    public void Found_Footage_is_sacrificed_to_surveil_two_and_then_draw()
    {
        var game = Start();
        var it = Put(game, "Found Footage");
        Deck(game, "Ox:1 Elk:2 Yak:3");
        Say(game, "", "Ox");
        Pay(game, it, "{2}");
        Assert.Equal(("2", "Elk", "Found Footage,Ox", "Yak"), (Scried(game, surveil: true), HandOf(game), GraveOf(game), Tops(game, 1)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Point_the_Way_fetches_as_many_basic_lands_as_your_speed(int speed)
    {
        var game = Start(new Do("Nest|Forest"));
        var it = Play(game, "Point the Way", "{G}");
        Assert.Equal((1, 0), (game.P0().Speed, game.P1().Speed));
        for (var turn = 1; turn < speed; turn++)
        {
            Gain(game, -1, P1);
            Gain(game, -1, P1);
            Assert.Equal(turn + 1, game.P0().Speed);
            Turn(game, P1);
            Gain(game, -1, P1);
            Turn(game, P0);
        }
        Top(game, Thing("Nest", "", "Land"));
        Pay(game, it, "{3}{G}");
        Assert.Equal((speed, true, Zone.Graveyard), (On(game, "Forest"), Shuffled(game), In(game, it)));
        Assert.All(game.State.Battlefield, x => Assert.True(x.Tapped));
    }

    [Fact]
    public void Serras_Hymn_prevents_as_much_damage_as_it_has_verses_divided_as_you_choose()
    {
        var game = Start(new Do("P0|Mine"));
        var it = Play(game, "Serra's Hymn", "{W}");
        for (var i = 0; i < 3; i++)
        {
            Turn(game, P1, Step.Upkeep);
            Turn(game, P0, Step.Upkeep);
        }
        Assert.Equal(3, Counters(game, it, "verse"));
        Say(game, "verse", "no");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(3, Counters(game, it, "verse"));
        var (mine, foe) = (Mine(game, 1, 9), Foe(game));
        Pay(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Hit(game, foe, P0, 4);
        Hit(game, foe, mine, 4);
        Assert.Equal(8 - 3, 20 - Life(game) + Damage(game, mine));
        Assert.True(Life(game) > 16 && Damage(game, mine) < 4);
    }

    [Fact]
    public void Katara_Water_Tribes_Hope_sets_your_creatures_to_X_paid_for_by_tapping_them()
    {
        var game = Start(new Do(number: 3));
        var it = Play(game, "Katara, Water Tribe's Hope", "{2}{W}{U}{U}");
        Assert.Equal(("3/3 Vigilance", "1/1 White Creature Ally"), (Is(game, it), Made(game)));
        var (mine, foe) = (Mine(game), Foe(game, 1, 1));
        Count(game, mine, "+1/+1", 1);
        Pool(game, "{1}");
        Use(game, it, "{1}", 3);
        Assert.Equal(("4/4", "3/3", "1/1", "3/3"), (PT(game, mine), PT(game, it), PT(game, foe), PT(game, Tokens(game)[0].Id)));
        Assert.Equal((2, 0), (new[] { it, mine, Tokens(game)[0].Id }.Count(x => Tapped(game, x)), game.P0().Pool.Total));
        var late = Mine(game, 1, 1, "Late");
        Assert.Equal("1/1", PT(game, late));
        Turn(game, P1);
        Assert.Equal(("3/3", "1/1"), (PT(game, mine), PT(game, Tokens(game)[0].Id)));
        Fresh(game, it, mine, late);
        Assert.False(Offered(game, it, "{4}"));
        Turn(game, P0);
        Assert.True(Offered(game, it, "{4}"));
        Tire(game, it, mine, late, Tokens(game)[0].Id);
        Assert.False(Offered(game, it, ""));
    }

    static void Use(Game game, ObjectId source, string mana, int x)
    {
        Assert.True(Offered(game, source, mana));
        game.Take(Abilities(game, source).Single(), P0);
        Settle(game);
    }

    [Theory]
    [InlineData(4, "Ox", 0, Zone.Battlefield)]
    [InlineData(4, "Ox", 1, Zone.Battlefield)]
    [InlineData(3, "Ox", 0, Zone.Exile)]
    [InlineData(4, "Island", 0, Zone.Battlefield)]
    [InlineData(4, "Island", 1, Zone.Exile)]
    public void Clives_Hideaway_plays_the_hidden_card_free_if_you_control_four_legendary_creatures(int legends, string card, int whoseTurn, Zone zone)
    {
        var game = Start(new Do(card));
        var deck = Deck(game, "Elk:1 Ox:5 Island Yak:2 Cow:1");
        var it = PlayLand(game, "Clive's Hideaway");
        var hidden = deck[card == "Ox" ? 1 : 2];
        Assert.Equal((Zone.Exile, true, "C", "Cow", 44), (In(game, hidden), game.State.Object(hidden).FaceDown, TapsFor(game, it), Tops(game, 1), Library(game)));
        Assert.Equal((false, true), (game.State.Object(hidden).IsKnownTo(P1), game.State.Object(hidden).IsKnownTo(P0)));
        for (var i = 0; i < legends; i++) Put(game, Legend("L" + i, "{W}"), P0);
        Put(game, Legend("Theirs", "{W}"), P1);
        Mine(game);
        Turn(game, new PlayerId(whoseTurn));
        Pay(game, it, "{2}{T}", "play");
        Assert.Equal(zone, In(game, hidden));
        if (zone == Zone.Exile) Assert.False(Playable(game, hidden, "{9}"));
    }

    [Theory]
    [InlineData(3, 0, Zone.Battlefield)]
    [InlineData(2, 1, Zone.Exile)]
    public void Windbrisk_Heights_plays_the_hidden_card_free_after_an_attack_by_three(int attackers, int added, Zone zone)
    {
        var game = Start(new Do("Ox"));
        var ox = Deck(game, "Elk:1 Ox:5 Island Yak:2 Cow:1")[1];
        var it = PlayLand(game, "Windbrisk Heights");
        Assert.Equal((Zone.Exile, true, true, "Cow"), (In(game, ox), game.State.Object(ox).FaceDown, Tapped(game, it), Tops(game, 1)));
        Assert.Equal("W", TapsFor(game, it));
        var all = Enumerable.Range(0, attackers).Select(x => Mine(game, name: "A" + x)).ToArray();
        Turn(game, P0);
        Fight(game, all);
        // One who has attacked before attacks again in a second combat, and is one creature still.
        if (added == 1)
        {
            Fresh(game, all);
            Fight(game, all[0]);
        }
        Pay(game, it, "{W}{T}", "play");
        Assert.Equal(zone, In(game, ox));
    }

    static void Fight(Game game, ObjectId attacker) => Fight(game, [attacker]);

    [Theory]
    [InlineData("Jace", "Chandra", "Jace", 2)]
    [InlineData("Jace", "Jace", "Jace", 1)]
    public void Tam_the_Possibility_proliferates_once_for_each_type_of_your_planeswalkers(string one, string two, string three, int times)
    {
        var game = Start();
        var it = Play(game, "Tam, the Possibility", "{1}{G}{U}");
        Assert.True(Castable(game, Held(game, "Jace Beleren"), "{U}{U}"));
        Assert.False(Castable(game, Held(game, "Divination"), "{1}{U}"));
        var (a, b, c, foe) = (Walks(game, "W1", one), Walks(game, "W2", two), Walks(game, "W3", three), Walks(game, "W4", "Liliana", of: P1));
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 1);
        Count(game, mine, "charge", 1);
        game.Emit(new PoisonChanged(P1, 1));
        Say(game, "", "W1|Mine|P1");
        Pay(game, it, "{W}{U}{B}{R}{G}{T}");
        Assert.Equal((3 + times, 3, 3, 3), (Counters(game, a, "loyalty"), Counters(game, b, "loyalty"), Counters(game, c, "loyalty"), Counters(game, foe, "loyalty")));
        Assert.Equal((1 + times, 1 + times, 1 + times), (Counters(game, mine), Counters(game, mine, "charge"), game.P1().Poison));
    }

    [Theory]
    [InlineData("untaps")]
    [InlineData("leaves")]
    public void The_Pandorica_untaps_a_permanent_and_keeps_it_phased_out_while_it_stays_tapped(string how)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "The Pandorica", "{2}{W}");
        var foe = Foe(game);
        Count(game, foe, "+1/+1", 1);
        Tire(game, foe);
        OnlyAsASorcery(game, it, "{1}{W}");
        Pay(game, it, "{1}{W}{T}");
        Assert.Equal((true, "Foe"), (Phased(game, foe), Offer(game, "target")));
        Say(game, "untap", "no");
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.Equal((true, true), (Phased(game, foe), Tapped(game, it)));
        Say(game, "untap", "yes");
        if (how == "untaps") Turn(game, P0, Step.Untap, Step.Upkeep);
        else Dies(game, it);
        Assert.Equal((false, false, "3/3", how == "untaps"), (Phased(game, foe), Tapped(game, foe), PT(game, foe), In(game, it) == Zone.Battlefield));
    }

    [Fact]
    public void The_Pandorica_takes_no_land_and_not_itself()
    {
        var game = Start();
        var it = Put(game, "The Pandorica");
        Put(game, "Island", P1);
        Assert.False(Offered(game, it, "{1}{W}"));
        Stone(game, P1);
        Mine(game);
        Pay(game, it, "{1}{W}{T}");
        Assert.Equal("Mine,Stone", Offer(game, "target"));
    }

    [Theory]
    [InlineData("Snow-Covered Island", "")]
    [InlineData("Island", "Foe")]
    [InlineData("Snow-Covered Forest", "Foe")]
    public void Barbarian_Guides_lead_a_creature_past_snow_lands_of_the_chosen_type_and_home_again(string land, string blocks)
    {
        var game = Start(new Do("Mine"));
        Say(game, "land type", "Island");
        Foe(game, name: "Wall");
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Barbarian Guides", "{2}{R}");
        Put(game, land, P1);
        Pay(game, it, "{2}{R}{T}");
        Assert.Equal("Barbarian Guides,Mine", Offer(game, "target"));
        Declare(game, mine);
        Assert.Equal(blocks, Blocks(game, (foe, mine)));
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Go(game, Step.End);
        Assert.Equal(Zone.Hand, In(game, mine));
    }

    [Fact]
    public void The_Jolly_Balloon_Man_blows_up_a_small_flying_copy_that_pops_at_the_end_step()
    {
        var game = Start(new Do("Ogre"));
        var it = Play(game, "The Jolly Balloon Man", "{1}{R}{W}");
        Assert.Equal("1/4 Haste", Is(game, it));
        Assert.False(Offered(game, it, "{1}"));
        var ogre = Mine(game, 4, 4, "Ogre", "Ogre", "{2}{G}", "Trample");
        Count(game, ogre, "+1/+1", 1);
        Foe(game);
        OnlyAsASorcery(game, it, "{1}");
        Pay(game, it, "{1}{T}");
        var copy = Assert.Single(Tokens(game));
        Assert.Equal(("1/1 Red Green Creature Balloon Ogre", "1/1 Flying,Haste,Trample", "Ogre", "Ogre"), (Looks(game, copy.Id), Is(game, copy.Id), copy.Card.Name, Offer(game)));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
        Assert.Equal((Zone.Battlefield, "5/5"), (In(game, ogre), PT(game, ogre)));
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("new top", false)]
    [InlineData("shuffled", false)]
    [InlineData("next turn", false)]
    public void Temporal_Aperture_lets_you_play_the_top_card_free_while_it_stays_there(string then, bool playable)
    {
        var game = Start();
        foreach (var id in game.P0().Library) game.MoveToZone(id, Zone.Exile);
        Deck(game, "Ox:7 Ox:7 Ox:7 Ox:7");
        var it = Play(game, "Temporal Aperture", "{2}");
        Pay(game, it, "{5}{T}");
        Assert.True(Shuffled(game));
        var top = game.P0().Library[0];
        Assert.True(game.State.Object(top).IsKnownTo(P1));
        if (then == "new top") Top(game, Creature("Elk"));
        if (then == "shuffled") game.Shuffle(P0);
        if (then == "next turn") Turn(game, P0);
        Assert.Equal(playable, Playable(game, top, ""));
        if (then != "") return;
        As(game, top, "");
        Assert.Equal((Zone.Battlefield, 3), (In(game, top), Library(game)));
        Assert.False(Playable(game, game.P0().Library[0], ""));
    }

    [Fact]
    public void Temporal_Aperture_lets_you_play_a_land_off_the_top()
    {
        var game = Start();
        var it = Put(game, "Temporal Aperture");
        Pay(game, it, "{5}{T}");
        var top = game.P0().Library[0];
        Land(game, top);
        Assert.Equal((Zone.Battlefield, false), (In(game, top), Playable(game, game.P0().Library[0], "")));
    }

    [Fact]
    public void Lazav_the_Multifarious_becomes_the_creature_card_of_mana_value_X_in_your_graveyard()
    {
        var game = Start(new Do("Ogre|Elk"));
        Deck(game, "Yak:1");
        var it = Play(game, "Lazav, the Multifarious", "{U}{B}");
        Assert.Equal("1", Scried(game, surveil: true));
        Grave(game, Body("Ogre", 4, 4, "Ogre", "{2}{R}", "Trample"));
        Grave(game, Body("Elk", 3, 2, "Elk", "{G}"));
        Grave(game, Body("Theirs", 3, 2, "Elk", "{2}{G}"), P1);
        Grave(game, Trick("{3}"));
        Count(game, it, "+1/+1", 1);
        Say(game, "choose x", "3");
        Pay(game, it, "{3}", x: true);
        Assert.Equal(("5/5 Red Creature Ogre", "5/5 Trample", "Ogre"), (Looks(game, it), Is(game, it), Offer(game)));
        Assert.Equal(("Lazav, the Multifarious", 3, true), (Characteristics.AsCopied(game.State, game.State.Object(it)).Card.Name, Characteristics.AsCopied(game.State, game.State.Object(it)).Card.ManaCost.ManaValue, Now(game, it).Supertypes.Contains("Legendary")));
        Turn(game, P1);
        Assert.Equal("5/5 Trample", Is(game, it));
        Say(game, "choose x", "1");
        Pay(game, it, "{1}", x: true);
        Assert.Equal(("4/3 Green Creature Elk", "4/3", "Elk,Yak"), (Looks(game, it), Is(game, it), Offer(game)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ertais_Familiar_phases_out_every_other_turn_and_mills_three_unless_held(bool held)
    {
        var game = Start();
        var it = Play(game, "Ertai's Familiar", "{1}{U}");
        if (held)
        {
            Turn(game, P1);
            Pay(game, it, "{U}");
        }
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((!held, held ? 0 : 3), (Phased(game, it), game.P0().Graveyard.Count));
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((held, 3, "2/2"), (Phased(game, it), game.P0().Graveyard.Count, PT(game, it)));
        if (held) return;
        Dies(game, it);
        Assert.Equal(7, game.P0().Graveyard.Count);
    }

    [Fact]
    public void Quicksilver_Elemental_borrows_activated_abilities_and_pays_for_them_with_blue()
    {
        var game = Start();
        var (dragon, pinger) = (Put(game, "Shivan Dragon", P1), Put(game, "Prodigal Pyromancer", P1));
        var own = Put(game, "Shivan Dragon");
        var it = Play(game, "Quicksilver Elemental", "{3}{U}{U}");
        Say(game, "", "Shivan Dragon");
        Pay(game, it, "{U}", "gains all");
        Assert.False(Offered(game, it, "{G}", "+1/+0"));
        Assert.False(Offered(game, own, "{U}"));
        Pool(game, "{U}");
        game.Take(Abilities(game, it).First(x => x.Text.Contains("+1/+0")), P0);
        Settle(game);
        Assert.Equal(("4/4", "5/5 Flying", "5/5 Flying", 0), (Is(game, it), Is(game, dragon), Is(game, own), game.P0().Pool.Total));
        Say(game, "", "Prodigal Pyromancer");
        Use(game, it, "gains all");
        Say(game, "", "P1");
        Use(game, it, "1 damage");
        Assert.Equal(("20:19", true, false), (Lives(game), Tapped(game, it), Tapped(game, pinger)));
        Turn(game, P1);
        Pool(game, "{U}{U}{U}");
        Assert.Equal(("3/4", 1), (PT(game, it), Abilities(game, it).Count));
    }

    [Fact]
    public void Spawnsire_of_Ulamog_annihilates_spawns_and_calls_Eldrazi_from_outside_the_game()
    {
        var game = Start(new Do("All Is Dust|Ulamog's Crusher"));
        var (crusher, bear, dust) = (Outside(game, "Ulamog's Crusher"), Outside(game, "Shivan Dragon"), Outside(game, "All Is Dust"));
        var it = Play(game, "Spawnsire of Ulamog", "{10}");
        Pay(game, it, "{4}", "spawn");
        Assert.Equal("0/1 Colorless Creature Eldrazi Spawn, 0/1 Colorless Creature Eldrazi Spawn", Made(game));
        Assert.Equal("C", Makes(game, Tokens(game)[0].Id));
        Makes(game, Assert.Single(Tokens(game)).Id);
        var foe = Foe(game);
        var other = Outside(game, "Artisan of Kozilek");
        Say(game, "Cast Artisan", "no");
        Pay(game, it, "{20}", "outside");
        Assert.Equal(Zone.Outside, In(game, other));
        Assert.Equal("Battlefield,Outside,Graveyard,Graveyard", Zones(game, crusher, bear, dust, foe));
        var stone = Stone(game, P1);
        Stone(game, P1);
        Declare(game, it);
        Assert.Single(game.State.Battlefield, x => x.Controller == P1);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Hall_of_Storm_Giants_enters_tapped_beside_two_other_lands(int others, bool tapped)
    {
        var game = Start();
        for (var i = 0; i < others; i++) Put(game, "Plains");
        Put(game, "Plains", P1);
        var it = PlayLand(game, "Hall of Storm Giants");
        Assert.Equal((tapped, "U"), (Tapped(game, it), TapsFor(game, it)));
    }

    [Theory]
    [InlineData("{R}", 0)]
    [InlineData("{R}{3}", 2)]
    public void Hall_of_Storm_Giants_becomes_a_giant_with_ward_for_a_turn(string mana, int damage)
    {
        var game = Start(null, new Do("Hall of Storm Giants"));
        var it = Put(game, "Hall of Storm Giants");
        Tire(game, it);
        Pay(game, it, "{5}{U}");
        Assert.Equal("7/7 Blue Creature Land Giant", Looks(game, it));
        As(game, Held(game, "Shock", P1), mana, by: P1, settle: false, left: mana == "{R}" ? 0 : 3);
        Settle(game);
        Assert.Equal((damage, 0), (Damage(game, it), game.P1().Pool.Total));
        Turn(game, P1);
        Assert.Equal("Colorless Land", Looks(game, it));
    }

    [Theory]
    [InlineData("cast", Zone.Graveyard)]
    [InlineData("left", Zone.Hand)]
    [InlineData("enchantment gone", Zone.Graveyard)]
    [InlineData("creature", Zone.Hand)]
    public void Planeswalkers_Mischief_lends_you_an_instant_or_sorcery_from_their_hand_until_the_end_step(string then, Zone zone)
    {
        var game = Start();
        var it = Play(game, "Planeswalker's Mischief", "{2}{U}");
        var card = Held(game, then == "creature" ? Creature("Ox") : Trick("{5}{R}"), P1);
        OnlyAsASorcery(game, it, "{3}{U}");
        Pay(game, it, "{3}{U}");
        Assert.Equal(then == "creature" ? Zone.Hand : Zone.Exile, In(game, card));
        Assert.Equal(then != "creature", Playable(game, card, ""));
        if (then == "enchantment gone") Dies(game, it);
        if (then is "cast" or "enchantment gone") As(game, card, "");
        Go(game, Step.End);
        Assert.Equal((zone, P1), (In(game, card), game.State.Object(card).Owner));
        Assert.False(Playable(game, card, ""));
    }

    [Theory]
    [InlineData("card")]
    [InlineData("theirs")]
    [InlineData("token")]
    public void Mirror_Mad_Phantasm_digs_itself_out_of_its_owners_library(string what)
    {
        var game = Start();
        ObjectId it;
        if (what == "card") it = Play(game, "Mirror-Mad Phantasm", "{3}{U}{U}");
        else it = Put(game, what == "token" ? Named("Mirror-Mad Phantasm") with { IsToken = true } : Named("Mirror-Mad Phantasm"), what == "theirs" ? P1 : P0);
        if (what == "theirs") game.Emit(new ControlChanged(it, P0));
        Assert.Equal("5/1 Flying", Is(game, it));
        Count(game, it, "charge", 1);
        Pay(game, it, "{1}{U}");
        var owner = what == "theirs" ? P1 : P0;
        Assert.True(Shuffled(game, owner));
        var (library, graveyard) = (Library(game, owner), game.State.Player(owner).Graveyard.Count);
        Assert.Equal(40, library + graveyard);
        Assert.Equal(40, Library(game, owner == P0 ? P1 : P0));
        if (what == "token") Assert.Equal((0, 0), (library, On(game, "Mirror-Mad Phantasm")));
        else Assert.Equal((Zone.Battlefield, owner, 0), (In(game, it), Whose(game, it), Counters(game, it, "charge")));
        Assert.True(what != "card" || graveyard > 0);
    }

    [Theory]
    [InlineData("Imp")]
    [InlineData("Golem")]
    [InlineData("none")]
    public void Purphoros_Bronze_Blooded_puts_down_a_red_or_an_artifact_creature_for_a_turn(string wants)
    {
        var game = Start(new Do(wants, yes: wants != "none"));
        var it = Play(game, "Purphoros, Bronze-Blooded", "{4}{R}");
        Assert.Equal(("Red Enchantment", true), (Looks(game, it), Has(game, it, "Indestructible")));
        var cards = new[] { Held(game, Body("Imp", cost: "{5}{R}")), Held(game, Golem()), Held(game, Creature("Bear")), Held(game, Thing("Rock", "{1}", "Artifact")), Held(game, Trick("{R}")) };
        Pay(game, it, "{2}{R}");
        if (wants != "none") Assert.Equal("Golem,Imp", Offer(game));
        var down = game.State.Battlefield.Where(x => x.Id != it).ToList();
        Assert.Equal(wants == "none" ? "" : wants + " Haste", string.Join(",", down.Select(x => $"{x.Card.Name} {Kw(game, x.Id)}")));
        Go(game, Step.End);
        Assert.Equal((1, wants == "none" ? "" : wants), (game.State.Battlefield.Count(), GraveOf(game)));
    }

    [Theory]
    [InlineData("{R}{R}{R}", false)]
    [InlineData("{R}{R}{R/G}{R}", true)]
    public void Purphoros_Bronze_Blooded_is_a_creature_at_a_devotion_of_five(string cost, bool creature)
    {
        var game = Start();
        var it = Put(game, "Purphoros, Bronze-Blooded");
        var mine = Mine(game, cost: cost);
        Foe(game, cost: "{R}{R}{R}{R}{R}");
        Assert.Equal((creature, "2/2 Haste", false), (Now(game, it).IsCreature, Is(game, mine), Has(game, it, "Haste")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Flickerform_takes_its_creature_and_all_auras_on_it_away_until_the_end_step(bool token)
    {
        var game = Start(new Do("Ogre"));
        var ogre = Put(game, Body("Ogre", 3, 3) with { IsToken = token }, P1);
        game.Emit(new ControlChanged(ogre, P0));
        var (mine, theirs, sword) = (Wear(game, "Holy Strength", ogre), Wear(game, "Rancor", ogre, P1), Wear(game, "Short Sword", ogre));
        var (bear, other) = (Mine(game), default(ObjectId));
        other = Wear(game, "Pacifism", bear);
        var it = Play(game, "Flickerform", "{1}{W}");
        Count(game, ogre, "charge", 1);
        Pay(game, it, "{2}{W}{W}");
        Assert.Equal("Exile,Exile,Exile,Battlefield,Battlefield", Zones(game, mine, theirs, it, sword, other));
        Go(game, Step.End);
        if (token)
        {
            Assert.Equal("Exile,Exile,Exile", Zones(game, mine, theirs, it));
            return;
        }
        Assert.Equal((Zone.Battlefield, P1, 0, "6/5 Trample"), (In(game, ogre), Whose(game, ogre), Counters(game, ogre, "charge"), Is(game, ogre)));
        Assert.All([mine, theirs, it], x => Assert.Equal(ogre, game.State.Object(x).AttachedTo));
        Assert.Equal((P0, P1, P0), (Whose(game, mine), Whose(game, theirs), Whose(game, it)));
        Assert.Null(game.State.Object(sword).AttachedTo);
    }

    [Fact]
    public void Obsidian_Fireheart_sets_a_land_ablaze_for_good()
    {
        var game = Start(new Do("Island"));
        var (island, plains, swamp) = (Put(game, "Island", P1), Put(game, "Plains", P1), Put(game, "Swamp", P0));
        Tire(game, swamp);
        var it = Play(game, "Obsidian Fireheart", "{1}{R}{R}{R}");
        Pay(game, it, "{1}{R}{R}");
        Assert.Equal((1, "Island,Plains,Swamp"), (Counters(game, island, "blaze"), Offer(game)));
        Say(game, "", "Swamp");
        Pay(game, it, "{1}{R}{R}");
        Assert.Equal("Plains,Swamp", Offer(game));
        Dies(game, it);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("19:20", Lives(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("19:19", Lives(game));
        game.Emit(new ControlChanged(island, P0));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("17:19", Lives(game));
        Count(game, island, "blaze", -1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("16:19", Zone.Battlefield), (Lives(game), In(game, plains)));
    }

    [Fact]
    public void The_Animus_remembers_a_legend_from_a_graveyard_and_lends_you_its_shape_for_a_round()
    {
        var game = Start(new Do("Lord|Dame"));
        var it = Play(game, "The Animus", "{2}");
        var lord = Grave(game, Legend("Lord", "{3}{R}", 5, 4, "Ogre"), P1);
        Grave(game, Creature("Plain"), P1);
        Go(game, Step.End);
        Assert.Equal((Zone.Exile, 1, "Lord"), (In(game, lord), Counters(game, lord, "memory"), Offer(game)));
        Put(game, Creature("Else"), P0, Zone.Exile);
        var dame = Put(game, Legend("Dame", "{W}"), P0);
        Mine(game);
        Put(game, Legend("Foe", "{W}"), P1);
        Turn(game, P0);
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Assert.Contains("Lord", Offers(game));
        Assert.Contains("Dame", Offers(game));
        Assert.Equal("5/4 Red Creature Ogre", Looks(game, dame));
        Go(game, Step.End);
        Turn(game, P1);
        Assert.Equal("5/4", PT(game, dame));
        Turn(game, P0);
        Assert.Equal("2/2 White Creature Bear", Looks(game, dame));
    }

    static List<string> Offers(Game game, PlayerId? who = null) => [.. Of(game, who).Offers.Select(x => x.Names)];

    [Fact]
    public void Dynaheir_Invoker_Adept_lets_your_other_creatures_tap_at_once()
    {
        var game = Start(new Do("P1"));
        var early = Cast(game, "Prodigal Pyromancer");
        Assert.False(Offered(game, early));
        Play(game, "Dynaheir, Invoker Adept", "{1}{U}{R}{W}");
        var it = Cast(game, "Prodigal Pyromancer");
        Assert.True(Offered(game, it));
        Assert.Equal("1/1", Is(game, it));
        Use(game, it);
        Assert.Equal("20:19", Lives(game));
        Assert.Equal("", Declare(game, Cast(game, Body("Late"))));
    }

    [Theory]
    [InlineData("Jayemdae Tome", "{4}", 2)]
    [InlineData("Crystal Ball", "{1}", 1)]
    public void Dynaheir_Invoker_Adept_copies_the_next_ability_worth_four_mana(string what, string cost, int times)
    {
        var game = Start();
        var it = Play(game, "Dynaheir, Invoker Adept", "{1}{U}{R}{W}");
        Assert.Equal("4/4 Haste", Is(game, it));
        var (one, two) = (Put(game, what), Put(game, "Jayemdae Tome"));
        Pay(game, it, "{T}");
        Pay(game, one, cost + "{T}");
        if (times == 2) Assert.Equal(2, Hand(game));
        else Assert.Equal("2", Scried(game));
        Pay(game, two, "{4}{T}");
        Assert.Equal(times == 2 ? 3 : 2, Hand(game));
    }

    [Theory]
    [InlineData("P1|Foe", false)]
    [InlineData("P1|Foe", true)]
    public void Dynaheir_Invoker_Adepts_copy_may_have_another_target_but_only_this_turn(string aims, bool late)
    {
        var game = Start(new Do(aims));
        var foe = Foe(game, 2, 9);
        var it = Put(game, "Dynaheir, Invoker Adept");
        var ring = Put(game, "Aladdin's Ring");
        Pay(game, it, "{T}");
        if (late) Turn(game, P1);
        Pay(game, ring, "{8}{T}", settle: false);
        Say(game, "", "Foe");
        Settle(game);
        Assert.Equal(("20:16", late ? 0 : 4), (Lives(game), Damage(game, foe)));
    }

    [Theory]
    [InlineData("Foe grows", 1)]
    [InlineData("untapped", 1)]
    [InlineData("gone", 1)]
    [InlineData("next turn", 0)]
    public void Old_Man_of_the_Sea_keeps_a_creature_while_tapped_and_no_weaker(string then, int whose)
    {
        var game = Start(new Do("Big|Foe"));
        var (foe, big) = (Foe(game), Foe(game, 3, 3, "Big"));
        var it = Play(game, "Old Man of the Sea", "{1}{U}{U}");
        Pay(game, it, "{T}");
        Assert.Equal((P0, "Foe,Old Man of the Sea"), (Whose(game, foe), Offer(game)));
        Turn(game, P1);
        Say(game, "untap", "no");
        Turn(game, P0, Step.Untap);
        Assert.Equal((P0, true), (Whose(game, foe), Tapped(game, it)));
        if (then == "Foe grows") Count(game, foe, "+1/+1", 1);
        if (then == "untapped") Say(game, "untap", "yes");
        if (then == "gone") Dies(game, it);
        Turn(game, P0, Step.Untap);
        Settle(game);
        Assert.Equal(new PlayerId(whose), Whose(game, foe));
    }

    [Fact]
    public void Old_Man_of_the_Sea_loses_the_creature_when_he_weakens_himself()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Put(game, "Old Man of the Sea");
        Pay(game, it, "{T}");
        Assert.Equal(P0, Whose(game, foe));
        Count(game, it, "-1/-1", 1);
        Assert.Equal(P1, Whose(game, foe));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Porcuparrot_deals_as_much_as_it_has_mutated(int mutations)
    {
        var game = Start(new Do("Beast|P1"));
        Put(game, Body("Man", type: "Human"), P0);
        ObjectId it;
        if (mutations == 0) it = Play(game, "Porcuparrot", "{3}{R}");
        else it = Mine(game, name: "Beast");
        for (var i = 0; i < mutations; i++)
        {
            Say(game, "", i == 0 ? "Beast" : "Porcuparrot|Beast");
            Way(game, "Porcuparrot", "{2}{R}", "with mutate");
            Assert.DoesNotContain("Man", Offer(game, "target") ?? "");
        }
        Assert.Equal((2, "3/4"), (game.State.Battlefield.Count(), PT(game, it)));
        Say(game, "", "P1");
        Pool(game, "");
        game.Take(Abilities(game, it)[0], P0);
        Settle(game);
        Assert.Equal((20 - mutations, true), (Life(game, P1), Tapped(game, it)));
    }

    [Fact]
    public void Confession_Dial_lets_a_legend_escape_this_turn_for_three_other_cards()
    {
        var game = Start(new Do("Lord|A|B|C"));
        Deck(game, "S1:1 S2:1 S3:1 S4:1");
        Say(game, "surveil", "none");
        var it = Play(game, "Confession Dial", "{3}");
        Assert.Equal("3", Scried(game, surveil: true));
        foreach (var id in game.P0().Graveyard) game.MoveToZone(id, Zone.Exile);
        var lord = Grave(game, Legend("Lord", "{2}{R}", 5, 4));
        var fodder = new[] { Grave(game, Creature("A")), Grave(game, Trick(name: "B")) };
        Grave(game, Legend("Theirs", "{R}"), P1);
        Pay(game, it, "{T}");
        Assert.Equal("Lord", Offer(game, "target"));
        Assert.False(For(game, lord, "{2}{R}"));
        fodder = [.. fodder, Grave(game, Creature("C"))];
        Assert.False(For(game, lord, "{3}") || For(game, lord, "{1}{R}"));
        As(game, lord, "{2}{R}", "with escape");
        Assert.Equal(("Exile,Exile,Exile", Zone.Battlefield), (Zones(game, fodder), In(game, lord)));
    }

    [Fact]
    public void Confession_Dials_escape_ends_with_the_turn()
    {
        var game = Start();
        var lord = Grave(game, Legend("Lord", "{2}{R}"));
        for (var i = 0; i < 3; i++) Grave(game, Trick());
        Pay(game, Put(game, "Confession Dial"), "{T}");
        Assert.True(For(game, lord, "{2}{R}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, lord, "{2}{R}"));
    }

    [Fact]
    public void The_Master_Transcendent_raises_a_creature_milled_this_turn_as_a_green_mutant()
    {
        var game = Start(new Do("P1|Ogre"));
        Deck(game, "S:1:Artifact", P1);
        var it = Play(game, "The Master, Transcendent", "{1}{B}{G}{U}");
        Assert.Equal((0, 2), (game.P0().CountersOf("rad"), game.P1().CountersOf("rad")));
        Grave(game, Creature("Not milled"), P1);
        Assert.False(Offered(game, it));
        var ogre = Top(game, Legend("Ogre", "{2}{R}", 6, 6, "Ogre"), P1);
        Cast(game, "Tome Scour");
        Assert.Equal(Zone.Graveyard, In(game, ogre));
        Pay(game, it, "{T}");
        Assert.Equal(("Ogre", "3/3 Green Creature Mutant", P0, true), (Offer(game), Looks(game, ogre), Whose(game, ogre), Now(game, ogre).Supertypes.Contains("Legendary")));
        Count(game, ogre, "+1/+1", 1);
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, ogre));
        Turn(game, P0);
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Master_of_the_Wild_Hunt_sends_every_untapped_wolf_and_they_are_bitten_as_its_controller_likes()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Master of the Wild Hunt", "{2}{G}{G}");
        Turn(game, P1, Step.Upkeep);
        Assert.Empty(Tokens(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("2/2 Green Creature Wolf", Made(game));
        var wolves = new[] { Mine(game, 3, 5, "W1", "Wolf"), Mine(game, 1, 5, "W2", "Wolf"), Mine(game, 4, 5, "W3", "Wolf"), Tokens(game)[0].Id };
        var bear = Mine(game);
        Tire(game, wolves[2]);
        Say(game, "left to wolf", "0", P1);
        Say(game, "left to w1", "3", P1);
        Go(game, Step.Main1);
        var foe = Foe(game, 5, 9);
        Pay(game, it, "{T}");
        Assert.Equal((6, "TTTTU", 5), (Damage(game, foe), Turned(game, [.. wolves, bear]), Damage(game, wolves[0]) + Damage(game, wolves[1])));
        Assert.Equal(2, Damage(game, wolves[1]));
        Assert.Equal((0, 0, Zone.Battlefield), (Damage(game, wolves[2]), Damage(game, bear), In(game, wolves[3])));
    }

    [Fact]
    public void Whip_Vine_holds_a_flier_it_blocks_for_as_long_as_it_stays_tapped()
    {
        var game = Start(new Do("Bird"));
        var it = Play(game, "Whip Vine", "{2}{G}");
        Assert.Equal(("1/4", true, true), (PT(game, it), Has(game, it, "Defender"), Has(game, it, "Reach")));
        var (bird, other) = (Foe(game, 1, 1, "Bird", keywords: "Flying"), Foe(game, 1, 1, "Other", keywords: "Flying"));
        Turn(game, P1);
        Assert.False(Offered(game, it));
        Declare(game, bird, other);
        Blocks(game, (it, bird));
        Fresh(game, bird, other);
        Pay(game, it, "{T}");
        Assert.Equal((true, false, "Bird"), (Tapped(game, bird), Tapped(game, other), Offer(game)));
        Say(game, "untap", "no");
        Turn(game, P0, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.Equal("TT", Turned(game, it, bird));
        Say(game, "untap", "yes");
        Turn(game, P0, Step.Untap);
        Assert.Equal("UT", Turned(game, it, bird));
        Turn(game, P1, Step.Untap);
        Assert.Equal("UU", Turned(game, it, bird));
    }

    [Fact]
    public void Whip_Vine_cannot_hold_a_creature_without_flying()
    {
        var game = Start();
        var it = Put(game, "Whip Vine");
        var foe = Foe(game);
        Turn(game, P1);
        Declare(game, foe);
        Blocks(game, (it, foe));
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Speaker_of_the_Heavens_calls_an_angel_at_seven_life_above_the_start()
    {
        var game = Start();
        var it = Play(game, "Speaker of the Heavens", "{W}");
        Gain(game, 6);
        Assert.False(Offered(game, it));
        Gain(game, 1);
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Assert.Equal(("4/4 White Creature Angel", "4/4 Flying"), (Made(game), Is(game, Tokens(game)[0].Id)));
        Gain(game, -1);
        Fresh(game, it);
        Assert.False(Offered(game, it));
        Gain(game, -6);
        Fight(game, [it]);
        Assert.Equal(("21:19", false), (Lives(game), Tapped(game, it)));
    }

    [Fact]
    public void Capricopian_is_fed_only_by_the_player_it_attacks_as_attackers_are_declared()
    {
        var game = Start(new Do(number: 3));
        var it = As(game, "Capricopian", "{3}{G}");
        Assert.Equal((3, "3/3"), (Counters(game, it), PT(game, it)));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.False(Offered(game, it, "{2}", by: P1) || Offered(game, it, "{2}"));
        Declare(game, it);
        Assert.False(Offered(game, it, "{2}"));
        Pay(game, it, "{2}", by: P1);
        Pay(game, it, "{2}", by: P1);
        Assert.Equal(5, Counters(game, it));
        Blocks(game);
        Assert.False(Offered(game, it, "{2}", by: P1));
        Strike(game);
        Assert.Equal("20:15", Lives(game));
    }

    [Theory]
    [InlineData("")]
    [InlineData("their spell")]
    [InlineData("my spell")]
    [InlineData("last turn")]
    public void Once_Upon_a_Time_is_free_as_your_first_spell_of_the_game(string before)
    {
        var game = Start(new Do("Ox"));
        if (before == "their spell") Spell(game, "{1}", by: P1);
        if (before is "my spell" or "last turn") Spell(game, "{1}");
        if (before == "last turn") Turn(game, P1);
        Deck(game, "S1:1:Instant Ox:3 Forest S2:1:Instant Elk:1 Yak:1");
        var it = Held(game, "Once Upon a Time");
        var free = before is "" or "their spell";
        Assert.Equal((free, true), (For(game, it, ""), For(game, it, "{1}{G}")));
        As(game, it, free ? "" : "{1}{G}");
        Assert.Equal(("Ox", "Elk,Forest,Ox", "Yak", "Elk,Forest,S1,S2", Zone.Graveyard), (HandOf(game), Offer(game), Tops(game, 1), Bottoms(game, 4), In(game, it)));
    }

    /// <summary>To your next turn's first main phase, where a saga goes on.</summary>
    static void Chapter(Game game)
    {
        Turn(game, P1);
        Turn(game, P0, Step.Main1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Rite_of_Belzenlok_ends_with_a_demon_that_eats_creatures_or_you(bool fed)
    {
        var game = Start();
        var it = Play(game, "Rite of Belzenlok", "{2}{B}{B}");
        Assert.Equal("0/1 Black Creature Cleric, 0/1 Black Creature Cleric", Made(game));
        Chapter(game);
        Assert.Equal(4, Tokens(game).Count);
        Chapter(game);
        var demon = Tokens(game).Single(x => x.Card.Subtypes.Contains("Demon")).Id;
        Assert.Equal(("6/6 Black Creature Demon", "6/6 Flying,Trample", Zone.Graveyard), (Looks(game, demon), Is(game, demon), In(game, it)));
        if (!fed) foreach (var cleric in Tokens(game).Where(x => x.Id != demon)) Dies(game, cleric.Id);
        Foe(game);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((20, fed ? 5 : 1), (Life(game), Tokens(game).Count));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((fed ? 20 : 14, fed ? 4 : 1, Zone.Battlefield), (Life(game), Tokens(game).Count, In(game, demon)));
    }

    [Fact]
    public void Summon_Bahamut_destroys_twice_draws_and_flares_for_the_mana_value_of_your_others()
    {
        var game = Start(new Do("Foe|Stone"));
        var (foe, stone, land) = (Foe(game), Stone(game, P1), Put(game, "Island", P1));
        var it = Play(game, "Summon: Bahamut", "{9}");
        Assert.Equal(("9/9 Flying", "Graveyard,Battlefield,Battlefield"), (Is(game, it), Zones(game, foe, stone, land)));
        Assert.DoesNotContain("Island", Offer(game));
        Chapter(game);
        Assert.Equal((Zone.Graveyard, 0), (In(game, stone), Hand(game)));
        Chapter(game);
        Assert.Equal(2, Hand(game));
        Mine(game);
        Mine(game, cost: "{2}{R}{R}");
        Foe(game, cost: "{7}");
        Put(game, "Forest");
        Chapter(game);
        Assert.Equal(("20:14", Zone.Graveyard), (Lives(game), In(game, it)));
    }

    [Fact]
    public void Summon_Valefor_sends_home_their_choice_of_their_costliest_and_stuns_three_times()
    {
        var game = Start(new Do("Small"), new Do("Small|Big2"));
        var (small, big, big2) = (Foe(game, name: "Small"), Foe(game, name: "Big", cost: "{5}"), Foe(game, name: "Big2", cost: "{4}{R}"));
        Mine(game, cost: "{8}");
        game.Emit(new ControlChanged(big2, P0));
        game.Emit(new ControlChanged(big2, P1));
        var it = Play(game, "Summon: Valefor", "{4}{U}");
        Assert.Equal(("5/4 Flying", "Battlefield,Battlefield,Hand", "Big,Big2"), (Is(game, it), Zones(game, small, big, big2), Offer(game, who: P1)));
        for (var i = 1; i <= 3; i++)
        {
            Assert.Equal(Zone.Battlefield, In(game, it));
            Chapter(game);
            Assert.Equal((true, i), (Tapped(game, small), Counters(game, small, "stun")));
        }
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Day_of_the_Moon_goads_all_creatures_of_every_name_chosen_so_far()
    {
        var game = Start();
        game.CardNamed = Named;
        foreach (var name in new[] { "Llanowar Elves", "Wind Drake", "Serra Angel" }) Put(game, name, P1);
        Say(game, "name", "Llanowar Elves");
        var it = Play(game, "Day of the Moon", "{2}{R}");
        Assert.Equal("Llanowar Elves", Attacks(game));
        Say(game, "name", "Wind Drake");
        Turn(game, P0, Step.Main1);
        Assert.Equal("Llanowar Elves,Wind Drake", Attacks(game));
        Say(game, "name", "Llanowar Elves");
        Turn(game, P0, Step.Main1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.Equal("Llanowar Elves,Wind Drake", Attacks(game));
        Turn(game, P0, Step.Main1);
        Assert.Equal("", Attacks(game));
    }

    /// <summary>In the next turn, the other player's, what attacks though that player wants nothing to.</summary>
    static string Attacks(Game game)
    {
        Turn(game, P1, Step.Untap);
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        return string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name).Order());
    }

    [Theory]
    [InlineData("A|B|C|D", 3)]
    [InlineData("A|C", 0)]
    [InlineData("A|B", 2)]
    public void Vault_21_House_Gambit_pays_for_each_card_revealed_that_has_an_equal(string shown, int treasures)
    {
        var game = Start();
        for (var i = 0; i < 3; i++) Junk(game, name: "Chip" + i);
        Say(game, "discard", "Chip0|Chip1");
        var it = Play(game, "Vault 21: House Gambit", "{1}{R}");
        Assert.Equal("1-1", Flow(game));
        Chapter(game);
        Assert.Equal("2-2", Flow(game));
        foreach (var id in game.P0().Hand) game.MoveToZone(id, Zone.Exile);
        foreach (var (name, cost) in new[] { ("A", "{2}"), ("B", "{1}{R}"), ("C", "{3}"), ("D", "{R}{R}") }) Held(game, Trick(cost, name: name));
        Held(game, "Forest");
        Held(game, "Island");
        Say(game, "choose", shown);
        Chapter(game);
        Assert.Equal((treasures, "A,B,C,D", 6, Zone.Graveyard), (On(game, "Treasure"), Offer(game, "choose"), Hand(game), In(game, it)));
    }

    [Fact]
    public void Long_List_of_the_Ents_gives_the_next_creature_spell_of_each_type_noted_a_counter()
    {
        var game = Start();
        Mine(game, type: "Elf");
        Mine(game, type: "Goblin");
        Say(game, "type", "Elf");
        var it = Play(game, "Long List of the Ents", "{G}");
        Assert.Equal("2/2", PT(game, As(game, Body("Gob", type: "Goblin"), "{1}{G}")));
        var down = Put(game, Body("Put", type: "Elf"), P0);
        Settle(game);
        Say(game, "type", "Human");
        Assert.Equal(("3/3", "2/2", "2/2"), (PT(game, As(game, Body("E1", type: "Elf Goblin"), "{1}{G}")), PT(game, As(game, Body("E2", type: "Elf"), "{1}{G}")), PT(game, down)));
        Chapter(game);
        Assert.DoesNotContain(Of(game).Asked.OfType<ChooseOne>().Last(x => x.Prompt.Contains("type", StringComparison.OrdinalIgnoreCase)).Options, x => x == "Elf");
        Say(game, "type", "Goblin");
        Chapter(game);
        Assert.Equal("2/2", PT(game, As(game, Body("E3", type: "Elf"), "{1}{G}")));
        Assert.Equal("3/3", PT(game, As(game, Body("G2", type: "Goblin"), "{1}{G}")));
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal((3 + i, Zone.Battlefield), (Counters(game, it, "lore"), In(game, it)));
            Chapter(game);
        }
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Long_List_of_the_Ents_waits_no_longer_than_the_turn()
    {
        var game = Start();
        Mine(game, type: "Elf");
        Say(game, "type", "Elf");
        Play(game, "Long List of the Ents", "{G}");
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, As(game, Body("E1", type: "Elf"), "{1}{G}")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Time_of_Ice_keeps_two_creatures_tapped_and_returns_all_that_is_tapped(bool gone)
    {
        var game = Start(new Do("One|Two"));
        var (one, two, up) = (Foe(game, name: "One"), Foe(game, name: "Two"), Foe(game, name: "Up"));
        var (mine, land) = (Mine(game), Put(game, "Island", P1));
        var it = Play(game, "Time of Ice", "{3}{U}");
        Assert.Equal(("TUU", "One,Two,Up"), (Turned(game, one, two, up), Offer(game)));
        Turn(game, P1, Step.Untap);
        Assert.Equal("TUU", Turned(game, one, two, up));
        Say(game, "", "Two");
        Turn(game, P0, Step.Main1);
        if (gone) Dies(game, it);
        Turn(game, P1, Step.Untap);
        Assert.Equal(gone ? "UUU" : "TTU", Turned(game, one, two, up));
        if (gone) return;
        Tire(game, mine, land);
        Turn(game, P0, Step.Main1);
        Assert.Equal("Hand,Hand,Battlefield,Hand,Battlefield,Graveyard", Zones(game, one, two, up, mine, land, it));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(9, 1)]
    [InlineData(10, 2)]
    [InlineData(19, 2)]
    [InlineData(20, 3)]
    public void Chaos_Channeler_exiles_by_its_roll_what_you_may_play_this_turn(int roll, int cards)
    {
        var game = Start();
        var deck = Deck(game, "Ox:1 Forest Elk:1 Yak:1");
        var it = Play(game, "Chaos Channeler", "{2}{R}{R}");
        Roll(game, roll);
        Declare(game, it);
        Assert.Equal(cards, game.P0().Exile.Count);
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal(cards, deck.Count(x => Playable(game, x, "{1}")));
        Assert.False(Playable(game, deck[0], ""));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(0, deck.Count(x => Playable(game, x, "{1}")));
    }

    [Theory]
    [InlineData(5, 0, "4/5 Flying,Lifelink")]
    [InlineData(4, 1, "2/3 Flying")]
    public void Dust_Animus_enters_grown_if_you_have_five_untapped_lands(int lands, int tapped, string size)
    {
        var game = Start();
        for (var i = 0; i < lands; i++) Put(game, "Plains");
        for (var i = 0; i < tapped; i++) Tire(game, Put(game, "Plains"));
        Put(game, "Plains", P1);
        var card = Held(game, "Dust Animus");
        Pool(game, "{1}{W}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == -1), P0);
        Settle(game);
        Assert.Equal((0, size, size[0] == '4' ? 1 : 0), (game.P0().Pool.Total, Is(game, card), Counters(game, card, "lifelink")));
    }

    [Fact]
    public void Dust_Animus_is_plotted_and_cast_free_on_a_later_turn()
    {
        var game = Start();
        var it = Way(game, "Dust Animus", "{1}{W}", "plot");
        Assert.Equal((Zone.Exile, false), (In(game, it), Playable(game, it, "{1}{W}")));
        Turn(game, P1);
        Assert.False(Playable(game, it, "{1}{W}"));
        Turn(game, P0);
        As(game, it, "");
        Assert.Equal("2/3 Flying", Is(game, it));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Myriad_Construct_kicked_grows_with_their_nonbasic_lands(bool kicked, int counters)
    {
        var game = Start(new Do(no: kicked ? null : "kicker"));
        foreach (var land in new[] { "Evolving Wilds", "Evolving Wilds", "Plains" }) Put(game, land, P1);
        Put(game, "Evolving Wilds");
        Tire(game, [.. game.State.Battlefield.Select(x => x.Id)]);
        var it = As(game, Held(game, "Myriad Construct"), "{7}", left: kicked ? 0 : 3);
        Assert.Equal((counters, $"{4 + counters}/{4 + counters}"), (Counters(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData("Giant Growth", 4)]
    [InlineData("Prodigal Pyromancer", 0)]
    public void Myriad_Construct_falls_apart_when_a_spell_is_aimed_at_it(string what, int tokens)
    {
        var game = Start(null, new Do("Myriad Construct"));
        var it = Play(game, "Myriad Construct", "{4}");
        if (tokens > 0) Cast(game, what, P1);
        else Use(game, Put(game, what, P1), by: P1);
        Assert.Equal((tokens == 0 ? Zone.Battlefield : Zone.Graveyard, tokens), (In(game, it), Tokens(game).Count));
        Assert.All(Tokens(game), x => Assert.Equal("1/1 Colorless Artifact Creature Construct", Looks(game, x.Id)));
    }

    [Theory]
    [InlineData(true, "7/7 Flying")]
    [InlineData(false, "2/2")]
    public void Dralnus_Pet_kicked_with_a_discarded_creature_card_flies_and_grows_by_its_mana_value(bool kicked, string size)
    {
        var game = Start(new Do("Ox", no: kicked ? null : "kicker"));
        var (ox, rune) = (Held(game, Creature("Ox", cost: "{5}")), Held(game, Trick("{6}")));
        var it = As(game, Held(game, "Dralnu's Pet"), "{1}{U}{U}{2}{B}", left: kicked ? 0 : 3);
        Assert.Equal((size, kicked ? Zone.Graveyard : Zone.Hand, Zone.Hand), (Is(game, it), In(game, ox), In(game, rune)));
    }

    [Fact]
    public void Dralnus_Pet_cannot_be_kicked_without_a_creature_card_or_the_mana()
    {
        var game = Start();
        Held(game, Trick("{6}"));
        Assert.Equal("2/2", Is(game, As(game, Held(game, "Dralnu's Pet"), "{1}{U}{U}{2}{B}", left: 3)));
        var ox = Held(game, Creature("Ox", cost: "{5}"));
        Assert.Equal(("2/2", Zone.Hand), (Is(game, As(game, Held(game, "Dralnu's Pet"), "{1}{U}{U}{2}", left: 2)), In(game, ox)));
    }

    [Fact]
    public void Quantum_Reduction_has_flash_only_with_teamwork()
    {
        var game = Start(new Do("Foe|Mine"));
        var (foe, mine) = (Foe(game, 6, 6, keywords: "Trample"), Mine(game));
        var it = Held(game, "Quantum Reduction");
        Turn(game, P1);
        Tire(game, mine);
        Assert.False(For(game, it, "{1}{U}"));
        Fresh(game, mine);
        As(game, it, "{1}{U}");
        Assert.Equal(("1/6", true, (ObjectId?)foe), (Is(game, foe), Tapped(game, mine), game.State.Object(it).AttachedTo));
    }

    [Fact]
    public void Quantum_Reduction_at_sorcery_speed_needs_no_team()
    {
        var game = Start(new Do("Foe", no: "teamwork"));
        var (foe, mine) = (Foe(game, 6, 6, keywords: "Flying"), Mine(game));
        Play(game, "Quantum Reduction", "{1}{U}");
        Assert.Equal(("1/6", false), (Is(game, foe), Tapped(game, mine)));
    }

    [Fact]
    public void Quantum_Reduction_needs_creatures_of_power_two_for_its_flash()
    {
        var game = Start();
        Mine(game, 1, 1);
        Foe(game);
        var it = Held(game, "Quantum Reduction");
        Turn(game, P1);
        Assert.False(For(game, it, "{1}{U}"));
        Mine(game, 1, 1);
        Assert.True(For(game, it, "{1}{U}"));
    }

    /// <summary>Whether a Shock of theirs may be aimed at it now (it is aimed at you).</summary>
    static bool Aimable(Game game, ObjectId id)
    {
        Say(game, "target", "P0", P1);
        Cast(game, "Shock", P1);
        return Of(game, P1).Asked.OfType<ChooseTargets>().Last().Candidates.Contains(TargetRef.Of(id));
    }

    [Fact]
    public void Bilbos_Ring_hides_its_bearer_in_your_turn_and_serves_halflings_for_less()
    {
        var game = Start(new Do("Sam"));
        var (sam, bear, foe) = (Mine(game, name: "Sam", type: "Halfling"), Mine(game), Foe(game));
        var it = Play(game, "Bilbo's Ring", "{3}");
        Pay(game, it, "{1}", "halfling");
        Assert.Equal(((ObjectId?)sam, "Sam"), (game.State.Object(it).AttachedTo, Offer(game)));
        Assert.False(Aimable(game, sam));
        Declare(game, sam);
        Assert.Equal("", Blocks(game, (foe, sam)));
        Assert.Equal((1, 17), (Hand(game), Life(game)));
        Strike(game);
        Assert.Equal(18, Life(game, P1));
        Turn(game, P1);
        Assert.True(Aimable(game, sam));
        Fresh(game, sam);
        Declare(game, foe);
        Assert.Equal("Sam", Blocks(game, (sam, foe)));
        Turn(game, P0);
        Fresh(game, foe);
        Say(game, "", "Mine");
        Pay(game, it, "{4}", "{4}");
        Assert.Equal((ObjectId?)bear, game.State.Object(it).AttachedTo);
        var (hand, life) = (Hand(game), Life(game));
        Declare(game, sam, bear);
        Assert.Equal((hand, life, "Foe"), (Hand(game), Life(game), Blocks(game, (foe, sam))));
    }

    [Theory]
    [InlineData(2, "3/3", "Kami", "Hand,Graveyard,Graveyard,Graveyard")]
    [InlineData(4, "5/5", "Kami,Kodama of the Center Tree,Oni", "Graveyard,Hand,Graveyard,Graveyard")]
    [InlineData(0, "1/1", "", "Graveyard,Graveyard,Graveyard,Graveyard")]
    public void Kodama_of_the_Center_Tree_shifts_back_a_spirit_worth_no_more_than_the_spirits_you_had(int others, string size, string offer, string zones)
    {
        var game = Start(new Do("Oni|Kami"));
        for (var i = 0; i < others; i++) Mine(game, name: "S" + i, type: "Spirit");
        Foe(game, type: "Spirit");
        Mine(game);
        var it = Play(game, "Kodama of the Center Tree", "{4}{G}");
        var cards = new[] { Body("Kami", type: "Spirit", cost: "{3}"), Body("Oni", type: "Spirit", cost: "{5}"), Body("Bear", cost: "{1}") }.Select(x => Grave(game, x)).ToArray();
        Assert.Equal(size, PT(game, it));
        Dies(game, it);
        Assert.Equal((offer, zones), (Offer(game) ?? "", Zones(game, [.. cards, it])));
    }

    [Theory]
    [InlineData(1, "3/2", "{3}{R}")]
    [InlineData(3, "5/2", "{1}{R}")]
    [InlineData(4, "6/2", "{R}")]
    public void Samut_the_Driving_Force_strengthens_others_and_cheapens_noncreature_spells_by_your_speed(int speed, string size, string cost)
    {
        var game = Start(new Do("P1"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Samut, the Driving Force", "{3}{R}{G}{W}");
        Assert.Equal((1, "4/5 FirstStrike,Haste,Vigilance"), (game.P0().Speed, Is(game, it)));
        for (var turn = 1; turn < speed; turn++)
        {
            Gain(game, -1, P1);
            Turn(game, P0);
        }
        Assert.Equal((speed, size, "4/5", "2/2"), (game.P0().Speed, PT(game, mine), PT(game, it), PT(game, foe)));
        Way(game, "Lava Axe", cost, null);
        Assert.Equal(20 - 5 - (speed - 1), Life(game, P1));
        Assert.False(For(game, Held(game, Body("Ox", cost: "{2}{R}")), "{1}{R}"));
        Assert.False(For(game, Held(game, Trick("{2}{R}"), P1), "{1}{R}", by: P1));
    }

    [Fact]
    public void Baeloth_Barrityl_goads_whatever_of_theirs_is_weaker_than_he_is_for_as_long_as_it_is()
    {
        var game = Start();
        var it = Play(game, "Baeloth Barrityl, Entertainer", "{4}{R}");
        Assert.Equal("2/5", PT(game, it));
        var (weak, _) = (Foe(game, 1, 1, "Weak"), Foe(game, 2, 2, "Equal"));
        Assert.Equal("Weak", Attacks(game));
        game.Emit(new CombatEnded());
        Count(game, it, "+1/+1", 1);
        Assert.Equal("Equal,Weak", Attacks(game));
        game.Emit(new CombatEnded());
        Count(game, weak, "+1/+1", 2);
        Assert.Equal("Equal", Attacks(game));
        Dies(game, it);
        Assert.Equal("", Attacks(game));
    }

    [Fact]
    public void Baeloth_Barrityl_earns_a_treasure_for_a_goaded_creature_dying_in_combat()
    {
        var game = Start();
        Put(game, "Baeloth Barrityl, Entertainer");
        var mine = Mine(game, 3, 3);
        var (weak, two, idle, equal) = (Foe(game, 1, 1, "Weak"), Foe(game, 1, 1, "Two"), Foe(game, 1, 1, "Idle"), Foe(game, 2, 2, "Equal"));
        Dies(game, idle);
        Assert.Empty(Tokens(game));
        Fight(game, [mine], (weak, mine));
        Assert.Equal((Zone.Graveyard, "Colorless Artifact Treasure"), (In(game, weak), Made(game)));
        Turn(game, P1);
        Fresh(game, mine);
        Fight(game, [equal], (mine, equal));
        Assert.Equal((Zone.Graveyard, 1), (In(game, equal), Tokens(game).Count));
        Turn(game, P1, Step.Untap);
        game.Emit(new SummoningSicknessCleared(P1));
        Fight(game, [two], (mine, two));
        Assert.Equal((Zone.Graveyard, 2, 0), (In(game, two), Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData("Ogre", 3, "4/4 Trample")]
    [InlineData("Keldon Marauders", 2, "3/3")]
    public void Flesh_Duplicate_copies_a_creature_that_vanishes_unless_it_does_already(string what, int time, string looks)
    {
        var game = Start(new Do(what + "|P1"));
        if (what == "Ogre") Foe(game, 4, 4, "Ogre", "Ogre", "{2}{R}", "Trample");
        else Put(game, what, P1);
        var it = Play(game, "Flesh Duplicate", "{U}{U}");
        Assert.Equal((time, looks), (Counters(game, it, "time"), Is(game, it).Replace(",Vanishing", "").Replace(" Vanishing", "")));
        Turn(game, P1, Step.Upkeep);
        for (var left = time - 1; left > 0; left--)
        {
            Turn(game, P0, Step.Upkeep);
            Assert.Equal((left, Zone.Battlefield), (Counters(game, it, "time"), In(game, it)));
        }
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Flesh Duplicate", "{U}{U}")]
    [InlineData("Vesuvan Doppelganger", "{3}{U}{U}")]
    [InlineData("Wall of Stolen Identity", "{3}{U}")]
    [InlineData("Naga Fleshcrafter", "{3}{U}")]
    public void Flesh_Duplicate_and_others_that_copy_nothing_are_0_0_and_die(string card, string mana)
    {
        var game = Start(new Do(yes: false));
        var foe = Foe(game);
        Assert.Equal((Zone.Graveyard, false), (In(game, Play(game, card, mana)), Tapped(game, foe)));
    }

    [Fact]
    public void Vesuvan_Doppelganger_stays_blue_and_may_change_its_shape_each_upkeep()
    {
        var game = Start(new Do("Ogre"));
        var (ogre, elk) = (Foe(game, 4, 4, "Ogre", "Ogre", "{2}{R}", "Trample"), Foe(game, 3, 5, "Elk", "Elk", "{W}"));
        var it = Play(game, "Vesuvan Doppelganger", "{3}{U}{U}");
        Assert.Equal(("4/4 Blue Creature Ogre", "4/4 Trample", 3), (Looks(game, it), Is(game, it), game.State.Object(it).Card.ManaCost.ManaValue));
        Say(game, "", "Elk");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("4/4", PT(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("3/5 Blue Creature Elk", "3/5"), (Looks(game, it), Is(game, it)));
        Assert.Equal("3/5 White Creature Elk", Looks(game, elk));
        Say(game, "", "Ogre");
        Say(game, "copy", "no");
        Say(game, "become", "no");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("3/5", PT(game, it));
        Say(game, "copy", "yes");
        Say(game, "become", "yes");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("4/4 Blue Creature Ogre", "4/4 Red Creature Ogre"), (Looks(game, it), Looks(game, ogre)));
    }

    [Fact]
    public void Sakashimas_Protege_copies_a_permanent_that_came_this_turn_such_as_what_it_cascaded_into()
    {
        var game = Start(new Do("Elk"));
        Deck(game, "Forest Ox:6 Elk:5 Yak:1");
        Foe(game, name: "Old");
        Turn(game, P1);
        Stone(game, P1);
        var it = Play(game, "Sakashima's Protege", "{4}{U}{U}");
        Assert.Equal((1, "Elk,Elk,Forest,Ox,Stone"), (On(game, "Elk") - 1, string.Join(",", new[] { Board(game), Bottoms(game, 2), Board(game, P1).Replace("Old,", "") }.SelectMany(x => x.Split(',')).Order())));
        Assert.Equal(("2/2 Colorless Creature Bear", "Elk,Stone", "Yak"), (Looks(game, it), Offer(game), Tops(game, 1)));
    }

    [Theory]
    [InlineData("Stone", "Colorless Artifact")]
    [InlineData("none", "3/1 Blue Creature Shapeshifter")]
    public void Sakashimas_Protege_may_be_an_artifact_or_itself(string wants, string looks)
    {
        var game = Start(new Do(wants, yes: wants != "none"));
        Deck(game, "Yak:1");
        Stone(game, P1);
        Assert.Equal(looks, Looks(game, Play(game, "Sakashima's Protege", "{4}{U}{U}")));
    }

    [Fact]
    public void Intrepid_Paleontologist_casts_the_dinosaurs_of_yours_it_dug_up_once_more()
    {
        var game = Start(new Do("Rex|Bear|Theirs|P1"));
        var it = Play(game, "Intrepid Paleontologist", "{1}{G}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        Tire(game, it);
        var (rex, bear, theirs) = (Grave(game, Body("Rex", 4, 4, "Dinosaur", "{2}{G}")), Grave(game, Creature("Bear")), Grave(game, Body("Theirs", type: "Dinosaur"), P1));
        var other = Put(game, Body("Other", type: "Dinosaur"), P0, Zone.Exile);
        for (var i = 0; i < 3; i++) Pay(game, it, "{2}");
        Assert.Equal("Exile,Exile,Exile", Zones(game, rex, bear, theirs));
        Assert.Equal((false, false, false, false), (Playable(game, bear, "{1}{G}"), Playable(game, theirs, "{1}{G}"), Playable(game, other, "{1}{G}"), Playable(game, rex, "{1}{G}")));
        As(game, rex, "{2}{G}");
        Assert.Equal((Zone.Battlefield, 1, "4/4"), (In(game, rex), Counters(game, rex, "finality"), PT(game, rex)));
        Dies(game, rex);
        Assert.Equal(Zone.Exile, In(game, rex));
        Assert.False(Playable(game, rex, "{2}{G}"));
        var again = Cast(game, Body("Hand", type: "Dinosaur"));
        Assert.Equal(0, Counters(game, again, "finality"));
    }

    [Fact]
    public void Intrepid_Paleontologist_gone_takes_the_permission_along()
    {
        var game = Start();
        var it = Put(game, "Intrepid Paleontologist");
        Tire(game, it);
        var rex = Grave(game, Body("Rex", 4, 4, "Dinosaur", "{2}{G}"));
        Pay(game, it, "{2}");
        Assert.True(Playable(game, rex, "{2}{G}"));
        Dies(game, it);
        Assert.False(Playable(game, rex, "{2}{G}"));
    }

    [Fact]
    public void Eye_of_Nidhogg_makes_a_goaded_black_dragon_and_comes_back_to_your_hand()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Golem("Foe", 1, 1, "{2}{R}") with { Supertypes = ["Legendary"] }, P1);
        Count(game, foe, "+1/+1", 1);
        var it = Play(game, "Eye of Nidhogg", "{2}{B}");
        Assert.Equal(("5/3 Black Artifact Creature Dragon", "5/3 Deathtouch,Flying", true), (Looks(game, foe), Is(game, foe), Now(game, foe).Supertypes.Contains("Legendary")));
        Assert.Equal("Foe", Attacks(game));
        game.Emit(new CombatEnded());
        Dies(game, it);
        Assert.Equal((Zone.Hand, "2/2 Red Artifact Creature Golem", ""), (In(game, it), Looks(game, foe), Attacks(game)));
    }

    [Fact]
    public void Ninjas_Blades_arm_a_hero_who_draws_discards_and_drains()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Ninja's Blades", "{2}{B}");
        var hero = Assert.Single(Tokens(game)).Id;
        Assert.Equal(((ObjectId?)hero, "2/2 Colorless Creature Hero Ninja"), (game.State.Object(it).AttachedTo, Looks(game, hero)));
        Held(game, Trick("{4}{B}", name: "Five"));
        Say(game, "discard", "Five");
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [hero]);
        Assert.Equal(("20:13", "1-1", "Five"), (Lives(game), Flow(game), GraveOf(game)));
        Go(game, Step.Main2);
        Say(game, "", "Mine");
        Pay(game, it, "{2}", "equip");
        Assert.Equal(("3/3 Green Creature Bear Ninja", "1/1 Colorless Creature Hero"), (Looks(game, mine), Looks(game, hero)));
        Hit(game, mine, P1, 1, false);
        Assert.Equal("1-1", Flow(game));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Wall_of_Stolen_Identity_holds_the_creature_it_copied_while_you_control_it(bool lost)
    {
        var game = Start(new Do("Ogre"));
        var (ogre, other) = (Foe(game, 4, 4, "Ogre", "Ogre", "{2}{R}", "Trample"), Foe(game));
        var it = Play(game, "Wall of Stolen Identity", "{3}{U}");
        Assert.Equal(("4/4 Red Creature Ogre Wall", "4/4 Defender,Trample", "TU"), (Looks(game, it), Is(game, it), Turned(game, ogre, other)));
        Turn(game, P1, Step.Untap);
        Assert.Equal("TU", Turned(game, ogre, other));
        if (lost) game.Emit(new ControlChanged(it, P1));
        Settle(game);
        Turn(game, P1, Step.Untap);
        Assert.Equal(lost ? "U" : "T", Turned(game, ogre));
        Dies(game, it);
        Turn(game, P1, Step.Untap);
        Assert.Equal("U", Turned(game, ogre));
    }

    [Theory]
    [InlineData(2, "2/2", "5/4")]
    [InlineData(3, "3/2 Vigilance", "6/4 Vigilance")]
    [InlineData(5, "3/2 Vigilance", "6/4 Vigilance")]
    [InlineData(6, "4/2 Trample,Vigilance", "7/4 Trample,Vigilance")]
    [InlineData(8, "4/2 Trample,Vigilance", "7/4 Trample,Vigilance")]
    [InlineData(9, "5/2 DoubleStrike,Trample,Vigilance", "8/4 DoubleStrike,Trample,Vigilance")]
    public void Jetmir_Nexus_of_Revels_lifts_your_creatures_at_three_six_and_nine(int count, string mine, string his)
    {
        var game = Start();
        for (var i = 0; i < count - 1; i++) Mine(game, name: "M" + i);
        for (var i = 0; i < 9; i++) Foe(game, name: "F" + i);
        Stone(game);
        var it = Play(game, "Jetmir, Nexus of Revels", "{1}{R}{G}{W}");
        Assert.Equal((mine, his, "2/2"), (Is(game, game.State.Battlefield.First(x => x.Card.Name == "M0").Id), Is(game, it), Is(game, game.State.Battlefield.First(x => x.Card.Name == "F0").Id)));
    }

    [Fact]
    public void Naga_Fleshcrafter_enters_as_a_copy_and_renews_to_turn_your_others_into_one_of_yours()
    {
        var game = Start(new Do("Ogre"));
        var ogre = Foe(game, 4, 4, "Ogre", "Ogre", "{2}{R}", "Trample");
        var it = Play(game, "Naga Fleshcrafter", "{3}{U}");
        Assert.Equal(("4/4 Red Creature Ogre", "4/4 Trample"), (Looks(game, it), Is(game, it)));
        var (elk, mine) = (Mine(game, 3, 5, "Elk", "Elk", "{W}", "Reach"), Mine(game));
        Put(game, Legend("Lord", "{W}"), P0);
        Dies(game, it);
        Say(game, "", "Elk");
        OnlyAsASorcery(game, it, "{2}{U}");
        Pay(game, it, "{2}{U}");
        Assert.Equal((Zone.Exile, "Elk,Mine", 1, 0), (In(game, it), Offer(game), Counters(game, elk), Counters(game, mine)));
        Assert.Equal(("4/6 Reach", "3/5 White Creature Elk", "3/5 Reach", 3, "4/4"), (Is(game, elk), Looks(game, mine), Is(game, mine), On(game, "Elk"), PT(game, ogre)));
        Turn(game, P1);
        Assert.Equal(("2/2 Green Creature Bear", "4/6", 1), (Looks(game, mine), PT(game, elk), On(game, "Lord")));
    }

    [Theory]
    [InlineData(5, 2)]
    [InlineData(1, 0)]
    public void Sokrates_Athenian_Teacher_turns_combat_damage_to_a_player_into_half_as_many_cards_for_each(int power, int cards)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Sokrates, Athenian Teacher", "{1}{W}{U}");
        Assert.Equal((true, false), (Has(game, it, "Defender"), Aimable(game, it)));
        var mine = Mine(game, power, 5);
        Pay(game, it, "{T}");
        Assert.True(Aimable(game, it));
        Fight(game, [mine]);
        Assert.Equal((20, cards, cards), (Life(game, P1), Hand(game), Hand(game, P1)));
        Hit(game, mine, P1, 1, false);
        Assert.Equal(19, Life(game, P1));
        Turn(game, P0, Step.Untap);
        Fight(game, [mine]);
        Assert.Equal((19 - power, cards), (Life(game, P1), Hand(game)));
    }

    [Fact]
    public void Sokrates_Athenian_Teacher_lets_damage_to_creatures_through()
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, "Sokrates, Athenian Teacher");
        var (mine, foe) = (Mine(game, 4, 5), Foe(game, 1, 5));
        Pay(game, it, "{T}");
        Fight(game, [mine], (foe, mine));
        Assert.Equal((4, 0), (Damage(game, foe), Hand(game)));
    }

    [Theory]
    [InlineData(true, "7/6 Trample")]
    [InlineData(false, "4/3 Trample")]
    public void Scarlet_Spider_Ben_Reilly_slung_in_has_a_counter_for_each_mana_of_what_returned(bool slung, string size)
    {
        var game = Start(new Do("Elk"));
        var elk = Mine(game, name: "Elk", cost: "{2}{W}");
        var it = Held(game, "Scarlet Spider, Ben Reilly");
        Assert.False(For(game, it, "{R}{G}"));
        Tire(game, elk);
        if (slung) As(game, it, "{R}{G}", "with web-slinging");
        else it = Play(game, "Scarlet Spider, Ben Reilly", "{1}{R}{G}");
        Assert.Equal((size, slung ? Zone.Hand : Zone.Battlefield), (Is(game, it), In(game, elk)));
    }

    [Fact]
    public void Case_of_the_Locked_Hothouse_solved_shows_your_top_card_and_lets_you_play_it()
    {
        var game = Start();
        var it = Play(game, "Case of the Locked Hothouse", "{3}{G}");
        PlayLand(game, "Plains");
        var second = Held(game, "Plains");
        Assert.True(Playable(game, second));
        Land(game, second);
        Assert.False(Playable(game, Held(game, "Plains")));
        for (var i = 0; i < 4; i++) Put(game, "Plains");
        Go(game, Step.End);
        for (var i = 0; i < 2; i++) Top(game, "Forest");
        Turn(game, P0);
        Assert.False(Playable(game, game.P0().Library[0]));
        Put(game, "Plains");
        Go(game, Step.End);
        Turn(game, P0);
        Tire(game, [.. game.State.Battlefield.Select(x => x.Id)]);
        Assert.Equal((true, false), (game.State.Object(game.P0().Library[0]).IsKnownTo(P0), game.State.Object(game.P0().Library[0]).IsKnownTo(P1)));
        Land(game, game.P0().Library[0]);
        Land(game, game.P0().Library[0]);
        Assert.False(Playable(game, game.P0().Library[0]));
        foreach (var (type, may) in new[] { ("Creature", true), ("Enchantment", true), ("Artifact", false), ("Instant", false) })
            Assert.Equal(may, Playable(game, Top(game, Thing(type, "{1}", type)), "{1}"));
        Dies(game, it);
        Assert.False(Playable(game, Top(game, Creature("Ox", cost: "{1}")), "{1}"));
    }

    [Theory]
    [InlineData("{1}{W}{W}", 1)]
    [InlineData("{2}{W}{W}{W}{W}", 2)]
    [InlineData("{3}{W}{W}{W}{W}{W}{W}", 3)]
    public void Ian_Chesterton_lets_sagas_be_replicated(string mana, int sagas)
    {
        var game = Start();
        Play(game, "Ian Chesterton", "{2}{W}");
        As(game, "History of Benalia", mana);
        Assert.Equal((sagas, sagas - 1, sagas), (On(game, "History of Benalia"), Tokens(game).Count(x => x.Card.Name == "History of Benalia"), Tokens(game).Count(x => x.Card.Subtypes.Contains("Knight"))));
    }

    [Fact]
    public void Ian_Chesterton_gives_replicate_to_sagas_only()
    {
        var game = Start();
        Put(game, "Ian Chesterton");
        As(game, Held(game, Thing("Charm", "{1}", "Enchantment")), "{3}", left: 2);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData("battlefield")]
    [InlineData("graveyard")]
    [InlineData("none")]
    public void Taskmaster_Mercenary_Mimic_is_another_until_your_next_turn_but_keeps_his_name_and_kind(string from)
    {
        var game = Start();
        var it = Play(game, "Taskmaster, Mercenary Mimic", "{2}{U}{B}");
        Say(game, "", from == "none" ? "none" : "Ogre");
        var ogre = Body("Ogre", 6, 4, "Ogre", "{2}{R}", "Trample");
        Put(game, ogre, P1, from == "graveyard" ? Zone.Graveyard : Zone.Battlefield);
        Grave(game, Trick());
        Turn(game, P0, Step.Main1);
        Assert.DoesNotContain("Trick", Offer(game));
        var (looks, now) = from == "none" ? ("3/5 Blue Black Creature Human Mercenary Villain", "3/5") : ("6/4 Red Creature Human Mercenary Villain", "6/4 Trample");
        Assert.Equal((looks, now, true), (Looks(game, it), Is(game, it), Now(game, it).Supertypes.Contains("Legendary")));
        Assert.Equal("Taskmaster, Mercenary Mimic", Characteristics.AsCopied(game.State, game.State.Object(it)).Card.Name);
        Go(game, Step.Main2);
        Turn(game, P1, Step.Main1);
        Assert.Equal(now, Is(game, it));
        Say(game, "", "none");
        Turn(game, P0, Step.Untap, Step.Main1);
        Assert.Equal("3/5", Is(game, it));
    }

    [Theory]
    [InlineData("discard", 3, 20, 3)]
    [InlineData("damage", 4, 16, 0)]
    public void Sycorax_Commander_has_the_opponent_choose_between_cards_and_life(string choice, int hand, int life, int drawn)
    {
        var game = Start();
        for (var i = 0; i < 4; i++) Junk(game, P1, "J" + i);
        Junk(game);
        Say(game, "", choice, P1);
        var it = Play(game, "Sycorax Commander", "{2}{B}{R}");
        Assert.Equal((hand, life, drawn, 1), (Hand(game, P1), Life(game, P1), game.Log.OfType<Drew>().Count(x => x.Player == P1), Hand(game)));
        Assert.Equal((choice == "discard" ? 4 : 0, "4/2 FirstStrike,Haste"), (game.P1().Graveyard.Count, Is(game, it)));
    }

    [Theory]
    [InlineData("mine", "Ox", "Battlefield,Exile")]
    [InlineData("mine", "Yak", "Exile,Battlefield")]
    [InlineData("mine", "none", "Exile,Exile")]
    [InlineData("theirs", "Ox", "Exile,Exile")]
    public void Krang_and_Shredder_exile_to_a_nonland_card_as_they_come_and_attack_and_cast_one_if_something_of_yours_left(string left, string wants, string zones)
    {
        var game = Start(new Do(wants, yes: wants != "none"));
        if (wants == "Ox") Say(game, "Cast Yak", "no");
        var deck = Deck(game, "Forest Island Ox:9 Yak:1 Elk:1", P1);
        var it = As(game, "Krang & Shredder", "{4}{U}{B}");
        Assert.Equal(("Exile,Exile,Exile,Library,Library", "6/7"), (Zones(game, deck), PT(game, it)));
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, it);
        Assert.Equal("Exile,Exile,Exile,Exile,Library", Zones(game, deck));
        Strike(game);
        game.MoveToZone(left == "mine" ? Mine(game) : Foe(game), Zone.Hand);
        Pool(game, "");
        Go(game, Step.End);
        Assert.Equal(zones, Zones(game, deck[2], deck[3]));
        Assert.All(new[] { deck[2], deck[3] }.Where(x => In(game, x) == Zone.Battlefield), x => Assert.Equal(P0, Whose(game, x)));
    }

    [Fact]
    public void Ellie_Brick_Master_sends_a_cordyceps_along_when_you_attack_but_not_when_they_do()
    {
        var game = Start();
        var mine = Mine(game);
        var foe = Foe(game);
        Play(game, "Ellie, Brick Master", "{1}{R}");
        Declare(game, mine);
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("Cordyceps Infected", "1/1 Black Creature Fungus Zombie", true, true), (token.Card.Name, Looks(game, token.Id), token.Tapped, token.Attacking));
        Strike(game);
        Assert.Equal("20:17", Lives(game));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal(("18:17", 1, 0), (Lives(game), Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Ghyrson_Starn_adds_two_to_exactly_one_damage_of_your_other_sources()
    {
        var game = Start(new Do("P1"));
        var (mine, foe) = (Mine(game), Foe(game, 1, 9));
        var it = Play(game, "Ghyrson Starn, Kelermorph", "{1}{U}{R}");
        Use(game, Put(game, "Prodigal Pyromancer"));
        Assert.Equal("20:17", Lives(game));
        Hit(game, mine, P1, 2);
        Hit(game, it, P1, 1);
        Assert.Equal("20:14", Lives(game));
        Hit(game, foe, P0, 1);
        Hit(game, foe, P1, 1);
        Assert.Equal("19:13", Lives(game));
        Hit(game, mine, foe, 1);
        Hit(game, mine, mine, 1);
        Assert.Equal((3, Zone.Graveyard), (Damage(game, foe), In(game, mine)));
        Say(game, "", "Ghyrson Starn, Kelermorph", P1);
        As(game, Held(game, "Shock", P1), "{R}{1}", by: P1, settle: false, left: 1);
        Settle(game);
        Assert.Equal(0, Damage(game, it));
    }

    [Theory]
    [InlineData(2, "Foe", 0, 4, 3)]
    [InlineData(5, "Foe", 1, 7, 3)]
    [InlineData(4, "none", 0, 0, 0)]
    public void Mawloc_comes_up_fighting_and_what_it_fought_is_exiled_if_it_dies_this_turn(int x, string target, int drawn, int foes, int its)
    {
        var game = Start(new Do(target, number: x, few: target == "none"));
        var (foe, mine) = (Foe(game, 3, 9), Mine(game));
        var it = As(game, "Mawloc", $"{{{x}}}{{R}}{{G}}");
        Assert.Equal(($"{2 + x}/{2 + x}", x, drawn, foes, its, 0), (PT(game, it), Counters(game, it), Hand(game), Damage(game, foe), Damage(game, it), Damage(game, mine)));
        Assert.Equal("Foe", Offer(game, "target"));
        Dies(game, it);
        Dies(game, foe);
        Assert.Equal(target == "none" ? Zone.Graveyard : Zone.Exile, In(game, foe));
    }

    [Fact]
    public void Mawlocs_hold_on_its_foe_ends_with_the_turn()
    {
        var game = Start(new Do("Foe", number: 2));
        var foe = Foe(game, 1, 9);
        As(game, "Mawloc", "{2}{R}{G}");
        Turn(game, P1);
        Dies(game, foe);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Ghost_Ark_crewed_lets_your_artifact_creature_cards_be_unearthed_this_turn()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Ghost Ark", "{4}");
        var (bot, rock, ogre, theirs, other) = (Grave(game, Golem("Bot", 3, 3)), Grave(game, Thing("Rock", "{1}", "Artifact")), Grave(game, Creature("Ogre")), Grave(game, Golem("Theirs"), P1), Grave(game, Golem("Other")));
        Assert.False(Offered(game, bot, "{3}"));
        Use(game, it, "crew");
        Assert.Equal(("3/3 Flying", true), (Is(game, it), Tapped(game, mine)));
        Pool(game, "{3}");
        Assert.Equal("1,0,0,0", string.Join(",", new[] { bot, rock, ogre, theirs }.Select(x => Abilities(game, x).Count)));
        var late = Grave(game, Golem("Late"));
        Assert.False(Offered(game, late, "{3}"));
        Pay(game, bot, "{3}");
        Assert.Equal((Zone.Battlefield, "3/3 Haste"), (In(game, bot), Is(game, bot)));
        Go(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, bot));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Offered(game, other, "{3}"));
    }

    [Fact]
    public void Rose_Tyler_grows_as_she_attacks_by_each_suspended_card_and_other_permanent_with_time_on_it()
    {
        var game = Start();
        var it = Play(game, "Rose Tyler", "{1}{W}");
        var (mine, stone, foe) = (Mine(game), Stone(game), Foe(game));
        Mine(game);
        Count(game, mine, "time", 3);
        Count(game, stone, "time", 1);
        Count(game, foe, "time", 1);
        var waiting = Put(game, "Errant Ephemeron", P0, Zone.Exile);
        foreach (var id in new[] { waiting, Put(game, "Errant Ephemeron", P1, Zone.Exile), Put(game, Creature("Ox"), P0, Zone.Exile) }) game.Emit(new CountersChanged(id, "time", 2));
        Put(game, "Errant Ephemeron", P0, Zone.Exile);
        Assert.Equal("2/2", PT(game, it));
        Declare(game, it);
        Assert.Equal((3, "5/5"), (Counters(game, it, "time"), PT(game, it)));
        Strike(game);
        Fresh(game, it);
        Count(game, stone, "time", -1);
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal("7/7", PT(game, it));
    }

    [Fact]
    public void Illithid_Harvester_turns_tapped_creatures_face_down_as_horrors()
    {
        var game = Start(new Do("Ogre|Mine|Elk"));
        var (ogre, mine, elk) = (Foe(game, 4, 4, "Ogre", "Ogre", "{2}{R}", "Trample"), Mine(game, 1, 1), Foe(game, name: "Elk"));
        var token = Token(game, P1);
        var two = Put(game, "Delver of Secrets // Insectile Aberration", P1);
        Tire(game, ogre, mine, token, two);
        Count(game, ogre, "+1/+1", 1);
        var it = Play(game, "Illithid Harvester // Plant Tadpoles", "{4}{U}");
        Assert.Equal(("Delver of Secrets // Insectile Aberration,Mine,Ogre", "4/4 Blue Creature Horror"), (Offer(game, "target"), Looks(game, it)));
        Assert.Equal(("3/3 Colorless Creature Horror", "3/3", "2/2 Colorless Creature Horror", "2/2"), (Looks(game, ogre), Is(game, ogre), Looks(game, mine), PT(game, elk)));
        Assert.Equal((true, true, false), (game.State.Object(ogre).FaceDown, game.State.Object(mine).FaceDown, game.State.Object(two).FaceDown));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(("3/3 Colorless Creature Horror", P1), (Looks(game, ogre), Whose(game, ogre)));
    }

    [Fact]
    public void Illithid_Harvester_cannot_turn_a_two_faced_card_face_down()
    {
        var game = Start(new Do("Delver of Secrets // Insectile Aberration"));
        var two = Put(game, "Delver of Secrets // Insectile Aberration", P1);
        Tire(game, two);
        Play(game, "Illithid Harvester // Plant Tadpoles", "{4}{U}");
        Assert.Equal((false, "1/1 Blue Creature Human Wizard"), (game.State.Object(two).FaceDown, Looks(game, two)));
    }

    [Fact]
    public void Plant_Tadpoles_taps_X_creatures_past_their_next_untap_step_and_leaves_the_Harvester_to_cast()
    {
        var game = Start(new Do("A|B", number: 2));
        var (a, b, c, mine) = (Foe(game, name: "A"), Foe(game, name: "B"), Foe(game, name: "C"), Mine(game));
        var it = Held(game, "Illithid Harvester // Plant Tadpoles");
        Pool(game, "{2}{U}{U}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal(("TTUU", Zone.Exile, 0), (Turned(game, a, b, c, mine), In(game, it), game.P0().Pool.Total));
        Turn(game, P1, Step.Untap);
        Assert.Equal("TT", Turned(game, a, b));
        Turn(game, P0);
        Say(game, "", "none");
        As(game, it, "{4}{U}");
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P1, Step.Untap);
        Assert.Equal("UU", Turned(game, a, b));
    }

    [Theory]
    [InlineData(8, "Ox", 15)]
    [InlineData(8, "none", 17)]
    [InlineData(7, "Ox", 17)]
    public void Owlbear_Cub_calls_a_creature_into_the_attack_on_a_player_with_eight_lands(int lands, string wants, int life)
    {
        var game = Start(new Do(wants, yes: wants != "none"));
        for (var i = 0; i < lands; i++) Put(game, "Plains", P1);
        for (var i = 0; i < 9; i++) Tire(game, Put(game, "Forest"));
        var deck = Deck(game, "S1:1:Instant Forest Forest Ox:5 Forest Forest Forest Elk:2 Yak:1");
        var it = Play(game, "Owlbear Cub", "{2}{G}");
        Declare(game, it);
        var (came, looked) = (life == 15, lands == 8);
        Assert.Equal((came ? Zone.Battlefield : Zone.Library, came), (In(game, deck[3]), game.State.Object(deck[3]).Attacking));
        Assert.Equal(looked ? "Yak" : "S1", Tops(game, 1));
        if (came) Assert.Equal("Elk,Ox", Offer(game));
        if (came) Assert.Equal((true, "Elk,Forest,Forest,Forest,Forest,Forest,S1"), (Tapped(game, deck[3]), Bottoms(game, 7)));
        Strike(game);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData("Foe")]
    [InlineData("Plains")]
    public void The_Flood_of_Mars_turns_a_creature_into_itself_or_a_land_into_an_island_too(string target)
    {
        var game = Start(new Do(target));
        var (foe, land) = (Foe(game, 1, 1), Put(game, "Plains", P1));
        Stone(game, P1);
        var it = Play(game, "The Flood of Mars", "{2}{U}{U}");
        Assert.Equal("3/3 Islandwalk", Is(game, it));
        Declare(game, it);
        Assert.Equal("Foe,Plains", Offer(game));
        if (target == "Foe") Assert.Equal(("3/3 Blue Creature Alien Horror Zombie", "3/3 Islandwalk", 1, 0), (Looks(game, foe), Is(game, foe), Counters(game, foe, "flood"), Counters(game, land, "flood")));
        else Assert.Equal(("Colorless Basic Land Island Plains", 1, "UW"), ("Colorless Basic " + Looks(game, land)["Colorless ".Length..], Counters(game, land, "flood"), TapsFor(game, land)));
        Assert.Equal(target == "Foe" ? "The Flood of Mars" : "", Blocks(game, (foe, it)));
        Turn(game, P0);
        Assert.Equal(target == "Foe" ? "The Flood of Mars" : "Foe", Characteristics.AsCopied(game.State, game.State.Object(foe)).Card.Name);
    }

    [Theory]
    [InlineData(true, true, "Hand,Graveyard,Battlefield,Graveyard")]
    [InlineData(false, true, "Graveyard,Graveyard,Graveyard,Graveyard")]
    [InlineData(true, false, "Hand,Graveyard,Graveyard,Graveyard")]
    public void Neyam_Shai_Murad_trades_a_card_of_their_graveyard_for_the_one_of_yours_they_choose(bool yes, bool mine, string zones)
    {
        var game = Start(new Do("Theirs|Good", yes: yes), new Do("Bad"));
        var it = Play(game, "Neyam Shai Murad", "{2}{W}{B}");
        var (theirs, spell) = (Grave(game, "Forest", P1), Grave(game, Trick(name: "Spell"), P1));
        Say(game, "target", "Forest");
        var good = Grave(game, mine ? Creature("Good") : Trick(name: "Good"));
        var bad = mine ? Grave(game, Thing("Bad", "{1}", "Artifact")) : Grave(game, Trick(name: "Bad"));
        Fight(game, [it]);
        Assert.Equal((mine ? zones : "Hand,Graveyard,Graveyard,Graveyard", 17), (Zones(game, theirs, spell, bad, good), Life(game, P1)));
        if (yes && mine) Assert.Equal(P0, Whose(game, bad));
        Assert.Equal("Forest", Offer(game, "target"));
    }

    [Fact]
    public void Rory_Williams_waits_three_turns_and_leaves_a_clue()
    {
        var game = Start(new Do("P0|Amy Pond"));
        Top(game, "Amy Pond");
        var it = Held(game, "Rory Williams");
        foreach (var less in TooLittle("{W}{U}")) Assert.False(For(game, it, less));
        As(game, it, "{W}{U}");
        Assert.Equal((Zone.Exile, 3, "Colorless Artifact Clue"), (In(game, it), Counters(game, it, "time"), Made(game)));
        for (var left = 2; left > 0; left--)
        {
            Turn(game, P1, Step.Upkeep);
            Turn(game, P0, Step.Upkeep);
            Assert.Equal((Zone.Exile, left), (In(game, it), Counters(game, it, "time")));
        }
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, "3/3 FirstStrike,Haste,Lifelink", 1, "Amy Pond"), (In(game, it), Is(game, it), Tokens(game).Count, HandOf(game)));
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Necron_Monolith_makes_a_warrior_for_each_creature_card_it_mills_as_it_attacks()
    {
        var game = Start(new Do("Big"));
        var (big, weak) = (Mine(game, 4, 4, "Big"), Mine(game, 3, 3, "Weak"));
        Tire(game, big);
        Deck(game, "Ox:1 Rune:1:Instant Bot:1:Artifact+Creature Elk:1");
        var it = Play(game, "Necron Monolith", "{7}");
        Assert.False(Offered(game, it, "", "crew"));
        Fresh(game, big);
        Tire(game, weak);
        Use(game, it, "crew");
        Assert.Equal(("7/7 Flying,Indestructible", "T"), (Is(game, it), Turned(game, big)));
        Declare(game, it);
        Assert.Equal(("2/2 Black Artifact Creature Necron Warrior, 2/2 Black Artifact Creature Necron Warrior", "Bot,Ox,Rune", "Elk"), (Made(game), GraveOf(game), Tops(game, 1)));
    }

    [Theory]
    [InlineData(false, 2, "22:20", "26:20", 6)]
    [InlineData(true, 0, "22:18", "26:14", 0)]
    public void Craig_Boone_shoots_a_creature_unless_its_controller_takes_the_damage(bool takes, int damage, string lives, string later, int total)
    {
        var game = Start(new Do("Foe"), new Do(yes: takes));
        var (a, b, foe) = (Mine(game, 0, 1, "A"), Mine(game, 0, 1, "B"), Foe(game, 1, 9));
        var it = Play(game, "Craig Boone, Novac Guard", "{1}{R}{W}");
        Assert.Equal("3/3 Lifelink,Reach", Is(game, it));
        Declare(game, a);
        Assert.Equal(0, Counters(game, it, "quest"));
        Strike(game);
        Fresh(game, a);
        Declare(game, a, b);
        Assert.Equal((2, damage, lives), (Counters(game, it, "quest"), Damage(game, foe), Lives(game)));
        Strike(game);
        Fresh(game, a, b);
        Declare(game, a, b);
        Assert.Equal((4, total, later), (Counters(game, it, "quest"), Damage(game, foe), Lives(game)));
    }

    [Fact]
    public void Lunar_Hatchling_fetches_a_basic_land_or_escapes_for_a_land_and_five_cards()
    {
        var game = Start(new Do("Island|Plains"));
        Assert.Equal("6/6 Flying,Trample", Is(game, Play(game, "Lunar Hatchling", "{4}{G}{U}")));
        Top(game, "Island");
        var it = Held(game, "Lunar Hatchling");
        Pay(game, it, "{2}");
        Assert.Equal(("Island", Zone.Graveyard, true), (HandOf(game), In(game, it), Shuffled(game)));
        var fodder = Enumerable.Range(0, 5).Select(x => Grave(game, Trick(name: "T" + x))).ToArray();
        Assert.False(For(game, it, "{4}{G}{U}"));
        var land = Put(game, "Plains");
        Tire(game, land);
        foreach (var less in TooLittle("{4}{G}{U}")) Assert.False(For(game, it, less));
        game.MoveToZone(fodder[0], Zone.Hand);
        Assert.False(For(game, it, "{4}{G}{U}"));
        game.MoveToZone(fodder[0], Zone.Graveyard);
        As(game, it, "{4}{G}{U}", "with escape");
        Assert.Equal(("Exile,Exile,Exile,Exile,Exile", Zone.Exile, "6/6 Flying,Trample"), (Zones(game, fodder), In(game, land), Is(game, it)));
    }

    [Fact]
    public void Nethergoyf_counts_the_card_types_in_your_graveyard()
    {
        var game = Start();
        var it = Play(game, "Nethergoyf", "{B}");
        Assert.Equal("0/1", PT(game, it));
        Grave(game, Golem());
        Grave(game, "Forest");
        Grave(game, "Forest");
        Grave(game, Trick(type: "Sorcery"), P1);
        Assert.Equal("3/4", PT(game, it));
    }

    [Theory]
    [InlineData("Golem|Forest|T", true)]
    [InlineData("Golem|Forest|Bear", false)]
    public void Nethergoyf_escapes_for_other_cards_with_four_types_among_them(string cards, bool may)
    {
        var game = Start(new Do(cards));
        var fodder = cards.Split('|').Select(x => Grave(game, x == "Golem" ? Golem() : x == "Forest" ? Named(x) : x == "T" ? Trick(name: "T") : Creature(x))).ToArray();
        var it = Grave(game, "Nethergoyf");
        Grave(game, Trick(), P1);
        Assert.Equal(may, For(game, it, "{2}{B}"));
        if (!may) return;
        foreach (var less in TooLittle("{2}{B}")) Assert.False(For(game, it, less));
        As(game, it, "{2}{B}", "with escape");
        Assert.Equal(("Exile,Exile,Exile", Zone.Battlefield, "0/1"), (Zones(game, fodder), In(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData("", "{7}{G}")]
    [InlineData("Forest Forest Island Evolving Wilds", "{5}{G}")]
    [InlineData("Plains Island Swamp Mountain Forest", "{2}{G}")]
    public void Llanowar_Greenwidow_returns_tapped_for_less_by_domain_and_is_exiled_when_it_leaves(string lands, string cost)
    {
        var game = Start();
        foreach (var land in lands.Replace("Evolving Wilds", "Evolving_Wilds").Split(' ', StringSplitOptions.RemoveEmptyEntries)) Tire(game, Put(game, land.Replace('_', ' ')));
        Put(game, "Mountain", P1);
        var it = Play(game, "Llanowar Greenwidow", "{2}{G}");
        Assert.Equal("4/3 Reach,Trample", Is(game, it));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Pay(game, it, cost);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData(false, "{4}")]
    [InlineData(true, "{5}{G}")]
    public void White_Tiger_powers_up_once_for_less_in_the_turn_she_came(bool late, string cost)
    {
        var game = Start();
        var it = Play(game, "White Tiger, Ava Ayala", "{1}{G}");
        if (late) Turn(game, P1);
        Pay(game, it, cost);
        var god = Assert.Single(Tokens(game));
        Assert.Equal(("3/3", "4/4 Green Creature Cat God", "The Tiger God", true), (PT(game, it), Looks(game, god.Id), god.Card.Name, god.Card.Supertypes.Contains("Legendary")));
        Assert.False(Offered(game, it, "{5}{G}"));
        Turn(game, P0);
        Assert.False(Offered(game, it, "{5}{G}"));
        var (a, b) = (Foe(game, name: "A"), Foe(game, name: "B"));
        Declare(game, god.Id, it);
        Assert.NotEqual("A,B", Blocks(game, (a, god.Id), (b, god.Id)));
    }

    [Fact]
    public void Urianger_Augurelt_draws_arcana_plays_them_for_less_and_gains_life()
    {
        var game = Start();
        var it = Play(game, "Urianger Augurelt", "{W}{U}");
        var deck = Deck(game, "Ox:3 Forest Elk:5 Yak:4");
        foreach (var n in new[] { 0, 1, 2 })
        {
            Pay(game, it, "{T}", "look");
            Assert.Equal((Zone.Exile, true, true, false), (In(game, deck[n]), game.State.Object(deck[n]).FaceDown, game.State.Object(deck[n]).IsKnownTo(P0), game.State.Object(deck[n]).IsKnownTo(P1)));
            Fresh(game, it);
        }
        Say(game, "", "no");
        Pay(game, it, "{T}", "look");
        Assert.Equal(Zone.Library, In(game, deck[3]));
        Fresh(game, it);
        Assert.False(Playable(game, deck[0], "{3}") || Playable(game, deck[1]));
        Pay(game, it, "{T}", "play");
        Assert.False(Playable(game, deck[0], ""));
        As(game, deck[0], "{1}");
        Assert.Equal((Zone.Battlefield, 22), (In(game, deck[0]), Life(game)));
        Land(game, deck[1]);
        Assert.Equal((Zone.Battlefield, 24), (In(game, deck[1]), Life(game)));
        Tire(game, deck[1]);
        Assert.False(For(game, Held(game, Creature("Hand", cost: "{2}")), "{1}"));
        Spell(game, "{1}");
        Assert.Equal(24, Life(game));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Playable(game, deck[2], "{5}"));
    }

    [Theory]
    [InlineData("Stone|Foe|Charm", 2, "Graveyard,Graveyard,Graveyard", 9)]
    [InlineData("Foe", 2, "Battlefield,Graveyard,Battlefield", 4)]
    [InlineData("Stone|Foe|Charm", 1, "Graveyard,Graveyard,Graveyard", 0)]
    public void Convert_to_Slime_makes_an_ooze_of_what_it_destroyed_at_delirium(string targets, int types, string zones, int size)
    {
        var game = Start();
        Say(game, "", targets);
        var (stone, foe, charm) = (Put(game, Thing("Stone", "{3}", "Artifact"), P1), Foe(game, cost: "{3}{G}"), Charm(game, P1));
        var (other, mine) = (Stone(game, P1, "Other"), Mine(game));
        Grave(game, Golem());
        if (types == 2) Grave(game, "Forest");
        Grave(game, Trick(type: "Sorcery"));
        Play(game, "Convert to Slime", "{3}{B}{G}");
        Assert.Equal((zones, "Battlefield,Battlefield"), (Zones(game, stone, foe, charm), Zones(game, other, mine)));
        Assert.Equal(size == 0 ? "" : $"{size}/{size} Green Creature Ooze", Made(game));
    }

    [Theory]
    [InlineData("{R}", Zone.Battlefield)]
    [InlineData("{2}{R}", Zone.Graveyard)]
    public void Ghyrson_Starn_has_a_ward_of_two(string mana, Zone zone)
    {
        var game = Start(second: new Do("Ghyrson Starn, Kelermorph"));
        var it = Put(game, "Ghyrson Starn, Kelermorph");
        As(game, Held(game, "Shock", P1), mana, by: P1, settle: false, left: mana == "{R}" ? 0 : 2);
        Settle(game);
        Assert.Equal(zone, In(game, it));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Minas_Tirith_sibling_of_Windbrisk_Heights_draws_after_an_attack_by_two_different_creatures(int attackers, bool may)
    {
        var game = Start();
        var it = Put(game, "Minas Tirith");
        Fresh(game, it);
        var all = Enumerable.Range(0, attackers).Select(x => Mine(game, name: "A" + x)).ToArray();
        Fight(game, all);
        Fresh(game, all);
        Fight(game, [all[0]]);
        Assert.Equal(may, Offered(game, it, "{1}{W}", "draw"));
    }

    [Theory]
    [InlineData("Delver of Secrets // Insectile Aberration", "1/1 Blue Creature Human Wizard", false)]
    [InlineData("Kazandu Mammoth // Kazandu Valley", "3/3 Green Creature Elephant", false)]
    [InlineData("Serra Angel", "2/2 Colorless Artifact Creature Cyberman", true)]
    public void Cyber_Conversion_sibling_of_Illithid_Harvester_turns_no_double_faced_card(string card, string looks, bool down)
    {
        var game = Start(new Do(card));
        var foe = Put(game, card, P1);
        Cast(game, "Cyber Conversion");
        Assert.Equal((down, looks), (game.State.Object(foe).FaceDown, Looks(game, foe)));
    }

    [Fact]
    public void Ixidron_sibling_of_Illithid_Harvester_turns_no_double_faced_card()
    {
        var game = Start();
        var (two, one) = (Put(game, "Delver of Secrets // Insectile Aberration", P1), Put(game, "Serra Angel", P1));
        var it = Play(game, "Ixidron", "{3}{U}{U}");
        Assert.Equal(("1/1 Blue Creature Human Wizard", "2/2 Colorless Creature", "1/1"), (Looks(game, two), Looks(game, one), PT(game, it)));
    }

    [Fact]
    public void Kodama_of_the_Center_Tree_counts_the_spirits_that_died_with_it()
    {
        var game = Start(new Do("Kami"));
        var spirits = Enumerable.Range(0, 2).Select(x => Mine(game, name: "S" + x, type: "Spirit", cost: "{6}")).ToArray();
        var it = Put(game, "Kodama of the Center Tree");
        var kami = Grave(game, Body("Kami", type: "Spirit", cost: "{3}"));
        Cast(game, "Wrath of God");
        Assert.Equal("Graveyard,Graveyard,Graveyard,Hand", Zones(game, [.. spirits, it, kami]));
    }

    [Fact]
    public void Cyber_Conversion_lasts_while_the_creature_is_face_down()
    {
        var game = Start(new Do("Mischievous Quanar"));
        var it = Put(game, "Mischievous Quanar");
        Cast(game, "Cyber Conversion");
        Assert.Equal("2/2 Colorless Artifact Creature Cyberman", Looks(game, it));
        game.TurnUp(it, pay: false);
        Settle(game);
        Assert.Equal("3/3 Blue Creature Beast", Looks(game, it));
    }

    [Fact]
    public void Yedora_sibling_of_Cyber_Conversion_makes_a_forest_only_while_it_is_face_down()
    {
        var game = Start(new Do("Serra Angel"));
        Put(game, "Yedora, Grave Gardener");
        var it = Put(game, "Serra Angel");
        Cast(game, "Murder");
        Settle(game);
        Assert.Equal((true, "Colorless Land Forest"), (game.State.Object(it).FaceDown, Looks(game, it)));
        game.TurnUp(it, pay: false);
        Settle(game);
        Assert.Equal("4/4 White Creature Angel", Looks(game, it));
    }

    [Fact]
    public void Cybership_sibling_of_Cyber_Conversion_makes_cybermen_only_while_they_are_face_down()
    {
        var game = Start();
        var it = Put(game, "Cybership");
        Mine(game, 4, 4);
        Fresh(game, it);
        Deck(game, "Ox:3 Bear:2 S:3", P1);
        Use(game, it, "crew");
        Fight(game, [it]);
        var mask = game.State.Battlefield.Where(x => x.FaceDown).ToList();
        Assert.Equal(2, mask.Count);
        Assert.All(mask, x => Assert.Equal((P0, "2/2 Colorless Artifact Creature Cyberman"), (x.Controller, Looks(game, x.Id))));
        game.TurnUp(mask[0].Id, pay: false);
        Settle(game);
        Assert.Equal(["2/2 Colorless Artifact Creature Cyberman", "2/2 Colorless Creature Bear"], mask.Select(x => Looks(game, x.Id)).Order());
    }
}
