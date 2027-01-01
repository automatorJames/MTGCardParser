using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 107: the planeswalkers whose loyalty abilities have a shape no other test shows.</summary>
public sealed class Parcel107Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        public readonly Dictionary<string, string> Picks = [];

        /// <summary>The planeswalker that what attacks is sent at, if not the player.</summary>
        public ObjectId? At;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseAttackers declared && At is { } walker)
                return new DecisionResponse(Attacks: [.. declared.Candidates.Where(x => rest.Attacking?.Contains(x) != false).Select(x => (x, TargetRef.Of(walker)))]);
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

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    /// <summary>The colored and colorless mana in the pool now, as symbols.</summary>
    static string Pooled(Game game, PlayerId? of = null)
    {
        var pool = game.State.Player(of ?? P0).Pool;
        return string.Concat(Colors.All.Select(x => new string(ManaCost.Symbol(x)[0], pool.Colored.GetValueOrDefault(x)))) + new string('C', pool.Total - Colors.All.Sum(x => pool.Colored.GetValueOrDefault(x)));
    }

    static ObjectId Token(Game game, PlayerId? of = null, string name = "Tok", string cost = "", int power = 1, int toughness = 1) => Put(game, Body(name, power, toughness, "Goblin", cost) with { IsToken = true }, of ?? P0);

    /// <summary>The names of a player's permanents.</summary>
    static string Board(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Card.Name).Order());

    static bool Shuffled(Game game, PlayerId? of = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (of ?? P0) && x.EffectOf is not null);

    static string Topmost(Game game, PlayerId? of = null) => game.State.Object(game.State.Player(of ?? P0).Library[0]).Card.Name;

    /// <summary>The names every choice of objects has offered so far, one list a choice.</summary>
    static List<string> Offers(Game game, PlayerId? who = null) => [.. Of(game, who).Asked.OfType<ChooseTargets>().Select(x => string.Join(",", x.Candidates.Select(y => Name(game.State, y)).Order()))];

    static CardDefinition Legend(string name, string cost, int power = 2, int toughness = 2, string type = "Bear") => Body(name, power, toughness, type, cost) with { Supertypes = ["Legendary"] };

    static ObjectId Exiled(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Exile);

    static int Loyalty(Game game, ObjectId walker) => Counters(game, walker, "loyalty");

    static ObjectId Walker(Game game, string name, int loyalty, PlayerId? owner = null)
    {
        var id = Put(game, name, owner);
        game.Emit(new CountersChanged(id, "loyalty", loyalty - Loyalty(game, id)));
        Settle(game);
        return id;
    }

    /// <summary>What is offered of a planeswalker's loyalty abilities, for no mana, by label ("[-2]") and words.</summary>
    static List<ActivateAbility> Ways(Game game, ObjectId walker, string label = "[", string text = "", PlayerId? by = null)
    {
        Pool(game, "", by);
        return [.. Abilities(game, walker, by).Where(x => x.Text.Replace('−', '-').StartsWith(label, StringComparison.OrdinalIgnoreCase) && x.Text.Contains(text, StringComparison.OrdinalIgnoreCase))];
    }

    /// <summary>Activates a loyalty ability once its loyalty is <paramref name="with"/>, in a new turn of its player if one was used, and sees that the cost is paid at once.</summary>
    static void Loyal(Game game, ObjectId walker, string label, int with = 0, string text = "", bool settle = true, int x = 0)
    {
        if (with > 0) game.Emit(new CountersChanged(walker, "loyalty", with - Loyalty(game, walker)));
        if (Ways(game, walker).Count == 0) Turn(game, P0);
        var before = Loyalty(game, walker);
        if (x > 0) Say(game, "Choose X", x.ToString());
        game.Take(Ways(game, walker, label, text).First(), P0);
        Of(game).Picks.Remove("Choose X");
        Assert.Equal(before + (x > 0 ? -x : int.Parse(label.Trim('[', ']', '+'))), Loyalty(game, walker));
        if (settle) Settle(game);
    }

    static ObjectId Emblem(Game game, PlayerId? of = null) => Assert.Single(game.State.Emblems, x => x.Controller == (of ?? P0)).Id;

    [Theory]
    [InlineData("P1", "Foe", "")]
    [InlineData("P0", "", "Mine")]
    public void Rowan_Kenrith_makes_the_creatures_of_the_target_player_attack_in_their_next_turn(string whom, string theirs, string yours)
    {
        var game = Start(new Do(whom));
        var it = Play(game, "Rowan Kenrith", "{4}{R}{R}");
        Mine(game);
        Foe(game);
        Loyal(game, it, "[+2]");
        Assert.Equal(6, Loyalty(game, it));
        Turn(game, P1);
        Assert.Equal(theirs, Declare(game));
        Turn(game, P0);
        Assert.Equal(yours, Declare(game));
        Turn(game, P1);
        Assert.Equal("", Declare(game));
        Turn(game, P0);
        Assert.Equal("", Declare(game));
    }

    [Theory]
    [InlineData("P1", "3,0,0")]
    [InlineData("P0", "0,0,3")]
    public void Rowan_Kenrith_burns_the_tapped_creatures_of_the_target_player(string whom, string damage)
    {
        var game = Start(new Do(whom));
        var it = Walker(game, "Rowan Kenrith", 4);
        var (tapped, ready, mine) = (Foe(game, 2, 4), Foe(game, 2, 4), Mine(game, 2, 4));
        Tire(game, tapped, mine);
        Loyal(game, it, "[-2]");
        Assert.Equal(damage, string.Join(",", new[] { tapped, ready, mine }.Select(x => Damage(game, x))));
    }

    [Theory]
    [InlineData("P0", "20:18", "19:18")]
    [InlineData("P1", "20:19", "18:19")]
    public void Rowan_Kenriths_emblem_copies_the_activated_abilities_of_the_player_who_has_it(string whom, string first, string second)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Walker(game, "Rowan Kenrith", 8);
        var (pinger, elf, theirs) = (Put(game, "Prodigal Pyromancer"), Put(game, "Llanowar Elves"), Put(game, "Prodigal Pyromancer", P1));
        Say(game, "", whom);
        Loyal(game, it, "[-8]");
        Emblem(game, whom == "P0" ? P0 : P1);
        Say(game, "", "P1");
        Use(game, pinger);
        Assert.Equal(first, Lives(game));
        Use(game, theirs, by: P1);
        Assert.Equal(second, Lives(game));
        Assert.Equal("G", Makes(game, elf));
    }

    [Theory]
    [InlineData("Rowan Kenrith", "Will Kenrith", "{4}{R}{R}", "P0")]
    [InlineData("Rowan Kenrith", "Will Kenrith", "{4}{R}{R}", "P1")]
    [InlineData("Will Kenrith", "Rowan Kenrith", "{4}{U}{U}", "P0")]
    public void Rowan_Kenrith_and_Will_Kenrith_let_a_player_find_the_other(string name, string partner, string cost, string whom)
    {
        var game = Start(new Do(whom + "|" + partner), new Do(partner));
        var (ours, yours) = (Put(game, partner, P0, Zone.Library), Put(game, partner, P1, Zone.Library));
        Play(game, name, cost);
        Assert.Equal(whom == "P0" ? "Hand,Library" : "Library,Hand", Zones(game, ours, yours));
    }

    [Fact]
    public void Will_Kenrith_makes_two_creatures_0_3_without_abilities_until_your_next_turn()
    {
        var game = Start(new Do("Serra Angel|Mine"));
        var it = Play(game, "Will Kenrith", "{4}{U}{U}");
        var (angel, mine, foe) = (Put(game, "Serra Angel", P1), Mine(game, 3, 1, keywords: "Trample"), Foe(game));
        Count(game, mine, "+1/+1", 1);
        Loyal(game, it, "[+2]");
        Assert.Equal(("0/3; 1/4; 2/2", 6), (Is(game, angel, mine, foe), Loyalty(game, it)));
        Turn(game, P1);
        Assert.Equal("0/3; 1/4; 2/2", Is(game, angel, mine, foe));
        Turn(game, P0);
        Assert.Equal("4/4 Flying,Vigilance; 4/2 Trample; 2/2", Is(game, angel, mine, foe));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("P1")]
    public void Will_Kenrith_draws_two_for_a_player_whose_spells_of_three_kinds_cost_two_less_until_your_next_turn(string whom)
    {
        var (who, other) = whom == "P0" ? (P0, P1) : (P1, P0);
        var game = Start(new Do(whom));
        var it = Walker(game, "Will Kenrith", 4);
        var cards = new[] { Trick("{3}{U}", "Instant"), Trick("{3}{U}"), Thing("Walker", "{3}{U}", "Planeswalker"), Body("Ox", cost: "{3}{U}"), Thing("Rock", "{3}{U}", "Artifact") };
        var (held, others) = (cards.Select(x => Held(game, x, who)).ToArray(), Held(game, cards[0], other));
        Loyal(game, it, "[-2]");
        Assert.Equal(("2-0", "0-0"), (Flow(game, who), Flow(game, other)));
        string Cheap() => string.Join(",", held.Select(x => For(game, x, "{1}{U}", by: who) ? "1" : "0"));
        if (who == P1) { Assert.True(For(game, held[0], "{1}{U}", by: P1)); Turn(game, P1); }
        Assert.Equal(("1,1,1,0,0", false), (Cheap(), For(game, others, "{1}{U}", by: other)));
        Assert.False(For(game, held[0], "{U}", by: who));
        if (who == P0) { Turn(game, P1); Assert.True(For(game, held[0], "{1}{U}")); }
        Turn(game, P0);
        Assert.False(For(game, held[0], "{1}{U}", by: who));
    }

    [Fact]
    public void Will_Kenriths_emblem_copies_each_instant_and_sorcery_you_cast()
    {
        var game = Start(new Do("P0"), new Do("P0"));
        var it = Walker(game, "Will Kenrith", 8);
        Loyal(game, it, "[-8]");
        Emblem(game);
        Say(game, "", "P1");
        As(game, "Shock", "{R}");
        Assert.Equal("20:16", Lives(game));
        As(game, "Lava Spike", "{R}");
        Assert.Equal("20:10", Lives(game));
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal("18:10", Lives(game));
        As(game, Body("Ox"), "{1}{G}");
        Assert.Equal(1, On(game, "Ox"));
    }

    [Theory]
    [InlineData("Mine", "3/3 Indestructible")]
    [InlineData("nobody", "2/2")]
    public void Basri_Ket_strengthens_up_to_one_creature(string wants, string becomes)
    {
        var game = Start(new Do(wants, few: wants == "nobody"));
        var it = Play(game, "Basri Ket", "{1}{W}{W}");
        var mine = Mine(game);
        if (wants == "nobody") Say(game, "", "");
        Loyal(game, it, "[+1]");
        Assert.Equal((becomes, 4), (Is(game, mine), Loyalty(game, it)));
        Turn(game, P1);
        Assert.Equal(wants == "Mine" ? "3/3" : "2/2", Is(game, mine));
    }

    [Fact]
    public void Basri_Ket_adds_an_attacking_Soldier_for_each_nontoken_attacker_this_turn()
    {
        var game = Start();
        var it = Walker(game, "Basri Ket", 3);
        var (one, two, token) = (Mine(game), Mine(game), Token(game));
        Loyal(game, it, "[-2]");
        Declare(game, one, two, token);
        var made = Tokens(game).Where(x => x.Id != token).ToList();
        Assert.Equal(("1/1 White Creature Soldier,1/1 White Creature Soldier", "TT", true), (string.Join(",", made.Select(x => Looks(game, x.Id))), Turned(game, [.. made.Select(x => x.Id)]), made.All(x => x.Attacking)));
        Strike(game);
        Assert.Equal(13, Life(game, P1));
        Tire(game);
        game.Emit(new Untapped(one));
        game.Emit(new Untapped(token));
        Declare(game, token);
        Assert.Equal(3, Tokens(game).Count);
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(token));
        Declare(game, one);
        Assert.Equal(4, Tokens(game).Count);
        Turn(game, P0, Step.Untap);
        Declare(game, one, two);
        Assert.Equal(4, Tokens(game).Count);
    }

    [Fact]
    public void Basri_Kets_emblem_makes_a_Soldier_and_strengthens_all_at_your_combat()
    {
        var game = Start();
        var it = Walker(game, "Basri Ket", 6);
        var (mine, foe) = (Mine(game), Foe(game));
        Loyal(game, it, "[-6]");
        Emblem(game);
        Turn(game, P1, Step.BeginCombat);
        Assert.Empty(Tokens(game));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(("2/2 White Creature Soldier", "3/3", "2/2"), (Made(game), PT(game, mine), PT(game, foe)));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(("2/2 White Creature Soldier, 3/3 White Creature Soldier", "4/4"), (Made(game), PT(game, mine)));
    }

    [Fact]
    public void Tyvar_Kell_gives_Elves_black_mana_and_strengthens_and_untaps_one()
    {
        var game = Start(new Do("Elf"));
        var it = Play(game, "Tyvar Kell", "{2}{G}{G}");
        var (elf, bear, foe) = (Mine(game, name: "Elf", type: "Elf"), Mine(game), Foe(game, type: "Elf"));
        Assert.Equal(("B", "", ""), (TapsFor(game, elf), TapsFor(game, bear), TapsFor(game, foe)));
        Tire(game, elf);
        Loyal(game, it, "[+1]");
        Assert.Equal(("3/3 Deathtouch", "U", "Elf,Foe", 4), (Is(game, elf), Turned(game, elf), Offer(game), Loyalty(game, it)));
        Loyal(game, it, "[0]");
        Assert.Equal(("3/3", "1/1 Green Creature Elf Warrior"), (Is(game, elf), Made(game)));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("B", TapsFor(game, Tokens(game)[0].Id));
    }

    [Fact]
    public void Tyvar_Kells_emblem_hastens_each_Elf_cast_and_draws_two()
    {
        var game = Start();
        var it = Walker(game, "Tyvar Kell", 6);
        Loyal(game, it, "[-6]");
        Emblem(game);
        var elf = As(game, Body("Elf", type: "Elf"), "{1}{G}");
        Assert.Equal(("2/2 Haste", 2), (Is(game, elf), Hand(game)));
        var bear = As(game, Body("Ox"), "{1}{G}");
        Assert.Equal(("2/2", 2), (Is(game, bear), Hand(game)));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, elf));
        As(game, Body("Elf", type: "Elf"), "{1}{G}", by: P1);
        Assert.Equal((2, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Jaya_Fiery_Negotiator_makes_a_Monk_with_prowess()
    {
        var game = Start();
        var it = Play(game, "Jaya, Fiery Negotiator", "{2}{R}{R}");
        Loyal(game, it, "[+1]");
        var monk = Tokens(game).Single().Id;
        Assert.Equal(("1/1 Red Creature Monk", 5), (Looks(game, monk), Loyalty(game, it)));
        Spell(game, "{1}");
        Assert.Equal("2/2", PT(game, monk));
    }

    [Theory]
    [InlineData("Ox", "0,1,0")]
    [InlineData("Forest", "1,0,0")]
    public void Jaya_Fiery_Negotiator_lets_you_play_one_of_two_exiled_cards_this_turn(string wants, string open)
    {
        var game = Start(new Do(wants));
        var it = Walker(game, "Jaya, Fiery Negotiator", 4);
        var cards = Deck(game, "Forest Ox:2 Hound:3");
        Loyal(game, it, "[-1]");
        Assert.Equal(("Exile,Exile,Library", "Forest,Ox"), (Zones(game, cards), Offer(game)));
        string Open() => string.Join(",", cards.Select(x => CanCast(game, x) ? "1" : "0"));
        Assert.Equal(open, Open());
        Assert.False(CanCast(game, cards[wants == "Ox" ? 1 : 0], P1));
        Turn(game, P0);
        Assert.Equal("0,0,0", Open());
    }

    [Fact]
    public void Jaya_Fiery_Negotiator_burns_the_chosen_creature_each_time_you_attack_this_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Walker(game, "Jaya, Fiery Negotiator", 4);
        var (foe, other, one, two) = (Foe(game, 2, 9), Foe(game, 2, 9, "Other"), Mine(game), Mine(game));
        Loyal(game, it, "[-2]");
        Assert.Equal(0, Damage(game, foe));
        Declare(game, one, two);
        Assert.Equal((2, 0), (Damage(game, foe), Damage(game, other)));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(one));
        Declare(game, one);
        Assert.Equal(3, Damage(game, foe));
        Turn(game, P0, Step.Untap);
        Declare(game, one, two);
        Assert.Equal(0, Damage(game, foe));
    }

    [Fact]
    public void Jaya_Fiery_Negotiators_emblem_copies_red_instants_and_sorceries_twice()
    {
        var game = Start(new Do("P1"));
        var it = Walker(game, "Jaya, Fiery Negotiator", 8);
        Loyal(game, it, "[-8]");
        Emblem(game);
        As(game, "Shock", "{R}");
        Assert.Equal(14, Life(game, P1));
        As(game, "Psionic Blast", "{2}{U}");
        Assert.Equal("18:10", Lives(game));
        As(game, Body("Ox", cost: "{R}"), "{R}");
        Assert.Equal(1, On(game, "Ox"));
    }

    [Fact]
    public void Chandra_Flameshaper_adds_three_red_and_lets_you_play_one_of_three_exiled_cards()
    {
        var game = Start(new Do("Ox"));
        var it = Play(game, "Chandra, Flameshaper", "{5}{R}{R}");
        var cards = Deck(game, "Forest Ox:3 Hound:3 Cat:1");
        Loyal(game, it, "[+2]");
        Assert.Equal(("RRR", "Exile,Exile,Exile,Library", "Forest,Hound,Ox", 8), (Pooled(game), Zones(game, cards), Offer(game), Loyalty(game, it)));
        Assert.Equal("0,1,0,0", string.Join(",", cards.Select(x => CanCast(game, x) ? "1" : "0")));
        Turn(game, P0);
        Assert.False(CanCast(game, cards[1]));
    }

    [Fact]
    public void Chandra_Flameshaper_copies_your_creature_with_haste_until_the_end_step()
    {
        var game = Start(new Do("Serra Angel"));
        var it = Walker(game, "Chandra, Flameshaper", 6);
        var (angel, foe) = (Put(game, "Serra Angel"), Foe(game));
        Loyal(game, it, "[+1]");
        var copy = Tokens(game).Single();
        Assert.Equal(("Serra Angel", "4/4 Flying,Haste,Vigilance", "Serra Angel", 7), (copy.Card.Name, Is(game, copy.Id), Offer(game), Loyalty(game, it)));
        Go(game, Step.End);
        Assert.Equal((0, Zone.Battlefield, Zone.Battlefield), (Tokens(game).Count, In(game, angel), In(game, foe)));
    }

    [Fact]
    public void Chandra_Flameshaper_divides_eight_damage_among_creatures_and_planeswalkers()
    {
        var game = Start(new Do("Foe|Jace Beleren"));
        var it = Walker(game, "Chandra, Flameshaper", 6);
        var (foe, mine, jace) = (Foe(game, 2, 9), Mine(game), Walker(game, "Jace Beleren", 5, P1));
        Say(game, "how much", "6");
        Loyal(game, it, "[-4]");
        Assert.Equal((6, 3, 0, "20:20"), (Damage(game, foe), Loyalty(game, jace), Damage(game, mine), Lives(game)));
        Assert.Equal("Chandra, Flameshaper,Foe,Jace Beleren,Mine", Offer(game));
    }

    [Theory]
    [InlineData("Ox", "Hand,Exile")]
    [InlineData("Hound", "Exile,Hand")]
    public void Karn_Scion_of_Urza_takes_the_card_the_opponent_chooses_and_later_the_other(string wants, string zones)
    {
        var game = Start(null, new Do(wants));
        var it = Play(game, "Karn, Scion of Urza", "{4}");
        var cards = Deck(game, "Ox:2 Hound:3");
        Loyal(game, it, "[+1]");
        var other = cards[wants == "Ox" ? 1 : 0];
        Assert.Equal((zones, 1, 6), (Zones(game, cards), Counters(game, other, "silver"), Loyalty(game, it)));
        var (plain, theirs) = (Exiled(game, Trick(name: "Plain")), Exiled(game, Trick(name: "Theirs"), P1));
        game.Emit(new CountersChanged(theirs, "silver", 1));
        Loyal(game, it, "[-1]");
        Assert.Equal(("Hand,Hand", "Exile,Exile"), (Zones(game, cards), Zones(game, plain, theirs)));
    }

    [Fact]
    public void Karn_Scion_of_Urza_makes_a_Construct_that_counts_your_artifacts()
    {
        var game = Start();
        var it = Walker(game, "Karn, Scion of Urza", 5);
        Stone(game, P1);
        Loyal(game, it, "[-2]");
        var construct = Tokens(game).Single().Id;
        Assert.Equal("1/1 Colorless Artifact Creature Construct", Looks(game, construct));
        var stone = Stone(game);
        Assert.Equal("2/2", PT(game, construct));
        Dies(game, stone);
        Assert.Equal("1/1", PT(game, construct));
    }

    [Fact]
    public void Mordenkainen_draws_two_and_puts_one_on_the_bottom()
    {
        var game = Start(new Do("Junk"));
        var it = Play(game, "Mordenkainen", "{4}{U}{U}");
        Junk(game);
        Deck(game, "Ox:2 Hound:3");
        Loyal(game, it, "[+2]");
        Assert.Equal(("Hound,Ox", "Junk", 7), (HandOf(game), Bottoms(game, 1), Loyalty(game, it)));
    }

    [Fact]
    public void Mordenkainens_Dog_is_twice_as_large_as_your_hand()
    {
        var game = Start();
        var it = Walker(game, "Mordenkainen", 5);
        var held = Junk(game);
        Junk(game);
        Junk(game, P1);
        Loyal(game, it, "[-2]");
        var dog = Tokens(game).Single().Id;
        Assert.Equal("4/4 Blue Creature Dog Illusion", Looks(game, dog));
        Draws(game, 1);
        Assert.Equal("6/6", PT(game, dog));
        Dies(game, held);
        Assert.Equal("4/4", PT(game, dog));
    }

    [Fact]
    public void Mordenkainen_exchanges_hand_and_library_for_good()
    {
        var game = Start();
        var it = Walker(game, "Mordenkainen", 10);
        Junk(game);
        Junk(game, name: "Second");
        Loyal(game, it, "[-10]");
        Emblem(game);
        Assert.Equal((40, 2, "Junk,Second", true), (Hand(game), Library(game), Bottoms(game, 2), Shuffled(game)));
        Turn(game, P1);
        Assert.Equal(40, Hand(game));
    }

    [Theory]
    [InlineData(1, "Graveyard")]
    [InlineData(2, "Battlefield")]
    public void Vraska_the_Unseen_destroys_what_hurts_her_in_combat_until_your_next_turn(int turns, string fate)
    {
        var game = Start();
        var it = Play(game, "Vraska the Unseen", "{3}{B}{G}");
        var (foe, other) = (Foe(game, 1, 5), Foe(game, 1, 5));
        Loyal(game, it, "[+1]");
        Assert.Equal(6, Loyalty(game, it));
        Hit(game, other, it, 1);
        for (var i = 1; i < turns; i++) { Turn(game, P1); Turn(game, P0); }
        Turn(game, P1);
        Of(game, P1).At = it;
        Declare(game, foe);
        Strike(game);
        Assert.Equal((4, fate, Zone.Battlefield), (Loyalty(game, it), Zones(game, foe), In(game, other)));
    }

    [Fact]
    public void Vraska_the_Unseen_destroys_a_nonland_permanent()
    {
        var game = Start(new Do("Stone"));
        var it = Walker(game, "Vraska the Unseen", 5);
        var stone = Stone(game, P1);
        Put(game, "Plains", P1);
        Loyal(game, it, "[-3]");
        Assert.Equal((Zone.Graveyard, "Stone,Vraska the Unseen"), (In(game, stone), Offer(game)));
    }

    [Fact]
    public void Vraska_the_Unseens_Assassins_win_by_combat_damage()
    {
        var game = Start();
        var it = Walker(game, "Vraska the Unseen", 7);
        Loyal(game, it, "[-7]");
        Assert.Equal("1/1 Black Creature Assassin, 1/1 Black Creature Assassin, 1/1 Black Creature Assassin", Made(game));
        var token = Tokens(game)[0].Id;
        Hit(game, token, P1, 1, combat: false);
        Assert.False(game.P1().Lost);
        Turn(game, P0);
        Declare(game, token);
        Strike(game);
        Assert.Equal((18, true, false), (Life(game, P1), game.P1().Lost, game.P0().Lost));
    }

    [Fact]
    public void Teferi_Temporal_Pilgrim_and_his_Spirit_grow_with_each_card_you_draw()
    {
        var game = Start();
        var it = Play(game, "Teferi, Temporal Pilgrim", "{3}{U}{U}");
        Loyal(game, it, "[0]");
        Assert.Equal((1, 5), (Hand(game), Loyalty(game, it)));
        Loyal(game, it, "[-2]");
        var spirit = Tokens(game).Single().Id;
        Assert.Equal(("2/2 Blue Creature Spirit", "2/2 Vigilance"), (Looks(game, spirit), Is(game, spirit)));
        Draws(game, 2);
        Draws(game, 1, P1);
        Assert.Equal((5, "4/4", 2), (Loyalty(game, it), PT(game, spirit), Counters(game, spirit)));
    }

    [Fact]
    public void Teferi_Temporal_Pilgrim_leaves_the_opponent_lands_and_a_card()
    {
        var game = Start(new Do("P1"), new Do("Foe"));
        var it = Walker(game, "Teferi, Temporal Pilgrim", 12);
        var (foe, stone, land, mine) = (Foe(game), Stone(game, P1), Put(game, "Plains", P1), Mine(game));
        Loyal(game, it, "[-12]");
        Assert.Equal("Hand,Library,Battlefield,Battlefield", Zones(game, foe, stone, land, mine));
        Assert.Equal("Foe,Plains,Stone", Offer(game, who: P1));
        Assert.True(Shuffled(game, P1));
    }

    [Fact]
    public void Saheeli_the_Gifted_makes_a_Servo_and_gives_the_next_spell_affinity_for_artifacts()
    {
        var game = Start();
        var it = Play(game, "Saheeli, the Gifted", "{2}{U}{R}");
        Loyal(game, it, "[+1]", text: "servo");
        Assert.Equal(("1/1 Colorless Artifact Creature Servo", 5), (Made(game), Loyalty(game, it)));
        Stone(game);
        Stone(game, P1);
        var (one, two) = (Held(game, Trick("{5}{U}")), Held(game, Trick("{5}{U}")));
        Loyal(game, it, "[+1]", text: "affinity");
        Assert.False(For(game, one, "{2}{U}"));
        As(game, one, "{3}{U}");
        Assert.Equal((false, true), (For(game, two, "{4}{U}"), For(game, two, "{5}{U}")));
    }

    [Fact]
    public void Saheeli_the_Gifteds_affinity_ends_with_the_turn()
    {
        var game = Start();
        var it = Walker(game, "Saheeli, the Gifted", 4);
        Stone(game);
        var held = Held(game, Trick("{5}{U}"));
        Loyal(game, it, "[+1]", text: "affinity");
        Assert.True(For(game, held, "{4}{U}"));
        Turn(game, P0);
        Assert.False(For(game, held, "{4}{U}"));
    }

    [Fact]
    public void Saheeli_the_Gifted_copies_every_artifact_of_yours_until_the_end_step()
    {
        var game = Start();
        var it = Walker(game, "Saheeli, the Gifted", 7);
        Put(game, Golem(), P0);
        Stone(game);
        Stone(game, P1, "Theirs");
        Mine(game);
        Loyal(game, it, "[-7]");
        Assert.Equal(("Golem,Stone", "Haste;Haste"), (string.Join(",", Tokens(game).Select(x => x.Card.Name).Order()), string.Join(";", Tokens(game).Select(x => Kw(game, x.Id)))));
        Turn(game, P1, Step.End);
        Assert.Equal("Golem,Mine,Stone", Board(game));
    }

    [Fact]
    public void Sarkhan_the_Mad_draws_at_a_price_and_turns_creatures_into_Dragons()
    {
        var game = Start(new Do("Foe"), new Do("Other"));
        var it = Play(game, "Sarkhan the Mad", "{3}{B}{R}");
        Deck(game, "Ox:3");
        Loyal(game, it, "[0]");
        Assert.Equal(("Ox", 4, 20), (HandOf(game), Loyalty(game, it), Life(game)));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Loyal(game, it, "[-2]");
        Assert.Equal(("Graveyard,Battlefield", "5/5 Red Creature Dragon", 0), (Zones(game, foe, other), Made(game, P1), Tokens(game).Count));
        Assert.True(Has(game, Tokens(game, P1)[0].Id, "Flying"));
    }

    [Theory]
    [InlineData("P1", 11, 9)]
    [InlineData("Jace Beleren", 20, 0)]
    public void Sarkhan_the_Mads_Dragons_each_deal_their_power(string whom, int life, int loyalty)
    {
        var game = Start(new Do(whom));
        var it = Walker(game, "Sarkhan the Mad", 7);
        var jace = Walker(game, "Jace Beleren", 9, P1);
        Mine(game, 4, 4, "Shivan", "Dragon");
        Mine(game, 5, 5, "Whelp", "Dragon");
        Mine(game, 7, 7);
        Foe(game, 8, 8, type: "Dragon");
        Loyal(game, it, "[-4]");
        Assert.Equal((life, loyalty), (Life(game, P1), Loyalty(game, jace)));
    }

    [Theory]
    [InlineData("P1", 19, 5, "1,1,0")]
    [InlineData("Jace Beleren", 20, 4, "1,1,0")]
    [InlineData("Karn Liberated", 20, 5, "0,0,1")]
    public void Angrath_Minotaur_Pirate_pings_an_opponent_or_planeswalker_and_the_creatures_beside_it(string whom, int life, int loyalty, string damage)
    {
        var game = Start(new Do(whom));
        var it = Play(game, "Angrath, Minotaur Pirate", "{4}{B}{R}");
        var (one, two, mine) = (Foe(game, 2, 4), Foe(game, 2, 4), Mine(game, 2, 4));
        var (jace, karn) = (Walker(game, "Jace Beleren", 5, P1), Walker(game, "Karn Liberated", 6));
        Loyal(game, it, "[+2]");
        Assert.Equal((life, loyalty, damage, whom.StartsWith("Karn") ? 5 : 6, 20), (Life(game, P1), Loyalty(game, jace), string.Join(",", new[] { one, two, mine }.Select(x => Damage(game, x))), Loyalty(game, karn), Life(game)));
        Assert.Equal("Angrath, Minotaur Pirate,Jace Beleren,Karn Liberated,P1", Offer(game));
    }

    [Fact]
    public void Angrath_Minotaur_Pirate_returns_a_Pirate_from_your_graveyard()
    {
        var game = Start(new Do("Sailor|Foe"));
        var it = Walker(game, "Angrath, Minotaur Pirate", 5);
        var (pirate, bear, theirs) = (Grave(game, Body("Sailor", type: "Pirate")), Grave(game, Body("Ox")), Grave(game, Body("Foe", type: "Pirate"), P1));
        Loyal(game, it, "[-3]");
        Assert.Equal(("Battlefield,Graveyard,Graveyard", "Sailor"), (Zones(game, pirate, bear, theirs), Offer(game)));
    }

    [Fact]
    public void Angrath_Minotaur_Pirate_destroys_all_their_creatures_and_deals_their_power()
    {
        var game = Start(new Do("P1"));
        var it = Walker(game, "Angrath, Minotaur Pirate", 11);
        var (one, two, mine) = (Foe(game, 3), Foe(game, 4), Mine(game));
        Loyal(game, it, "[-11]");
        Assert.Equal(("Graveyard,Graveyard,Battlefield", "20:13"), (Zones(game, one, two, mine), Lives(game)));
    }

    [Fact]
    public void Nahiri_Heir_of_the_Ancients_makes_a_Kor_who_may_take_up_an_Equipment()
    {
        var game = Start(new Do("Bonesplitter"));
        var it = Play(game, "Nahiri, Heir of the Ancients", "{2}{R}{W}");
        var axe = Put(game, "Bonesplitter");
        Put(game, "Short Sword", P1);
        Loyal(game, it, "[+1]");
        var kor = Tokens(game).Single().Id;
        Assert.Equal(("3/1 White Creature Kor Warrior", kor, 5), (Looks(game, kor), game.State.Object(axe).AttachedTo, Loyalty(game, it)));
    }

    [Theory]
    [InlineData("Ox", 0)]
    [InlineData("Fighter", 1)]
    [InlineData("Bonesplitter", 1)]
    public void Nahiri_Heir_of_the_Ancients_finds_a_Warrior_or_Equipment_among_six_cards(string wants, int found)
    {
        var game = Start(new Do(wants, yes: found == 1));
        var it = Walker(game, "Nahiri, Heir of the Ancients", 4);
        Deck(game, "Ox:1 Rune:1:Instant Forest Island Bonesplitter");
        var cards = game.P0().Library.Take(5).ToList();
        Top(game, Body("Fighter", type: "Warrior"));
        Loyal(game, it, "[-2]");
        Assert.Equal((found, 40 + 6 - found), (Hand(game), Library(game)));
        Assert.Equal(6 - found, Bottoms(game, 6 - found).Split(',').Count(x => x is "Ox" or "Rune" or "Forest" or "Island" or "Bonesplitter" or "Fighter"));
        if (found == 1) Assert.Equal((wants, "Bonesplitter,Fighter"), (HandOf(game), Offer(game)));
        Assert.Equal("Forest", Topmost(game));
    }

    [Theory]
    [InlineData("Foe", 4, 5)]
    [InlineData("Jace Beleren", 0, 1)]
    public void Nahiri_Heir_of_the_Ancients_deals_twice_your_Equipment(string wants, int damage, int loyalty)
    {
        var game = Start(new Do(wants));
        var it = Walker(game, "Nahiri, Heir of the Ancients", 4);
        var (foe, jace) = (Foe(game, 2, 9), Walker(game, "Jace Beleren", 5, P1));
        Put(game, "Bonesplitter");
        Put(game, "Short Sword");
        Put(game, "Short Sword", P1);
        Stone(game);
        Loyal(game, it, "[-3]");
        Assert.Equal((damage, loyalty, "Foe,Jace Beleren,Nahiri, Heir of the Ancients"), (Damage(game, foe), Loyalty(game, jace), Offer(game)));
    }

    [Theory]
    [InlineData("P0|P1", 1, 1)]
    [InlineData("P1", 2, 1)]
    [InlineData("", 2, 2)]
    public void Ral_Zarek_Guest_Lecturer_surveils_and_makes_any_number_of_players_discard(string whom, int mine, int theirs)
    {
        var game = Start();
        var it = Play(game, "Ral Zarek, Guest Lecturer", "{1}{B}{B}");
        foreach (var i in new[] { 1, 2 }) { Junk(game); Junk(game, P1); }
        Loyal(game, it, "[+1]");
        Assert.Equal(("2", 4), (Scried(game, surveil: true), Loyalty(game, it)));
        Say(game, "target", whom);
        Loyal(game, it, "[-1]");
        Assert.Equal((mine, theirs), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Ral_Zarek_Guest_Lecturer_raises_a_cheap_creature()
    {
        var game = Start(new Do("Three|Four"));
        var it = Walker(game, "Ral Zarek, Guest Lecturer", 3);
        var (three, four) = (Grave(game, Body("Three", cost: "{3}")), Grave(game, Body("Four", cost: "{4}")));
        Grave(game, Body("Theirs", cost: "{1}"), P1);
        Loyal(game, it, "[-2]");
        Assert.Equal(("Battlefield,Graveyard", "Three"), (Zones(game, three, four), Offer(game)));
    }

    [Theory]
    [InlineData(0, "1")]
    [InlineData(3, "0,0,0,1")]
    public void Ral_Zarek_Guest_Lecturer_makes_the_opponent_skip_a_turn_for_each_heads(int heads, string turns)
    {
        var game = Start(new Do("P1"));
        var it = Walker(game, "Ral Zarek, Guest Lecturer", 7);
        int Coming() { var rng = game.Rng.Copy(); return Enumerable.Range(0, 5).Count(_ => rng.Next(2) == 0); }
        while (Coming() != heads) game.Rng.Next();
        Loyal(game, it, "[-7]");
        Assert.Equal(heads, game.TurnsToSkip.GetValueOrDefault(P1));
        var from = game.Log.Count;
        game.Run(maxTurns: game.State.Turn + heads + 1);
        Assert.Equal(turns, string.Join(",", game.Log.Skip(from).OfType<TurnBegan>().Select(x => x.Player.Value).Take(heads + 1)));
    }

    [Theory]
    [InlineData("Foe")]
    [InlineData("Plains")]
    public void Ajani_Vengeant_keeps_a_permanent_tapped_through_one_untap_step(string wants)
    {
        var game = Start(new Do(wants));
        var it = Play(game, "Ajani Vengeant", "{2}{R}{W}");
        var (foe, land) = (Foe(game), Put(game, "Plains", P1));
        Tire(game, foe, land);
        Loyal(game, it, "[+1]");
        Assert.Equal(4, Loyalty(game, it));
        Turn(game, P1, Step.Untap);
        Assert.Equal(wants == "Foe" ? "TU" : "UT", Turned(game, foe, land));
        Turn(game, P1, Step.Untap);
        Assert.Equal("UU", Turned(game, foe, land));
    }

    [Theory]
    [InlineData("P1", "23:17", 0)]
    [InlineData("Foe", "23:20", 3)]
    public void Ajani_Vengeant_helixes_any_target(string wants, string lives, int damage)
    {
        var game = Start(new Do(wants));
        var it = Walker(game, "Ajani Vengeant", 3);
        var foe = Foe(game, 2, 5);
        Loyal(game, it, "[-2]");
        Assert.Equal((lives, damage), (Lives(game), Damage(game, foe)));
    }

    [Theory]
    [InlineData("P1", "Graveyard,Graveyard,Battlefield,Battlefield")]
    [InlineData("P0", "Battlefield,Battlefield,Battlefield,Graveyard")]
    public void Ajani_Vengeant_destroys_all_lands_of_the_target_player(string whom, string zones)
    {
        var game = Start(new Do(whom));
        var it = Walker(game, "Ajani Vengeant", 7);
        var ids = new[] { Put(game, "Plains", P1), Put(game, "Taiga", P1), Foe(game), Put(game, "Plains") };
        Loyal(game, it, "[-7]");
        Assert.Equal(zones, Zones(game, ids));
    }

    [Fact]
    public void Teyo_Geometric_Tactician_makes_a_Wall_draws_for_both_and_turns_no_attack_away_from_the_only_opponent()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Teyo, Geometric Tactician", "{2}{W}");
        var wall = Tokens(game).Single().Id;
        Assert.Equal(("0/4 White Creature Wall", "0/4 Defender,Flying"), (Looks(game, wall), Is(game, wall)));
        Loyal(game, it, "[+1]");
        Assert.Equal((1, 1, 4), (Hand(game), Hand(game, P1), Loyalty(game, it)));
        Loyal(game, it, "[-2]");
        Assert.Equal(2, Loyalty(game, it));
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.Equal("Mine", Declare(game, mine));
        Turn(game, P1);
        Of(game, P1).At = it;
        Assert.Equal("Foe", Declare(game, foe));
        Strike(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Ashiok_Nightmare_Weaver_exiles_three_cards_and_brings_a_creature_among_them_back_as_a_Nightmare()
    {
        var game = Start(new Do("P1|Ox|Hound|Cat|Spare"));
        var it = Play(game, "Ashiok, Nightmare Weaver", "{1}{U}{B}");
        var cards = Deck(game, "Ox:2 Hound:3 Rune:2:Instant", P1);
        Exiled(game, Body("Spare", cost: "{2}"), P1);
        Loyal(game, it, "[+2]");
        Assert.Equal(("Exile,Exile,Exile", 5), (Zones(game, cards), Loyalty(game, it)));
        Loyal(game, it, "[-X]", x: 2);
        Assert.Equal(("Battlefield,Exile,Exile", P0, "2/2 Colorless Creature Bear Nightmare"), (Zones(game, cards), Whose(game, cards[0]), Looks(game, cards[0])));
    }

    [Fact]
    public void Ashiok_Nightmare_Weaver_exiles_the_opponents_hand_and_graveyard()
    {
        var game = Start();
        var it = Walker(game, "Ashiok, Nightmare Weaver", 10);
        var (hand, grave, foe, mine, mineToo) = (Junk(game, P1), Grave(game, Trick(), P1), Foe(game), Junk(game), Grave(game, Trick()));
        Loyal(game, it, "[-10]");
        Assert.Equal("Exile,Exile,Battlefield,Hand,Graveyard", Zones(game, hand, grave, foe, mine, mineToo));
    }

    [Fact]
    public void Gideon_Champion_of_Justice_counts_their_creatures_and_becomes_as_large_as_his_loyalty()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Gideon, Champion of Justice", "{2}{W}{W}");
        Mine(game);
        var foe = Foe(game);
        Foe(game);
        Loyal(game, it, "[+1]");
        Assert.Equal((7, false), (Loyalty(game, it), Now(game, it).IsCreature));
        Loyal(game, it, "[0]");
        Assert.Equal(("7/7 White Creature Planeswalker Gideon Human Soldier", "7/7 Indestructible"), (Looks(game, it), Is(game, it)));
        Hit(game, foe, it, 3);
        Assert.Equal((7, 0), (Loyalty(game, it), Damage(game, it)));
        Count(game, it, "loyalty", 1);
        Assert.Equal("7/7", PT(game, it));
        Turn(game, P1);
        Hit(game, foe, it, 3);
        Assert.Equal((5, false), (Loyalty(game, it), Now(game, it).IsCreature));
    }

    [Fact]
    public void Gideon_Champion_of_Justice_exiles_all_other_permanents()
    {
        var game = Start();
        var it = Walker(game, "Gideon, Champion of Justice", 16);
        var ids = new[] { Mine(game), Foe(game), Put(game, "Plains"), Put(game, "Plains", P1), Charm(game), it };
        Loyal(game, it, "[-15]");
        Assert.Equal("Exile,Exile,Exile,Exile,Exile,Battlefield", Zones(game, ids));
    }

    [Fact]
    public void The_Wanderer_prevents_noncombat_damage_to_you_and_your_other_permanents()
    {
        var game = Start();
        var it = Play(game, "The Wanderer", "{3}{W}");
        var (mine, foe, jace) = (Mine(game, 2, 5), Foe(game, 2, 5), Walker(game, "Jace Beleren", 3));
        Hit(game, foe, P0, 3, combat: false);
        Hit(game, foe, mine, 1);
        Hit(game, foe, jace, 1);
        Hit(game, mine, foe, 1);
        Assert.Equal((20, 0, 3, 1), (Life(game), Damage(game, mine), Loyalty(game, jace), Damage(game, foe)));
        Hit(game, foe, it, 1);
        Hit(game, foe, P0, 2);
        Assert.Equal((4, 18), (Loyalty(game, it), Life(game)));
    }

    [Fact]
    public void The_Wanderer_exiles_a_creature_with_power_four_or_greater()
    {
        var game = Start(new Do("Small|Big"));
        var it = Walker(game, "The Wanderer", 5);
        var (small, big) = (Foe(game, 3, 3, "Small"), Foe(game, 4, 1, "Big"));
        Loyal(game, it, "[-2]");
        Assert.Equal(("Battlefield,Exile", "Big"), (Zones(game, small, big), Offer(game)));
    }

    [Theory]
    [InlineData("R")]
    [InlineData("G")]
    public void Domri_Anarch_of_Bolas_adds_mana_and_shields_your_creature_spells(string color)
    {
        var game = Start(new Do(says: $"{{{color}}}"), new Do("Ox|Rune"));
        var it = Play(game, "Domri, Anarch of Bolas", "{1}{R}{G}");
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.Equal("3/2; 2/2", Is(game, mine, foe));
        Loyal(game, it, "[+1]");
        Assert.Equal((color, 4), (Pooled(game), Loyalty(game, it)));
        var ox = As(game, Body("Ox"), "{1}{G}", settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal(Zone.Battlefield, In(game, ox));
        var rune = As(game, Trick("{1}", name: "Rune") with { Types = ["Artifact"] }, "{1}", settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal(Zone.Graveyard, In(game, rune));
        Turn(game, P0);
        var late = As(game, Body("Ox"), "{1}{G}", settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal(Zone.Graveyard, In(game, late));
    }

    [Fact]
    public void Domri_Anarch_of_Bolas_makes_two_creatures_fight()
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Walker(game, "Domri, Anarch of Bolas", 4);
        var (mine, foe) = (Mine(game, 2, 6), Foe(game, 4, 6));
        Loyal(game, it, "[-2]");
        Assert.Equal((4, 3), (Damage(game, mine), Damage(game, foe)));
        Assert.Equal(["Mine", "Foe"], Offers(game));
    }

    [Fact]
    public void Tamiyo_the_Moon_Sage_taps_a_permanent_through_the_next_untap_step_and_draws_for_tapped_creatures()
    {
        var game = Start(new Do("Foe|P1"));
        var it = Play(game, "Tamiyo, the Moon Sage", "{3}{U}{U}");
        var (foe, other, mine) = (Foe(game), Foe(game, name: "Other"), Mine(game));
        Foe(game, name: "Third");
        Loyal(game, it, "[+1]");
        Assert.Equal(("TU", 5), (Turned(game, foe, other), Loyalty(game, it)));
        Turn(game, P1, Step.Untap);
        Assert.True(Tapped(game, foe));
        Tire(game, other, mine, Put(game, "Plains", P1));
        Loyal(game, it, "[-2]");
        Assert.Equal(("2-0", "0-0"), (Flow(game), Flow(game, P1)));
        Turn(game, P1, Step.Untap);
        Assert.False(Tapped(game, foe));
    }

    [Fact]
    public void Tamiyo_the_Moon_Sages_emblem_brings_cards_back_and_lifts_the_hand_limit()
    {
        var game = Start(new Do("P1"));
        var it = Walker(game, "Tamiyo, the Moon Sage", 8);
        foreach (var i in Enumerable.Range(0, 9)) Junk(game);
        Loyal(game, it, "[-8]");
        Assert.NotEmpty(game.State.Emblems);
        Assert.Equal(Zone.Graveyard, In(game, it));
        var shock = As(game, "Shock", "{R}");
        Assert.Equal((Zone.Hand, 18), (In(game, shock), Life(game, P1)));
        var (mine, foe) = (Mine(game), Foe(game));
        Dies(game, mine);
        Dies(game, foe);
        Assert.Equal("Hand,Graveyard", Zones(game, mine, foe));
        var held = Hand(game);
        Turn(game, P1);
        Assert.Equal(held, Hand(game));
    }

    /// <summary>A card of two faces on the battlefield with its back up, with this loyalty.</summary>
    static ObjectId Flipped(Game game, string name, int loyalty)
    {
        var id = Put(game, name);
        Assert.True(game.Transform(id, toBack: true));
        game.Emit(new CountersChanged(id, "loyalty", loyalty - Loyalty(game, id)));
        Settle(game);
        return id;
    }

    /// <summary>Another card of this player's, outside the game.</summary>
    static ObjectId Outside(Game game, CardDefinition card, PlayerId? of = null)
    {
        var id = new ObjectId(GameState.OutsideIds + game.State.OutsideOf(P0).Count() + game.State.OutsideOf(P1).Count());
        game.Emit(new ObjectCreated(new GameObject(id, card, of ?? P0, of ?? P0, Zone.Outside)));
        return id;
    }

    /// <summary>How much damage each has, or the zone of one that isn't on the battlefield.</summary>
    static string Hurt(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x => In(game, x) == Zone.Battlefield ? Damage(game, x).ToString() : In(game, x).ToString()));

    /// <summary>The name of the face that is up.</summary>
    static string Faced(Game game, ObjectId id) => game.State.Object(id) is var card && card.Transformed ? card.Card.Name : card.Card.Name.Split(" // ")[0];

    /// <summary>Which of these could be cast or played now, for any mana.</summary>
    static string Open(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x => CanCast(game, x) ? "1" : "0"));

    [Theory]
    [InlineData("returned", "{G}", true)]
    [InlineData("returned", "", false)]
    [InlineData("cast from graveyard", "{G}", true)]
    [InlineData("from hand", "{G}", false)]
    [InlineData("theirs", "{G}", false)]
    public void Grist_Voracious_Larva_turns_into_a_planeswalker_for_a_creature_from_your_graveyard(string how, string mana, bool turned)
    {
        var game = Start();
        var it = Play(game, "Grist, Voracious Larva // Grist, the Plague Swarm", "{G}");
        Assert.Equal("1/2 Deathtouch", Is(game, it));
        if (how == "cast from graveyard")
        {
            Mine(game, type: "Zombie");
            As(game, Grave(game, "Gravecrawler"), "{B}", settle: false);
            Pool(game, mana);
            Settle(game);
        }
        else if (how == "from hand")
        {
            As(game, Body("Ox"), "{1}{G}", settle: false);
            Pool(game, mana);
            Settle(game);
        }
        else
        {
            var who = how == "theirs" ? P1 : P0;
            var ox = Grave(game, Body("Ox"), who);
            Pool(game, mana);
            game.MoveToZone(ox, Zone.Battlefield, who);
            Settle(game);
        }
        var grist = game.State.Battlefield.Single(x => x.Card.Name.StartsWith("Grist"));
        Assert.Equal(turned ? ("Grist, the Plague Swarm", "Black Green Planeswalker Grist", 3) : ("Grist, Voracious Larva // Grist, the Plague Swarm", "1/2 Green Creature Insect", 0), (grist.Card.Name, Looks(game, grist.Id), Loyalty(game, grist.Id)));
    }

    [Fact]
    public void Grist_Voracious_Larva_returning_from_the_graveyard_transforms_herself()
    {
        var game = Start();
        var it = Grave(game, "Grist, Voracious Larva // Grist, the Plague Swarm");
        Pool(game, "{G}");
        game.MoveToZone(it, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal("Grist, the Plague Swarm", Board(game));
    }

    [Theory]
    [InlineData("{1}{B}", "Deathtouch", 1)]
    [InlineData("{1}{G}", "", 0)]
    public void Grist_the_Plague_Swarm_makes_an_Insect_deadly_if_a_black_card_is_milled(string cost, string keywords, int counters)
    {
        var game = Start(new Do("Stone"));
        var it = Flipped(game, "Grist, Voracious Larva // Grist, the Plague Swarm", 3);
        Top(game, Trick(cost, name: "Milled"));
        Top(game, "Forest");
        Loyal(game, it, "[+1]");
        var insect = Tokens(game).Single().Id;
        Assert.Equal(("1/1 Black Green Creature Insect", keywords, counters, "Forest,Milled"), (Looks(game, insect), Kw(game, insect), Counters(game, insect, "deathtouch"), GraveOf(game)));
        var stone = Stone(game, P1);
        Foe(game);
        Loyal(game, it, "[-2]");
        Assert.Equal((Zone.Graveyard, "Stone"), (In(game, stone), Offer(game)));
    }

    [Theory]
    [InlineData(7, 2)]
    [InlineData(6, 3)]
    public void Grist_the_Plague_Swarm_copies_each_creature_card_in_your_graveyard_as_an_Insect(int loyalty, int made)
    {
        var game = Start();
        var it = Flipped(game, "Grist, Voracious Larva // Grist, the Plague Swarm", loyalty);
        Grave(game, "Serra Angel");
        Grave(game, Body("Ox", 5, 5));
        Grave(game, Trick());
        Grave(game, Body("Theirs"), P1);
        Loyal(game, it, "[-6]");
        Assert.Equal("Ox 1/1 Black Green Creature Insect ,Serra Angel 1/1 Black Green Creature Insect Flying,Vigilance", string.Join(",", Tokens(game).Where(x => !x.Card.Name.StartsWith("Grist")).Select(x => $"{x.Card.Name} {Looks(game, x.Id)} {Kw(game, x.Id)}").Order()));
        Assert.Equal((made, made == 3), (Tokens(game).Count, Tokens(game).Any(x => x.Card.Name.StartsWith("Grist") && Is(game, x.Id) == "1/1 Deathtouch")));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Niko_Aris_makes_X_Shards(int x)
    {
        var game = Start();
        var it = As(game, "Niko Aris", x == 0 ? "{W}{U}{U}" : $"{{{x}}}{{W}}{{U}}{{U}}");
        Assert.Equal((3, x), (Loyalty(game, it), Tokens(game).Count));
        if (x == 0) return;
        var shard = Tokens(game)[0].Id;
        Assert.Equal("Colorless Enchantment Shard", Looks(game, shard));
        Pay(game, shard, "{2}");
        Assert.Equal((1, "1", 1), (Tokens(game).Count, Scried(game), Hand(game)));
        Loyal(game, it, "[-1]", text: "shard");
        Assert.Equal(2, On(game, "Shard"));
    }

    [Fact]
    public void Niko_Aris_makes_a_creature_unblockable_that_returns_to_the_hand_once_it_deals_damage()
    {
        var game = Start(new Do("Mine"));
        var it = Walker(game, "Niko Aris", 3);
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        Loyal(game, it, "[+1]");
        Assert.Equal(("Mine,Other", 4), (Offer(game), Loyalty(game, it)));
        Declare(game, mine, other);
        Assert.Equal("", Blocks(game, (foe, mine)));
        Strike(game);
        Assert.Equal(("Hand,Battlefield", 16), (Zones(game, mine, other), Life(game, P1)));
    }

    [Theory]
    [InlineData(2, 4)]
    [InlineData(0, 0)]
    public void Niko_Aris_deals_two_damage_to_a_tapped_creature_for_each_card_drawn_this_turn(int drawn, int damage)
    {
        var game = Start(new Do("Foe"));
        var it = Walker(game, "Niko Aris", 3);
        Draws(game, 1);
        Turn(game, P0);
        var (foe, ready) = (Foe(game, 2, 9), Foe(game, 2, 9, "Ready"));
        Tire(game, foe);
        if (drawn > 0) Draws(game, drawn);
        Draws(game, 1, P1);
        Loyal(game, it, "[-1]", text: "damage");
        Assert.Equal(($"{damage},0", "Foe", 2), (Hurt(game, foe, ready), Offer(game), Loyalty(game, it)));
    }

    [Theory]
    [InlineData(true, "Graveyard", "2-0")]
    [InlineData(false, "Battlefield", "0-0")]
    public void Tevesh_Szat_makes_Thrulls_and_draws_two_for_a_sacrifice(bool gives, string zone, string flow)
    {
        var game = Start(new Do("Jace Beleren", yes: gives));
        var it = Play(game, "Tevesh Szat, Doom of Fools", "{4}{B}");
        Loyal(game, it, "[+2]");
        Assert.Equal(("0/1 Black Creature Thrull, 0/1 Black Creature Thrull", 6), (Made(game), Loyalty(game, it)));
        var jace = Walker(game, "Jace Beleren", 3);
        Loyal(game, it, "[+1]");
        Assert.Equal((zone, flow, 7), (Zones(game, jace), Flow(game), Loyalty(game, it)));
        if (gives) Assert.Equal("Jace Beleren,Thrull,Thrull", Offer(game));
    }

    [Fact]
    public void Tevesh_Szat_takes_no_legendary_creature_that_is_no_commander()
    {
        var game = Start();
        var it = Walker(game, "Tevesh Szat, Doom of Fools", 10);
        var foe = Put(game, Legend("Lord", "{2}"), P1);
        Loyal(game, it, "[-10]");
        Assert.Equal((P1, Zone.Graveyard), (Whose(game, foe), In(game, it)));
    }

    [Fact]
    public void Jace_Cunning_Castaway_loots_once_for_all_combat_damage_to_a_player_this_turn()
    {
        var game = Start(new Do("Junk"));
        var it = Play(game, "Jace, Cunning Castaway", "{1}{U}{U}");
        foreach (var i in new[] { 1, 2, 3 }) Junk(game);
        var (one, two) = (Mine(game), Mine(game));
        Loyal(game, it, "[+1]");
        Assert.Equal(("0-0", 4), (Flow(game), Loyalty(game, it)));
        Hit(game, one, P1, 1, combat: false);
        Assert.Equal("0-0", Flow(game));
        Fight(game, [one, two]);
        Assert.Equal("1-1", Flow(game));
        Turn(game, P0, Step.Untap);
        Fight(game, [one, two]);
        Assert.Equal("1-1", Flow(game));
    }

    [Fact]
    public void Jace_Cunning_Castaways_Illusion_is_sacrificed_as_a_spell_aims_at_it()
    {
        var game = Start(null, new Do("Illusion"));
        var it = Walker(game, "Jace, Cunning Castaway", 3);
        Loyal(game, it, "[-2]");
        var illusion = Tokens(game).Single();
        Assert.Equal("2/2 Blue Creature Illusion", Looks(game, illusion.Id));
        Say(game, "", illusion.Card.Name, P1);
        Use(game, Put(game, "Prodigal Pyromancer", P1), by: P1);
        Assert.Equal((1, 1), (Tokens(game).Count, Damage(game, illusion.Id)));
        As(game, "Giant Growth", "{G}", by: P1, settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(5, 2)]
    [InlineData(6, 3)]
    public void Jace_Cunning_Castaway_makes_two_copies_of_himself_that_are_not_legendary(int loyalty, int walkers)
    {
        var game = Start();
        var it = Walker(game, "Jace, Cunning Castaway", loyalty);
        Loyal(game, it, "[-5]");
        Assert.Equal((walkers, "3,3"), (On(game, "Jace, Cunning Castaway"), string.Join(",", Tokens(game).Select(x => Loyalty(game, x.Id)))));
        var token = Tokens(game)[0].Id;
        Assert.Equal(("Blue Planeswalker Jace", false), (Looks(game, token), Now(game, token).Supertypes.Contains("Legendary")));
        Loyal(game, token, "[-2]");
        Assert.Equal("2/2 Blue Creature Illusion", Looks(game, Tokens(game).Single(x => Now(game, x.Id).IsCreature).Id));
    }

    [Fact]
    public void Teferi_Time_Raveler_holds_opponents_to_sorcery_timing()
    {
        var game = Start();
        var it = Play(game, "Teferi, Time Raveler", "{1}{W}{U}");
        var (theirs, mine) = (Held(game, Trick("{1}", "Instant"), P1), Held(game, Trick("{1}", "Instant")));
        Assert.Equal((false, true), (For(game, theirs, "{1}", by: P1), For(game, mine, "{1}")));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((false, true), (For(game, theirs, "{1}", by: P1), For(game, mine, "{1}")));
        Turn(game, P1);
        Assert.True(For(game, theirs, "{1}", by: P1));
        As(game, mine, "{1}", settle: false);
        Assert.False(For(game, theirs, "{1}", by: P1));
        Settle(game);
        Dies(game, it);
        Turn(game, P0);
        Assert.True(For(game, theirs, "{1}", by: P1));
    }

    [Fact]
    public void Teferi_Time_Raveler_lets_you_cast_sorceries_at_any_time_until_your_next_turn()
    {
        var game = Start();
        var it = Walker(game, "Teferi, Time Raveler", 4);
        var (sorcery, creature) = (Held(game, Trick("{1}")), Held(game, Body("Ox", cost: "{1}")));
        Turn(game, P1);
        Assert.False(For(game, sorcery, "{1}"));
        Turn(game, P0);
        Loyal(game, it, "[+1]");
        Assert.Equal(5, Loyalty(game, it));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((true, false), (For(game, sorcery, "{1}"), For(game, creature, "{1}")));
        Turn(game, P0, Step.Upkeep);
        Assert.False(For(game, sorcery, "{1}"));
    }

    [Theory]
    [InlineData("Foe", "Hand,Battlefield", 1)]
    [InlineData("Stone", "Battlefield,Hand", 1)]
    [InlineData("", "Battlefield,Battlefield", 1)]
    public void Teferi_Time_Raveler_returns_up_to_one_permanent_and_draws(string wants, string zones, int drawn)
    {
        var game = Start();
        var it = Walker(game, "Teferi, Time Raveler", 4);
        var (foe, stone) = (Foe(game), Stone(game, P1));
        Put(game, "Plains", P1);
        Say(game, "", wants);
        Loyal(game, it, "[-3]");
        Assert.Equal((zones, drawn, "Foe,Stone"), (Zones(game, foe, stone), Hand(game), Offer(game)));
    }

    [Fact]
    public void Gideon_of_the_Trials_prevents_all_damage_of_a_permanent_until_your_next_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Gideon of the Trials", "{1}{W}{W}");
        var (foe, other, mine) = (Foe(game), Foe(game, name: "Other"), Mine(game, 2, 9));
        Loyal(game, it, "[+1]");
        Assert.Equal(4, Loyalty(game, it));
        Hit(game, foe, mine, 2);
        Hit(game, other, mine, 1);
        Dies(game, it);
        Turn(game, P1);
        Hit(game, foe, P0, 2);
        Hit(game, foe, P0, 2, combat: false);
        Assert.Equal((20, 1), (Life(game), game.Log.OfType<DamageDealt>().Count()));
        Turn(game, P0);
        Hit(game, foe, P0, 2);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Gideon_of_the_Trials_becomes_a_4_4_that_takes_no_damage_this_turn()
    {
        var game = Start();
        var it = Walker(game, "Gideon of the Trials", 3);
        var foe = Foe(game);
        Loyal(game, it, "[0]", text: "becomes");
        Assert.Equal(("4/4 White Creature Planeswalker Gideon Human Soldier", "4/4 Indestructible"), (Looks(game, it), Is(game, it)));
        Hit(game, foe, it, 2);
        Assert.Equal((3, 0), (Loyalty(game, it), Damage(game, it)));
        Turn(game, P1);
        Hit(game, foe, it, 2);
        Assert.Equal((1, "White Planeswalker Gideon"), (Loyalty(game, it), Looks(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gideon_of_the_Trials_emblem_saves_you_while_you_have_a_Gideon(bool life)
    {
        var game = Start();
        var it = Walker(game, "Gideon of the Trials", 3);
        Loyal(game, it, "[0]", text: "emblem");
        Emblem(game);
        if (life) Gain(game, -25);
        else
        {
            Put(game, "Felidar Sovereign", P1);
            Gain(game, 30, P1);
            Turn(game, P1, Step.Upkeep);
        }
        Assert.Equal((false, (PlayerId?)null), (game.P0().Lost, game.State.Winner));
        Dies(game, it);
        if (!life) Turn(game, P1, Step.Upkeep);
        Assert.True(game.P0().Lost || game.State.Winner == P1);
    }

    [Fact]
    public void Arlinn_the_Packs_Hope_gives_creature_spells_flash_and_your_creatures_a_counter_until_your_next_turn()
    {
        var game = Start();
        var it = Play(game, "Arlinn, the Pack's Hope // Arlinn, the Moon's Fury", "{2}{R}{G}");
        var (ox, sorcery) = (Held(game, Body("Ox")), Held(game, Trick("{1}")));
        Loyal(game, it, "[+1]");
        Assert.Equal((5, 1), (Loyalty(game, it), Counters(game, As(game, Body("Cat"), "{1}{G}"))));
        Turn(game, P1);
        Assert.Equal((true, false), (For(game, ox, "{1}{G}"), For(game, sorcery, "{1}")));
        As(game, ox, "{1}{G}");
        Assert.Equal((1, 0, 1), (Counters(game, ox), Counters(game, As(game, Body("Theirs"), "{1}{G}", by: P1)), Counters(game, Come(game, Body("Put")))));
        var late = Held(game, Body("Late"));
        Turn(game, P0, Step.Upkeep);
        Assert.False(For(game, late, "{1}{G}"));
        Turn(game, P0);
        Assert.Equal(0, Counters(game, As(game, late, "{1}{G}")));
    }

    [Fact]
    public void Arlinn_makes_two_Wolves_and_turns_with_day_and_night()
    {
        var game = Start();
        var it = Play(game, "Arlinn, the Pack's Hope // Arlinn, the Moon's Fury", "{2}{R}{G}");
        Loyal(game, it, "[-3]");
        Assert.Equal(("2/2 Green Creature Wolf, 2/2 Green Creature Wolf", 1), (Made(game), Loyalty(game, it)));
        Dawn(game, P1);
        Assert.Equal("Arlinn, the Pack's Hope", Faced(game, it));
        Dawn(game, P0);
        Assert.Equal(("Arlinn, the Moon's Fury", 1), (Faced(game, it), Loyalty(game, it)));
        Loyal(game, it, "[+2]");
        Assert.Equal(("RG", 3), (Pooled(game), Loyalty(game, it)));
        Spell(game, "{1}");
        Dawn(game, P1);
        Assert.Equal("Arlinn, the Moon's Fury", Faced(game, it));
        Spell(game, "{1}", by: P1);
        Spell(game, "{1}", by: P1);
        Dawn(game, P0);
        Assert.Equal("Arlinn, the Pack's Hope", Faced(game, it));
    }

    [Fact]
    public void Arlinn_the_Moons_Fury_becomes_a_Werewolf_until_end_of_turn()
    {
        var game = Start();
        Play(game, "Arlinn, the Pack's Hope // Arlinn, the Moon's Fury", "{2}{R}{G}");
        Dawn(game, P1);
        Dawn(game, P0);
        var it = game.State.Battlefield.Single().Id;
        Loyal(game, it, "[0]");
        Assert.Equal(("5/5 Red Green Creature Werewolf", "5/5 Haste,Indestructible,Trample"), (Looks(game, it), Is(game, it)));
        Fight(game, [it]);
        Hit(game, Foe(game), it, 2);
        Assert.Equal((15, 4), (Life(game, P1), Loyalty(game, it)));
        Turn(game, P1);
        Assert.Equal("Red Green Planeswalker Arlinn", Looks(game, it));
    }

    [Theory]
    [InlineData("Ox:3", "Ox", "Forest")]
    [InlineData("Rune:1:Instant", "", "Rune")]
    public void Garruk_Savage_Herald_reveals_a_creature_to_his_hand(string top, string hand, string bottom)
    {
        var game = Start();
        var it = Play(game, "Garruk, Savage Herald", "{4}{G}{G}");
        Deck(game, top);
        Loyal(game, it, "[+1]");
        Assert.Equal((hand, bottom, 6), (HandOf(game), Bottoms(game, 1), Loyalty(game, it)));
    }

    [Fact]
    public void Garruk_Savage_Herald_has_a_creature_of_yours_bite_another()
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Walker(game, "Garruk, Savage Herald", 5);
        var (mine, other, foe) = (Mine(game, 3, 3), Mine(game, 2, 2, "Other"), Foe(game, 4, 4));
        Loyal(game, it, "[-2]");
        Assert.Equal(("0,0,3", "Mine,Other"), (Hurt(game, mine, other, foe), Offers(game)[0]));
        Assert.Equal("Foe,Other", Offers(game)[1]);
    }

    [Theory]
    [InlineData(true, 16, "0")]
    [InlineData(false, 20, "4")]
    public void Garruk_Savage_Herald_lets_your_creatures_strike_past_their_blockers(bool past, int life, string damage)
    {
        var game = Start(new Do(yes: past));
        var it = Walker(game, "Garruk, Savage Herald", 7);
        var (mine, wall) = (Mine(game, 4, 9), Foe(game, 0, 9));
        Loyal(game, it, "[-7]");
        Fight(game, [mine], (wall, mine));
        Assert.Equal((life, damage), (Life(game, P1), Hurt(game, wall)));
        Turn(game, P0, Step.Untap);
        Fight(game, [mine], (wall, mine));
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Greensleeves_makes_a_Badger_that_grows_as_it_blocks()
    {
        var game = Start();
        var it = Play(game, "Greensleeves", "{4}{G}{G}");
        Loyal(game, it, "[+2]");
        var badger = Tokens(game).Single();
        Assert.Equal(("2/2 Green Creature Badger", "Giant Badger", 3, 7), (Looks(game, badger.Id), badger.Card.Name, badger.Card.ManaCost.ManaValue, Loyalty(game, it)));
        var foe = Foe(game, 1, 9);
        Turn(game, P1);
        Declare(game, foe);
        Blocks(game, (badger.Id, foe));
        Assert.Equal("4/4", PT(game, badger.Id));
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, badger.Id));
    }

    [Fact]
    public void Greensleeves_keeps_all_permanent_cards_of_three_milled()
    {
        var game = Start();
        var it = Walker(game, "Greensleeves", 5);
        var cards = Deck(game, "Island Rune:1:Instant Ox:2 Hound:3");
        Loyal(game, it, "[-3]");
        Assert.Equal("Hand,Graveyard,Hand,Library", Zones(game, cards));
    }

    [Fact]
    public void Greensleeves_makes_your_creatures_8_8_with_trample_this_turn()
    {
        var game = Start();
        var it = Walker(game, "Greensleeves", 8);
        var (mine, foe) = (Mine(game), Foe(game));
        Count(game, mine, "+1/+1", 1);
        Loyal(game, it, "[-8]");
        Assert.Equal("9/9 Trample; 2/2", Is(game, mine, foe));
        Assert.Equal("2/2", Is(game, Come(game, Body("Late"))));
        Turn(game, P1);
        Assert.Equal("3/3", Is(game, mine));
    }

    [Theory]
    [InlineData("Mine", 2)]
    [InlineData("", 0)]
    public void Oko_the_Trickster_strengthens_up_to_one_creature_of_yours(string wants, int counters)
    {
        var game = Start();
        var it = Play(game, "Oko, the Trickster", "{4}{G}{U}");
        var mine = Mine(game);
        Foe(game);
        Say(game, "", wants);
        Loyal(game, it, "[+1]");
        Assert.Equal((counters, "Mine", 5), (Counters(game, mine), Offer(game), Loyalty(game, it)));
    }

    [Fact]
    public void Oko_the_Trickster_becomes_a_creature_of_yours_that_takes_no_damage_this_turn()
    {
        var game = Start(new Do("Serra Angel"));
        var it = Walker(game, "Oko, the Trickster", 4);
        var angel = Put(game, "Serra Angel");
        Count(game, angel, "+1/+1", 1);
        var foe = Foe(game);
        Loyal(game, it, "[0]");
        Assert.Equal(("Serra Angel", "4/4 White Creature Angel", "4/4 Flying,Vigilance", "Serra Angel"), (game.State.Object(it).Card.Name, Looks(game, it), Is(game, it), Offer(game)));
        Hit(game, foe, it, 3);
        Assert.Equal((0, 4), (Damage(game, it), Loyalty(game, it)));
        Turn(game, P1);
        Assert.Equal(("Oko, the Trickster", "Blue Green Planeswalker Oko"), (game.State.Object(it).Card.Name, Looks(game, it)));
        Hit(game, foe, it, 3);
        Assert.Equal(1, Loyalty(game, it));
    }

    [Fact]
    public void Oko_the_Trickster_makes_your_creatures_10_10_with_trample_this_turn()
    {
        var game = Start();
        var it = Walker(game, "Oko, the Trickster", 7);
        var (mine, foe) = (Mine(game), Foe(game));
        Count(game, mine, "+1/+1", 1);
        Loyal(game, it, "[-7]");
        Assert.Equal("11/11 Trample; 2/2", Is(game, mine, foe));
        Turn(game, P1);
        Assert.Equal("3/3", Is(game, mine));
    }

    [Theory]
    [InlineData("{3}{G}{G}{G}{G}", 20, 7)]
    [InlineData("{3}{G}{G}{G}", 18, 5)]
    [InlineData("{3}{G}{G}", 16, 3)]
    public void Nissa_Ascended_Animist_enters_with_two_fewer_for_each_life_payment_and_makes_a_Horror(string mana, int life, int loyalty)
    {
        var game = Start(new Do("Stone"));
        var it = As(game, "Nissa, Ascended Animist", mana);
        Assert.Equal((life, loyalty), (Life(game), Loyalty(game, it)));
        Loyal(game, it, "[+1]");
        var horror = Tokens(game).Single().Id;
        Assert.Equal($"{loyalty + 1}/{loyalty + 1} Green Creature Horror Phyrexian", Looks(game, horror));
        var (stone, charm) = (Stone(game, P1), Charm(game, P1));
        Loyal(game, it, "[-1]");
        Assert.Equal(("Graveyard,Battlefield", $"{loyalty + 1}/{loyalty + 1}", "Charm,Stone"), (Zones(game, stone, charm), PT(game, horror), Offer(game)));
    }

    [Fact]
    public void Nissa_Ascended_Animist_strengthens_your_creatures_for_each_Forest_this_turn()
    {
        var game = Start();
        var it = Walker(game, "Nissa, Ascended Animist", 7);
        var (mine, foe) = (Mine(game), Foe(game));
        foreach (var land in new[] { "Forest", "Taiga", "Island" }) Put(game, land);
        Put(game, "Forest", P1);
        Loyal(game, it, "[-7]");
        Put(game, "Forest");
        Assert.Equal("4/4 Trample; 2/2", Is(game, mine, foe));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Fact]
    public void Jace_Reality_Sculptor_empowers_a_Jace_token_by_the_number_of_your_Islands()
    {
        var game = Start();
        var it = Play(game, "Jace, Reality Sculptor", "{3}{U}{U}");
        foreach (var land in new[] { "Island", "Tundra", "Forest" }) Put(game, land);
        Put(game, "Island", P1);
        Loyal(game, it, "[+1]");
        var token = Tokens(game).Single().Id;
        Assert.Equal((6, 2, "Blue Planeswalker Jace"), (Loyalty(game, it), Loyalty(game, token), Looks(game, token)));
        Put(game, "Island");
        Loyal(game, it, "[+1]");
        Assert.Equal((7, 5, 1), (Loyalty(game, it), Loyalty(game, token), Tokens(game).Count));
        Loyal(game, token, "[-3]");
        Assert.Equal((1, 2), (Hand(game), Loyalty(game, token)));
        Loyal(game, token, "[-1]");
        Assert.Equal("1", Scried(game, surveil: true));
    }

    [Fact]
    public void Jace_Reality_Sculptor_weakens_what_attacks_you_or_your_planeswalkers_until_your_next_turn()
    {
        var game = Start();
        var it = Walker(game, "Jace, Reality Sculptor", 5);
        var (one, two, home) = (Foe(game, 6, 6), Foe(game, 6, 6, "Second"), Foe(game, 6, 6, "Home"));
        Loyal(game, it, "[-3]");
        Turn(game, P1);
        Declare(game, one);
        Assert.Equal("1/6,6/6", $"{PT(game, one)},{PT(game, home)}");
        Of(game, P1).At = it;
        game.Emit(new CombatEnded());
        Declare(game, two);
        Assert.Equal("1/6", PT(game, two));
        Of(game, P1).At = null;
        Turn(game, P0);
        Assert.Equal("6/6,6/6", $"{PT(game, one)},{PT(game, two)}");
        Turn(game, P1, Step.Untap);
        Declare(game, one);
        Assert.Equal("6/6", PT(game, one));
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(9, false)]
    public void Jace_Reality_Sculptor_leaves_the_bottom_card_with_25_loyalty_among_your_Jaces(int other, bool may)
    {
        var game = Start();
        var it = Walker(game, "Jace, Reality Sculptor", 15);
        Walker(game, "Jace Beleren", other);
        Walker(game, "Jace Beleren", 9, P1);
        Walker(game, "Karn Liberated", 9);
        Assert.Equal(may, Ways(game, it, "[0]").Count == 1);
        if (!may) return;
        var bottom = game.P1().Library[^1];
        Loyal(game, it, "[0]");
        Assert.Equal((bottom, 1, 39, 40), (game.P1().Library.Single(), Library(game, P1), game.P1().Exile.Count, Library(game)));
    }

    [Fact]
    public void Jiang_Yanggu_has_one_Mowu_at_a_time()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Jiang Yanggu", "{4}{G}");
        var mine = Mine(game);
        Loyal(game, it, "[+1]");
        Assert.Equal(("4/4", 5), (PT(game, mine), Loyalty(game, it)));
        Loyal(game, it, "[-1]");
        var mowu = Tokens(game).Single();
        Assert.Equal(("2/2", "Mowu", "3/3 Green Creature Dog", true), (PT(game, mine), mowu.Card.Name, Looks(game, mowu.Id), Now(game, mowu.Id).Supertypes.Contains("Legendary")));
        Loyal(game, it, "[-1]");
        Assert.Equal((1, mowu.Id), (Tokens(game).Count, Tokens(game)[0].Id));
    }

    [Fact]
    public void Jiang_Yanggu_strengthens_a_creature_by_the_number_of_your_lands()
    {
        var game = Start(new Do("Mine"));
        var it = Walker(game, "Jiang Yanggu", 5);
        var mine = Mine(game);
        foreach (var land in new[] { "Forest", "Island", "Plains" }) Put(game, land);
        Put(game, "Forest", P1);
        Loyal(game, it, "[-5]");
        Assert.Equal("5/5 Trample", Is(game, mine));
        Put(game, "Forest");
        Assert.Equal("5/5 Trample", Is(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Fact]
    public void Commodore_Guff_adds_loyalty_to_another_planeswalker_at_your_end_step()
    {
        var game = Start(new Do("Jace Beleren"));
        var it = Play(game, "Commodore Guff", "{1}{U}{R}{W}");
        var (jace, theirs) = (Walker(game, "Jace Beleren", 3), Walker(game, "Karn Liberated", 6, P1));
        Turn(game, P1, Step.End);
        Assert.Equal(3, Loyalty(game, jace));
        Turn(game, P0, Step.End);
        Assert.Equal((4, 5, 6, "Jace Beleren"), (Loyalty(game, jace), Loyalty(game, it), Loyalty(game, theirs), Offer(game)));
    }

    [Fact]
    public void Commodore_Guffs_Wizard_pays_for_planeswalkers_alone_and_he_draws_for_each()
    {
        var game = Start();
        var it = Walker(game, "Commodore Guff", 5);
        Loyal(game, it, "[+1]");
        var wizard = Tokens(game).Single().Id;
        Assert.Equal("1/1 Red Creature Wizard", Looks(game, wizard));
        game.Emit(new SummoningSicknessCleared(P0));
        var (walker, goblin) = (Held(game, Thing("Walker", "{R}", "Planeswalker")), Held(game, Body("Goblin", cost: "{R}")));
        Assert.Equal((true, false), (For(game, walker, ""), For(game, goblin, "")));
        As(game, walker, "");
        Assert.True(Tapped(game, wizard));
        Dies(game, walker);
        Walker(game, "Jace Beleren", 3);
        Walker(game, "Karn Liberated", 6, P1);
        var held = Hand(game);
        Loyal(game, it, "[-3]");
        Assert.Equal((held + 2, "20:18"), (Hand(game), Lives(game)));
    }

    [Fact]
    public void Garruk_Relentless_fights_from_afar_and_turns_when_he_is_down_to_two()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Garruk Relentless // Garruk, the Veil-Cursed", "{3}{G}");
        Loyal(game, it, "[0]", text: "wolf");
        Assert.Equal(("2/2 Green Creature Wolf", 3, "Garruk Relentless"), (Made(game), Loyalty(game, it), Faced(game, it)));
        var foe = Foe(game, 1, 4);
        Loyal(game, it, "[0]", text: "damage");
        Assert.Equal(("3", 2, "Garruk, the Veil-Cursed", "Black Green Planeswalker Garruk"), (Hurt(game, foe), Loyalty(game, it), Faced(game, it), Looks(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Garruk_the_Veil_Cursed_makes_a_deadly_Wolf_and_trades_a_creature_for_one_in_the_library(bool creature)
    {
        var game = Start(new Do("Ox|Wolf"));
        var it = Flipped(game, "Garruk Relentless // Garruk, the Veil-Cursed", 2);
        Put(game, Body("Ox"), P0, Zone.Library);
        var foe = Foe(game);
        if (creature)
        {
            Loyal(game, it, "[+1]");
            Assert.Equal(("1/1 Black Creature Wolf", "1/1 Deathtouch"), (Made(game), Is(game, Tokens(game)[0].Id)));
        }
        Loyal(game, it, "[-1]");
        Assert.Equal((creature ? "Ox" : "", 0, Zone.Battlefield), (HandOf(game), Tokens(game).Count, In(game, foe)));
    }

    [Fact]
    public void Garruk_the_Veil_Cursed_strengthens_by_the_creature_cards_in_your_graveyard()
    {
        var game = Start();
        var it = Flipped(game, "Garruk Relentless // Garruk, the Veil-Cursed", 3);
        var (mine, foe) = (Mine(game), Foe(game));
        foreach (var x in new[] { 1, 2, 3 }) Grave(game, Body("Ox"));
        Grave(game, Trick());
        Grave(game, Body("Theirs"), P1);
        Loyal(game, it, "[-3]");
        Assert.Equal("5/5 Trample; 2/2", Is(game, mine, foe));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Theory]
    [InlineData("{2}{R}{G}{G}", 20, 5)]
    [InlineData("{2}{R}{R}{G}", 20, 5)]
    [InlineData("{2}{R}{G}", 18, 3)]
    public void Lukka_Bound_to_Ruin_enters_with_two_fewer_if_life_was_paid(string mana, int life, int loyalty)
    {
        var game = Start();
        var it = As(game, "Lukka, Bound to Ruin", mana);
        Assert.Equal((life, loyalty), (Life(game), Loyalty(game, it)));
    }

    [Fact]
    public void Lukka_Bound_to_Ruin_adds_mana_for_creatures_and_makes_a_toxic_Beast()
    {
        var game = Start();
        var it = Walker(game, "Lukka, Bound to Ruin", 5);
        var (ox, sorcery, dragon, axe) = (Held(game, Body("Ox")), Held(game, Trick("{R}")), Put(game, "Shivan Dragon"), Put(game, "Bonesplitter"));
        Loyal(game, it, "[+1]");
        Assert.Equal(("RG", 6), (string.Concat(game.P0().RestrictedList.Select(x => ManaCost.Symbol(x.Color.Value)).Order().Reverse()), Loyalty(game, it)));
        game.Emit(new PriorityGiven(P0));
        var offered = game.LegalActions(P0);
        Assert.Equal((true, false, true, false), (offered.Any(x => x is CastSpell cast && cast.Card == ox), offered.Any(x => x is CastSpell cast && cast.Card == sorcery), offered.Any(x => x is ActivateAbility use && use.Source == dragon), offered.Any(x => x is ActivateAbility use && use.Source == axe)));
        Loyal(game, it, "[-1]");
        var beast = Tokens(game).Single().Id;
        Assert.Equal("3/3 Green Creature Beast Phyrexian", Looks(game, beast));
        Turn(game, P0);
        Fight(game, [beast]);
        Assert.Equal((17, 1), (Life(game, P1), game.P1().Poison));
    }

    [Fact]
    public void Lukka_Bound_to_Ruin_divides_the_greatest_power_among_your_creatures()
    {
        var game = Start(new Do("Foe|Jace Beleren"));
        var it = Walker(game, "Lukka, Bound to Ruin", 5);
        var (big, foe, jace) = (Mine(game, 6, 6), Foe(game, 9, 9), Walker(game, "Jace Beleren", 5, P1));
        Mine(game, 3, 3);
        Say(game, "how much", "4");
        Loyal(game, it, "[-4]", settle: false);
        Dies(game, big);
        Settle(game);
        Assert.Equal(("4", 3, "20:20"), (Hurt(game, foe), Loyalty(game, jace), Lives(game)));
    }

    [Fact]
    public void Ajani_Caller_of_the_Pride_strengthens_lifts_and_calls_a_Cat_for_each_life()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Ajani, Caller of the Pride", "{1}{W}{W}");
        var mine = Mine(game);
        Loyal(game, it, "[+1]");
        Assert.Equal(("3/3", 5), (Is(game, mine), Loyalty(game, it)));
        Loyal(game, it, "[-3]");
        Assert.Equal("3/3 DoubleStrike,Flying", Is(game, mine));
        var wall = Foe(game, 0, 9);
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (wall, mine)));
        Go(game, Step.CombatDamage);
        Assert.Equal(14, Life(game, P1));
        Turn(game, P1);
        Assert.Equal("3/3", Is(game, mine));
        Gain(game, -13);
        Loyal(game, it, "[-8]", with: 8);
        Assert.Equal((7, "2/2 White Creature Cat"), (Tokens(game).Count, Looks(game, Tokens(game)[6].Id)));
    }

    [Fact]
    public void Tezzeret_Master_of_Metal_digs_for_an_artifact_and_drains_for_each()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Tezzeret, Master of Metal", "{4}{U}{B}");
        Deck(game, "Ox:2 Forest Golem:3:Artifact Hound:2");
        Loyal(game, it, "[+1]");
        Assert.Equal(("Golem", "Hound", "Forest,Ox", 6), (HandOf(game), Topmost(game), Bottoms(game, 2), Loyalty(game, it)));
        Stone(game);
        Put(game, Golem(), P0);
        Stone(game, P1);
        Loyal(game, it, "[-3]");
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Tezzeret_Master_of_Metal_takes_their_artifacts_and_creatures_for_good()
    {
        var game = Start(new Do("P1"));
        var it = Walker(game, "Tezzeret, Master of Metal", 8);
        var ids = new[] { Foe(game), Stone(game, P1), Charm(game, P1), Put(game, "Plains", P1) };
        Loyal(game, it, "[-8]");
        Turn(game, P1);
        Assert.Equal("0,0,1,1", string.Join(",", ids.Select(x => Whose(game, x).Value)));
    }

    [Theory]
    [InlineData("P1", 40, 20, 2, 1)]
    [InlineData("P0", 20, 40, 1, 2)]
    public void Jace_Beleren_draws_for_all_or_one_and_mills_twenty(string whom, int mine, int theirs, int held, int heldByThem)
    {
        var game = Start(new Do(whom));
        var it = Play(game, "Jace Beleren", "{1}{U}{U}");
        Loyal(game, it, "[+2]");
        Assert.Equal((1, 1, 5), (Hand(game), Hand(game, P1), Loyalty(game, it)));
        Loyal(game, it, "[-1]");
        Assert.Equal((heldByThem, held), (Hand(game), Hand(game, P1)));
        foreach (var who in new[] { P0, P1 }) while (Library(game, who) < 40) Top(game, "Forest", who);
        Loyal(game, it, "[-10]", with: 10);
        Assert.Equal((mine, theirs, whom == "P0" ? 21 : 1), (Library(game), Library(game, P1), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("Mine|Second", "3/3 Trample; 3/3 Trample")]
    [InlineData("Mine", "4/4 Trample; 2/2")]
    public void Vivien_Arkbow_Ranger_distributes_two_counters(string wants, string become)
    {
        var game = Start(new Do(wants));
        var it = Play(game, "Vivien, Arkbow Ranger", "{1}{G}{G}{G}");
        var (mine, second) = (Mine(game), Mine(game, name: "Second"));
        Loyal(game, it, "[+1]");
        Assert.Equal((become, 5), (Is(game, mine, second), Loyalty(game, it)));
        Turn(game, P1);
        Assert.Equal(become.Replace(" Trample", ""), Is(game, mine, second));
    }

    [Theory]
    [InlineData("Foe", "0,4", 6)]
    [InlineData("Jace Beleren", "0,0", 2)]
    public void Vivien_Arkbow_Ranger_has_your_creature_bite_a_creature_or_planeswalker(string wants, string hurt, int loyalty)
    {
        var game = Start(new Do(wants + "|Mine"));
        var it = Walker(game, "Vivien, Arkbow Ranger", 4);
        var (mine, foe, jace) = (Mine(game, 4, 4), Foe(game, 5, 5), Walker(game, "Jace Beleren", 6, P1));
        Loyal(game, it, "[-3]");
        Assert.Equal((hurt, loyalty), (Hurt(game, mine, foe), Loyalty(game, jace)));
    }

    [Theory]
    [InlineData(true, "Ox")]
    [InlineData(false, "")]
    public void Vivien_Arkbow_Ranger_fetches_a_creature_card_from_outside_the_game(bool yes, string hand)
    {
        var game = Start(new Do("Ox|Trick|Theirs", yes: yes, few: !yes));
        var it = Walker(game, "Vivien, Arkbow Ranger", 5);
        Outside(game, Body("Ox"));
        Outside(game, Trick());
        Outside(game, Body("Theirs"), P1);
        Loyal(game, it, "[-5]");
        Assert.Equal(hand, HandOf(game));
        if (yes) Assert.DoesNotContain("T", Offer(game) ?? "");
    }

    [Fact]
    public void Teferi_Master_of_Time_loots_at_instant_speed_in_any_turn_but_once_a_turn()
    {
        var game = Start(new Do("Junk"));
        var it = Play(game, "Teferi, Master of Time", "{2}{U}{U}");
        foreach (var i in new[] { 1, 2, 3 }) Junk(game);
        game.Take(Ways(game, it, "[+1]").Single(), P0);
        Settle(game);
        Assert.Equal(("1-1", 4, 0), (Flow(game), Loyalty(game, it), Ways(game, it).Count));
        Turn(game, P1, Step.Upkeep);
        As(game, Trick("{1}", "Instant"), "{1}", by: P1, settle: false);
        game.Take(Ways(game, it, "[+1]").Single(), P0);
        Settle(game);
        Assert.Equal(("2-2", 5, 0), (Flow(game), Loyalty(game, it), Ways(game, it).Count));
    }

    [Fact]
    public void Teferi_Master_of_Time_phases_out_a_creature_until_its_controllers_next_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Walker(game, "Teferi, Master of Time", 3);
        var foe = Foe(game);
        var axe = Wear(game, "Bonesplitter", foe, P1);
        Mine(game);
        Loyal(game, it, "[-3]");
        Assert.Equal((true, true, "Foe"), (game.State.Object(foe).PhasedOut, game.State.Object(axe).PhasedOut, Offer(game)));
        Turn(game, P1, Step.Untap);
        Assert.Equal((false, "4/2"), (game.State.Object(foe).PhasedOut, PT(game, foe)));
    }

    [Fact]
    public void Teferi_Master_of_Time_takes_two_extra_turns()
    {
        var game = Start();
        var it = Walker(game, "Teferi, Master of Time", 10);
        Loyal(game, it, "[-10]");
        Assert.Equal([P0, P0], game.ExtraTurns);
        var from = game.Log.Count;
        game.Run(maxTurns: game.State.Turn + 3);
        Assert.Equal("0,0,1", string.Join(",", game.Log.Skip(from).OfType<TurnBegan>().Select(x => x.Player.Value).Take(3)));
    }

    [Fact]
    public void Karn_Liberated_exiles_from_hand_and_battlefield_and_begins_again_with_what_he_exiled()
    {
        var game = Start(new Do("P1|Stone"), new Do("Ox"));
        var it = Play(game, "Karn Liberated", "{7}");
        var (ox, junk, stone) = (Held(game, Body("Ox"), P1), Junk(game, P1), Stone(game, P1));
        Loyal(game, it, "[+4]");
        Assert.Equal(("Exile,Hand", 10), (Zones(game, ox, junk), Loyalty(game, it)));
        Loyal(game, it, "[-3]");
        Assert.Equal((Zone.Exile, 7), (In(game, stone), Loyalty(game, it)));
        Exiled(game, Body("Unlinked"), P1);
        Gain(game, -7);
        Loyal(game, it, "[-14]", with: 14);
        Assert.Equal(("Ox,Stone", "", "20:20", "7,7"), (Board(game), Board(game, P1), Lives(game), $"{Hand(game)},{Hand(game, P1)}"));
    }

    [Fact]
    public void Gideon_Blackblade_is_a_creature_that_takes_no_damage_in_your_turn()
    {
        var game = Start();
        var it = Play(game, "Gideon Blackblade", "{1}{W}{W}");
        var foe = Foe(game);
        Assert.Equal(("4/4 White Creature Planeswalker Gideon Human Soldier", "4/4 Indestructible"), (Looks(game, it), Is(game, it)));
        Hit(game, foe, it, 3);
        Assert.Equal((4, 0), (Loyalty(game, it), Damage(game, it)));
        Turn(game, P1);
        Assert.Equal("White Planeswalker Gideon", Looks(game, it));
        Hit(game, foe, it, 3);
        Assert.Equal(1, Loyalty(game, it));
    }

    [Theory]
    [InlineData("Vigilance")]
    [InlineData("Lifelink")]
    [InlineData("Indestructible")]
    public void Gideon_Blackblade_gives_another_creature_a_keyword_of_your_choice(string keyword)
    {
        var game = Start(new Do("Mine", says: keyword));
        var it = Walker(game, "Gideon Blackblade", 4);
        var mine = Mine(game);
        Foe(game);
        Loyal(game, it, "[+1]");
        Assert.Equal(("2/2 " + keyword, "Mine", 5), (Is(game, mine), Offer(game), Loyalty(game, it)));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Fact]
    public void Gideon_Blackblade_exiles_a_nonland_permanent()
    {
        var game = Start(new Do("Stone"));
        var it = Walker(game, "Gideon Blackblade", 7);
        var stone = Stone(game, P1);
        Put(game, "Plains", P1);
        Loyal(game, it, "[-6]");
        Assert.Equal((Zone.Exile, "Gideon Blackblade,Stone"), (In(game, stone), Offer(game)));
    }

    [Fact]
    public void Liliana_of_the_Veil_has_each_player_discard_and_one_sacrifice_a_creature()
    {
        var game = Start(new Do("P1|Junk"), new Do("Second|Kept"));
        var it = Play(game, "Liliana of the Veil", "{1}{B}{B}");
        Junk(game);
        Junk(game, name: "Mine");
        Junk(game, P1);
        Junk(game, P1, "Kept");
        Loyal(game, it, "[+1]");
        Assert.Equal(("Mine", "Junk", 4), (HandOf(game), HandOf(game, P1), Loyalty(game, it)));
        var ids = new[] { Foe(game), Foe(game, name: "Second"), Stone(game, P1), Mine(game) };
        Loyal(game, it, "[-2]");
        Assert.Equal(("Battlefield,Graveyard,Battlefield,Battlefield", "Foe,Second"), (Zones(game, ids), Offer(game, who: P1)));
    }

    [Theory]
    [InlineData("Plains", "Graveyard,Graveyard,Battlefield")]
    [InlineData("Foe", "Battlefield,Battlefield,Graveyard")]
    public void Liliana_of_the_Veil_has_a_player_give_up_one_of_two_piles(string keeps, string zones)
    {
        var game = Start(new Do("P1"), new Do());
        var it = Walker(game, "Liliana of the Veil", 6);
        var ids = new[] { Foe(game), Stone(game, P1), Put(game, "Plains", P1) };
        var mine = Mine(game);
        Say(game, "pile", "Foe|Stone");
        Say(game, "pile", keeps == "Plains" ? "Foe" : "Plains", P1);
        Loyal(game, it, "[-6]");
        Assert.Equal((zones, Zone.Battlefield), (Zones(game, ids), In(game, mine)));
    }

    [Theory]
    [InlineData("Golem", "3/3", "U")]
    [InlineData("Stone", "", "U")]
    [InlineData("Mine", "2/2", "U")]
    public void Tezzeret_Cruel_Captain_gains_loyalty_for_artifacts_and_untaps_strengthening_an_artifact_creature(string wants, string size, string turned)
    {
        var game = Start(new Do(wants));
        var it = Play(game, "Tezzeret, Cruel Captain", "{3}");
        var ids = new Dictionary<string, ObjectId> { ["Golem"] = Come(game, Golem()), ["Stone"] = Come(game, Thing("Stone", "{2}", "Artifact")), ["Mine"] = Come(game, Body("Mine")) };
        Come(game, Golem("Theirs"), P1);
        Assert.Equal(6, Loyalty(game, it));
        Tire(game, [.. ids.Values]);
        Loyal(game, it, "[0]");
        var at = ids[wants];
        Assert.Equal((size, turned, wants == "Golem" ? 1 : 0, 1), (Now(game, at).IsCreature ? PT(game, at) : "", Turned(game, at), Counters(game, at), ids.Values.Count(x => !Tapped(game, x))));
        Assert.Equal("Golem,Mine,Stone,Theirs", Offer(game));
    }

    [Fact]
    public void Tezzeret_Cruel_Captain_finds_a_cheap_artifact()
    {
        var game = Start(new Do("Two|One"));
        var it = Walker(game, "Tezzeret, Cruel Captain", 4);
        Put(game, Thing("One", "{1}", "Artifact"), P0, Zone.Library);
        Put(game, Thing("Two", "{2}", "Artifact"), P0, Zone.Library);
        Put(game, Thing("Charm", "{1}", "Enchantment"), P0, Zone.Library);
        Loyal(game, it, "[-3]");
        Assert.Equal(("One", "One", true), (HandOf(game), Offer(game), Shuffled(game)));
    }

    [Theory]
    [InlineData("Stone", "3/3 Colorless Artifact Creature Robot")]
    [InlineData("Golem", "5/5 Green Artifact Creature Golem")]
    public void Tezzeret_Cruel_Captains_emblem_puts_three_counters_on_an_artifact_that_becomes_a_Robot(string wants, string looks)
    {
        var game = Start(new Do(wants));
        var it = Walker(game, "Tezzeret, Cruel Captain", 7);
        var at = wants == "Stone" ? Put(game, Thing("Stone", "{2}", "Artifact"), P0) : Put(game, Body("Golem", type: "Golem", cost: "{G}") with { Types = ["Artifact", "Creature"] }, P0);
        game.Emit(new CountersChanged(it, "loyalty", 7 - Loyalty(game, it)));
        Loyal(game, it, "[-7]");
        Emblem(game);
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(0, Counters(game, at));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(looks, Looks(game, at));
        Turn(game, P1);
        Assert.Equal(looks, Looks(game, at));
    }

    [Theory]
    [InlineData("Aura", 1)]
    [InlineData("Creature", 0)]
    [InlineData("later", 0)]
    public void The_Unluckiest_Planeswalker_makes_a_Gremlin_for_an_Aura_cast_with_her_mana(string what, int gremlins)
    {
        var game = Start(new Do("Mine", says: "W"));
        var it = Play(game, "The Unluckiest Planeswalker", "{2}{R}");
        Mine(game);
        Loyal(game, it, "[+1]");
        Assert.Equal(("W", 5), (Pooled(game), Loyalty(game, it)));
        var card = what == "Creature" ? Held(game, Body("Ox", cost: "{W}")) : Held(game, "Holy Strength");
        game.Emit(new PriorityGiven(P0));
        if (what == "later") Pool(game, "{W}");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal((gremlins, Zone.Battlefield), (Tokens(game).Count, In(game, card)));
        if (gremlins == 1) Assert.Equal("1/1 Red Creature Gremlin", Made(game));
    }

    [Fact]
    public void The_Unluckiest_Planeswalker_draws_twice_your_Auras_and_passes_on_those_attached_to_you()
    {
        var game = Start(new Do("Mine|P1"), new Do("P0"));
        var it = Walker(game, "The Unluckiest Planeswalker", 4);
        var mine = Mine(game);
        Wear(game, "Holy Strength", mine);
        Charm(game);
        Turn(game, P1);
        var curse = As(game, "Curse of Thirst", "{4}{B}", by: P1);
        Assert.Equal(P0, game.State.Object(curse).AttachedToPlayer);
        Turn(game, P0);
        foreach (var i in new[] { 1, 2, 3 }) Junk(game);
        Loyal(game, it, "[-3]");
        Assert.Equal(("2-3", 2, P1), (Flow(game), Hand(game), game.State.Object(curse).AttachedToPlayer));
    }

    [Theory]
    [InlineData("Ox:3", true)]
    [InlineData("Ox:4", false)]
    [InlineData("Forest", true)]
    [InlineData("Rune:1:Instant", false)]
    public void Nissa_Steward_of_Elements_enters_with_X_and_puts_a_land_or_cheap_creature_onto_the_battlefield(string top, bool put)
    {
        var game = Start();
        var it = As(game, "Nissa, Steward of Elements", "{3}{G}{U}");
        Assert.Equal(3, Loyalty(game, it));
        var card = Deck(game, top)[0];
        Loyal(game, it, "[0]");
        Assert.Equal(put ? Zone.Battlefield : Zone.Library, In(game, card));
        if (!put) Assert.Equal(card, game.P0().Library[0]);
        Loyal(game, it, "[+2]");
        Assert.Equal(("2", 5), (Scried(game), Loyalty(game, it)));
    }

    [Fact]
    public void Nissa_Steward_of_Elements_wakes_two_lands_that_attack_at_once()
    {
        var game = Start(new Do("Island|Forest|Plains"));
        var it = Walker(game, "Nissa, Steward of Elements", 6);
        var (one, two, three) = (Put(game, "Island"), Put(game, "Forest"), Put(game, "Mountain"));
        Put(game, "Plains", P1);
        Tire(game, one, two, three);
        Loyal(game, it, "[-6]");
        Assert.Equal(("UUT", "5/5 Flying,Haste; 5/5 Flying,Haste", "5/5 Colorless Creature Land Elemental Island", "Forest,Island,Mountain"), (Turned(game, one, two, three), Is(game, one, two), Looks(game, one), Offer(game)));
        Turn(game, P1);
        Assert.False(Now(game, one).IsCreature);
    }

    [Fact]
    public void Gideon_Ally_of_Zendikar_fights_makes_Knights_and_strengthens_all()
    {
        var game = Start();
        var it = Play(game, "Gideon, Ally of Zendikar", "{2}{W}{W}");
        var foe = Foe(game);
        Loyal(game, it, "[+1]");
        Assert.Equal(("5/5 White Creature Planeswalker Ally Gideon Human Soldier", "5/5 Indestructible", 5), (Looks(game, it), Is(game, it), Loyalty(game, it)));
        Hit(game, foe, it, 3);
        Assert.Equal((5, 0), (Loyalty(game, it), Damage(game, it)));
        Turn(game, P1);
        Hit(game, foe, it, 1);
        Assert.Equal((4, false), (Loyalty(game, it), Now(game, it).IsCreature));
        Loyal(game, it, "[0]");
        Assert.Equal("2/2 White Creature Ally Knight", Made(game));
        Loyal(game, it, "[-4]");
        Emblem(game);
        Assert.Equal(("3/3 White Creature Ally Knight", "2/2"), (Made(game), PT(game, foe)));
    }

    [Theory]
    [InlineData(2, "3/3,3/3,2/2")]
    [InlineData(1, "2/2,2/2,2/2")]
    public void Gideon_the_Oathsworn_strengthens_two_or_more_attackers_that_are_no_Gideons(int attackers, string sizes)
    {
        var game = Start();
        var it = Play(game, "Gideon, the Oathsworn", "{4}{W}{W}");
        var ids = new[] { Mine(game), Mine(game), Mine(game) };
        Loyal(game, it, "[+2]");
        Assert.Equal(("5/5 White Creature Planeswalker Gideon Soldier", "5/5", 6), (Looks(game, it), Is(game, it), Loyalty(game, it)));
        Hit(game, Foe(game), it, 3);
        Assert.Equal((6, 0), (Loyalty(game, it), Damage(game, it)));
        Turn(game, P0);
        Loyal(game, it, "[+2]");
        Declare(game, [it, .. ids.Take(attackers)]);
        Assert.Equal((sizes, 0), (string.Join(",", ids.Select(x => PT(game, x))), Counters(game, it)));
    }

    [Theory]
    [InlineData(10, Zone.Exile)]
    [InlineData(9, Zone.Graveyard)]
    public void Gideon_the_Oathsworn_exiles_himself_and_all_their_creatures(int loyalty, Zone zone)
    {
        var game = Start();
        var it = Walker(game, "Gideon, the Oathsworn", loyalty);
        var (foe, other, stone, mine) = (Foe(game), Foe(game), Stone(game, P1), Mine(game));
        Loyal(game, it, "[-9]");
        Assert.Equal((zone, "Exile,Exile,Battlefield,Battlefield"), (In(game, it), Zones(game, foe, other, stone, mine)));
    }

    [Theory]
    [InlineData("{4}{B}{B}", 20, 6)]
    [InlineData("{4}{B}", 18, 4)]
    public void Vraska_Betrayals_Sting_draws_for_life_and_proliferates(string mana, int life, int loyalty)
    {
        var game = Start();
        var it = As(game, "Vraska, Betrayal's Sting", mana);
        Assert.Equal((life, loyalty), (Life(game), Loyalty(game, it)));
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 1);
        game.Emit(new PoisonChanged(P1, 1));
        Loyal(game, it, "[0]");
        Assert.Equal(("1-0", life - 1, loyalty + 1, 2, 2), (Flow(game), Life(game), Loyalty(game, it), Counters(game, mine), game.P1().Poison));
    }

    [Fact]
    public void Vraska_Betrayals_Sting_turns_a_creature_into_a_Treasure()
    {
        var game = Start(new Do("Serra Angel"), new Do(says: "Blue"));
        var it = Walker(game, "Vraska, Betrayal's Sting", 6);
        var angel = Put(game, "Serra Angel", P1);
        Loyal(game, it, "[-2]");
        Assert.Equal(("White Artifact Treasure", "", 4), (Looks(game, angel), Kw(game, angel), Loyalty(game, it)));
        Turn(game, P1);
        Assert.Equal("White Artifact Treasure", Looks(game, angel));
        As(game, Body("Ox", cost: "{U}"), "", by: P1);
        Assert.Equal(Zone.Graveyard, In(game, angel));
    }

    [Theory]
    [InlineData(2, 9)]
    [InlineData(9, 9)]
    public void Vraska_Betrayals_Sting_brings_a_player_to_nine_poison_counters(int had, int has)
    {
        var game = Start(new Do("P1"));
        var it = Walker(game, "Vraska, Betrayal's Sting", 9);
        game.Emit(new PoisonChanged(P1, had));
        Loyal(game, it, "[-9]");
        Assert.Equal((has, 0), (game.P1().Poison, game.P0().Poison));
    }

    [Fact]
    public void The_Aetherspark_cannot_be_attacked_while_worn_and_grows_with_its_bearers_damage_in_your_turn()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "The Aetherspark", "{4}");
        var (mine, foe) = (Mine(game), Foe(game));
        Loyal(game, it, "[+1]");
        Assert.Equal((mine, "3/3", 5, "Mine"), (game.State.Object(it).AttachedTo, PT(game, mine), Loyalty(game, it), Offer(game)));
        Fight(game, [mine]);
        Assert.Equal((17, 8), (Life(game, P1), Loyalty(game, it)));
        Turn(game, P1);
        Of(game, P1).At = it;
        Assert.Equal("", Declare(game, foe));
        Of(game, P1).At = null;
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(mine));
        Fight(game, [foe], (mine, foe));
        Assert.Equal((Zone.Graveyard, 8), (In(game, foe), Loyalty(game, it)));
        Dies(game, mine);
        foe = Foe(game);
        Of(game, P1).At = it;
        Assert.Equal("Foe", Declare(game, foe));
        Strike(game);
        Assert.Equal(6, Loyalty(game, it));
    }

    [Fact]
    public void The_Aetherspark_draws_two_and_adds_ten_of_one_color()
    {
        var game = Start(new Do(says: "Red"));
        var it = Walker(game, "The Aetherspark", 15);
        Loyal(game, it, "[-5]");
        Assert.Equal((2, 10), (Hand(game), Loyalty(game, it)));
        Loyal(game, it, "[-10]");
        Assert.Equal("RRRRRRRRRR", Pooled(game));
    }

    [Fact]
    public void Ugin_the_Spirit_Dragon_burns_and_exiles_colored_permanents_of_small_value()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Ugin, the Spirit Dragon", "{8}");
        Loyal(game, it, "[+2]");
        Assert.Equal(("20:17", 9), (Lives(game), Loyalty(game, it)));
        var ids = new[] { Foe(game), Foe(game, name: "Dear", cost: "{2}{G}"), Stone(game, P1), Mine(game), Put(game, "Plains", P1), Token(game, P1, cost: "{R}") };
        Loyal(game, it, "[-X]", x: 2);
        Assert.Equal("Exile,Battlefield,Battlefield,Exile,Battlefield", Zones(game, ids[..5]));
        Assert.Empty(Tokens(game, P1));
    }

    [Fact]
    public void Ugin_the_Spirit_Dragon_gains_seven_draws_seven_and_puts_up_to_seven_permanents()
    {
        var game = Start();
        var it = Walker(game, "Ugin, the Spirit Dragon", 10);
        Deck(game, "Forest Ox:9 Rune:1:Instant Cat:5 Island Stone:2:Artifact Hound:3");
        foreach (var i in Enumerable.Range(1, 3)) Held(game, Body("Held" + i));
        Say(game, "", "Forest|Ox|Cat|Stone|Hound|Held1|Held2|Held3|Rune");
        Loyal(game, it, "[-10]");
        Assert.Equal((27, "7-0", "Cat,Forest,Held1,Held2,Hound,Ox,Stone", "Held3,Island,Rune"), (Life(game), Flow(game), Board(game), HandOf(game)));
    }

    [Fact]
    public void Vivien_Champion_of_the_Wilds_gives_creatures_flash_and_one_reach_and_vigilance_until_your_next_turn()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Vivien, Champion of the Wilds", "{2}{G}");
        var mine = Mine(game);
        Loyal(game, it, "[+1]");
        Assert.Equal(("2/2 Reach,Vigilance", 5), (Is(game, mine), Loyalty(game, it)));
        Turn(game, P1);
        Assert.Equal(("2/2 Reach,Vigilance", true, false), (Is(game, mine), For(game, Held(game, Body("Ox")), "{1}{G}"), For(game, Held(game, Trick()), "{1}")));
        Turn(game, P0);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Theory]
    [InlineData("Ox", true)]
    [InlineData("Rune", false)]
    public void Vivien_Champion_of_the_Wilds_exiles_one_of_three_cards_face_down_to_cast_if_a_creature(string wants, bool castable)
    {
        var game = Start(new Do(wants));
        var it = Walker(game, "Vivien, Champion of the Wilds", 4);
        var cards = Deck(game, "Ox:2 Rune:1:Instant Forest Hound:2");
        Loyal(game, it, "[-2]");
        var card = cards[wants == "Ox" ? 0 : 1];
        Assert.Equal((Zone.Exile, true, 2, "Hound"), (In(game, card), game.State.Object(card).FaceDown, cards.Take(3).Count(x => game.P0().Library.TakeLast(2).Contains(x)), Topmost(game)));
        Dies(game, it);
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(castable, CanCast(game, card));
        if (!castable) return;
        As(game, card, "{2}");
        Assert.Equal("2/2", Is(game, card));
    }

    [Fact]
    public void Tezzeret_Master_of_the_Bridge_gives_creature_and_planeswalker_spells_affinity()
    {
        var game = Start(new Do("Stone"));
        var it = Play(game, "Tezzeret, Master of the Bridge", "{4}{U}{B}");
        var (ox, walker, spell) = (Held(game, Body("Ox", cost: "{4}{G}")), Held(game, Thing("Walker", "{4}{G}", "Planeswalker")), Held(game, Trick("{4}{G}")));
        Stone(game);
        Stone(game);
        Stone(game, P1);
        Assert.Equal((true, false, true, false), (For(game, ox, "{2}{G}"), For(game, ox, "{1}{G}"), For(game, walker, "{2}{G}"), For(game, spell, "{2}{G}")));
        Loyal(game, it, "[+2]");
        Assert.Equal(("22:18", 7), (Lives(game), Loyalty(game, it)));
        var dead = Grave(game, Thing("Stone", "{2}", "Artifact"));
        Loyal(game, it, "[-3]");
        Assert.Equal(Zone.Hand, In(game, dead));
    }

    [Fact]
    public void Tezzeret_Master_of_the_Bridge_puts_all_artifacts_among_ten_cards_onto_the_battlefield()
    {
        var game = Start();
        var it = Walker(game, "Tezzeret, Master of the Bridge", 8);
        var cards = Deck(game, "Stone:9:Artifact Ox:2 Rock:2:Artifact Forest Forest Forest Forest Forest Forest Last:1:Artifact Eleventh:1:Artifact");
        Loyal(game, it, "[-8]");
        Assert.Equal(("Last,Rock,Stone", 7, Zone.Library), (Board(game), game.P0().Exile.Count, In(game, cards[^1])));
    }

    [Theory]
    [InlineData(true, "Graveyard,Battlefield,Library")]
    [InlineData(false, "Battlefield,Library,Library")]
    public void Vivien_on_the_Hunt_trades_a_creature_for_one_a_mana_dearer(bool yes, string zones)
    {
        var game = Start(new Do("Mine|Four|Three", yes: yes, few: !yes));
        var it = Play(game, "Vivien on the Hunt", "{4}{G}{G}");
        var ids = new[] { Mine(game), Put(game, Body("Three", cost: "{3}"), P0, Zone.Library), Put(game, Body("Four", cost: "{4}"), P0, Zone.Library) };
        Loyal(game, it, "[+2]");
        Assert.Equal((zones, 6), (Zones(game, ids), Loyalty(game, it)));
    }

    [Theory]
    [InlineData("Ox|Hound", "Hand,Graveyard,Hand,Graveyard,Graveyard,Library")]
    [InlineData("Ox", "Hand,Graveyard,Graveyard,Graveyard,Graveyard,Library")]
    [InlineData("", "Graveyard,Graveyard,Graveyard,Graveyard,Graveyard,Library")]
    public void Vivien_on_the_Hunt_keeps_any_number_of_creatures_among_five_milled(string wants, string zones)
    {
        var game = Start();
        var it = Walker(game, "Vivien on the Hunt", 4);
        Grave(game, Body("Old"));
        var cards = Deck(game, "Ox:2 Rune:1:Instant Hound:3 Forest Forest Cat:1");
        Say(game, "", wants);
        Loyal(game, it, "[+1]");
        Assert.Equal((zones, "Hound,Ox"), (Zones(game, cards), Offer(game)));
        Loyal(game, it, "[-1]");
        Assert.Equal("4/4 Green Creature Rhino Warrior", Made(game));
    }

    [Fact]
    public void Grand_Master_of_Flowers_is_a_Dragon_God_with_seven_loyalty()
    {
        var game = Start();
        var it = Play(game, "Grand Master of Flowers", "{2}{W}{W}");
        Count(game, it, "loyalty", 3);
        Assert.Equal("White Planeswalker Bahamut", Looks(game, it));
        Count(game, it, "loyalty", 1);
        Assert.Equal(("7/7 White Creature Dragon God", "7/7 Flying,Indestructible"), (Looks(game, it), Is(game, it)));
        Hit(game, Foe(game), it, 2);
        Assert.Equal((7, 2), (Loyalty(game, it), Damage(game, it)));
        Assert.Equal(2, Ways(game, it, "[+1]").Count);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("Vigilance", false)]
    [InlineData("DoubleStrike", false)]
    [InlineData("FirstStrike", false)]
    public void Grand_Master_of_Flowers_keeps_a_creature_from_attacking_and_blocking_until_your_next_turn(string keyword, bool held)
    {
        var game = Start(new Do("Foe"));
        var it = Walker(game, "Grand Master of Flowers", 3);
        var (foe, mine) = (Foe(game, keywords: keyword), Mine(game));
        if (!held)
        {
            Foe(game, name: "Other");
            Loyal(game, it, "[+1]", text: "attack");
            Assert.Equal("Mine,Other", Offer(game));
            return;
        }
        Loyal(game, it, "[+1]", text: "attack");
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (foe, mine)));
        Turn(game, P1);
        Assert.Equal("", Declare(game, foe));
        Turn(game, P0, Step.Untap);
        Declare(game, mine);
        Assert.Equal("Foe", Blocks(game, (foe, mine)));
    }

    [Theory]
    [InlineData(Zone.Library)]
    [InlineData(Zone.Graveyard)]
    public void Grand_Master_of_Flowers_finds_a_Monk_of_the_Open_Hand(Zone zone)
    {
        var game = Start(new Do("Monk of the Open Hand"));
        var it = Walker(game, "Grand Master of Flowers", 3);
        var monk = Put(game, "Monk of the Open Hand", P0, zone);
        var other = Put(game, Body("Ox"), P0, zone);
        Loyal(game, it, "[+1]", text: "search");
        Assert.Equal(("Hand," + zone, 4), (Zones(game, monk, other), Loyalty(game, it)));
    }

    [Fact]
    public void Ellywick_Tumblestrum_ventures_on_from_room_to_room()
    {
        var game = Start();
        var it = Play(game, "Ellywick Tumblestrum", "{2}{G}{G}");
        Loyal(game, it, "[+1]");
        Assert.Equal((1, 5, "1"), (game.P0().DungeonRoom, Loyalty(game, it), Scried(game)));
        Say(game, "Venture", "Goblin Lair");
        Loyal(game, it, "[+1]");
        Assert.Equal((2, "1/1 Red Creature Goblin"), (game.P0().DungeonRoom, Made(game)));
    }

    [Theory]
    [InlineData("Ox", 20)]
    [InlineData("Ragavan, Nimble Pilferer", 23)]
    public void Ellywick_Tumblestrum_finds_a_creature_and_gains_three_for_a_legendary_one(string wants, int life)
    {
        var game = Start(new Do(wants));
        var it = Walker(game, "Ellywick Tumblestrum", 4);
        Deck(game, "Ox:1 Rune:1:Instant Forest Island Plains");
        Top(game, "Ragavan, Nimble Pilferer");
        Loyal(game, it, "[-2]");
        Assert.Equal((wants, life, "Ox,Ragavan, Nimble Pilferer", "Forest"), (HandOf(game), Life(game), Offer(game), Topmost(game)));
        Assert.Contains("Rune", Bottoms(game, 5));
    }

    [Fact]
    public void Ellywick_Tumblestrums_emblem_counts_the_dungeons_you_completed()
    {
        var game = Start();
        var it = Walker(game, "Ellywick Tumblestrum", 7);
        var (mine, foe) = (Mine(game), Foe(game));
        Loyal(game, it, "[-7]");
        Emblem(game);
        Assert.Equal("2/2 Haste,Trample; 2/2", Is(game, mine, foe));
        foreach (var dungeon in new[] { "Lost Mine of Phandelver", "Lost Mine of Phandelver", "Tomb of Annihilation" }) game.Emit(new DungeonCompleted(P0, dungeon));
        Assert.Equal("6/6 Haste,Trample; 2/2", Is(game, mine, foe));
    }

    [Theory]
    [InlineData("flying", "Flying")]
    [InlineData("first strike", "FirstStrike")]
    [InlineData("lifelink", "Lifelink")]
    [InlineData("vigilance", "Vigilance")]
    public void Elspeth_Resplendent_puts_two_counters_on_a_creature(string kind, string keyword)
    {
        var game = Start(new Do("Mine", says: kind));
        var it = Play(game, "Elspeth Resplendent", "{3}{W}{W}");
        var mine = Mine(game);
        Loyal(game, it, "[+1]");
        Turn(game, P1);
        Assert.Equal(("3/3 " + keyword, 1, 6), (Is(game, mine), Counters(game, mine), Loyalty(game, it)));
    }

    [Theory]
    [InlineData("Three")]
    [InlineData("Plains")]
    [InlineData("")]
    public void Elspeth_Resplendent_puts_a_cheap_permanent_with_a_shield_onto_the_battlefield(string wants)
    {
        var game = Start(new Do(wants, yes: wants != "", few: wants == ""));
        var it = Walker(game, "Elspeth Resplendent", 5);
        Deck(game, "Three:3 Four:4 Rune:1:Instant Plains Six:6 Seven:7 Eight:8 Two:2");
        Loyal(game, it, "[-3]");
        Assert.Equal((wants == "" ? "Elspeth Resplendent" : string.Join(",", new[] { "Elspeth Resplendent", wants }.Order()), "Two"), (Board(game), Topmost(game)));
        if (wants == "") return;
        Assert.Equal("Plains,Three", Offer(game));
        var put = game.State.Battlefield.Single(x => x.Id != it).Id;
        Assert.Equal(1, Counters(game, put, "shield"));
        if (wants == "Plains") return;
        Hit(game, it, put, 2);
        Assert.Equal((Zone.Battlefield, 0), (In(game, put), Counters(game, put, "shield")));
    }

    [Fact]
    public void Elspeth_Resplendent_makes_five_Angels()
    {
        var game = Start();
        var it = Walker(game, "Elspeth Resplendent", 7);
        Loyal(game, it, "[-7]");
        Assert.Equal((5, "3/3 White Creature Angel", true), (Tokens(game).Count, Looks(game, Tokens(game)[0].Id), Tokens(game).All(x => Has(game, x.Id, "Flying"))));
    }

    [Fact]
    public void Narset_Parter_of_Veils_lets_each_opponent_draw_one_card_a_turn()
    {
        var game = Start();
        Draws(game, 1, P1);
        Play(game, "Narset, Parter of Veils", "{1}{U}{U}");
        Draws(game, 2, P1);
        Draws(game, 2);
        Assert.Equal((1, 2), (Hand(game, P1), Hand(game)));
        Turn(game, P0);
        Draws(game, 3, P1);
        Assert.Equal(2, Hand(game, P1));
    }

    [Theory]
    [InlineData("Rune", true)]
    [InlineData("", false)]
    public void Narset_Parter_of_Veils_finds_a_noncreature_nonland_card(string wants, bool yes)
    {
        var game = Start(new Do(wants, yes: yes, few: !yes));
        var it = Walker(game, "Narset, Parter of Veils", 5);
        Deck(game, "Ox:1 Rune:1:Instant Forest Stone:2:Artifact Hound:3");
        Loyal(game, it, "[-2]");
        Assert.Equal((wants, "Hound", 3), (HandOf(game), Topmost(game), Loyalty(game, it)));
        if (yes) Assert.Equal(("Rune,Stone", "Forest,Ox,Stone"), (Offer(game), Bottoms(game, 3)));
        else Assert.Equal("Forest,Ox,Rune,Stone", Bottoms(game, 4));
    }

    [Fact]
    public void Worzel_the_Protectors_Cat_adds_loyalty_to_each_planeswalker_of_yours()
    {
        var game = Start();
        var it = Play(game, "Worzel, the Protector", "{1}{W}{W}{W}");
        Loyal(game, it, "[0]");
        var cat = Tokens(game).Single().Id;
        Assert.Equal(("1/1 White Creature Cat", 0), (Looks(game, cat), Abilities(game, cat).Count));
        var (jace, theirs) = (Walker(game, "Jace Beleren", 3), Walker(game, "Jace Beleren", 3, P1));
        game.Emit(new SummoningSicknessCleared(P0));
        Pay(game, cat, "{T}");
        Assert.Equal((5, 4, 3), (Loyalty(game, it), Loyalty(game, jace), Loyalty(game, theirs)));
    }

    [Theory]
    [InlineData("Plains")]
    [InlineData("Jace Beleren")]
    public void Worzel_the_Protector_finds_a_planeswalker_or_basic_Plains(string wants)
    {
        var game = Start(new Do(wants));
        var it = Walker(game, "Worzel, the Protector", 9);
        var cards = new[] { "Plains", "Forest", "Tundra", "Jace Beleren", "Shock", "Opt", "Plains" }.Reverse().Select(x => Top(game, x)).ToArray();
        Loyal(game, it, "[-1]");
        Assert.Equal((wants, "Jace Beleren,Plains", "Plains", 8), (HandOf(game), Offer(game), Topmost(game), Loyalty(game, it)));
        Assert.Equal(5, game.P0().Library.TakeLast(5).Count(cards.Contains));
        Loyal(game, it, "[-8]");
        var sprites = Tokens(game)[0];
        Assert.Equal((10, "Scryb Sprites", "1/1 Green Creature Faerie", "1/1 Flying", 1), (Tokens(game).Count, sprites.Card.Name, Looks(game, sprites.Id), Is(game, sprites.Id), sprites.Card.ManaCost.ManaValue));
    }

    [Theory]
    [InlineData("Charm", true)]
    [InlineData("", false)]
    public void Calix_Destinys_Hand_finds_an_enchantment(string wants, bool yes)
    {
        var game = Start(new Do(wants, yes: yes, few: !yes));
        var it = Play(game, "Calix, Destiny's Hand", "{2}{G}{W}");
        Deck(game, "Ox:1 Charm:1:Enchantment Forest Rite:2:Enchantment Hound:3");
        Loyal(game, it, "[+1]");
        Assert.Equal((wants, "Hound", 5), (HandOf(game), Topmost(game), Loyalty(game, it)));
        if (yes) Assert.Equal(("Charm,Rite", "Forest,Ox,Rite"), (Offer(game), Bottoms(game, 3)));
    }

    [Fact]
    public void Calix_Destinys_Hand_exiles_for_as_long_as_your_enchantment_stays_and_returns_enchantments()
    {
        var game = Start(new Do("Foe|Charm"));
        var it = Walker(game, "Calix, Destiny's Hand", 4);
        var (foe, charm) = (Foe(game), Charm(game));
        Loyal(game, it, "[-3]");
        Assert.Equal("Exile,Battlefield", Zones(game, foe, charm));
        Dies(game, charm);
        Assert.Equal("Battlefield,Graveyard", Zones(game, foe, charm));
        var (ox, theirs) = (Grave(game, Body("Ox")), Grave(game, Thing("Theirs", "{1}", "Enchantment"), P1));
        Loyal(game, it, "[-7]", with: 7);
        Assert.Equal("Battlefield,Graveyard,Graveyard", Zones(game, charm, ox, theirs));
    }

    [Theory]
    [InlineData("counter", "3/3")]
    [InlineData("haste", "2/2 Haste")]
    public void Domri_Chaos_Bringer_gives_riot_to_a_creature_cast_with_his_mana(string riot, string becomes)
    {
        var game = Start(new Do(says: "G"));
        var it = Play(game, "Domri, Chaos Bringer", "{2}{R}{G}");
        Loyal(game, it, "[+1]");
        Assert.Equal(("G", 6), (Pooled(game), Loyalty(game, it)));
        Say(game, "", riot);
        foreach (var (name, looks) in new[] { ("Ox", becomes), ("Cat", "2/2") })
        {
            var card = Held(game, Body(name, cost: "{G}"));
            if (name == "Cat") Pool(game, "{G}");
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
            Settle(game);
            Assert.Equal(looks, Is(game, card));
        }
    }

    [Theory]
    [InlineData("Ox|Cat", "Cat,Ox", "Forest,Hound")]
    [InlineData("Ox", "Ox", "Cat,Forest,Hound")]
    public void Domri_Chaos_Bringer_finds_up_to_two_creatures(string wants, string hand, string bottom)
    {
        var game = Start(new Do(wants));
        var it = Walker(game, "Domri, Chaos Bringer", 5);
        Deck(game, "Ox:1 Cat:1 Forest Hound:3 Island");
        Loyal(game, it, "[-3]");
        Assert.Equal((hand, bottom, "Island", "Cat,Hound,Ox"), (HandOf(game), Bottoms(game, bottom.Split(',').Length), Topmost(game), Offers(game)[0]));
    }

    [Fact]
    public void Domri_Chaos_Bringers_emblem_makes_a_Beast_at_each_end_step()
    {
        var game = Start();
        var it = Walker(game, "Domri, Chaos Bringer", 8);
        Loyal(game, it, "[-8]");
        Emblem(game);
        Go(game, Step.End);
        Assert.Equal(("4/4 Red Green Creature Beast", true), (Made(game), Has(game, Tokens(game)[0].Id, "Trample")));
        Turn(game, P1, Step.End);
        Assert.Equal((2, 0), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Aminatou_the_Fateshifter_draws_and_puts_one_back_and_reclaims_what_you_own()
    {
        var game = Start(new Do("Junk"));
        var it = Play(game, "Aminatou, the Fateshifter", "{W}{U}{B}");
        Junk(game);
        Loyal(game, it, "[+1]");
        Assert.Equal(("Forest", "Junk", 4), (HandOf(game), Topmost(game), Loyalty(game, it)));
        var (lent, theirs) = (Mine(game, name: "Lent"), Foe(game));
        Count(game, lent, "+1/+1", 1);
        game.Emit(new ControlChanged(lent, P1));
        Assert.Equal(P1, Whose(game, lent));
        Say(game, "", "Lent");
        Loyal(game, it, "[-1]");
        Assert.Equal((P0, Zone.Battlefield, "2/2", "Lent", P1), (Whose(game, lent), In(game, lent), PT(game, lent), Offer(game), Whose(game, theirs)));
    }

    [Theory]
    [InlineData("left")]
    [InlineData("right")]
    public void Aminatou_the_Fateshifter_exchanges_all_nonland_permanents(string way)
    {
        var game = Start(new Do(says: way));
        var it = Walker(game, "Aminatou, the Fateshifter", 7);
        var ids = new[] { Mine(game), Stone(game), Put(game, "Forest"), Foe(game), Put(game, "Plains", P1), it };
        Loyal(game, it, "[-6]");
        Turn(game, P1);
        Assert.Equal("1,1,0,0,1,0", string.Join(",", ids.Select(x => Whose(game, x).Value)));
    }

    [Theory]
    [InlineData("Stone|Mine|Plains", "UUUUTT")]
    [InlineData("Rock|Foe|Forest", "TTTTUU")]
    [InlineData("", "TUTUTU")]
    public void Teferi_Who_Slows_the_Sunset_untaps_yours_and_taps_theirs_of_three_kinds(string wants, string turned)
    {
        var game = Start();
        var it = Play(game, "Teferi, Who Slows the Sunset", "{2}{W}{U}");
        var ids = new[] { Stone(game), Stone(game, P1, "Rock"), Mine(game), Foe(game), Put(game, "Forest"), Put(game, "Plains", P1) };
        Tire(game, ids[0], ids[2], ids[4]);
        Say(game, "", wants);
        Loyal(game, it, "[+1]");
        Assert.Equal((turned, 22, 5), (Turned(game, ids), Life(game), Loyalty(game, it)));
    }

    [Fact]
    public void Teferi_Who_Slows_the_Sunset_takes_one_of_three_cards()
    {
        var game = Start(new Do("Cat"));
        var it = Walker(game, "Teferi, Who Slows the Sunset", 4);
        Deck(game, "Ox:1 Cat:1 Hound:3 Island");
        Loyal(game, it, "[-2]");
        Assert.Equal(("Cat", "Hound,Ox", "Island"), (HandOf(game), Bottoms(game, 2), Topmost(game)));
    }

    [Fact]
    public void Teferi_Who_Slows_the_Sunsets_emblem_untaps_and_draws_in_the_opponents_turn()
    {
        var game = Start();
        var it = Walker(game, "Teferi, Who Slows the Sunset", 7);
        Loyal(game, it, "[-7]");
        Assert.NotEmpty(game.State.Emblems);
        var (mine, land) = (Mine(game), Put(game, "Forest"));
        Tire(game, mine, land);
        Turn(game, P1, Step.Untap);
        Assert.Equal(("UU", "0-0"), (Turned(game, mine, land), Flow(game)));
        Go(game, Step.Draw);
        Assert.Equal(("1-0", "1-0"), (Flow(game), Flow(game, P1)));
    }

    [Fact]
    public void Tamiyo_Collector_of_Tales_stops_opponents_from_making_you_discard_or_sacrifice()
    {
        var game = Start(null, new Do("P0"));
        Play(game, "Tamiyo, Collector of Tales", "{2}{G}{U}");
        var mine = Mine(game);
        Junk(game);
        Turn(game, P1);
        As(game, "Mind Rot", "{2}{B}", by: P1);
        As(game, "Diabolic Edict", "{1}{B}", by: P1);
        Assert.Equal((1, Zone.Battlefield), (Hand(game), In(game, mine)));
        Turn(game, P0);
        Say(game, "", "P0");
        As(game, "Diabolic Edict", "{1}{B}");
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Tamiyo_Collector_of_Tales_takes_the_named_cards_among_four_and_one_from_the_graveyard()
    {
        var game = Start();
        var it = Walker(game, "Tamiyo, Collector of Tales", 5);
        var cards = Deck(game, "Ox:1 Cat:1 Ox:1 Forest Ox:1");
        Say(game, "name", "Ox");
        Loyal(game, it, "[+1]");
        Assert.Equal(("Hand,Graveyard,Hand,Graveyard,Library", 6), (Zones(game, cards), Loyalty(game, it)));
        var theirs = Grave(game, Trick(name: "Theirs"), P1);
        Say(game, "", "Cat|Theirs");
        Loyal(game, it, "[-3]");
        Assert.Equal((Zone.Hand, Zone.Graveyard, "Cat,Forest"), (In(game, cards[1]), In(game, theirs), Offer(game)));
    }

    [Theory]
    [InlineData(true, "4,3")]
    [InlineData(false, "3")]
    public void Ob_Nixilis_the_Adversary_is_copied_with_the_power_of_the_creature_sacrificed_as_loyalty(bool pays, string loyalties)
    {
        var game = Start(new Do("Mine", yes: pays));
        var mine = Mine(game, 4, 1);
        Play(game, "Ob Nixilis, the Adversary", "{1}{B}{R}");
        var walkers = game.State.Battlefield.Where(x => x.Card.Name.StartsWith("Ob Nixilis")).ToList();
        Assert.Equal((loyalties, pays ? Zone.Graveyard : Zone.Battlefield), (string.Join(",", walkers.Select(x => Loyalty(game, x.Id)).OrderDescending()), In(game, mine)));
        if (!pays) return;
        var copy = walkers.Single(x => x.IsToken);
        Assert.Equal((4, false), (Loyalty(game, copy.Id), Now(game, copy.Id).Supertypes.Contains("Legendary")));
        Loyal(game, copy.Id, "[-2]");
        Assert.Equal("1/1 Red Creature Devil", Looks(game, Tokens(game).Single(x => Now(game, x.Id).IsCreature).Id));
    }

    [Theory]
    [InlineData(true, "Bear", "20:20", 1)]
    [InlineData(false, "Bear", "20:18", 2)]
    [InlineData(false, "Demon", "22:18", 2)]
    [InlineData(true, "Devil", "22:20", 1)]
    public void Ob_Nixilis_the_Adversary_drains_who_does_not_discard_and_gains_with_a_Demon_or_Devil(bool discards, string type, string lives, int held)
    {
        var game = Start(null, new Do(yes: discards));
        var it = Walker(game, "Ob Nixilis, the Adversary", 3);
        Mine(game, type: type);
        Foe(game, type: "Demon");
        Junk(game, P1);
        Junk(game, P1);
        Loyal(game, it, "[+1]");
        Assert.Equal((lives, held, 4), (Lives(game), Hand(game, P1), Loyalty(game, it)));
    }

    [Theory]
    [InlineData("P1", "20:13", "0-0", "7-0")]
    [InlineData("P0", "13:20", "7-0", "0-0")]
    public void Ob_Nixilis_the_Adversary_makes_a_burning_Devil_and_has_a_player_draw_and_lose_seven(string whom, string lives, string mine, string theirs)
    {
        var game = Start(new Do("Foe"));
        var it = Walker(game, "Ob Nixilis, the Adversary", 3);
        Loyal(game, it, "[-2]");
        var foe = Foe(game, 2, 4);
        Dies(game, Tokens(game).Single().Id);
        Assert.Equal("1", Hurt(game, foe));
        Say(game, "", whom);
        Loyal(game, it, "[-7]", with: 7);
        Assert.Equal((lives, mine, theirs), (Lives(game), Flow(game), Flow(game, P1)));
    }

    [Fact]
    public void Oko_the_Ringleader_becomes_your_creature_with_hexproof_in_your_combat()
    {
        var game = Start(new Do("Serra Angel"));
        var it = Play(game, "Oko, the Ringleader", "{2}{G}{U}");
        Put(game, "Serra Angel");
        Foe(game);
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("Oko, the Ringleader", game.State.Object(it).Card.Name);
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(("Serra Angel", "4/4 Flying,Hexproof,Vigilance", "4/4 White Creature Angel", "Serra Angel", 3), (game.State.Object(it).Card.Name, Is(game, it), Looks(game, it), Offer(game), Loyalty(game, it)));
        Turn(game, P1);
        Assert.Equal("Blue Green Planeswalker Oko", Looks(game, it));
    }

    [Theory]
    [InlineData(true, "2-1")]
    [InlineData(false, "2-2")]
    public void Oko_the_Ringleader_discards_one_less_after_a_crime(bool crime, string flow)
    {
        var game = Start(new Do("P1"));
        var it = Walker(game, "Oko, the Ringleader", 3);
        As(game, "Shock", "{R}");
        Turn(game, P0);
        Say(game, "", crime ? "P1" : "P0");
        As(game, "Shock", "{R}");
        Loyal(game, it, "[+1]");
        Assert.Equal((flow, 4), (Flow(game), Loyalty(game, it)));
        Loyal(game, it, "[-1]");
        Assert.Equal("3/3 Green Creature Elk", Made(game));
    }

    [Fact]
    public void Oko_the_Ringleader_copies_each_other_nonland_permanent_of_yours()
    {
        var game = Start();
        var it = Walker(game, "Oko, the Ringleader", 6);
        var angel = Put(game, "Serra Angel");
        Count(game, angel, "+1/+1", 1);
        Stone(game);
        Walker(game, "Jace Beleren", 2);
        Put(game, "Forest");
        Foe(game);
        Say(game, "", "");
        Loyal(game, it, "[-5]");
        Assert.Equal(("Serra Angel,Stone", 1), (string.Join(",", Tokens(game).Where(x => x.Card.Name != "Jace Beleren").Select(x => x.Card.Name).Order()), On(game, "Jace Beleren")));
        Assert.Equal("4/4 Flying,Vigilance", Is(game, Tokens(game).Single(x => x.Card.Name == "Serra Angel").Id));
    }

    [Fact]
    public void Garruk_Veiled_Butcher_exiles_their_dead_and_weakens_one_until_your_next_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Garruk, Veiled Butcher", "{3}{B}{B}");
        var (foe, other, mine) = (Foe(game, 5, 5), Foe(game, name: "Other"), Mine(game));
        Loyal(game, it, "[+2]");
        Assert.Equal(("1/4", 7), (PT(game, foe), Loyalty(game, it)));
        Turn(game, P1);
        Assert.Equal("1/4", PT(game, foe));
        Turn(game, P0);
        Assert.Equal("5/5", PT(game, foe));
        Dies(game, other);
        Dies(game, mine);
        Assert.Equal("Exile,Graveyard", Zones(game, other, mine));
    }

    [Theory]
    [InlineData(true, "4/4 Green Creature Beast")]
    [InlineData(false, "")]
    public void Garruk_Veiled_Butcher_has_each_player_sacrifice_and_makes_a_Beast_for_yours(bool creature, string made)
    {
        var game = Start(null, new Do("Second"));
        var it = Walker(game, "Garruk, Veiled Butcher", 5);
        if (creature) Mine(game);
        var (foe, second) = (Foe(game), Foe(game, name: "Second"));
        Loyal(game, it, "[-2]");
        Assert.Equal((made, "Battlefield,Exile", 0), (Made(game), Zones(game, foe, second), On(game, "Mine")));
        if (creature) Assert.True(Has(game, Tokens(game)[0].Id, "Trample"));
    }

    [Theory]
    [InlineData("Junk Junk", 0)]
    [InlineData("Junk Forest", 1)]
    [InlineData("Junk", 1)]
    [InlineData("", 1)]
    public void Garruk_Veiled_Butcher_draws_unless_two_nonland_cards_were_discarded(string cards, int drawn)
    {
        var game = Start();
        var it = Walker(game, "Garruk, Veiled Butcher", 5);
        foreach (var card in cards.Split(' ', StringSplitOptions.RemoveEmptyEntries)) Held(game, card == "Junk" ? Trick() : Named(card), P1);
        Loyal(game, it, "[-3]");
        Assert.Equal((0, drawn), (Hand(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(6, true)]
    public void Nissa_Vastwood_Seer_finds_a_Forest_and_transforms_with_the_seventh_land(int lands, bool turned)
    {
        var game = Start(new Do("Forest"));
        var it = Play(game, "Nissa, Vastwood Seer // Nissa, Sage Animist", "{2}{G}");
        Assert.Equal(("Forest", 39), (HandOf(game), Library(game)));
        foreach (var i in Enumerable.Range(0, lands)) Come(game, Named("Island"));
        Come(game, Named("Island"), P1);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Transformed);
        PlayLand(game, "Island");
        var nissa = game.State.Battlefield.Single(x => x.Card.Name.StartsWith("Nissa"));
        Assert.Equal((turned, turned ? "Green Planeswalker Nissa" : "2/2 Green Creature Elf Scout", turned ? 3 : 0), (nissa.Transformed, Looks(game, nissa.Id), Loyalty(game, nissa.Id)));
    }

    [Theory]
    [InlineData("Island", Zone.Battlefield)]
    [InlineData("Shock", Zone.Hand)]
    public void Nissa_Sage_Animist_puts_a_land_onto_the_battlefield_or_another_card_into_the_hand(string top, Zone zone)
    {
        var game = Start();
        var it = Flipped(game, "Nissa, Vastwood Seer // Nissa, Sage Animist", 3);
        var card = Top(game, top);
        Loyal(game, it, "[+1]");
        Assert.Equal((zone, 4), (In(game, card), Loyalty(game, it)));
        Loyal(game, it, "[-2]");
        var ashaya = Tokens(game).Single();
        Assert.Equal(("Ashaya, the Awoken World", "4/4 Green Creature Elemental", true), (ashaya.Card.Name, Looks(game, ashaya.Id), Now(game, ashaya.Id).Supertypes.Contains("Legendary")));
    }

    [Fact]
    public void Nissa_Sage_Animist_wakes_up_to_six_lands_for_good()
    {
        var game = Start();
        var it = Flipped(game, "Nissa, Vastwood Seer // Nissa, Sage Animist", 7);
        var names = "Forest|Island|Swamp|Plains|Mountain|Taiga|Tundra".Split('|');
        var lands = names.Select(x => Put(game, x)).ToArray();
        Tire(game, lands);
        Say(game, "", string.Join("|", names));
        Loyal(game, it, "[-7]");
        Assert.Equal(("UUUUUUT", "6/6 Colorless Creature Land Elemental Forest", false), (Turned(game, lands), Looks(game, lands[0]), Now(game, lands[6]).IsCreature));
        Turn(game, P0);
        Assert.Equal("6/6", PT(game, lands[5]));
    }

    [Theory]
    [InlineData("Shock", true, Zone.Hand)]
    [InlineData("Shock", false, Zone.Library)]
    [InlineData("Forest", true, Zone.Library)]
    [InlineData("Serra Angel", true, Zone.Library)]
    public void Narset_Transcendent_takes_a_noncreature_nonland_card_from_the_top(string top, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Narset Transcendent", "{2}{W}{U}");
        var card = Top(game, top);
        Loyal(game, it, "[+1]");
        Assert.Equal((zone, 7), (In(game, card), Loyalty(game, it)));
        if (zone == Zone.Library) Assert.Equal(card, game.P0().Library[0]);
    }

    [Fact]
    public void Narset_Transcendent_gives_the_next_instant_or_sorcery_from_your_hand_rebound()
    {
        var game = Start(new Do("P1"));
        var it = Walker(game, "Narset Transcendent", 6);
        Loyal(game, it, "[-2]");
        As(game, Body("Ox"), "{1}{G}");
        var (shock, second) = (As(game, "Shock", "{R}"), As(game, "Shock", "{R}"));
        Assert.Equal(("Exile,Graveyard", 16), (Zones(game, shock, second), Life(game, P1)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(16, Life(game, P1));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, 14), (In(game, shock), Life(game, P1)));
    }

    [Fact]
    public void Narset_Transcendents_rebound_is_for_this_turn_alone()
    {
        var game = Start(new Do("P1"));
        var it = Walker(game, "Narset Transcendent", 6);
        Loyal(game, it, "[-2]");
        Turn(game, P0);
        Assert.Equal(Zone.Graveyard, In(game, As(game, "Shock", "{R}")));
    }

    [Fact]
    public void Narset_Transcendents_emblem_forbids_opponents_noncreature_spells()
    {
        var game = Start();
        var it = Walker(game, "Narset Transcendent", 9);
        Loyal(game, it, "[-9]");
        Emblem(game);
        Turn(game, P1);
        Assert.Equal((false, false, true), (For(game, Held(game, "Shock", P1), "{R}", by: P1), For(game, Held(game, Thing("Stone", "{1}", "Artifact"), P1), "{1}", by: P1), For(game, Held(game, Body("Ox"), P1), "{1}{G}", by: P1)));
        Assert.True(For(game, Held(game, "Shock"), "{R}"));
    }

    [Theory]
    [InlineData("{2}{U}{U}", 20, 5)]
    [InlineData("{2}{U}", 18, 3)]
    public void Jace_the_Perfected_Mind_weakens_a_creature_until_your_next_turn(string mana, int life, int loyalty)
    {
        var game = Start(new Do("Foe"));
        var it = As(game, "Jace, the Perfected Mind", mana);
        Assert.Equal((life, loyalty), (Life(game), Loyalty(game, it)));
        var foe = Foe(game, 5, 5);
        Loyal(game, it, "[+1]");
        Turn(game, P1);
        Assert.Equal("2/5", PT(game, foe));
        Turn(game, P0);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Theory]
    [InlineData(17, 0, 3)]
    [InlineData(16, 0, 1)]
    [InlineData(0, 20, 3)]
    [InlineData(12, 15, 1)]
    public void Jace_the_Perfected_Mind_mills_three_and_draws_by_the_fullest_graveyard(int theirs, int mine, int drawn)
    {
        var game = Start(new Do("P1"));
        var it = Walker(game, "Jace, the Perfected Mind", 5);
        foreach (var i in Enumerable.Range(0, theirs)) Grave(game, Trick(), P1);
        foreach (var i in Enumerable.Range(0, mine)) Grave(game, Trick());
        Loyal(game, it, "[-2]");
        Assert.Equal((theirs + 3, drawn, 0), (game.P1().Graveyard.Count, Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Jace_the_Perfected_Mind_mills_three_times_X()
    {
        var game = Start(new Do("P1"));
        var it = Walker(game, "Jace, the Perfected Mind", 5);
        Loyal(game, it, "[-X]", x: 4);
        Assert.Equal((12, 1), (game.P1().Graveyard.Count, Loyalty(game, it)));
    }

    /// <summary>Jace Reawakened cast in the first turn he may be, the player's fourth.</summary>
    static ObjectId Reawakened(Game game)
    {
        for (var turn = 2; turn <= 4; turn++)
        {
            Assert.False(For(game, Held(game, "Jace Reawakened"), "{U}{U}"));
            Turn(game, P1);
            Turn(game, P0);
        }
        foreach (var card in game.P0().Hand) game.MoveToZone(card, Zone.Exile);
        return Play(game, "Jace Reawakened", "{U}{U}");
    }

    [Theory]
    [InlineData("Three")]
    [InlineData("")]
    public void Jace_Reawakened_waits_for_the_fourth_turn_and_plots_a_cheap_card(string wants)
    {
        var game = Start();
        var it = Reawakened(game);
        Held(game, Trick("{1}", name: "Spare"));
        var (three, four, land) = (Held(game, Body("Three", cost: "{3}")), Held(game, Body("Four", cost: "{4}")), Held(game, "Forest"));
        Say(game, "", wants == "" ? "no" : wants);
        Loyal(game, it, "[+1]", text: "plotted");
        Assert.Equal((wants == "" ? "Hand,Hand,Hand" : "Exile,Hand,Hand", 4), (Zones(game, three, four, land), Loyalty(game, it)));
        if (wants == "") return;
        Assert.Equal("Spare,Three", Offer(game));
        Assert.False(For(game, three, ""));
        Turn(game, P1);
        Assert.False(For(game, three, ""));
        Turn(game, P0);
        Assert.True(For(game, three, ""));
        As(game, three, "");
        Assert.Equal(Zone.Battlefield, In(game, three));
    }

    [Fact]
    public void Jace_Reawakened_loots_and_copies_each_spell_you_cast_this_turn()
    {
        var game = Start(new Do("P1|Junk"));
        var it = Walker(game, "Jace Reawakened", 3);
        Junk(game);
        Loyal(game, it, "[+1]", text: "draw");
        Assert.Equal(("1-1", 4), (Flow(game), Loyalty(game, it)));
        Loyal(game, it, "[-6]", with: 7);
        As(game, "Shock", "{R}");
        Assert.Equal(16, Life(game, P1));
        As(game, Body("Ox"), "{1}{G}");
        Assert.Equal((2, 1), (On(game, "Ox"), Tokens(game).Count));
        As(game, "Shock", "{R}", by: P1);
        Turn(game, P0);
        var life = Life(game, P1);
        As(game, "Shock", "{R}");
        Assert.Equal(life - 2, Life(game, P1));
    }

    [Theory]
    [InlineData("Lava Spike", true, 17, Zone.Graveyard)]
    [InlineData("Lava Spike", false, 18, Zone.Exile)]
    [InlineData("Forest", true, 18, Zone.Exile)]
    [InlineData("Lava Axe", true, 18, Zone.Exile)]
    public void Chandra_Torch_of_Defiance_casts_the_top_card_or_deals_two(string top, bool casts, int life, Zone zone)
    {
        var game = Start(new Do("P1", yes: casts));
        var it = Play(game, "Chandra, Torch of Defiance", "{2}{R}{R}");
        Put(game, "Mountain");
        var card = Top(game, top);
        Loyal(game, it, "[+1]", text: "exile");
        Assert.Equal((life, zone, 20, 5), (Life(game, P1), In(game, card), Life(game), Loyalty(game, it)));
        game.Emit(new Untapped(game.Find("Mountain", Zone.Battlefield).Id));
        Assert.False(CanCast(game, card));
    }

    [Fact]
    public void Chandra_Torch_of_Defiance_adds_mana_burns_and_leaves_an_emblem()
    {
        var game = Start(new Do("Foe"));
        var it = Walker(game, "Chandra, Torch of Defiance", 4);
        Loyal(game, it, "[+1]", text: "add");
        Assert.Equal(("RR", 5), (Pooled(game), Loyalty(game, it)));
        var foe = Foe(game, 2, 5);
        Loyal(game, it, "[-3]");
        Assert.Equal("4", Hurt(game, foe));
        Loyal(game, it, "[-7]", with: 7);
        Emblem(game);
        Say(game, "", "P1");
        var ox = As(game, Body("Ox"), "{1}{G}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((15, Zone.Stack), (Life(game, P1), In(game, ox)));
        Settle(game);
        As(game, Trick("{1}", "Instant"), "{1}", by: P1);
        Assert.Equal("20:15", Lives(game));
    }

    [Theory]
    [InlineData(true, "Graveyard,Graveyard")]
    [InlineData(false, "Battlefield,Battlefield")]
    public void Daretti_Ingenious_Iconoclast_trades_an_artifact_for_an_artifact_or_creature(bool pays, string zones)
    {
        var game = Start(new Do("Foe|Stone", yes: pays));
        var it = Play(game, "Daretti, Ingenious Iconoclast", "{1}{B}{R}");
        Loyal(game, it, "[+1]");
        Assert.Equal(("1/1 Colorless Artifact Creature Construct", true, 4), (Made(game), Has(game, Tokens(game)[0].Id, "Defender"), Loyalty(game, it)));
        var (stone, foe) = (Stone(game), Foe(game));
        Loyal(game, it, "[-1]");
        Assert.Equal((zones, 1), (Zones(game, stone, foe), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Theirs")]
    [InlineData("Dead")]
    public void Daretti_Ingenious_Iconoclast_makes_three_copies_of_an_artifact(string wants)
    {
        var game = Start(new Do(wants));
        var it = Walker(game, "Daretti, Ingenious Iconoclast", 6);
        Stone(game, P1, "Theirs");
        Grave(game, Thing("Dead", "{3}", "Artifact"), P1);
        Grave(game, Body("Ox"));
        Foe(game);
        Loyal(game, it, "[-6]");
        Assert.Equal(($"{wants},{wants},{wants}", "Dead,Theirs"), (Board(game), Offer(game)));
    }

    [Theory]
    [InlineData(true, Zone.Hand, 17)]
    [InlineData(false, Zone.Library, 20)]
    public void Sorin_the_Mirthless_takes_the_top_card_for_life(bool yes, Zone zone, int life)
    {
        var game = Start(new Do("P1", yes: yes));
        var it = Play(game, "Sorin the Mirthless", "{2}{B}{B}");
        var card = Deck(game, "Ox:3")[0];
        Loyal(game, it, "[+1]");
        Assert.Equal((zone, life, 5), (In(game, card), Life(game), Loyalty(game, it)));
        Loyal(game, it, "[-2]");
        Assert.Equal(("2/3 Black Creature Vampire", "2/3 Flying,Lifelink"), (Made(game), Is(game, Tokens(game)[0].Id)));
        Loyal(game, it, "[-7]", with: 7);
        Assert.Equal($"{life + 13}:7", Lives(game));
    }

    [Fact]
    public void Grist_the_Hunger_Tide_is_a_creature_card_but_no_creature_on_the_battlefield()
    {
        var game = Start();
        var held = Held(game, "Grist, the Hunger Tide");
        var scatter = Held(game, "Essence Scatter", P1);
        Assert.False(For(game, scatter, "{1}{U}", by: P1));
        As(game, held, "{1}{B}{G}", settle: false);
        Assert.True(For(game, scatter, "{1}{U}", by: P1));
        Settle(game);
        Assert.Equal(("Black Green Planeswalker Grist", 3), (Looks(game, held), Loyalty(game, held)));
        Dies(game, held);
        Assert.Equal("1/1 Black Green Creature Planeswalker Grist Insect", Looks(game, held));
    }

    [Fact]
    public void Grist_the_Hunger_Tide_goes_on_for_each_Insect_milled()
    {
        var game = Start();
        var it = Play(game, "Grist, the Hunger Tide", "{1}{B}{G}");
        foreach (var x in new[] { "Last", "Ox" }) Top(game, Body(x));
        foreach (var x in new[] { "Ant", "Bee" }) Top(game, Body(x, type: "Insect"));
        Loyal(game, it, "[+1]");
        Assert.Equal((3, "1/1 Black Green Creature Insect", 6, "Ant,Bee,Ox"), (Tokens(game).Count, Looks(game, Tokens(game)[0].Id), Loyalty(game, it), GraveOf(game)));
    }

    [Theory]
    [InlineData(true, "Foe", "Graveyard,Graveyard,Battlefield")]
    [InlineData(true, "Jace Beleren", "Graveyard,Battlefield,Graveyard")]
    [InlineData(false, "Foe", "Battlefield,Battlefield,Battlefield")]
    public void Grist_the_Hunger_Tide_destroys_for_a_sacrifice(bool pays, string wants, string zones)
    {
        var game = Start(new Do(wants + "|Mine", yes: pays));
        var it = Walker(game, "Grist, the Hunger Tide", 3);
        var ids = new[] { Mine(game), Foe(game), Walker(game, "Jace Beleren", 3, P1) };
        Loyal(game, it, "[-2]");
        Assert.Equal(zones, Zones(game, ids));
    }

    [Theory]
    [InlineData(6, 18)]
    [InlineData(5, 17)]
    public void Grist_the_Hunger_Tide_drains_for_the_creature_cards_in_your_graveyard(int loyalty, int life)
    {
        var game = Start();
        var it = Walker(game, "Grist, the Hunger Tide", loyalty);
        Grave(game, Body("Ox"));
        Grave(game, Body("Cat"));
        Grave(game, Trick());
        Grave(game, Body("Theirs"), P1);
        Loyal(game, it, "[-5]");
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
    }

    const string _stones = "The Mightstone and Weakstone // Urza, Planeswalker";

    [Theory]
    [InlineData("draw", 2, "6/6")]
    [InlineData("-5/-5", 0, "1/1")]
    public void The_Mightstone_and_Weakstone_draws_or_weakens(string mode, int drawn, string size)
    {
        var game = Start(new Do("Foe", says: mode));
        var (foe, other) = (Foe(game, 6, 6), Foe(game, name: "Other"));
        Play(game, _stones, "{5}");
        Assert.Equal((drawn, size, "2/2"), (Hand(game), PT(game, foe), PT(game, other)));
        Turn(game, P1);
        Assert.Equal("6/6", PT(game, foe));
    }

    [Fact]
    public void The_Mightstone_and_Weakstone_taps_for_two_but_not_for_nonartifact_spells()
    {
        var game = Start(new Do(says: "draw"));
        var it = Enter(game, _stones);
        var (stone, spell) = (Held(game, Thing("Stone", "{2}", "Artifact")), Held(game, Trick("{2}")));
        Assert.Equal((true, false), (For(game, stone, ""), For(game, spell, "")));
        var (axe, mine) = (Put(game, "Bonesplitter"), Mine(game));
        Assert.Equal((Zone.Battlefield, true), (In(game, mine), Offered(game, axe)));
        As(game, stone, "");
        Assert.True(Tapped(game, it));
    }

    /// <summary>The two cards melded as Urza, Lord Protector does it, or as the one card has him on its back, with this loyalty.</summary>
    static ObjectId Urza(Game game, bool melded, int loyalty = 7)
    {
        if (!melded)
        {
            var back = Put(game, Named(_stones).Back, P0);
            game.Emit(new CountersChanged(back, "loyalty", loyalty - Loyalty(game, back)));
            return back;
        }
        Put(game, _stones);
        var lord = Put(game, "Urza, Lord Protector // Urza, Planeswalker");
        foreach (var token in game.State.Battlefield.Where(x => x.IsToken)) game.MoveToZone(token.Id, Zone.Graveyard);
        Use(game, lord, "meld");
        var it = game.State.Battlefield.Single(x => x.Card.Name == "Urza, Planeswalker").Id;
        Assert.Equal(7, Loyalty(game, it));
        game.Emit(new CountersChanged(it, "loyalty", loyalty - 7));
        return it;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Urza_Planeswalker_uses_two_loyalty_abilities_a_turn_and_cheapens_three_kinds_of_spells(bool melded)
    {
        var game = Start();
        var it = Urza(game, melded);
        Settle(game);
        var hand = Hand(game);
        var cards = new[] { Thing("Stone", "{3}", "Artifact"), Trick("{3}", "Instant"), Trick("{3}"), Body("Ox", cost: "{3}") }.Select(x => Held(game, x)).ToArray();
        game.Take(Ways(game, it, "[+2]").Single(), P0);
        Settle(game);
        Assert.Equal((22, 9, "1,1,1,0"), (Life(game), Loyalty(game, it), string.Join(",", cards.Select(x => For(game, x, "{1}") ? "1" : "0"))));
        game.Take(Ways(game, it, "[0]").Single(), P0);
        Settle(game);
        Assert.Equal(("1/1 Colorless Artifact Creature Soldier, 1/1 Colorless Artifact Creature Soldier", 0), (Made(game), Ways(game, it).Count));
        Turn(game, P0);
        Assert.False(For(game, cards[0], "{1}"));
        Assert.Equal(melded ? "2-0" : "0-0", Flow(game));
        game.Take(Ways(game, it, "[+1]").Single(), P0);
        Settle(game);
        Assert.Equal((hand + 4 + 1, 10, melded ? "4-1" : "2-1"), (Hand(game), Loyalty(game, it), Flow(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Urza_Planeswalker_exiles_a_permanent_and_destroys_all_nonland_ones_but_your_artifacts_and_planeswalkers(bool melded)
    {
        var game = Start(new Do("Foe"));
        var it = Urza(game, melded, 15);
        var ids = new[] { Foe(game), Stone(game, P1), Put(game, "Plains", P1), Mine(game), Stone(game), Walker(game, "Jace Beleren", 3), it };
        game.Take(Ways(game, it, "[-3]").Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Exile, 12), (In(game, ids[0]), Loyalty(game, it)));
        game.Take(Ways(game, it, "[-10]").Single(), P0);
        Settle(game);
        Assert.Equal("Exile,Graveyard,Battlefield,Graveyard,Battlefield,Battlefield,Battlefield", Zones(game, ids));
    }

    [Fact]
    public void Tamiyo_Field_Researcher_draws_as_two_creatures_deal_combat_damage_until_your_next_turn()
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Play(game, "Tamiyo, Field Researcher", "{1}{G}{W}{U}");
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        Loyal(game, it, "[+1]");
        Assert.Equal(5, Loyalty(game, it));
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal("0-0", Flow(game));
        Fight(game, [mine, other]);
        Assert.Equal("1-0", Flow(game));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal(("2-0", "0-0"), (Flow(game), Flow(game, P1)));
        Turn(game, P0, Step.Untap);
        Fight(game, [mine]);
        Assert.Equal("2-0", Flow(game));
    }

    [Fact]
    public void Tamiyo_Field_Researcher_keeps_two_permanents_tapped_through_an_untap_step()
    {
        var game = Start(new Do("Foe|Stone"));
        var it = Walker(game, "Tamiyo, Field Researcher", 4);
        var (foe, stone, land) = (Foe(game), Stone(game, P1), Put(game, "Plains", P1));
        Loyal(game, it, "[-2]");
        Assert.Equal(("TTU", "Foe,Stone,Tamiyo, Field Researcher"), (Turned(game, foe, stone, land), Offer(game)));
        Turn(game, P1, Step.Untap);
        Assert.Equal("TTU", Turned(game, foe, stone, land));
        Turn(game, P1, Step.Untap);
        Assert.Equal("UUU", Turned(game, foe, stone, land));
    }

    [Fact]
    public void Tamiyo_Field_Researchers_emblem_lets_you_cast_from_your_hand_for_nothing()
    {
        var game = Start();
        var it = Walker(game, "Tamiyo, Field Researcher", 7);
        Loyal(game, it, "[-7]");
        Emblem(game);
        Assert.Equal(3, Hand(game));
        var (ox, theirs, dead) = (Held(game, Body("Ox", cost: "{7}{G}{G}")), Held(game, Trick("{1}", "Instant"), P1), Grave(game, "Gravecrawler"));
        Mine(game, type: "Zombie");
        Assert.Equal((true, false, false), (For(game, ox, ""), For(game, theirs, "", by: P1), For(game, dead, "")));
        As(game, ox, "");
        Assert.Equal(Zone.Battlefield, In(game, ox));
    }

    [Fact]
    public void Nissa_Who_Shakes_the_World_doubles_Forests_and_wakes_a_land()
    {
        var game = Start(new Do("Mountain"));
        var it = Play(game, "Nissa, Who Shakes the World", "{3}{G}{G}");
        var (forest, mountain) = (Put(game, "Forest"), Put(game, "Mountain"));
        Assert.Equal(("GG", "R"), (Makes(game, forest), Makes(game, mountain)));
        Loyal(game, it, "[+1]");
        Assert.Equal(("3/3 Colorless Creature Land Elemental Mountain", "3/3 Haste,Vigilance", false, 6, "Forest,Mountain"), (Looks(game, mountain), Is(game, mountain), Tapped(game, mountain), Loyalty(game, it), Offer(game)));
        Turn(game, P1);
        Assert.Equal("3/3 Haste,Vigilance", Is(game, mountain));
    }

    [Fact]
    public void Nissa_Who_Shakes_the_World_fetches_every_Forest_and_makes_your_lands_indestructible()
    {
        var game = Start();
        var it = Walker(game, "Nissa, Who Shakes the World", 8);
        var (island, theirs, mine) = (Put(game, "Island"), Put(game, "Island", P1), Mine(game));
        Loyal(game, it, "[-8]");
        Emblem(game);
        var forests = game.State.Battlefield.Where(x => x.Card.Name == "Forest").ToList();
        Assert.Equal((40, true, 0), (forests.Count, forests.All(x => x.Tapped), Library(game)));
        Assert.Equal((true, true, false, false), (Has(game, forests[0].Id, "Indestructible"), Has(game, island, "Indestructible"), Has(game, theirs, "Indestructible"), Has(game, mine, "Indestructible")));
    }

    [Fact]
    public void Ral_Crackling_Wit_grows_with_noncreature_spells_and_makes_an_Otter()
    {
        var game = Start(new Do("Junk"));
        var it = Play(game, "Ral, Crackling Wit", "{2}{U}{R}");
        Assert.Equal(4, Loyalty(game, it));
        Spell(game, "{1}");
        As(game, Body("Ox"), "{1}{G}");
        As(game, Trick("{1}", "Instant"), "{1}", by: P1);
        Assert.Equal(5, Loyalty(game, it));
        Loyal(game, it, "[+1]");
        var otter = Tokens(game).Single().Id;
        Assert.Equal(("1/1 Blue Red Creature Otter", 6), (Looks(game, otter), Loyalty(game, it)));
        Spell(game, "{1}");
        Assert.Equal(("2/2", 7), (PT(game, otter), Loyalty(game, it)));
        Loyal(game, it, "[-3]");
        Assert.Equal(("3-2", 4), (Flow(game), Loyalty(game, it)));
    }

    [Fact]
    public void Ral_Crackling_Wits_emblem_gives_your_instants_and_sorceries_storm()
    {
        var game = Start(new Do("P1"));
        var it = Walker(game, "Ral, Crackling Wit", 10);
        Loyal(game, it, "[-10]");
        Emblem(game);
        Assert.Equal(3, Hand(game));
        As(game, "Shock", "{R}");
        Assert.Equal(18, Life(game, P1));
        As(game, Body("Ox"), "{1}{G}");
        Assert.Equal(1, On(game, "Ox"));
        As(game, "Shock", "{R}");
        Assert.Equal(12, Life(game, P1));
    }

    [Fact]
    public void Sarkhan_the_Dragonspeaker_becomes_a_Dragon_and_no_planeswalker_this_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Sarkhan, the Dragonspeaker", "{3}{R}{R}");
        Loyal(game, it, "[+1]");
        Assert.Equal(("4/4 Red Creature Dragon", "4/4 Flying,Haste,Indestructible", true), (Looks(game, it), Is(game, it), Now(game, it).Supertypes.Contains("Legendary")));
        var foe = Foe(game, 2, 5);
        Hit(game, foe, it, 2);
        Fight(game, [it]);
        Assert.Equal((5, 2, 16), (Loyalty(game, it), Damage(game, it), Life(game, P1)));
        Turn(game, P1);
        Assert.Equal("Red Planeswalker Sarkhan", Looks(game, it));
        Loyal(game, it, "[-3]");
        Assert.Equal("4", Hurt(game, foe));
    }

    [Fact]
    public void Sarkhan_the_Dragonspeakers_emblem_draws_two_more_and_discards_the_hand()
    {
        var game = Start();
        var it = Walker(game, "Sarkhan, the Dragonspeaker", 6);
        Loyal(game, it, "[-6]");
        Assert.NotEmpty(game.State.Emblems);
        Junk(game, P1);
        Turn(game, P1, Step.Draw, Step.End);
        Assert.Equal(("0-0", "1-0"), (Flow(game), Flow(game, P1)));
        Turn(game, P0, Step.Draw);
        Assert.Equal("3-0", Flow(game));
        Go(game, Step.End);
        Assert.Equal(("3-3", 0), (Flow(game), Hand(game)));
    }

    [Fact]
    public void Elminster_scries_to_cheapen_the_next_instant_or_sorcery()
    {
        var game = Start();
        var it = Play(game, "Elminster", "{3}{W}{U}");
        var (one, two, ox) = (Held(game, Trick("{4}")), Held(game, Trick("{4}", "Instant")), Held(game, Body("Ox", cost: "{4}")));
        Loyal(game, it, "[+2]");
        Assert.Equal(("1-0", "2", 7), (Flow(game), Scried(game), Loyalty(game, it)));
        Assert.Equal((false, true, false), (For(game, one, "{1}"), For(game, one, "{2}"), For(game, ox, "{2}")));
        As(game, one, "{2}");
        Assert.Equal((false, true), (For(game, two, "{2}"), For(game, two, "{4}")));
        Loyal(game, it, "[+2]");
        Turn(game, P1);
        Assert.False(For(game, two, "{2}"));
    }

    [Theory]
    [InlineData("Ox:3", 3)]
    [InlineData("Forest", 0)]
    public void Elminster_makes_a_Faerie_Dragon_for_each_mana_of_the_exiled_card(string top, int made)
    {
        var game = Start();
        var it = Walker(game, "Elminster", 5);
        var card = Deck(game, top)[0];
        Loyal(game, it, "[-3]");
        Assert.Equal((Zone.Exile, made), (In(game, card), Tokens(game).Count));
        if (made > 0) Assert.Equal(("1/1 Blue Creature Dragon Faerie", "1/1 Flying"), (Looks(game, Tokens(game)[0].Id), Is(game, Tokens(game)[0].Id)));
    }

    [Theory]
    [InlineData("Mine", "2/2 Green Artifact Creature Bear")]
    [InlineData("Stone", "Colorless Artifact")]
    public void Saheeli_Rai_copies_an_artifact_or_creature_of_yours_until_the_next_end_step(string wants, string looks)
    {
        var game = Start(new Do(wants));
        var it = Play(game, "Saheeli Rai", "{1}{U}{R}");
        Loyal(game, it, "[+1]");
        Assert.Equal(("1", "20:19", 4), (Scried(game), Lives(game), Loyalty(game, it)));
        var (mine, stone) = (Mine(game), Stone(game));
        Foe(game);
        Charm(game);
        Loyal(game, it, "[-2]");
        var copy = Tokens(game).Single();
        Assert.Equal((wants, looks, true, "Mine,Stone"), (copy.Card.Name, Looks(game, copy.Id), Has(game, copy.Id, "Haste"), Offer(game)));
        Go(game, Step.End);
        Assert.Equal((0, "Battlefield,Battlefield"), (Tokens(game).Count, Zones(game, mine, stone)));
    }

    [Fact]
    public void Saheeli_Rai_finds_three_artifacts_with_different_names()
    {
        var game = Start();
        var it = Walker(game, "Saheeli Rai", 7);
        foreach (var name in new[] { "One", "One", "Two", "Three", "Four" }) Put(game, Thing(name, "{2}", "Artifact"), P0, Zone.Library);
        Put(game, Body("Ox"), P0, Zone.Library);
        Say(game, "", "One|Two|Three|Four|Ox");
        Loyal(game, it, "[-7]");
        Assert.Equal(("One,Three,Two", true), (Board(game), Shuffled(game)));
    }

    [Fact]
    public void Chandra_Flamecaller_makes_two_Elementals_for_the_turn()
    {
        var game = Start();
        var it = Play(game, "Chandra, Flamecaller", "{4}{R}{R}");
        Loyal(game, it, "[+1]");
        Assert.Equal(("3/1 Red Creature Elemental, 3/1 Red Creature Elemental", 5), (Made(game), Loyalty(game, it)));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Haste")));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(3, "4-3")]
    [InlineData(0, "1-0")]
    public void Chandra_Flamecaller_trades_the_hand_for_one_card_more(int held, string flow)
    {
        var game = Start();
        var it = Walker(game, "Chandra, Flamecaller", 4);
        foreach (var i in Enumerable.Range(0, held)) Junk(game);
        Loyal(game, it, "[0]");
        Assert.Equal((flow, held + 1), (Flow(game), Hand(game)));
    }

    [Fact]
    public void Chandra_Flamecaller_deals_X_to_each_creature()
    {
        var game = Start();
        var it = Walker(game, "Chandra, Flamecaller", 4);
        var (mine, foe, big) = (Mine(game), Foe(game, 3, 3), Foe(game, 4, 4));
        var jace = Walker(game, "Jace Beleren", 3, P1);
        Loyal(game, it, "[-X]", x: 3);
        Assert.Equal(("Graveyard,Graveyard,3", 1, 3, "20:20"), (Hurt(game, mine, foe, big), Loyalty(game, it), Loyalty(game, jace), Lives(game)));
    }

    [Fact]
    public void Ugin_the_Ineffable_cheapens_colorless_spells_and_hides_a_card_behind_a_Spirit()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Ugin, the Ineffable", "{6}");
        Assert.Equal((true, false), (For(game, Held(game, Trick("{4}")), "{2}"), For(game, Held(game, Trick("{3}{R}")), "{1}{R}")));
        var card = Deck(game, "Ox:3")[0];
        Loyal(game, it, "[+1]");
        var spirit = Tokens(game).Single().Id;
        Assert.Equal((Zone.Exile, true, "2/2 Colorless Creature Spirit", 5), (In(game, card), game.State.Object(card).FaceDown, Looks(game, spirit), Loyalty(game, it)));
        Assert.False(CanCast(game, card));
        Dies(game, spirit);
        Assert.Equal(Zone.Hand, In(game, card));
        var foe = Foe(game);
        Stone(game, P1);
        Loyal(game, it, "[-3]");
        Assert.Equal((Zone.Graveyard, "Foe"), (In(game, foe), Offer(game)));
    }

    [Fact]
    public void Nissa_Steward_of_Elements_put_onto_the_battlefield_uncast_has_no_loyalty_and_dies()
    {
        var game = Start();
        var it = Enter(game, "Nissa, Steward of Elements");
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Ugin_the_Ineffable_gives_back_with_each_Spirit_the_card_exiled_with_it()
    {
        var game = Start();
        var it = Walker(game, "Ugin, the Ineffable", 4);
        var cards = Deck(game, "Ox:3 Cat:2");
        Loyal(game, it, "[+1]");
        var first = Tokens(game).Single().Id;
        Loyal(game, it, "[+1]");
        Assert.Equal("Exile,Exile", Zones(game, cards));
        Dies(game, Tokens(game).Single(x => x.Id != first).Id);
        Assert.Equal("Exile,Hand", Zones(game, cards));
        Dies(game, it);
        game.MoveToZone(first, Zone.Hand);
        Settle(game);
        Assert.Equal("Hand,Hand", Zones(game, cards));
    }

    [Fact]
    public void Jaya_Fiery_Negotiator_burns_the_chosen_creature_though_she_is_gone()
    {
        var game = Start(new Do("Foe"));
        var it = Walker(game, "Jaya, Fiery Negotiator", 2);
        var (foe, mine) = (Foe(game, 2, 9), Mine(game));
        Loyal(game, it, "[-2]");
        Assert.Equal(Zone.Graveyard, In(game, it));
        Declare(game, mine);
        Assert.Equal("1", Hurt(game, foe));
    }

    [Fact]
    public void Dovin_Baans_emblem_lets_the_opponent_untap_two_permanents_like_Narsets_forbids_spells()
    {
        var game = Start();
        var it = Walker(game, "Dovin Baan", 7);
        var ids = new[] { Foe(game), Foe(game), Stone(game, P1), Put(game, "Plains", P1) };
        Tire(game, ids);
        Loyal(game, it, "[-7]");
        Emblem(game);
        Turn(game, P1, Step.Untap);
        Assert.Equal(2, ids.Count(x => Tapped(game, x)));
    }
}
