using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 127: a hundred and three cards with long texts, each with an ability no other card has.</summary>
public sealed class Parcel127Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number; "this;then that" for one question after the other); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        public readonly Dictionary<string, string> Picks = [];

        /// <summary>What it does with priority, in a turn the engine plays.</summary>
        public Func<GameState, LegalAction, bool> Acts;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseAction action && Acts is { } acts) return DecisionResponse.Choose(Math.Max(0, action.Options.FindIndex(x => acts(state, x))));
            foreach (var (part, answers) in Picks.ToList())
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                {
                    var (pick, next) = answers.Split(';', 2) is [var first, var then] ? (first, then) : (answers, answers);
                    Picks[part] = next;
                    switch (decision)
                    {
                        case ChooseTargets targets:
                            var names = pick.Split('|').ToList();
                            return DecisionResponse.Of(targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => names.IndexOf(Name(state, x))).Take(targets.Max));
                        case YesNo: return new DecisionResponse(Yes: pick != "no");
                        case ChooseNumber: return new DecisionResponse(Number: int.Parse(pick));
                        case ChooseOne one: return DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(x => x.Contains(pick, StringComparison.OrdinalIgnoreCase))));
                    }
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

    static CardDefinition Golem(string name = "Golem", int power = 2, int toughness = 2, string cost = "{2}") => Body(name, power, toughness, "Golem", cost) with { Types = ["Artifact", "Creature"] };

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    /// <summary>A player takes a whole turn as the engine plays it, attacking with these (again, in each combat there is). The number of combats.</summary>
    static int Plays(Game game, PlayerId player, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var who in new[] { P0, P1 }) (Of(game, who).Rest.Attacking, Of(game, who).Rest.Blocking) = (attackers, blocks);
        game.PlayTurn(player);
        return game.StepsBegunThisTurn(Step.BeginCombat);
    }

    /// <summary>The colored and colorless mana in the pool now, as symbols.</summary>
    static string Pooled(Game game, PlayerId? of = null)
    {
        var pool = game.State.Player(of ?? P0).Pool;
        return string.Concat(Colors.All.Select(x => new string(ManaCost.Symbol(x)[0], pool.Colored.GetValueOrDefault(x)))) + new string('C', pool.Total - Colors.All.Sum(x => pool.Colored.GetValueOrDefault(x)));
    }

    static ObjectId Token(Game game, PlayerId? of = null, string name = "Tok", string cost = "", int power = 1, int toughness = 1) => Put(game, Body(name, power, toughness, "Goblin", cost) with { IsToken = true }, of ?? P0);

    /// <summary>The names of a player's permanents.</summary>
    static string Board(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Card.Name).Order());

    static string ExileOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Exile.Select(x => game.State.Object(x).Card.Name).Order());

    static bool Shuffled(Game game, PlayerId? of = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (of ?? P0) && x.EffectOf is not null);

    static string Topmost(Game game, PlayerId? of = null) => game.State.Object(game.State.Player(of ?? P0).Library[0]).Card.Name;

    /// <summary>The names every choice of objects has offered so far, one list a choice.</summary>
    static List<string> Offers(Game game, PlayerId? who = null) => [.. Of(game, who).Asked.OfType<ChooseTargets>().Select(x => string.Join(",", x.Candidates.Select(y => Name(game.State, y)).Order()))];

    static CardDefinition Legend(string name, string cost, int power = 2, int toughness = 2, string type = "Bear") => Body(name, power, toughness, type, cost) with { Supertypes = ["Legendary"] };

    /// <summary>The next d20 comes up as told.</summary>
    static void Load(Game game, int number)
    {
        while (game.Rng.Copy().Next(1, 21) != number) game.Rng.Next(1, 21);
    }

    /// <summary>Puts cards of so many types into a graveyard.</summary>
    static void Kinds(Game game, int types, PlayerId? of = null)
    {
        foreach (var type in new[] { "Artifact", "Enchantment", "Land", "Instant", "Sorcery", "Planeswalker" }.Take(types)) Grave(game, Thing("Old " + type, type == "Land" ? "" : "{1}", type), of);
    }

    static void Loyal(Game game, ObjectId walker, string label, int with = 0)
    {
        if (with > 0) Count(game, walker, "loyalty", with - Counters(game, walker, "loyalty"));
        Pool(game, "");
        game.Take(Abilities(game, walker).Single(x => x.Text.Replace('-', '−').StartsWith(label)), P0);
        Settle(game);
    }

    static bool CanTurnUp(Game game, ObjectId id, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == id);
    }

    static void FaceUp(Game game, ObjectId id, string mana)
    {
        foreach (var less in TooLittle(mana)) Assert.False(CanTurnUp(game, id, less), $"turned up for {less}");
        Assert.True(CanTurnUp(game, id, mana), "can't be turned up");
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == id), P0);
        Settle(game);
        Assert.Equal((false, 0), (game.State.Object(id).FaceDown, game.P0().Pool.Total));
    }

    /// <summary>A card that is a creature to be told apart by its name and cost in a library, hand or graveyard.</summary>
    static CardDefinition Card(string name, int value = 2, int power = 2, int toughness = 2, string type = "Bear") => Body(name, power, toughness, type, $"{{{value}}}");

    static void Unlock(Game game, ObjectId room, bool back)
    {
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().Single(x => x.Room == room && x.Back == back), P0);
        Settle(game);
    }

    static ObjectId Id(Game game, string name) => game.State.Battlefield.Last(x => x.Card.Name == name).Id;

    static ObjectId Faceless(Game game) => game.State.Battlefield.Single(x => x.FaceDown).Id;

    [Theory]
    [InlineData(4, 2, 5)]
    [InlineData(3, 0, 3)]
    public void Beastie_Beatdown_bites_with_what_delirium_has_made_of_the_creature(int types, int counters, int damage)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game, 3, 3), Foe(game, 2, 9));
        Kinds(game, types);
        Play(game, "Beastie Beatdown", "{R}{G}");
        Assert.Equal((counters, damage, 0), (Counters(game, mine), Damage(game, foe), Damage(game, mine)));
    }

    [Theory]
    [InlineData(4, "Graveyard,Exile,Exile,Exile,Exile", true)]
    [InlineData(3, "Graveyard,Graveyard,Graveyard,Hand,Library", false)]
    public void Invasive_Surgery_counters_a_sorcery_and_with_delirium_cuts_out_every_card_of_its_name(int types, string zones, bool shuffled)
    {
        var game = Start();
        Kinds(game, types);
        Turn(game, P1);
        var (buried, held, deep) = (Grave(game, Trick(), P1), Held(game, Trick(), P1), Top(game, Trick(), P1));
        var mine = Grave(game, Trick("{1}", "Enchantment"));
        var other = Held(game, Trick(name: "Else"), P1);
        var spell = As(game, Trick(), "{1}", by: P1, settle: false);
        var surgery = As(game, "Invasive Surgery", "{U}");
        Assert.Equal((zones, "Graveyard,Hand", shuffled, 20), (Zones(game, surgery, spell, buried, held, deep), Zones(game, mine, other), Shuffled(game, P1), Life(game)));
    }

    [Fact]
    public void Invasive_Surgery_doesnt_counter_an_instant()
    {
        var game = Start();
        Spell(game, "{1}", "Instant", P1, false);
        Assert.False(For(game, Held(game, "Invasive Surgery"), "{U}"));
    }

    [Theory]
    [InlineData(true, 11, 2)]
    [InlineData(false, 14, 1)]
    public void Howl_of_the_Horde_copies_the_next_spell_once_or_twice_after_an_attack(bool raid, int life, int copies)
    {
        var game = Start(new Do("P1"));
        if (raid)
        {
            Fight(game, [Mine(game, 0, 1)]);
            Go(game, Step.Main2);
        }
        Play(game, "Howl of the Horde", "{2}{R}");
        Spell(game, "{1}", "Artifact");
        As(game, "Lava Spike", "{R}");
        Assert.Equal((life, copies), (Life(game, P1), game.Log.OfType<DamageDealt>().Count(x => x.Target == TargetRef.Of(P1)) - 1));
        As(game, "Lava Spike", "{R}");
        Assert.Equal(life - 3, Life(game, P1));
    }

    [Fact]
    public void Howl_of_the_Horde_lets_each_copy_have_a_target_of_its_own_and_ends_with_the_turn()
    {
        var game = Start(new Do("One|Two|Three"));
        var all = new[] { Foe(game, 3, 3, "One"), Foe(game, 3, 3, "Two"), Foe(game, 3, 3, "Three") };
        Fight(game, [Mine(game, 0, 1)]);
        Go(game, Step.Main2);
        Play(game, "Howl of the Horde", "{2}{R}");
        Say(game, "Choose a target", "One;Two;Three");
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal("Graveyard,Graveyard,Graveyard", Zones(game, all));
        Play(game, "Howl of the Horde", "{2}{R}");
        Turn(game, P1);
        Turn(game, P0);
        Say(game, "Choose a target", "P1");
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal(17, Life(game, P1));
    }

    [Theory]
    [InlineData("{3}{U}{U}{R}{R}", "Foe,Plains", Zone.Battlefield)]
    [InlineData("{2}{U}{U}{U}{R}{R}", "Foe,Plains", Zone.Graveyard)]
    public void Desecrate_Reality_exiles_an_even_permanent_and_for_colorless_mana_returns_an_odd_one(string mana, string offered, Zone odd)
    {
        var game = Start(new Do("Foe|Odd|Even"));
        var foe = Foe(game);
        var (land, third) = (Put(game, "Plains", P1), Foe(game, name: "Third", cost: "{2}{G}"));
        Mine(game);
        var (even, grave, rite) = (Grave(game, Card("Even", 2)), Grave(game, Card("Odd", 3)), Grave(game, Trick("{1}", name: "Rite")));
        As(game, "Desecrate Reality", mana);
        Assert.Contains(offered, Offers(game));
        Assert.Equal(("Exile,Battlefield,Battlefield", "Graveyard,Graveyard", odd), (Zones(game, foe, land, third), Zones(game, even, rite), In(game, grave)));
    }

    [Theory]
    [InlineData("yes", 17, 11, 3)]
    [InlineData("no", 20, 14, 1)]
    public void Tempt_with_Mayhem_copies_once_more_for_an_opponent_who_copies(string tempted, int mine, int theirs, int copies)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Say(game, "copy", tempted, P1);
        Say(game, "target", "P0", P1);
        As(game, "Lava Spike", "{R}", settle: false);
        Say(game, "target", "Lava Spike;P1");
        As(game, "Tempt with Mayhem", "{1}{R}{R}");
        Assert.Equal((mine, theirs), (Life(game), Life(game, P1)));
        Assert.Equal(copies, game.Log.OfType<DamageDealt>().Count() - 1);
    }

    [Theory]
    [InlineData("Foe", "Foe", "2,0", "TU")]
    [InlineData("Foe", "Other", "1,1", "TT")]
    public void Trap_the_Trespassers_stuns_for_each_vote(string mine, string theirs, string stun, string tapped)
    {
        var game = Start();
        var (foe, other, own) = (Foe(game), Foe(game, name: "Other"), Mine(game));
        Say(game, "", mine);
        Say(game, "", theirs, P1);
        Play(game, "Trap the Trespassers", "{2}{U}");
        Assert.Equal((stun, tapped, "U"), (Counted(game, "stun", foe, other), Turned(game, foe, other), Turned(game, own)));
        Assert.Equal(("Foe,Other", "Foe,Other"), (Offer(game), Offer(game, who: P1)));
        Turn(game, P1, Step.Untap);
        Assert.Equal((1, "T"), (2 - Counters(game, foe, "stun") + (mine == theirs ? 0 : -1), Turned(game, foe)));
    }

    [Fact]
    public void Goddric_Cloaked_Reveler_is_a_Dragon_for_the_turn_two_nonland_permanents_came()
    {
        var game = Start();
        var (old, dragon) = (Mine(game, 2, 2, "Old", "Human"), Mine(game, 4, 4, "Drake", "Dragon"));
        Turn(game, P0);
        var it = Play(game, "Goddric, Cloaked Reveler", "{1}{R}{R}");
        PlayLand(game, "Plains");
        Foe(game);
        Assert.Equal(("3/3 Red Creature Human Noble", true, false), (Looks(game, it), Has(game, it, "Haste"), Offered(game, it, "{R}")));
        var stone = Put(game, Thing("Stone", "{2}", "Artifact"), P0);
        game.MoveToZone(stone, Zone.Graveyard);
        Assert.Equal(("4/4 Red Creature Dragon", "Flying,Haste"), (Looks(game, it), Kw(game, it)));
        Pay(game, it, "{R}");
        Assert.Equal(("5/4", "5/4", "2/2"), (PT(game, it), PT(game, dragon), PT(game, old)));
        Turn(game, P1);
        Assert.Equal(("3/3 Red Creature Human Noble", "Haste", "4/4"), (Looks(game, it), Kw(game, it), PT(game, dragon)));
    }

    [Theory]
    [InlineData("yes", "3/3 Green Creature Bear", 0)]
    [InlineData("no", "1/1 Green Creature Insect", 2)]
    public void Springheart_Nantuko_bestowed_copies_its_creature_for_each_land(string pays, string made, int left)
    {
        var game = Start(new Do("Ox"));
        var ox = Mine(game, 3, 3, "Ox");
        var it = Way(game, "Springheart Nantuko", "{1}{G}", "with bestow");
        Assert.Equal((ox, "4/4", false), (game.State.Object(it).AttachedTo.Value, PT(game, ox), Now(game, it).IsCreature));
        Pool(game, "{1}{G}");
        Say(game, "", pays);
        PlayLand(game, "Forest");
        Assert.Equal((made, left), (Made(game), game.P0().Pool.Total));
        Dies(game, ox);
        Assert.Equal("1/1 Green Creature Enchantment Insect Monk", Looks(game, it));
    }

    [Fact]
    public void Springheart_Nantuko_as_a_creature_or_on_anothers_creature_makes_Insects_only()
    {
        var game = Start(new Do("Foe"));
        Play(game, "Springheart Nantuko", "{1}{G}");
        Foe(game, 3, 3);
        Way(game, "Springheart Nantuko", "{1}{G}", "with bestow");
        Pool(game, "{1}{G}{1}{G}");
        PlayLand(game, "Forest");
        Put(game, "Forest", P1);
        Settle(game);
        Assert.Equal(("1/1 Green Creature Insect, 1/1 Green Creature Insect", 4), (Made(game), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData(4, 4)]
    [InlineData(3, 0)]
    public void Fear_of_Burning_Alive_turns_noncombat_damage_on_a_creature_too(int types, int damage)
    {
        var game = Start();
        Kinds(game, types);
        var (foe, mine) = (Foe(game, 0, 9), Mine(game, 2, 9));
        var it = Play(game, "Fear of Burning Alive", "{4}{R}{R}");
        Assert.Equal((16, damage, 0, 20), (Life(game, P1), Damage(game, foe), Damage(game, mine), Life(game)));
        if (damage > 0) Assert.Equal("Foe", Offer(game, "target"));
        Hit(game, mine, P1, 2);
        Hit(game, foe, P1, 2, false);
        Hit(game, mine, P0, 2, false);
        Assert.Equal(damage, Damage(game, foe));
        Hit(game, mine, P1, 3, false);
        Assert.Equal(damage > 0 ? 7 : 0, Damage(game, foe));
    }

    [Fact]
    public void Wall_of_Mourning_gives_its_card_back_once_there_are_three_different_powers()
    {
        var game = Start();
        var (lower, top) = (Top(game, Card("Lower")), Top(game, Card("Upper")));
        var it = Play(game, "Wall of Mourning", "{1}{W}");
        Assert.Equal((Zone.Exile, true, true, Zone.Library), (In(game, top), game.State.Object(top).FaceDown, Has(game, it, "Defender"), In(game, lower)));
        Mine(game, 1);
        Mine(game, 1, name: "Same");
        Foe(game, 5);
        Turn(game, P0, Step.End);
        Assert.Equal(Zone.Exile, In(game, top));
        Mine(game, 2, name: "Third");
        Turn(game, P1, Step.End);
        Assert.Equal(Zone.Exile, In(game, top));
        Turn(game, P0, Step.End);
        Assert.Equal((Zone.Hand, Zone.Library), (In(game, top), In(game, lower)));
    }

    [Fact]
    public void Veteran_Survivor_exiles_a_card_each_time_it_comes_back_tapped_and_grows_with_three()
    {
        var game = Start(new Do("A|B|C|D"));
        var all = new[] { Grave(game, Card("A")), Grave(game, Card("B"), P1), Grave(game, Card("C")), Grave(game, Card("D")) };
        game.MoveToZone(Top(game, Card("Else")), Zone.Exile);
        var it = Play(game, "Veteran Survivor", "{W}");
        Go(game, Step.Main2);
        Assert.Equal("Graveyard,Graveyard,Graveyard,Graveyard", Zones(game, all));
        foreach (var turn in new[] { 1, 2 })
        {
            Turn(game, P0);
            Tire(game, it);
            Go(game, Step.Main2);
        }
        Assert.Equal(("Exile,Exile,Graveyard,Graveyard", "2/1"), (Zones(game, all), Is(game, it)));
        Turn(game, P0);
        Tire(game, it);
        Go(game, Step.Main2);
        Assert.Equal(("Exile,Exile,Exile,Graveyard", "5/4 Hexproof"), (Zones(game, all), Is(game, it)));
    }

    [Fact]
    public void Defiant_Survivor_manifests_dread_when_it_has_attacked()
    {
        var game = Start(new Do("Elk"));
        var (elk, ox) = (Top(game, Card("Elk", 3, 5, 5)), Top(game, Card("Ox")));
        var it = Play(game, "Defiant Survivor", "{2}{G}");
        Go(game, Step.Main2);
        Assert.Equal(Zone.Library, In(game, elk));
        Turn(game, P0);
        Fight(game, [it]);
        Go(game, Step.Main2);
        Assert.Equal((17, "Battlefield,Graveyard", "2/2 Colorless Creature", true), (Life(game, P1), Zones(game, elk, ox), Looks(game, elk), game.State.Object(elk).FaceDown));
        FaceUp(game, elk, "{3}");
        Assert.Equal("5/5", PT(game, elk));
    }

    [Fact]
    public void Rose_Cutthroat_Raider_finds_junk_after_an_attack_and_makes_mana_of_it()
    {
        var game = Start();
        var it = Play(game, "Rose, Cutthroat Raider", "{2}{R}{R}");
        Assert.True(Has(game, it, "FirstStrike"));
        Go(game, Step.EndCombat);
        Assert.Empty(Tokens(game));
        Turn(game, P0);
        Fight(game, [Mine(game)]);
        var junk = Assert.Single(Tokens(game));
        Assert.Equal(("Junk", "Colorless Artifact Junk"), (junk.Card.Name, Looks(game, junk.Id)));
        Assert.False(Offered(game, junk.Id));
        Go(game, Step.Main2);
        var top = Top(game, "Lightning Bolt");
        Say(game, "target", "P1");
        Pay(game, junk.Id, "{T}", left: 0);
        Assert.Equal((Zone.Exile, "R", 0), (In(game, top), Pooled(game), Tokens(game).Count));
        As(game, top, "{R}");
        Assert.Equal(15, Life(game, P1));
        Turn(game, P1);
        Attack(game, Foe(game));
        Go(game, Step.EndCombat);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Rose_Cutthroat_Raider_makes_mana_only_of_junk_of_yours()
    {
        var game = Start(new Do("Junk|Stone"));
        var it = Put(game, "Rose, Cutthroat Raider");
        Fight(game, [it]);
        Stone(game);
        Pool(game, "");
        game.Sacrifice(P0, Id(game, "Stone"), "test");
        Settle(game);
        Assert.Equal("", Pooled(game));
        game.Sacrifice(P0, Id(game, "Junk"), "test");
        Settle(game);
        Assert.Equal("R", Pooled(game));
    }

    [Fact]
    public void Unwilling_Vessel_leaves_a_Spirit_as_big_as_all_its_counters()
    {
        var game = Start();
        var it = Play(game, "Unwilling Vessel", "{2}{U}");
        Assert.True(Has(game, it, "Vigilance"));
        Charm(game);
        Settle(game);
        Charm(game, P1);
        Stone(game);
        Settle(game);
        Assert.Equal(1, Counters(game, it, "possession"));
        var room = Put(game, "Glassworks // Shattered Yard");
        Settle(game);
        Assert.Equal(2, Counters(game, it, "possession"));
        Unlock(game, room, false);
        Assert.Equal(2, Counters(game, it, "possession"));
        Unlock(game, room, true);
        Assert.Equal(3, Counters(game, it, "possession"));
        Count(game, it, "+1/+1", 2);
        Dies(game, it);
        Assert.Equal(("5/5 Blue Creature Spirit", true), (Made(game), Has(game, Id(game, "Spirit"), "Flying")));
    }

    [Theory]
    [InlineData(3, 2, 16)]
    [InlineData(2, 1, 18)]
    public void Fear_of_Missing_Out_untaps_itself_for_a_second_combat_and_no_third(int types, int combats, int life)
    {
        var game = Start(new Do("Fear of Missing Out|Junk"));
        Kinds(game, types);
        var junk = Held(game, Card("Junk"));
        var top = Top(game, "Mountain");
        var it = Play(game, "Fear of Missing Out", "{1}{R}");
        Assert.Equal("Graveyard,Hand", Zones(game, junk, top));
        Assert.Equal((combats, life), (Plays(game, P0, [it]), Life(game, P1)));
    }

    [Fact]
    public void Fear_of_Missing_Out_discards_before_it_draws_and_needs_four_types()
    {
        var game = Start();
        var top = Top(game, "Mountain");
        Play(game, "Fear of Missing Out", "{1}{R}");
        Assert.Equal((Zone.Hand, 0), (In(game, top), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("A|Car|B", "A,Car", "B,Hill,Rock")]
    [InlineData("B", "B", "A,Car,Hill,Rock")]
    public void Rip_Spawn_Hunter_finds_creatures_and_vehicles_of_different_powers(string wants, string hand, string bottom)
    {
        var game = Start(new Do(wants, few: true));
        var deep = Top(game, Card("Deep", power: 7));
        Top(game, Thing("Rock", "{2}", "Artifact"));
        Top(game, Thing("Hill", "", "Land"));
        Top(game, Thing("Car", "{2}", "Artifact") with { Subtypes = ["Vehicle"], Power = 3, Toughness = 3 });
        Top(game, Card("B"));
        Top(game, Card("A"));
        var it = Play(game, "Rip, Spawn Hunter", "{2}{G}{W}");
        Go(game, Step.Main2);
        Assert.Equal("", HandOf(game));
        Count(game, it, "+1/+1", 1);
        Tire(game, it);
        Go(game, Step.Main2);
        Assert.Equal((hand, bottom, "Deep"), (HandOf(game), Bottoms(game, 5 - hand.Split(',').Length), Topmost(game)));
    }

    [Fact]
    public void Victor_Valgavoths_Seneschal_surveils_then_robs_then_raises_the_dead()
    {
        var game = Start(new Do("Dead|Junk"));
        var (dead, rite) = (Grave(game, Card("Dead", 5, 5, 5), P1), Grave(game, Trick(), P1));
        var (one, two) = (Junk(game, P1), Junk(game, P1));
        var it = Play(game, "Victor, Valgavoth's Seneschal", "{1}{W}{B}");
        Say(game, "Surveil", "");
        void Come() { Charm(game); Settle(game); }
        Come();
        Assert.Equal(("2", 2), (Scried(game, surveil: true), Hand(game, P1)));
        Come();
        Assert.Equal(("2", 1, 0, Zone.Graveyard), (Scried(game, surveil: true), Hand(game, P1), Hand(game), In(game, dead)));
        Come();
        Assert.Equal((1, Zone.Battlefield, P0, Zone.Graveyard), (Hand(game, P1), In(game, dead), Whose(game, dead), In(game, rite)));
        Come();
        Assert.Equal(("2", 1), (Scried(game, surveil: true), Hand(game, P1)));
        Turn(game, P1);
        var room = Put(game, "Glassworks // Shattered Yard");
        Settle(game);
        Turn(game, P0);
        Unlock(game, room, false);
        Assert.Equal("2,2", Scried(game, surveil: true));
        Unlock(game, room, true);
        Assert.Equal("2,2,2", Scried(game, surveil: true));
    }

    [Theory]
    [InlineData("P0", "P0", 2, 0, "", "Gem")]
    [InlineData("P0", "P1", 1, 1, "", "")]
    [InlineData("P1", "P1", 0, 2, "Stone", "")]
    public void Cirdan_the_Shipwright_has_votes_be_cards_and_no_votes_a_permanent(string mine, string theirs, int drawn, int others, string board, string board1)
    {
        var game = Start(new Do("Stone"), new Do("Gem"));
        Held(game, Thing("Stone", "{2}", "Artifact"));
        Held(game, Trick());
        Held(game, Thing("Gem", "{2}", "Artifact"), P1);
        Say(game, "vote", mine == "P0" ? "you" : "opponent");
        Say(game, "vote", theirs == "P1" ? "you" : "opponent", P1);
        var it = Play(game, "Círdan the Shipwright", "{3}{G}{U}");
        Assert.Equal(($"{drawn}-0", $"{others}-0"), (Flow(game), Flow(game, P1)));
        Assert.Equal((board == "" ? "Círdan the Shipwright" : "Círdan the Shipwright," + board, board1), (Board(game), Board(game, P1)));
        Say(game, "onto the battlefield", "no");
        Say(game, "onto the battlefield", "no", P1);
        Assert.Equal(("Círdan the Shipwright", false), (Declare(game, it), Tapped(game, it)));
        Assert.Equal(($"{2 * drawn}-0", $"{2 * others}-0"), (Flow(game), Flow(game, P1)));
    }

    [Theory]
    [InlineData(3, "Mine|Other", "0,0,0")]
    [InlineData(4, "Mine|Other", "1,1,0")]
    [InlineData(4, "Mine", "2,0,0")]
    [InlineData(5, "Mine|Other", "1,1,0")]
    [InlineData(6, "Mine|Other", "3,2,0")]
    [InlineData(6, "Mine", "6,0,0")]
    public void Omnivorous_Flytrap_grows_creatures_and_doubles_with_six_types(int types, string wants, string counters)
    {
        var game = Start(new Do(wants, few: true));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        if (types == 6) Count(game, mine, "+1/+1", 1);
        Kinds(game, types);
        var it = Play(game, "Omnivorous Flytrap", "{2}{G}");
        Assert.Equal(types == 6 && wants == "Mine|Other" ? "4,2,0" : counters, Counted(game, "+1/+1", mine, other, it));
        if (types != 4) return;
        Say(game, "target", "Omnivorous Flytrap");
        Declare(game, it);
        Assert.Equal(2, Counters(game, it));
    }

    [Theory]
    [InlineData(4, "Swamp", "yes", Zone.Battlefield)]
    [InlineData(4, "Swamp", "no", Zone.Hand)]
    [InlineData(4, "Shock", "yes", Zone.Hand)]
    [InlineData(3, "Swamp", "yes", Zone.Library)]
    public void Wickerfolk_Thresher_takes_the_top_card_as_it_attacks(int types, string card, string yes, Zone zone)
    {
        var game = Start();
        Kinds(game, types);
        var top = Top(game, card);
        var it = Play(game, "Wickerfolk Thresher", "{3}{G}");
        Assert.Equal(Zone.Library, In(game, top));
        Say(game, "", yes);
        Fight(game, [it]);
        Assert.Equal((zone, 15), (In(game, top), Life(game, P1)));
    }

    [Theory]
    [InlineData(4, "Old Artifact|Old Enchantment|Old Land|Old Instant", "Old Enchantment", "Old Artifact,Old Instant,Old Land", 1)]
    [InlineData(3, "Old Artifact|Old Enchantment|Old Land", "Old Enchantment", "", 0)]
    [InlineData(4, "", "Old Enchantment", "", 0)]
    public void Winter_Cynical_Opportunist_trades_four_types_for_a_permanent(int types, string exiles, string wants, string exiled, int counters)
    {
        var game = Start();
        Kinds(game, types);
        Grave(game, Thing("Else", "{1}", "Artifact"));
        var it = Play(game, "Winter, Cynical Opportunist", "{2}{B}{G}");
        Assert.True(Has(game, it, "Deathtouch"));
        Say(game, "", exiles == "" ? "no" : exiles + ";" + wants);
        Say(game, "onto the battlefield", wants);
        Go(game, Step.End);
        Assert.Equal(exiled, ExileOf(game));
        Assert.Equal(counters, On(game, wants));
        if (counters == 1)
        {
            Assert.Equal(1, Counters(game, Id(game, wants), "finality"));
            Dies(game, Id(game, wants));
            Assert.Equal("Old Artifact,Old Enchantment,Old Instant,Old Land", ExileOf(game));
        }
    }

    [Fact]
    public void Winter_Cynical_Opportunist_mills_as_it_attacks()
    {
        var game = Start();
        Declare(game, Put(game, "Winter, Cynical Opportunist"));
        Assert.Equal((3, 0), (game.P0().Graveyard.Count, game.P1().Graveyard.Count));
    }

    [Fact]
    public void Jaya_Ballard_makes_mana_for_sorceries_alone_and_trades_cards()
    {
        var game = Start();
        var it = Play(game, "Jaya Ballard", "{2}{R}{R}{R}");
        Assert.Equal(5, Counters(game, it, "loyalty"));
        Loyal(game, it, "[+1] Add");
        Assert.Equal((6, 3, ""), (Counters(game, it, "loyalty"), game.P0().RestrictedList.Where(x => x.Color == Color.Red).Sum(x => x.Amount), Pooled(game)));
        var (spell, thing) = (Held(game, Trick("{3}")), Held(game, Thing("Gem", "{3}", "Artifact")));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal([spell], game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card));
        Turn(game, P0);
        foreach (var name in new[] { "A", "B" }) Junk(game, name: name);
        Say(game, "discard", "A|B");
        Loyal(game, it, "[+1] Discard");
        Assert.Equal(("A,B", "2-2", 7), (GraveOf(game), Flow(game), Counters(game, it, "loyalty")));
    }

    [Fact]
    public void Jaya_Ballard_leaves_an_emblem_that_casts_instants_and_sorceries_from_the_graveyard()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Jaya Ballard");
        Loyal(game, it, "[−8]", 8);
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), game.State.Emblems.Count()));
        var (bolt, body, lost) = (Grave(game, "Lightning Bolt"), Grave(game, Card("Body")), Grave(game, "Lava Spike"));
        Assert.False(For(game, body, "{2}"));
        As(game, bolt, "{R}");
        Assert.Equal((17, Zone.Exile), (Life(game, P1), In(game, bolt)));
        Say(game, "target", "Lava Spike", P1);
        As(game, lost, "{R}", settle: false);
        As(game, "Counterspell", "{U}{U}", by: P1);
        Assert.Equal((17, Zone.Exile), (Life(game, P1), In(game, lost)));
        Turn(game, P1);
        Assert.False(For(game, Grave(game, "Lava Spike"), "{R}"));
        Assert.True(For(game, Grave(game, "Lightning Bolt"), "{R}"));
    }

    [Fact]
    public void Garruk_Curse_Breaker_draws_for_big_creatures_untaps_lands_and_makes_a_Beast()
    {
        var game = Start(new Do("Swamp|Plains"));
        var it = Play(game, "Garruk, Curse Breaker", "{3}{G}{G}");
        Mine(game, 3);
        Settle(game);
        Foe(game, 4);
        Settle(game);
        Assert.Equal(0, Hand(game));
        Mine(game, 4);
        Settle(game);
        Assert.Equal(1, Hand(game));
        var lands = new[] { Put(game, "Swamp"), Put(game, "Plains"), Put(game, "Island") };
        Tire(game, lands);
        Loyal(game, it, "[+2]");
        Assert.Equal(("UUT", 7), (Turned(game, lands), Counters(game, it, "loyalty")));
        Turn(game, P0);
        Loyal(game, it, "[−3]");
        Assert.Equal(("4/4 Green Creature Beast", true, 2, 4), (Made(game), Has(game, Tokens(game)[0].Id, "Trample"), Hand(game), Counters(game, it, "loyalty")));
    }

    [Fact]
    public void Garruk_Curse_Breaker_makes_what_attacks_an_opponent_bigger_until_your_next_turn()
    {
        var game = Start();
        var it = Put(game, "Garruk, Curse Breaker");
        var (one, two, home) = (Mine(game, name: "One"), Mine(game, name: "Two"), Mine(game, name: "Home"));
        Loyal(game, it, "[−4]");
        Assert.Equal(1, Counters(game, it, "loyalty"));
        Declare(game, one, two);
        Assert.Equal("4/4 Trample; 4/4 Trample; 2/2", Is(game, one, two, home));
        Strike(game);
        Assert.Equal(12, Life(game, P1));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, one));
        var foe = Foe(game);
        Declare(game, foe);
        Assert.Equal("2/2", Is(game, foe));
        Turn(game, P0);
        Declare(game, one);
        Assert.Equal("2/2", Is(game, one));
    }

    [Fact]
    public void Sorin_Lord_of_Innistrad_makes_Vampires_and_emblems()
    {
        var game = Start();
        var it = Play(game, "Sorin, Lord of Innistrad", "{2}{W}{B}");
        var foe = Foe(game);
        Loyal(game, it, "[+1]");
        Assert.Equal(("1/1 Black Creature Vampire", true, 4), (Made(game), Has(game, Tokens(game)[0].Id, "Lifelink"), Counters(game, it, "loyalty")));
        Turn(game, P0);
        Loyal(game, it, "[−2]");
        Assert.Equal(("2/1", "2/2", 2), (PT(game, Tokens(game)[0].Id), PT(game, foe), Counters(game, it, "loyalty")));
    }

    [Fact]
    public void Sorin_Lord_of_Innistrad_takes_up_to_three_of_what_he_kills()
    {
        var game = Start(new Do("Jace Beleren|Foe|Golem"));
        var jace = Put(game, "Jace Beleren", P1);
        var (foe, hard, rest) = (Foe(game), Foe(game, name: "Golem", keywords: "Indestructible"), Foe(game, name: "Rest"));
        var it = Put(game, "Sorin, Lord of Innistrad");
        Loyal(game, it, "[−6]", 7);
        Assert.Equal("Foe,Golem,Jace Beleren,Rest", Offer(game));
        Assert.Equal("Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, jace, foe, hard, rest));
        Assert.Equal((P0, P0, P1, P1, 3), (Whose(game, jace), Whose(game, foe), Whose(game, hard), Whose(game, rest), Counters(game, jace, "loyalty")));
    }

    [Fact]
    public void Sorin_Lord_of_Innistrad_doesnt_bring_back_a_token()
    {
        var game = Start(new Do("Foe|Tok"));
        var (foe, token) = (Foe(game), Token(game, P1));
        Loyal(game, Put(game, "Sorin, Lord of Innistrad"), "[−6]", 6);
        Assert.Equal((P0, 0, 0), (Whose(game, foe), On(game, "Tok"), On(game, "Tok", P1)));
    }

    [Theory]
    [InlineData(true, 16, 16)]
    [InlineData(false, 20, 20)]
    public void Sivitri_Dragon_Master_has_attackers_pay_life(bool pays, int attacker, int defender)
    {
        var game = Start(null, new Do(yes: pays));
        var it = Play(game, "Sivitri, Dragon Master", "{2}{U}{B}");
        var (one, two, mine) = (Foe(game), Foe(game, name: "Two"), Mine(game));
        Loyal(game, it, "[+1]");
        Assert.Equal(5, Counters(game, it, "loyalty"));
        Turn(game, P1);
        Fight(game, [one, two]);
        Assert.Equal((attacker, defender), (Life(game, P1), Life(game)));
        Turn(game, P0);
        Turn(game, P1, Step.Untap, Step.Main1);
        Fight(game, [one, two]);
        Assert.Equal((attacker, defender - 4), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Sivitri_Dragon_Master_finds_a_Dragon_and_destroys_the_rest()
    {
        var game = Start(new Do("Drake"));
        var (drake, other) = (Top(game, Card("Drake", 5, type: "Dragon")), Top(game, Card("Bird")));
        var it = Put(game, "Sivitri, Dragon Master");
        Loyal(game, it, "[−3]");
        Assert.Equal((Zone.Hand, Zone.Library, 1, true), (In(game, drake), In(game, other), Counters(game, it, "loyalty"), Shuffled(game)));
        Turn(game, P0);
        var (mine, foe, dragon) = (Mine(game), Foe(game), Foe(game, name: "Wyrm", type: "Dragon"));
        Loyal(game, it, "[−7]", 7);
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, mine, foe, dragon));
    }

    [Theory]
    [InlineData("Galian", "{1}{B}", "3/2")]
    [InlineData("Gigas", "{1}{B}{1}", "5/2")]
    [InlineData("Hellmasker", "{1}{B}{3}", "7/2")]
    public void Vincents_Limit_Break_sets_the_size_paid_for_and_brings_the_creature_back(string tier, string mana, string size)
    {
        var game = Start(new Do("Mine|Lent"));
        var (mine, stolen) = (Mine(game, 1, 1), Foe(game, name: "Lent"));
        game.Emit(new ControlChanged(stolen, P0));
        Say(game, "mode", tier);
        Say(game, "choose one", tier);
        if (tier != "Galian")
        {
            // With one mana less there is only a lesser tier.
            Pool(game, mana.Replace("{3}", "{2}").Replace("{B}{1}", "{B}"));
            game.Emit(new PriorityGiven(P0));
            var card = Held(game, "Vincent's Limit Break");
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
            Settle(game);
            Assert.Equal("3/2", PT(game, mine));
            Turn(game, P0);
        }
        As(game, "Vincent's Limit Break", mana);
        Assert.Equal(size, PT(game, mine));
        Dies(game, mine);
        Assert.Equal((Zone.Battlefield, true, "1/1"), (In(game, mine), Tapped(game, mine), PT(game, mine)));
        Dies(game, mine);
        Assert.Equal(Zone.Graveyard, In(game, mine));
        Say(game, "target", "Lent");
        As(game, "Vincent's Limit Break", mana);
        Assert.Equal(size, PT(game, stolen));
        Dies(game, stolen);
        Assert.Equal((Zone.Battlefield, P1), (In(game, stolen), Whose(game, stolen)));
    }

    [Fact]
    public void Venser_Fervent_Forger_copies_an_opponents_spell_twice()
    {
        var game = Start(new Do("P1|Lava Spike"), new Do("P0"));
        Turn(game, P1);
        As(game, "Lava Spike", "{R}", by: P1, settle: false);
        Say(game, "mode", "twice");
        Play(game, "Venser, Fervent Forger", "{4}{R}{R}");
        Assert.Equal((17, 14), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Venser_Fervent_Forger_makes_two_copies_of_an_opponents_permanent_for_the_turn()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game, 3, 3), Mine(game));
        Count(game, foe, "+1/+1", 2);
        Say(game, "mode", "tokens");
        Play(game, "Venser, Fervent Forger", "{4}{R}{R}");
        Assert.Equal(("3/3 Green Creature Bear, 3/3 Green Creature Bear", "Foe"), (Made(game), Offer(game, "target")));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Haste")));
        Go(game, Step.End);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game).Count, In(game, foe)));
    }

    [Fact]
    public void Outlaws_Merriment_makes_one_of_three_creatures_at_random_each_upkeep()
    {
        var game = Start(new Do("P1"));
        Play(game, "Outlaws' Merriment", "{1}{R}{W}{W}");
        Begin(game, Step.Upkeep, P1);
        Assert.Empty(Tokens(game));
        for (var i = 0; i < 15; i++) Begin(game, Step.Upkeep);
        var made = Tokens(game).Select(x => $"{Looks(game, x.Id)} {Kw(game, x.Id)}").ToList();
        Assert.Equal(15, made.Count);
        Assert.Equal(["1/2 White Red Creature Human Rogue Haste", "2/1 White Red Creature Cleric Human Haste,Lifelink", "3/1 White Red Creature Human Warrior Haste,Trample"], made.Distinct().Order());
        Assert.Equal(made.Count(x => x.Contains("Rogue")), 20 - Life(game, P1));
    }

    [Theory]
    [InlineData("Believe")]
    [InlineData("Doubt")]
    public void Phenomenon_Investigators_make_Horrors_or_doubt(string choice)
    {
        var game = Start(new Do("Gem"));
        Say(game, "choose one", choice);
        Play(game, "Phenomenon Investigators", "{2}{U}{B}");
        var (gem, land, theirs) = (Stone(game, name: "Gem"), Put(game, "Plains"), Stone(game, P1, "Gem"));
        Dies(game, Token(game));
        Dies(game, Foe(game));
        Assert.Empty(Tokens(game));
        Dies(game, Mine(game));
        Assert.Equal(choice == "Believe" ? "2/2 Black Creature Enchantment Horror" : "", Made(game));
        Say(game, "", "Gem");
        Go(game, Step.End);
        Assert.Equal(choice == "Believe" ? ("Battlefield,Battlefield", "0-0") : ("Hand,Battlefield", "1-0"), (Zones(game, gem, theirs), Flow(game)));
        Begin(game, Step.End, P1);
        Assert.Equal(choice == "Believe" ? "0-0" : "1-0", Flow(game));
    }

    [Fact]
    public void Phenomenon_Investigators_draw_nothing_when_nothing_is_returned()
    {
        var game = Start();
        Say(game, "choose", "Doubt");
        Play(game, "Phenomenon Investigators", "{2}{U}{B}");
        Say(game, "", "no");
        Go(game, Step.End);
        Assert.Equal(("Phenomenon Investigators", 0), (Board(game), Hand(game)));
    }

    [Theory]
    [InlineData("Brotherhood", false, "1-0", "1-0", 0)]
    [InlineData("Brotherhood", true, "0-0", "1-0", 0)]
    [InlineData("Enclave", false, "0-0", "0-0", 4)]
    public void Struggle_for_Project_Purity_shares_cards_or_punishes_attackers(string choice, bool kept, string mine, string theirs, int rad)
    {
        var game = Start();
        Say(game, "choose", choice);
        Play(game, "Struggle for Project Purity", "{3}{U}");
        if (kept)
        {
            Put(game, "Narset, Parter of Veils");
            Draws(game, 1, P1);
        }
        Go(game, Step.Upkeep);
        Assert.Equal((mine, theirs), (Flow(game), Flow(game, P1)));
        Turn(game, P1);
        Go(game, Step.Upkeep);
        Assert.Equal(mine, Flow(game));
        Declare(game, Foe(game), Foe(game, name: "Second"));
        Assert.Equal((rad, 0), (game.P1().CountersOf("rad"), game.P0().CountersOf("rad")));
        Turn(game, P0);
        Declare(game, Mine(game));
        Assert.Equal(0, game.P0().CountersOf("rad"));
    }

    [Fact]
    public void Vannifar_Evolved_Enigma_cloaks_a_card_and_then_grows_it()
    {
        var game = Start(new Do("Ox"));
        var it = Play(game, "Vannifar, Evolved Enigma", "{2}{G}{U}");
        var (ox, mine, golem) = (Held(game, Card("Ox", 3, 5, 5)), Mine(game), Put(game, Golem(), P0));
        Say(game, "mode", "cloak");
        Go(game, Step.BeginCombat);
        Assert.Equal(("2/2 Colorless Creature", true, true), (Looks(game, ox), game.State.Object(ox).FaceDown, Now(game, ox).Keywords.Any(x => x.StartsWith("Ward"))));
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal("0,0,0,0", Counted(game, "+1/+1", ox, golem, mine, it));
        Say(game, "mode", "counter");
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal("1,1,0,0", Counted(game, "+1/+1", ox, golem, mine, it));
        FaceUp(game, ox, "{3}");
        Assert.Equal("6/6", PT(game, ox));
    }

    [Theory]
    [InlineData("P1", "P0")]
    [InlineData("P0", "P1")]
    public void Casey_and_Raph_Hotheads_give_one_player_a_free_card_and_the_other_treasures(string free, string rich)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var lucky = free == "P0" ? P0 : P1;
        var top = Top(game, Card("Giant", 7, 7, 7), lucky);
        Say(game, "choose a mode", "exile");
        Say(game, "another mode", "yes");
        Say(game, "target", free + ";" + rich);
        Play(game, "Casey & Raph, Hotheads", "{4}{R}");
        Assert.Equal((Zone.Exile, free == "P0" ? 0 : 2, free == "P0" ? 2 : 0), (In(game, top), Tokens(game).Count(x => x.Card.Name == "Treasure"), Tokens(game, P1).Count(x => x.Card.Name == "Treasure")));
        if (free == "P1") Turn(game, P1);
        Assert.True(For(game, top, "", by: lucky));
        Go(game, Step.End);
        Turn(game, lucky);
        Assert.False(For(game, top, "{7}", by: lucky));
    }

    [Fact]
    public void Casey_and_Raph_Hotheads_free_card_is_cast_for_nothing()
    {
        var game = Start();
        var top = Top(game, Card("Giant", 7, 7, 7));
        Say(game, "choose a mode", "exile");
        Say(game, "another mode", "no");
        Say(game, "target", "P0");
        Play(game, "Casey & Raph, Hotheads", "{4}{R}");
        As(game, top, "");
        Assert.Equal(("7/7", 0), (PT(game, top), Tokens(game).Count + Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData("Hero", 2)]
    [InlineData("Relic", 0)]
    public void What_Must_Be_Done_returns_a_historic_card(string wants, int counters)
    {
        var game = Start(new Do(wants));
        var (hero, relic, saga, bear) = (Grave(game, Legend("Hero", "{2}")), Grave(game, Thing("Relic", "{2}", "Artifact")), Grave(game, Thing("Tale", "{2}", "Enchantment") with { Subtypes = ["Saga"] }), Grave(game, Card("Plain")));
        Grave(game, Thing("Edict", "{1}", "Sorcery") with { Supertypes = ["Legendary"] });
        Say(game, "mode", "release");
        Play(game, "What Must Be Done", "{3}{W}{W}");
        Assert.Equal(("Hero,Relic,Tale", Zone.Battlefield), (Offer(game, "target"), In(game, wants == "Hero" ? hero : relic)));
        Assert.Equal(counters, Counters(game, Id(game, wants)));
    }

    [Fact]
    public void What_Must_Be_Done_lets_the_world_burn()
    {
        var game = Start();
        var all = new[] { Mine(game), Foe(game), Stone(game, P1), Charm(game, P1), Put(game, "Jace Beleren", P1), Put(game, "Plains") };
        Tire(game, all[5]);
        Say(game, "mode", "burn");
        Play(game, "What Must Be Done", "{3}{W}{W}");
        Assert.Equal("Graveyard,Graveyard,Graveyard,Battlefield,Battlefield,Battlefield", Zones(game, all));
    }

    [Theory]
    [InlineData("horse", 3, 0)]
    [InlineData("create a", 1, 2)]
    public void Bill_Ferny_Bree_Swindler_sells_a_horse_or_finds_a_treasure_when_blocked(string mode, int treasures, int damage)
    {
        var game = Start();
        var it = Play(game, "Bill Ferny, Bree Swindler", "{1}{U}");
        var (horse, one, two) = (Mine(game, name: "Pony", type: "Horse"), Foe(game, 0, 9), Foe(game, 0, 9, "Two"));
        Say(game, "mode", mode);
        Say(game, "target", "P1|Pony");
        Declare(game, it);
        Assert.Empty(Tokens(game));
        Blocks(game, (one, it), (two, it));
        Assert.Equal((treasures, mode == "horse" ? P1 : P0, mode != "horse"), (On(game, "Treasure"), Whose(game, horse), game.State.Object(it).Attacking));
        Strike(game);
        Assert.Equal((damage, 20), (Damage(game, one) + Damage(game, two), Life(game, P1)));
    }

    [Theory]
    [InlineData("Foe", "Graveyard,Battlefield")]
    [InlineData("Jace Beleren", "Battlefield,Graveyard")]
    public void Vraskas_Final_Mercy_kills_a_creature_or_planeswalker_for_two_life(string wants, string zones)
    {
        var game = Start(new Do(wants));
        var (foe, jace) = (Foe(game), Put(game, "Jace Beleren", P1));
        Say(game, "mode", "destroy");
        Play(game, "Vraska's Final Mercy", "{B}{B}");
        Assert.Equal((zones, "18:20", 0), (Zones(game, foe, jace), Lives(game), Tokens(game).Count));
    }

    [Fact]
    public void Vraskas_Final_Mercy_empowers_one_Jace_token()
    {
        var game = Start();
        var printed = Put(game, "Jace Beleren");
        Say(game, "mode", "empower");
        Play(game, "Vraska's Final Mercy", "{B}{B}");
        var jace = Assert.Single(Tokens(game));
        Assert.Equal(("Blue Planeswalker Jace", 6, 3, "18:20"), (Looks(game, jace.Id), Counters(game, jace.Id, "loyalty"), Counters(game, printed, "loyalty"), Lives(game)));
        Play(game, "Vraska's Final Mercy", "{B}{B}");
        Assert.Equal((1, 12), (Tokens(game).Count, Counters(game, jace.Id, "loyalty")));
        Loyal(game, jace.Id, "[−1]");
        Assert.Equal((11, "1"), (Counters(game, jace.Id, "loyalty"), Scried(game, surveil: true)));
        Turn(game, P0);
        Loyal(game, jace.Id, "[−3]");
        Assert.Equal((8, 1), (Counters(game, jace.Id, "loyalty"), Hand(game)));
    }

    [Fact]
    public void Koma_Cosmos_Serpent_cant_be_countered_and_coils_each_upkeep()
    {
        var game = Start(null, new Do("Koma, Cosmos Serpent"));
        var it = Play(game, "Koma, Cosmos Serpent", "{3}{G}{G}{U}{U}", settle: false);
        As(game, "Counterspell", "{U}{U}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Assert.False(Offered(game, it));
        Begin(game, Step.Upkeep);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(("3/3 Blue Creature Serpent, 3/3 Blue Creature Serpent", 2), (Made(game), On(game, "Koma's Coil")));
    }

    [Fact]
    public void Koma_Cosmos_Serpent_taps_a_permanent_for_good_this_turn_or_hardens()
    {
        var game = Start();
        var it = Put(game, "Koma, Cosmos Serpent");
        Mine(game, name: "Snake", type: "Serpent");
        var elf = Put(game, "Llanowar Elves", P1);
        var stone = Put(game, "Prodigal Pyromancer", P1);
        Begin(game, Step.Upkeep);
        Say(game, "sacrifice", "Snake");
        Say(game, "mode", "tap target");
        Say(game, "target", "Llanowar Elves");
        Assert.True(Offered(game, it));
        game.Take(Abilities(game, it)[0], P0);
        Settle(game);
        Assert.Equal(("TU", 0, 1), (Turned(game, elf, stone), On(game, "Snake"), Tokens(game).Count));
        game.Emit(new Untapped(elf));
        Assert.Equal(("", true), (TapsFor(game, elf), Offered(game, stone, by: P1)));
        Say(game, "sacrifice", "Koma's Coil");
        Say(game, "mode", "indestructible");
        game.Take(Abilities(game, it)[0], P0);
        Settle(game);
        Assert.Equal((true, 0, false), (Has(game, it, "Indestructible"), Tokens(game).Count, Offered(game, it)));
        Turn(game, P1);
        Assert.Equal((false, "G"), (Has(game, it, "Indestructible"), TapsFor(game, elf)));
    }

    [Fact]
    public void Suncleanser_takes_all_counters_off_a_creature_and_lets_none_back_while_it_stays()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        foreach (var kind in new[] { "+1/+1", "charge" }) foreach (var id in new[] { foe, other }) Count(game, id, kind, 2);
        Say(game, "mode", "remove");
        var it = Play(game, "Suncleanser", "{1}{W}");
        Assert.Equal(("0,2", "0,2"), (Counted(game, "+1/+1", foe, other), Counted(game, "charge", foe, other)));
        Say(game, "target", "Foe;Other");
        As(game, "Battlegrowth", "{G}");
        Assert.Equal("0,2", Counted(game, "+1/+1", foe, other));
        As(game, "Battlegrowth", "{G}");
        Assert.Equal("0,3", Counted(game, "+1/+1", foe, other));
        Dies(game, it);
        Say(game, "target", "Foe");
        As(game, "Battlegrowth", "{G}");
        Assert.Equal("1,3", Counted(game, "+1/+1", foe, other));
    }

    [Fact]
    public void Suncleanser_takes_all_counters_off_an_opponent_and_lets_none_back_while_it_stays()
    {
        var game = Start();
        game.Emit(new PoisonChanged(P1, 3));
        game.Emit(new EnergyChanged(P1, 2));
        game.Emit(new PoisonChanged(P0, 1));
        game.Emit(new PlayerCountersChanged(P1, "rad", 2));
        Say(game, "mode", "opponent");
        var it = Play(game, "Suncleanser", "{1}{W}");
        Assert.Equal((0, 0, 0, 1), (game.P1().Poison, game.P1().Energy, game.P1().CountersOf("rad"), game.P0().Poison));
        var snake = Mine(game, 1, 1, "Adder", keywords: "Infect");
        Hit(game, snake, P1, 1);
        Turn(game, P1);
        As(game, "Attune with Aether", "{G}", by: P1);
        Assert.Equal((0, 0, 20), (game.P1().Poison, game.P1().Energy, Life(game, P1)));
        Dies(game, it);
        Hit(game, snake, P1, 1);
        Assert.Equal(1, game.P1().Poison);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Crowd_Control_Warden_counts_your_other_creatures_as_it_enters(int others)
    {
        var game = Start();
        for (var i = 0; i < others; i++) Mine(game);
        Foe(game);
        var it = Play(game, "Crowd-Control Warden", "{3}{G}{W}");
        Assert.Equal((others, $"{4 + others}/{4 + others}"), (Counters(game, it), PT(game, it)));
    }

    [Fact]
    public void Crowd_Control_Warden_counts_them_again_as_it_is_turned_up()
    {
        var game = Start();
        Mine(game);
        var it = Way(game, "Crowd-Control Warden", "{3}", "face down");
        Assert.Equal(("2/2 Colorless Creature", 0, true), (Looks(game, it), Counters(game, it), Now(game, it).Keywords.Any(x => x.StartsWith("Ward"))));
        Mine(game);
        Assert.False(CanTurnUp(game, it, "{5}"));
        FaceUp(game, it, "{3}{G}{W}");
        Assert.Equal((2, "6/6"), (Counters(game, it), PT(game, it)));
    }

    [Fact]
    public void Vesuvan_Shapeshifter_copies_a_creature_each_time_it_shows_its_face()
    {
        var game = Start(new Do("Ox"));
        var (ox, elk) = (Foe(game, 5, 5, "Ox"), Mine(game, 4, 3, "Elk", keywords: "Trample"));
        var it = Play(game, "Vesuvan Shapeshifter", "{3}{U}{U}");
        Assert.Equal(("5/5", "Ox"), (PT(game, it), Characteristics.AsCopied(game.State, game.State.Object(it)).Card.Name));
        Begin(game, Step.Upkeep, P1);
        Assert.False(game.State.Object(it).FaceDown);
        Begin(game, Step.Upkeep);
        Assert.Equal((true, "2/2 Colorless Creature", false), (game.State.Object(it).FaceDown, Looks(game, it), game.State.Object(ox).FaceDown));
        Begin(game, Step.Main1);
        Say(game, "", "Elk");
        FaceUp(game, it, "{1}{U}");
        Assert.Equal("4/3 Trample", Is(game, it));
        Say(game, "", "no");
        Begin(game, Step.Upkeep);
        Assert.Equal("4/3 Trample", Is(game, it));
        Say(game, "", "yes");
        Begin(game, Step.Upkeep);
        Assert.Equal("2/2", Is(game, it));
    }

    [Fact]
    public void Vesuvan_Shapeshifter_that_copies_nothing_is_nothing()
    {
        var game = Start(new Do("Ox"));
        Foe(game, 5, 5, "Ox");
        Say(game, "", "no");
        Assert.Equal(Zone.Graveyard, In(game, Play(game, "Vesuvan Shapeshifter", "{3}{U}{U}")));
        Say(game, "", "");
        var it = Way(game, "Vesuvan Shapeshifter", "{3}", "face down");
        Assert.Equal("2/2", PT(game, it));
        Say(game, "", "Ox");
        FaceUp(game, it, "{1}{U}");
        Assert.Equal("5/5", PT(game, it));
    }

    [Theory]
    [InlineData(20, 3)]
    [InlineData(2, 2)]
    public void Nameless_Race_is_as_big_as_the_life_paid_up_to_their_white_cards(int asked, int paid)
    {
        var game = Start(new Do(number: asked));
        Charm(game, P1);
        Put(game, Body("Knight", cost: "{W}"), P1);
        Token(game, P1, cost: "{W}");
        Foe(game);
        Charm(game);
        Grave(game, "Divination", P1);
        Grave(game, "Healing Salve", P1);
        var it = Play(game, "Nameless Race", "{3}{B}");
        Assert.Equal(($"{paid}/{paid} Black Creature", "Trample", 20 - paid), (Looks(game, it), Kw(game, it), Life(game)));
        Charm(game, P1);
        Gain(game, 5);
        Assert.Equal($"{paid}/{paid}", PT(game, it));
    }

    [Fact]
    public void Nameless_Race_without_life_dies()
    {
        var game = Start(new Do(number: 0));
        Charm(game, P1);
        Assert.Equal((Zone.Graveyard, 20), (In(game, Play(game, "Nameless Race", "{3}{B}")), Life(game)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Sheriff_of_Safe_Passage_counts_your_other_creatures(int others)
    {
        var game = Start();
        for (var i = 0; i < others; i++) Mine(game);
        Foe(game);
        Assert.Equal($"{1 + others}/{1 + others}", PT(game, Play(game, "Sheriff of Safe Passage", "{2}{W}")));
        var plotted = Way(game, "Sheriff of Safe Passage", "{1}{W}", "plot");
        Assert.Equal((Zone.Exile, false), (In(game, plotted), For(game, plotted, "")));
        Turn(game, P0);
        As(game, plotted, "");
        Assert.Equal($"{2 + others}/{2 + others}", PT(game, plotted));
    }

    [Fact]
    public void Tidewalker_lasts_a_turn_for_each_Island()
    {
        var game = Start();
        foreach (var land in new[] { Put(game, "Island"), Put(game, "Island"), Put(game, "Forest") }) Tire(game, land);
        Put(game, "Island", P1);
        var it = Play(game, "Tidewalker", "{2}{U}");
        Assert.Equal((2, "2/2"), (Counters(game, it, "time"), PT(game, it)));
        Put(game, "Island");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("2/2", PT(game, it));
        Begin(game, Step.Upkeep);
        Assert.Equal((1, "1/1"), (Counters(game, it, "time"), PT(game, it)));
        Begin(game, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Insult_doubles_all_damage_of_yours_and_Injury_follows_from_the_graveyard()
    {
        var game = Start(new Do("Foe|P1"), new Do());
        var (mine, foe) = (Mine(game), Foe(game, 3, 9));
        As(game, "Holy Day", "{W}", by: P1);
        var card = Held(game, "Insult // Injury");
        Assert.False(For(game, card, "{2}{G}"));
        As(game, card, "{2}{R}");
        Fight(game, [mine]);
        Hit(game, mine, P0, 1, false);
        Hit(game, foe, P0, 1, false);
        Assert.Equal((Zone.Graveyard, "17:16"), (In(game, card), Lives(game)));
        Go(game, Step.Main2);
        As(game, card, "{2}{R}");
        Assert.Equal((Zone.Exile, 4, "17:12"), (In(game, card), Damage(game, foe), Lives(game)));
        Turn(game, P0);
        Hit(game, mine, P1, 1, false);
        Assert.Equal("17:11", Lives(game));
    }

    [Fact]
    public void Injury_alone_does_two_to_a_creature_and_a_player()
    {
        var game = Start(new Do("Foe|P1"));
        var foe = Foe(game, 3, 9);
        var card = Grave(game, "Insult // Injury");
        Assert.False(For(game, card, "{1}{R}"));
        As(game, card, "{2}{R}");
        Assert.Equal((Zone.Exile, 2, "20:18"), (In(game, card), Damage(game, foe), Lives(game)));
    }

    [Fact]
    public void Isengard_Unleashed_triples_damage_to_opponents_and_theirs_alone()
    {
        var game = Start();
        var (mine, foe, second) = (Mine(game, 2, 9), Foe(game, 3, 20), Mine(game, 1, 9, "Second"));
        As(game, "Holy Day", "{W}", by: P1);
        var it = Play(game, "Isengard Unleashed", "{2}{R}{R}{R}");
        Fight(game, [mine, second], (foe, second));
        Assert.Equal(("20:14", 3, 3), (Lives(game), Damage(game, foe), Damage(game, second)));
        Hit(game, mine, P0, 1, false);
        Hit(game, mine, second, 1);
        Hit(game, foe, P1, 1, false);
        Assert.Equal(("19:13", 4), (Lives(game), Damage(game, second)));
        Go(game, Step.Main2);
        Assert.False(For(game, it, "{3}{R}{R}{R}"));
        As(game, it, "{4}{R}{R}{R}");
        Hit(game, mine, P1, 1, false);
        Assert.Equal(("19:4", Zone.Exile), (Lives(game), In(game, it)));
    }

    [Fact]
    public void Mjolnir_strikes_as_it_comes_and_doubles_the_damage_of_the_worthy()
    {
        var game = Start(new Do("Foe"));
        var (foe, big) = (Foe(game, 2, 5), Foe(game, 1, 9, "Big"));
        var it = Play(game, "Mjölnir, Hammer of Thor", "{3}{R}");
        Assert.Equal(4, Damage(game, foe));
        foreach (var (name, cost, type, legend) in new[] { ("Green", "{G}", "Bear", true), ("Evil", "{R}", "Villain", true), ("Common", "{R}", "Bear", false) })
            Put(game, Body(name, type: type, cost: cost) with { Supertypes = legend ? ["Legendary"] : [] }, P0);
        Assert.False(Offered(game, it, "{1}"));
        var thor = Put(game, Legend("Thor", "{1}{W}"), P0);
        Pay(game, it, "{1}");
        Assert.Equal(("Thor", thor, "2/2"), (Offer(game), game.State.Object(it).AttachedTo.Value, PT(game, thor)));
        Fight(game, [thor], (big, thor));
        Assert.Equal((4, 1), (Damage(game, big), Damage(game, thor)));
        Hit(game, thor, P1, 2, false);
        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void Mjolnir_thrown_from_the_hand_hits_each_creature_and_needs_no_target_as_it_comes()
    {
        var game = Start(new Do(few: true));
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 2, 9));
        Say(game, "target", "");
        Play(game, "Mjölnir, Hammer of Thor", "{3}{R}");
        var held = Held(game, "Mjölnir, Hammer of Thor");
        Pay(game, held, "{2}{R}");
        Assert.Equal((Zone.Graveyard, 2, 2, "20:20"), (In(game, held), Damage(game, mine), Damage(game, foe), Lives(game)));
    }

    [Fact]
    public void Gisela_Blade_of_Goldnight_doubles_what_they_are_dealt_and_halves_what_you_are()
    {
        var game = Start();
        var it = Play(game, "Gisela, Blade of Goldnight", "{4}{R}{W}{W}");
        Assert.Equal("5/5 FirstStrike,Flying", Is(game, it));
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 3, 20));
        Hit(game, mine, P1, 2, false);
        Hit(game, foe, P1, 1, false);
        Hit(game, mine, foe, 3);
        Assert.Equal(("20:14", 6), (Lives(game), Damage(game, foe)));
        Hit(game, foe, P0, 3, false);
        Hit(game, foe, mine, 5);
        Hit(game, mine, P0, 4, false);
        Assert.Equal(("17:14", 2), (Lives(game), Damage(game, mine)));
        Hit(game, foe, P0, 1, false);
        Assert.Equal(17, Life(game));
        Fight(game, [it]);
        Assert.Equal(4, Life(game, P1));
    }

    [Fact]
    public void Winding_Constrictor_adds_a_counter_of_each_kind_to_yours_and_to_you()
    {
        var game = Start();
        var it = Play(game, "Winding Constrictor", "{B}{G}");
        var (mine, foe, stone, charm) = (Mine(game), Foe(game), Stone(game), Charm(game));
        Say(game, "target", "Mine;Foe");
        As(game, "Battlegrowth", "{G}");
        As(game, "Battlegrowth", "{G}");
        Assert.Equal("2,1", Counted(game, "+1/+1", mine, foe));
        foreach (var id in new[] { stone, charm }) Count(game, id, "charge", 1);
        Say(game, "proliferate", "Stone|Charm");
        As(game, "Steady Progress", "{2}{U}");
        // (The first counter was one of two on the artifact too.)
        Assert.Equal("4,2", Counted(game, "charge", stone, charm));
        As(game, "Attune with Aether", "{G}");
        Assert.Equal(3, game.P0().Energy);
        Hit(game, Foe(game, 1, 1, "Adder", keywords: "Infect"), P0, 1);
        Assert.Equal(2, game.P0().Poison);
        Hit(game, Mine(game, 1, 1, "Asp", keywords: "Infect"), P1, 1);
        Assert.Equal((1, 0), (game.P1().Poison, Counters(game, it)));
        Assert.Equal(4, Counters(game, Put(game, "Triskelion")));
    }

    [Theory]
    [InlineData("nonland", "Ox", "Forest,Island")]
    [InlineData("land", "Forest", "")]
    public void Abundance_finds_the_kind_of_card_named_instead_of_a_draw(string kind, string hand, string bottom)
    {
        var game = Start();
        Play(game, "Abundance", "{2}{G}{G}");
        Deck(game, "Forest Island Ox:3 Swamp");
        Say(game, "choose", kind);
        Draws(game, 1);
        Assert.Equal((hand, "0-0", bottom == "" ? "Island" : "Swamp"), (HandOf(game), Flow(game), Topmost(game)));
        if (bottom != "") Assert.Equal(bottom, Bottoms(game, 2));
        Draws(game, 1, P1);
        Assert.Equal(1, Hand(game, P1));
    }

    [Fact]
    public void Abundance_may_be_left_alone()
    {
        var game = Start(new Do(yes: false));
        Put(game, "Abundance");
        Deck(game, "Island Ox:3");
        Draws(game, 1);
        Assert.Equal(("Island", "1-0", "Ox"), (HandOf(game), Flow(game), Topmost(game)));
    }

    [Theory]
    [InlineData(0, "0/3", 3, 3)]
    [InlineData(1, "1/4", 2, 2)]
    [InlineData(4, "1/4", 2, 2)]
    [InlineData(5, "2/5", 1, 1)]
    public void Hedron_Field_Purists_prevent_more_the_higher_they_are(int level, string size, int taken, int marked)
    {
        var game = Start();
        var it = Play(game, "Hedron-Field Purists", "{2}{W}");
        OnlyAsASorcery(game, it, "{2}{W}");
        for (var i = 0; i < level; i++) Pay(game, it, "{2}{W}");
        Assert.Equal((level, size), (Counters(game, it, "level"), PT(game, it)));
        var (foe, mine, jace) = (Foe(game), Mine(game, 2, 9), Put(game, "Jace Beleren"));
        Hit(game, foe, P0, 3, false);
        Hit(game, foe, mine, 3);
        Hit(game, foe, P1, 3, false);
        Hit(game, foe, jace, 1);
        Assert.Equal((20 - taken, marked, 17, 2), (Life(game), Damage(game, mine), Life(game, P1), Counters(game, jace, "loyalty")));
    }

    [Theory]
    [InlineData(3, 5, 3, Zone.Battlefield)]
    [InlineData(9, 0, 9, Zone.Graveyard)]
    public void Sekki_Seasons_Guide_becomes_Spirits_as_it_is_hurt(int damage, int left, int spirits, Zone zone)
    {
        var game = Start();
        var it = Play(game, "Sekki, Seasons' Guide", "{5}{G}{G}{G}");
        Assert.Equal((8, "8/8"), (Counters(game, it), PT(game, it)));
        Hit(game, Foe(game), it, damage);
        Assert.Equal((zone, spirits), (In(game, it), Tokens(game).Count));
        Assert.Equal("1/1 Colorless Creature Spirit", Looks(game, Tokens(game)[0].Id));
        if (zone == Zone.Battlefield)
            Assert.Equal((left, 0), (Counters(game, it), Damage(game, it)));
        else
        {
            Pay(game, it);
            Assert.Equal((Zone.Battlefield, 8, 1), (In(game, it), Counters(game, it), Tokens(game).Count));
        }
    }

    [Fact]
    public void Sekki_Seasons_Guide_needs_eight_Spirits_to_return()
    {
        var game = Start();
        var it = Grave(game, "Sekki, Seasons' Guide");
        for (var i = 0; i < 7; i++) Mine(game, type: "Spirit");
        Foe(game, type: "Spirit");
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void The_Darkness_Crystal_cheapens_black_spells_and_keeps_their_dead_for_you()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "The Darkness Crystal", "{2}{B}{B}");
        Assert.True(For(game, Held(game, Trick("{2}{B}")), "{1}{B}"));
        Assert.False(For(game, Held(game, Trick("{2}{R}")), "{1}{R}"));
        var (foe, token, mine, old) = (Foe(game, 3, 3), Token(game, P1), Mine(game), Foe(game, name: "Old"));
        game.MoveToZone(old, Zone.Exile);
        Dies(game, foe);
        Dies(game, token);
        Dies(game, mine);
        Assert.Equal((Zone.Exile, Zone.Graveyard, "22:20"), (In(game, foe), In(game, mine), Lives(game)));
        Pay(game, it, "{4}{B}{B}{T}");
        Assert.Equal(("Foe", Zone.Battlefield, P0, true, "5/5"), (Offer(game), In(game, foe), Whose(game, foe), Tapped(game, foe), PT(game, foe)));
    }

    [Theory]
    [InlineData("yes", 20, 17, Zone.Graveyard)]
    [InlineData("no", 20, 20, Zone.Exile)]
    public void Guile_steals_the_spells_you_counter(string plays, int mine, int theirs, Zone zone)
    {
        var game = Start(new Do("Lightning Bolt|P1"), new Do("P0"));
        Play(game, "Guile", "{3}{U}{U}{U}");
        Say(game, "play", plays);
        Say(game, "cast", plays);
        var bolt = As(game, "Lightning Bolt", "{R}", by: P1, settle: false);
        As(game, "Counterspell", "{U}{U}");
        Assert.Equal((mine, theirs, zone), (Life(game), Life(game, P1), In(game, bolt)));
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bolt);
    }

    [Fact]
    public void Guile_needs_three_blockers_and_goes_back_into_the_library()
    {
        var game = Start();
        var it = Put(game, "Guile");
        var foes = new[] { Foe(game, 0, 9, "A"), Foe(game, 0, 9, "B"), Foe(game, 0, 9, "C") };
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foes[0], it), (foes[1], it)));
        Assert.Equal("A,B,C", Blocks(game, [.. foes.Select(x => (x, it))]));
        game.Emit(new CombatEnded());
        Dies(game, it);
        Assert.Equal((Zone.Library, true), (In(game, it), Shuffled(game)));
        var held = Held(game, "Guile");
        game.MoveToZone(held, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Library, In(game, held));
    }

    [Theory]
    [InlineData(2, 3, 2)]
    [InlineData(7, 0, 5)]
    public void Bloatfly_Swarm_bursts_into_rads_for_each_counter_it_loses(int damage, int left, int rad)
    {
        var game = Start();
        var it = Play(game, "Bloatfly Swarm", "{3}{B}");
        Assert.Equal("5/5 Flying", Is(game, it));
        Hit(game, Foe(game), it, damage);
        Assert.Equal((rad, rad), (game.P0().CountersOf("rad"), game.P1().CountersOf("rad")));
        if (left > 0) Assert.Equal((left, 0), (Counters(game, it), Damage(game, it)));
        else Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(2, 3)]
    [InlineData(5, 0)]
    public void Magma_Pummeler_passes_damage_on_as_it_loses_counters(int damage, int left)
    {
        var game = Start(new Do("P1"));
        var it = As(game, "Magma Pummeler", "{5}{R}{R}");
        Assert.Equal("5/5", PT(game, it));
        Hit(game, Foe(game), it, damage);
        Assert.Equal(20 - damage, Life(game, P1));
        if (left > 0) Assert.Equal((left, 0), (Counters(game, it), Damage(game, it)));
        else Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Rite_of_the_Moth_returns_a_creature_for_one_more_life()
    {
        var game = Start(new Do("Ox"));
        var ox = Grave(game, Card("Ox", 5, 5, 5));
        Grave(game, Card("Theirs"), P1);
        Grave(game, Trick());
        var it = Play(game, "Rite of the Moth", "{1}{W}{B}{B}");
        Assert.Equal(("Ox", Zone.Battlefield, 1), (Offer(game), In(game, ox), Counters(game, ox, "finality")));
        Dies(game, ox);
        Assert.Equal(Zone.Exile, In(game, ox));
        var second = Grave(game, Card("Ox"));
        foreach (var less in TooLittle("{3}{W}{W}{B}")) Assert.False(For(game, it, less));
        As(game, it, "{3}{W}{W}{B}", "with flashback");
        Assert.Equal((Zone.Exile, 1), (In(game, it), Counters(game, second, "finality")));
    }

    [Theory]
    [InlineData("Silence", 16)]
    [InlineData("Snitch", 12)]
    public void Prisoners_Dilemma_asks_one_opponent(string choice, int life)
    {
        var game = Start();
        Say(game, "choose", choice, P1);
        var it = Play(game, "Prisoner's Dilemma", "{3}{R}{R}");
        Assert.Equal(("20:" + life, 0), (Lives(game), Times(game, "silence")));
        As(game, it, "{5}{R}{R}", "with flashback");
        Assert.Equal(("20:" + (2 * life - 20), Zone.Exile), (Lives(game), In(game, it)));
    }

    [Theory]
    [InlineData("Fame", 1)]
    [InlineData("Fortune", 0)]
    public void Seize_the_Spotlight_gives_a_creature_or_a_card_and_a_treasure(string choice, int fame)
    {
        var game = Start(new Do("Big"));
        var (foe, big) = (Foe(game), Foe(game, 4, 4, "Big", keywords: "Hexproof"));
        Tire(game, big, foe);
        Say(game, "choose", choice, P1);
        Play(game, "Seize the Spotlight", "{2}{R}");
        Assert.Equal((fame == 1 ? P0 : P1, fame == 1 ? "UT" : "TT", fame == 1, P1), (Whose(game, big), Turned(game, big, foe), Has(game, big, "Haste"), Whose(game, foe)));
        Assert.Equal((1 - fame, 1 - fame, 0), (Hand(game), On(game, "Treasure"), Hand(game, P1)));
        Turn(game, P1);
        Assert.Equal((P1, false), (Whose(game, big), Has(game, big, "Haste")));
    }

    [Theory]
    [InlineData("Ox", "{1}{R}", "3/3 Green Creature Bear")]
    [InlineData("Ox|Elk", "{1}{R}{2}{R}", "3/3 Green Creature Bear, 4/4 Green Creature Bear")]
    public void Twinflame_copies_as_many_creatures_as_are_paid_for(string wants, string mana, string made)
    {
        var game = Start(new Do(wants, few: true));
        var (ox, elk) = (Mine(game, 3, 3, "Ox"), Mine(game, 4, 4, "Elk"));
        Foe(game);
        var it = Held(game, "Twinflame");
        Assert.False(For(game, it, "{R}"));
        As(game, it, mana);
        Assert.Equal((made, "Elk,Ox"), (Made(game), Offer(game)));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Haste")));
        Assert.Equal((false, false), (Has(game, ox, "Haste"), Has(game, elk, "Haste")));
        Go(game, Step.End);
        Assert.Equal(("", "Battlefield,Battlefield"), (Made(game), Zones(game, ox, elk)));
    }

    [Theory]
    [InlineData("reveal", 5)]
    [InlineData("choose", 4)]
    [InlineData("neither", 3)]
    public void Dragons_Fire_burns_as_hot_as_the_Dragon_shown(string way, int damage)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 9);
        if (way == "reveal") Held(game, Card("Wyrm", 5, 5, 5, "Dragon"));
        if (way == "choose") Mine(game, 4, 4, "Drake", "Dragon");
        Foe(game, 7, 7, "Theirs", "Dragon");
        Held(game, Card("Bird", 7, 7, 7));
        Say(game, "reveal", "Wyrm|Drake");
        Play(game, "Dragon's Fire", "{1}{R}");
        Assert.Equal((damage, 0), (Damage(game, foe), game.P0().Graveyard.Count - 1));
    }

    [Fact]
    public void Dragons_Fire_may_go_without_a_Dragon_and_remembers_one_that_died()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 20);
        var drake = Mine(game, 5, 5, "Drake", "Dragon");
        Say(game, "", "no");
        Say(game, "target", "Foe");
        As(game, "Dragon's Fire", "{1}{R}");
        Assert.Equal(3, Damage(game, foe));
        Of(game).Picks.Remove("");
        Say(game, "reveal", "Drake");
        As(game, "Dragon's Fire", "{1}{R}", settle: false);
        game.MoveToZone(drake, Zone.Graveyard);
        Settle(game);
        Assert.Equal(8, Damage(game, foe));
    }

    [Theory]
    [InlineData(2, "A|B|C", "A,B")]
    [InlineData(1, "A|B|C", "A")]
    [InlineData(2, "none", "")]
    public void Gather_the_Pack_keeps_one_creature_or_two_with_spell_mastery(int spells, string wants, string hand)
    {
        var game = Start(new Do(wants, few: true));
        for (var i = 0; i < spells; i++) Grave(game, Trick());
        Deck(game, "A:1 B:1 C:1 Forest Rune:1:Instant Deep:1");
        Say(game, "", wants == "none" ? "no" : wants);
        Play(game, "Gather the Pack", "{1}{G}");
        Assert.Equal((hand, "Deep", 6 + spells - Hand(game)), (HandOf(game), Topmost(game), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData(4, "A|B|C", "A,B,Mine")]
    [InlineData(3, "A|B|C", "A,Mine")]
    [InlineData(4, "none", "Mine")]
    public void See_the_Unwritten_puts_down_one_creature_or_two_when_you_are_ferocious(int power, string wants, string board)
    {
        var game = Start();
        Mine(game, power);
        Foe(game, 5);
        Deck(game, "A:7 B:1 C:1 Forest Rune:1:Instant Forest Forest Forest Deep:1");
        Say(game, "", wants == "none" ? "no" : wants);
        Play(game, "See the Unwritten", "{4}{G}{G}");
        Assert.Equal((board, "Deep", 9 - board.Split(',').Length + 1), (Board(game), Topmost(game), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("A B C D", "C,D", "A,B")]
    [InlineData("A B C", "B,C", "A")]
    [InlineData("A", "A", "")]
    public void Struggle_for_Sanity_takes_half_of_a_hand_turn_by_turn(string held, string kept, string lost)
    {
        var game = Start(new Do("A|B|C|D"), new Do("D|C|B|A"));
        foreach (var name in held.Split(' ')) Junk(game, P1, name);
        Junk(game);
        Play(game, "Struggle for Sanity", "{2}{B}{B}");
        Assert.Equal((kept, lost, "Junk", ""), (HandOf(game, P1), GraveOf(game, P1), HandOf(game), ExileOf(game, P1)));
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 6)]
    public void Pollen_Remedy_divides_a_shield_twice_as_big_for_a_land(bool kicked, int shield)
    {
        var game = Start(new Do("Mine|P0"));
        var mine = Mine(game, 2, 9);
        var land = Put(game, "Plains");
        Tire(game, land);
        Say(game, "kick", kicked ? "yes" : "no");
        Say(game, "sacrifice", kicked ? "Plains" : "no");
        Say(game, "left to Mine", $"{shield - 1}");
        Play(game, "Pollen Remedy", "{W}");
        Assert.Equal(kicked ? Zone.Graveyard : Zone.Battlefield, In(game, land));
        var foe = Foe(game);
        Hit(game, foe, mine, shield);
        Hit(game, foe, P0, 2, false);
        Hit(game, foe, P0, 2, false);
        Hit(game, foe, P1, 1, false);
        Assert.Equal((1, "17:19"), (Damage(game, mine), Lives(game)));
    }

    [Theory]
    [InlineData(true, false, "1/1 Green Creature Bear", 1)]
    [InlineData(false, false, "", 0)]
    [InlineData(true, true, "", 1)]
    public void Coiling_Rebirth_brings_back_a_creature_and_a_small_copy_for_a_gift(bool gift, bool legendary, string made, int drawn)
    {
        var game = Start(new Do("Ox"));
        var ox = Grave(game, legendary ? Legend("Ox", "{4}{G}", 5, 5) : Card("Ox", 5, 5, 5) with { Colors = [Color.Green] });
        Grave(game, Card("Other"));
        Say(game, "gift", gift ? "yes" : "no");
        Play(game, "Coiling Rebirth", "{3}{B}{B}");
        Assert.Equal((Zone.Battlefield, "5/5", made, drawn, 0), (In(game, ox), PT(game, ox), Made(game), Hand(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(true, "Battlefield,Graveyard", "Exile,Exile,Graveyard")]
    [InlineData(false, "Graveyard,Battlefield", "Graveyard,Graveyard,Graveyard")]
    public void Extract_a_Confession_takes_the_greatest_when_there_is_evidence(bool evidence, string zones, string buried)
    {
        var game = Start(new Do("One|Two"), new Do("Small"));
        var (small, big, mine) = (Foe(game, 1, 1, "Small"), Foe(game, 4, 4, "Big"), Mine(game, 6));
        var cards = new[] { Grave(game, Card("One", 3)), Grave(game, Card("Two", 3)), Grave(game, Trick()) };
        Say(game, "evidence", evidence ? "One|Two" : "no");
        Play(game, "Extract a Confession", "{1}{B}");
        Assert.Equal((zones, buried, Zone.Battlefield), (Zones(game, small, big), Zones(game, cards), In(game, mine)));
    }

    [Theory]
    [InlineData(8, "copy target", "yes", 2, 1)]
    [InlineData(7, "copy target", "yes", 2, 0)]
    [InlineData(7, "target creature", "yes", 1, 1)]
    public void See_Double_copies_a_spell_or_a_creature_or_both(int buried, string mode, string both, int hits, int tokens)
    {
        var game = Start(new Do("Lava Spike|P1|Foe"), new Do("P0"));
        for (var i = 0; i < buried; i++) Grave(game, Trick(), P1);
        for (var i = 0; i < 8; i++) Grave(game, Trick());
        Foe(game, 3, 3);
        Say(game, "choose a mode", mode);
        Say(game, "another mode", both);
        As(game, "Lava Spike", "{R}", settle: false);
        As(game, "See Double", "{2}{U}{U}", settle: false);
        Assert.False(Times(game, "another mode") > 0 && buried == 7);
        Settle(game);
        Assert.Equal((20 - 3 * hits, tokens, tokens == 1 ? "3/3 Green Creature Bear" : ""), (Life(game, P1), Tokens(game).Count, Made(game)));
    }

    [Fact]
    public void See_Double_copies_a_creature_spell_and_cant_be_copied()
    {
        var game = Start(new Do("Ox"), new Do("See Double"));
        Say(game, "choose a mode", "copy target");
        As(game, Card("Ox", 2, 5, 5), "{2}", settle: false);
        As(game, "See Double", "{2}{U}{U}", settle: false);
        As(game, "Twincast", "{U}{U}", by: P1);
        Assert.Equal((2, 1, 0), (On(game, "Ox"), Tokens(game).Count, On(game, "Ox", P1)));
    }

    [Theory]
    [InlineData("Counterspell", true)]
    [InlineData("own", false)]
    [InlineData("sorcery", false)]
    [InlineData("none", false)]
    public void Summoning_Trap_is_free_once_an_opponent_has_countered_your_creature(string how, bool free)
    {
        var game = Start(new Do("Ox"), new Do("Body|Trick"));
        if (how != "none")
        {
            var spell = how == "sorcery" ? As(game, Trick(), "{1}", settle: false) : As(game, Card("Body"), "{2}", settle: false);
            Say(game, "target", "Body|Trick");
            As(game, "Counterspell", "{U}{U}", by: how == "own" ? P0 : P1);
            Assert.Equal(Zone.Graveyard, In(game, spell));
        }
        Say(game, "", "Ox");
        Deck(game, "Forest Forest Ox:7 Elk:1 Forest Forest Forest Deep:1");
        var trap = Held(game, "Summoning Trap");
        Assert.Equal(free, For(game, trap, ""));
        Assert.False(For(game, trap, "{3}{G}{G}") && !free);
        As(game, trap, free ? "" : "{4}{G}{G}");
        Assert.Equal(("Ox", "Deep", "Elk,Forest,Forest,Forest,Forest,Forest"), (Board(game), Topmost(game), Bottoms(game, 6)));
        Turn(game, P0);
        Assert.False(For(game, Held(game, "Summoning Trap"), ""));
    }

    [Theory]
    [InlineData(3, "Battlefield,Battlefield")]
    [InlineData(2, "Battlefield,Graveyard")]
    public void Geths_Summons_takes_from_a_corrupted_opponents_graveyard_too(int poison, string zones)
    {
        var game = Start(new Do("Ox|Yak"));
        var (ox, yak) = (Grave(game, Card("Ox")), Grave(game, Card("Yak"), P1));
        game.Emit(new PoisonChanged(P1, poison));
        As(game, "Geth's Summons", "{2}{B}{B}", settle: false);
        game.Emit(new PoisonChanged(P1, poison == 2 ? 2 : -3));
        Settle(game);
        Assert.Equal(zones, Zones(game, ox, yak));
        if (poison == 3) Assert.Equal((P0, P1), (Whose(game, yak), game.State.Object(yak).Owner));
    }

    [Fact]
    public void Scars_of_the_Veteran_prevents_seven_and_toughens_the_creature_later()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, 2, 2);
        Play(game, "Scars of the Veteran", "{4}{W}");
        var foe = Foe(game);
        Hit(game, foe, mine, 3);
        Hit(game, foe, mine, 2);
        Assert.Equal((0, 0), (Damage(game, mine), Counters(game, mine, "+0/+1")));
        Go(game, Step.End);
        Assert.Equal((5, "2/7"), (Counters(game, mine, "+0/+1"), PT(game, mine)));
    }

    [Fact]
    public void Scars_of_the_Veteran_for_a_white_card_shields_a_player()
    {
        var game = Start(new Do("P0|Salve"));
        var (salve, red) = (Held(game, Trick("{W}", name: "Salve")), Held(game, Trick("{R}", name: "Burn")));
        var it = Held(game, "Scars of the Veteran");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal("Exile,Hand", Zones(game, salve, red));
        Hit(game, Foe(game), P0, 9, false);
        Go(game, Step.End);
        Assert.Equal(18, Life(game));
    }

    [Theory]
    [InlineData("plain", "4/4")]
    [InlineData("enchantment", "4/4 Hexproof,Indestructible")]
    [InlineData("enchanted", "5/5 Hexproof,Indestructible")]
    public void Karametras_Blessing_shields_an_enchanted_creature_or_enchantment(string kind, string size)
    {
        var game = Start(new Do("Mine"));
        var mine = kind == "enchantment" ? Put(game, Body("Mine") with { Types = ["Enchantment", "Creature"] }, P0) : Mine(game);
        if (kind == "enchanted") Wear(game, "Ethereal Armor", mine);
        if (kind == "enchanted") Assert.Equal("3/3 FirstStrike", Is(game, mine));
        Play(game, "Karametra's Blessing", "{W}");
        Assert.Equal(size, Is(game, mine).Replace("FirstStrike,", ""));
        Turn(game, P1);
        Assert.Equal(kind == "enchanted" ? "3/3 FirstStrike" : "2/2", Is(game, mine));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Secret_of_Bloodbending_plays_an_opponents_combat_or_whole_turn(bool whole)
    {
        var game = Start();
        foreach (var name in new[] { "A", "B" }) Mine(game, name: name);
        Say(game, "waterbend", whole ? "yes" : "no");
        Say(game, "additional cost", whole ? "yes" : "no");
        // (Two of the ten are paid by tapping creatures.)
        var it = As(game, "Secret of Bloodbending", whole ? "{U}{U}{U}{U}{8}" : "{U}{U}{U}{U}");
        Assert.Equal((Zone.Exile, P1), (In(game, it), game.State.DecidingFor(P1)));
        var foe = Foe(game);
        PlayerId By(Step step)
        {
            Go(game, step);
            return game.State.DecidingFor(P1);
        }
        Turn(game, P1);
        Assert.Equal(whole ? P0 : P1, By(Step.Upkeep));
        Assert.Equal((P0, P0), (By(Step.BeginCombat), By(Step.DeclareAttackers)));
        Assert.Contains(Of(game).Asked, x => x is ChooseAttackers { Player: var who } && who == P1);
        Go(game, Step.EndCombat);
        game.Emit(new CombatEnded());
        Assert.Equal(whole ? P0 : P1, By(Step.Main2));
        Assert.Equal(P1, By(Step.BeginCombat) == P0 && !whole ? P0 : P1);
        Turn(game, P0);
        Assert.Equal(P1, game.State.DecidingFor(P1));
        Turn(game, P1);
        Assert.Equal((P1, P1), (By(Step.Main1), By(Step.BeginCombat)));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 2)]
    public void Burning_Curiosity_lends_two_cards_or_three_for_a_blight_until_your_next_turn_ends(bool blight, int exiled)
    {
        var game = Start();
        var mine = Mine(game, 3, 3);
        var cards = Deck(game, "A:1 B:1 Forest D:1");
        Say(game, "blight", blight ? "yes" : "no");
        Say(game, "additional cost", blight ? "yes" : "no");
        Play(game, "Burning Curiosity", "{2}{R}");
        Assert.Equal((blight ? 1 : 0, exiled), (Counters(game, mine, "-1/-1"), game.P0().Exile.Count));
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(For(game, cards[0], "{1}"));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(blight, game.LegalActions(P0).OfType<PlayLand>().Any(x => x.Card == cards[2]));
        As(game, cards[1], "{1}");
        Assert.Equal(Zone.Battlefield, In(game, cards[1]));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, cards[0], "{1}"));
    }

    [Fact]
    public void Sandmans_Quicksand_shrinks_all_or_for_mayhem_theirs_alone()
    {
        var game = Start();
        var (mine, foe) = (Mine(game, 3, 3), Foe(game, 3, 3));
        var it = Play(game, "Sandman's Quicksand", "{1}{B}{B}");
        Assert.Equal("1/1; 1/1", Is(game, mine, foe));
        Assert.False(For(game, it, "{3}{B}"));
        Turn(game, P0);
        Assert.Equal("3/3; 3/3", Is(game, mine, foe));
        var held = Held(game, "Sandman's Quicksand");
        game.Discard(P0, held);
        Settle(game);
        foreach (var less in TooLittle("{3}{B}")) Assert.False(For(game, held, less));
        As(game, held, "{3}{B}", "with mayhem");
        Assert.Equal("3/3; 1/1", Is(game, mine, foe));
    }

    [Theory]
    [InlineData(true, 22)]
    [InlineData(false, 20)]
    public void Ruinous_Waterbending_gains_life_for_the_dead_of_the_turn_when_waterbent(bool bent, int life)
    {
        var game = Start();
        Say(game, "waterbend", bent ? "yes" : "no");
        Say(game, "additional cost", bent ? "yes" : "no");
        var (mine, foe, big) = (Mine(game), Foe(game), Foe(game, 5, 5, "Big"));
        var it = As(game, "Ruinous Waterbending", bent ? "{1}{B}{B}{3}" : "{1}{B}{B}");
        Assert.Equal(("Graveyard,Graveyard,Battlefield", "3/3", life), (Zones(game, mine, foe, big), PT(game, big), Life(game)));
        Dies(game, big);
        Assert.Equal(bent ? 23 : 20, Life(game));
        Turn(game, P1);
        Dies(game, Foe(game));
        Assert.Equal((bent ? 23 : 20, 20), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("{2}{R}", 18 + 2, 0)]
    [InlineData("{2}{R}{2}{R}", 18, 0)]
    [InlineData("{2}{R}{3}{U}", 20, 2)]
    [InlineData("{2}{R}{2}{R}{3}{U}", 18, 2)]
    public void Illuminate_burns_a_controller_or_draws_as_it_is_kicked(string mana, int life, int drawn)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, 9);
        Say(game, "Choose X", "2");
        As(game, "Illuminate", mana);
        Assert.Equal((2, life, 20, drawn), (Damage(game, foe), Life(game, P1), Life(game), Hand(game)));
    }

    [Theory]
    [InlineData(false, "Exile,Exile,Graveyard", "2/2 Black Creature Rogue")]
    [InlineData(true, "Exile,Exile,Exile", "2/2 Black Creature Rogue, 2/2 Black Creature Rogue")]
    public void Waste_Management_exiles_two_cards_or_a_graveyard_and_makes_Rogues_of_the_creatures(bool kicked, string zones, string made)
    {
        var game = Start(new Do("Ox|Trick|Own|P1"));
        var cards = new[] { Grave(game, Card("Ox"), P1), Grave(game, Trick(), P1), Grave(game, Card("Elk"), P1) };
        var own = Grave(game, Card("Own"));
        Say(game, "kicker", kicked ? "yes" : "no");
        As(game, "Waste Management", kicked ? "{2}{B}{3}{B}" : "{2}{B}");
        Assert.Equal((zones, Zone.Graveyard, made), (Zones(game, cards), In(game, own), Made(game)));
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 15)]
    public void Sadistic_Sacrament_exiles_three_cards_or_fifteen(bool kicked, int exiled)
    {
        var game = Start(new Do("P1|Plains"));
        Say(game, "kicker", kicked ? "yes" : "no");
        As(game, "Sadistic Sacrament", kicked ? "{B}{B}{B}{7}" : "{B}{B}{B}");
        Assert.Equal((exiled, 40 - exiled, 0, true), (game.P1().Exile.Count, Library(game, P1), game.P0().Exile.Count, Shuffled(game, P1)));
        Assert.DoesNotContain(Of(game).Asked, x => x is ChooseTargets { Max: > 15 });
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 3)]
    public void Searing_Blaze_burns_a_player_and_a_creature_of_theirs_hotter_after_a_land(bool land, int damage)
    {
        var game = Start(new Do("P1|Foe"));
        var (foe, mine) = (Foe(game, 2, 9), Mine(game, 2, 9));
        Put(game, "Plains", P1);
        var it = Held(game, "Searing Blaze");
        if (land) Tire(game, PlayLand(game, "Forest"));
        As(game, it, "{R}{R}");
        Assert.Equal((damage, 20 - damage, 0, 20), (Damage(game, foe), Life(game, P1), Damage(game, mine), Life(game)));
        Assert.DoesNotContain(Offers(game), x => x.Contains("Mine") && x.Contains("Foe"));
    }

    [Fact]
    public void Searing_Blaze_burns_a_planeswalker_and_a_creature_of_its_controller()
    {
        var game = Start(new Do("Jace Beleren|Foe"));
        var (jace, foe) = (Put(game, "Jace Beleren", P1), Foe(game, 2, 9));
        Mine(game);
        As(game, "Searing Blaze", "{R}{R}");
        Assert.Equal((2, 1, 20), (Counters(game, jace, "loyalty"), Damage(game, foe), Life(game, P1)));
    }

    [Fact]
    public void Searing_Blaze_needs_a_creature_of_the_same_player()
    {
        var game = Start();
        Mine(game);
        As(game, Held(game, Trick()), "{1}");
        var it = Held(game, "Searing Blaze");
        Say(game, "target", "P1|Mine");
        Assert.True(For(game, it, "{R}{R}"));
        Dies(game, Id(game, "Mine"));
        Assert.False(For(game, it, "{R}{R}"));
    }

    [Fact]
    public void Disorder_in_the_Court_exiles_creatures_for_a_while_and_investigates()
    {
        var game = Start(new Do("Foe|Mine"));
        var (foe, mine, rest) = (Foe(game), Mine(game), Foe(game, name: "Rest"));
        Say(game, "Choose X", "2");
        As(game, "Disorder in the Court", "{2}{W}{U}");
        Assert.Equal(("Exile,Exile,Battlefield", 2), (Zones(game, foe, mine, rest), On(game, "Clue")));
        Go(game, Step.End);
        Assert.Equal(("Battlefield,Battlefield,Battlefield", "TTU", P1, P0), (Zones(game, foe, mine, rest), Turned(game, foe, mine, rest), Whose(game, foe), Whose(game, mine)));
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal((1, 1), (Hand(game), On(game, "Clue")));
    }

    [Fact]
    public void Dual_Strike_waits_for_a_cheap_spell_and_copies_it_once()
    {
        var game = Start(new Do("P1"));
        Play(game, "Dual Strike", "{R}{R}");
        As(game, "Lava Axe", "{4}{R}");
        Assert.Equal(15, Life(game, P1));
        Say(game, "Choose X", "4");
        As(game, "Blaze", "{4}{R}");
        Assert.Equal(11, Life(game, P1));
        As(game, "Lava Spike", "{R}");
        As(game, "Lava Spike", "{R}");
        Assert.Equal(2, Life(game, P1));
    }

    [Fact]
    public void Dual_Strike_foretold_is_cast_on_a_later_turn()
    {
        var game = Start(new Do("P1"));
        var it = Way(game, "Dual Strike", "{2}", "foretell");
        Assert.Equal((Zone.Exile, true, false), (In(game, it), game.State.Object(it).FaceDown, For(game, it, "{R}")));
        Turn(game, P0);
        As(game, it, "{R}", "foretold");
        Say(game, "new targets", "yes");
        Say(game, "Choose a target", "P1;P0");
        As(game, "Lava Spike", "{R}");
        Assert.Equal("17:17", Lives(game));
    }

    /// <summary>The next coins come up so: "WL" is one won and then one lost.</summary>
    static void Tosses(Game game, string coins)
    {
        bool Fits()
        {
            var rng = game.Rng.Copy();
            return coins.All(x => rng.Next(2) == 0 == (x == 'W'));
        }
        while (!Fits()) game.Rng.Next();
    }

    [Theory]
    [InlineData("W", "no", "yes", "21:19")]
    [InlineData("WW", "yes;no", "yes", "23:17")]
    [InlineData("WL", "yes", "no", "19:21")]
    [InlineData("LW", "no", "yes", "21:19")]
    [InlineData("LLW", "no", "yes;yes", "21:19")]
    [InlineData("L", "yes", "no", "19:21")]
    public void Game_of_Chaos_doubles_the_stakes_while_the_winner_dares(string coins, string mine, string theirs, string lives)
    {
        var game = Start(new Do("P1"));
        Say(game, "flip", mine);
        Say(game, "flip", theirs, P1);
        var it = Held(game, "Game of Chaos");
        Tosses(game, coins);
        As(game, it, "{R}{R}{R}");
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Asinine_Antics_curses_every_creature_of_an_opponent()
    {
        var game = Start();
        var (one, two, mine) = (Foe(game, 5, 5, keywords: "Hexproof"), Foe(game, 3, 3, "Two"), Mine(game, 4, 4));
        Play(game, "Asinine Antics", "{2}{U}{U}");
        Assert.Equal(("1/1 Hexproof; 1/1; 4/4", 2), (Is(game, one, two, mine), Tokens(game).Count));
        Assert.All(Tokens(game), x => Assert.Equal(("Cursed", "Colorless Enchantment Aura Role"), (x.Card.Name, Looks(game, x.Id))));
        Turn(game, P1);
        var held = Held(game, "Asinine Antics");
        Assert.False(For(game, held, "{3}{U}{U}"));
        As(game, held, "{4}{U}{U}");
        Assert.Equal(("1/1 Hexproof; 1/1", 2, 2), (Is(game, one, two), Tokens(game).Count, game.State.Battlefield.Count(x => x.AttachedTo is not null)));
    }

    [Fact]
    public void Ghouls_Night_Out_raises_one_creature_of_each_graveyard()
    {
        var game = Start(new Do("Ox|Yak"));
        var (ox, yak, elk) = (Grave(game, Card("Ox", type: "Ox")), Grave(game, Body("Yak", 3, 3, "Yak"), P1), Grave(game, Card("Elk"), P1));
        Play(game, "Ghouls' Night Out", "{3}{B}{B}");
        Assert.Equal(("Battlefield,Battlefield,Graveyard", P0, P0), (Zones(game, ox, yak, elk), Whose(game, ox), Whose(game, yak)));
        Assert.Equal(("2/2 Black Creature Ox Zombie", "3/3 Black Green Creature Yak Zombie"), (Looks(game, ox), Looks(game, yak)));
        Assert.Equal((true, true), (Has(game, ox, "Decayed"), Has(game, yak, "Decayed")));
        Turn(game, P1);
        var foe = Foe(game);
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (ox, foe)));
        Turn(game, P0);
        Fight(game, [yak]);
        Assert.Equal((Zone.Graveyard, 17), (In(game, yak), Life(game, P1)));
    }

    [Fact]
    public void Ghouls_Night_Out_takes_what_there_is()
    {
        var game = Start();
        Grave(game, Trick());
        var yak = Grave(game, Card("Yak"), P1);
        Play(game, "Ghouls' Night Out", "{3}{B}{B}");
        Assert.Equal((P0, 1), (Whose(game, yak), game.State.Battlefield.Count()));
    }

    [Fact]
    public void Indomitable_Creativity_turns_what_it_destroys_into_the_next_of_their_library()
    {
        var game = Start(new Do("Foe|Stone|Hard"));
        var (foe, stone, hard) = (Foe(game), Stone(game), Foe(game, name: "Hard", keywords: "Indestructible"));
        var mine = Deck(game, "Forest Rune:1:Instant Gem:3:Artifact Ox:1");
        var theirs = Deck(game, "Plains Yak:4 Elk:1", P1);
        Say(game, "Choose X", "3");
        As(game, "Indomitable Creativity", "{3}{R}{R}{R}");
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, foe, stone, hard));
        Assert.Equal(("Gem", "Hard,Yak"), (Board(game), Board(game, P1)));
        Assert.Equal((true, true), (Shuffled(game), Shuffled(game, P1)));
        Assert.Equal((Zone.Library, Zone.Library), (In(game, mine[3]), In(game, theirs[2])));
    }

    [Fact]
    public void Indomitable_Creativity_leaves_a_player_who_lost_nothing_alone()
    {
        var game = Start(new Do("Foe|Second"));
        var (foe, second) = (Foe(game), Foe(game, name: "Second"));
        Deck(game, "Ox:1");
        Deck(game, "Yak:1 Plains Elk:1 Gnu:1", P1);
        Say(game, "Choose X", "2");
        As(game, "Indomitable Creativity", "{2}{R}{R}{R}");
        Assert.Equal(("", "Elk,Yak", false, true), (Board(game), Board(game, P1), Shuffled(game), Shuffled(game, P1)));
    }

    [Theory]
    [InlineData("P1", "20:16", 3)]
    [InlineData("P1|Jace Beleren", "20:16", 1)]
    [InlineData("none", "20:20", 3)]
    public void Kaboom_reveals_to_a_nonland_card_for_each_target(string wants, string lives, int loyalty)
    {
        var game = Start(new Do(wants, few: true));
        var jace = Put(game, "Jace Beleren", P1);
        Deck(game, "Forest Four:4 Forest Two:2 Deep:9");
        Say(game, "target", wants);
        As(game, "Kaboom!", "{4}{R}");
        Assert.Equal((lives, loyalty), (Lives(game), Counters(game, jace, "loyalty")));
        Assert.Equal(wants switch { "P1" => ("Forest", "Forest,Four"), "none" => ("Forest", "Forest,Forest"), _ => ("Deep", "Forest,Forest,Four,Two") }, (Topmost(game), Bottoms(game, wants.Contains('|') ? 4 : 2)));
    }

    [Fact]
    public void Discontinuity_ends_your_turn_for_less()
    {
        var game = Start(new Do(), new Do("P0"));
        for (var i = 0; i < 9; i++) Junk(game);
        for (var i = 0; i < 2; i++) Put(game, "Island");
        Put(game, "Mountain", P1);
        var (mine, bolt, it) = (Mine(game), Held(game, "Lightning Bolt", P1), Held(game, "Discontinuity"));
        foreach (var less in new[] { "{U}", "{1}{1}" })
        {
            Tire(game, [.. game.State.Battlefield.Where(x => x.Card.Name == "Island").Select(x => x.Id)]);
            Assert.False(For(game, it, less));
        }
        Pool(game, "");
        Of(game).Acts = (state, x) => !state.StackIsEmpty && x is CastSpell;
        Of(game, P1).Acts = (state, x) => state.Step == Step.Main1 && x is CastSpell;
        All(game);
        game.PlayTurn(P0);
        Assert.Equal(("Exile,Exile", "20:20", 7, P0), (Zones(game, it, bolt), Lives(game), Hand(game), game.State.ActivePlayer));
        Assert.DoesNotContain(game.Log.OfType<StepBegan>(), x => x.Step is Step.BeginCombat or Step.End);
        (Of(game).Acts, Of(game, P1).Acts) = (null, null);
        Turn(game, P1);
        var held = Held(game, "Discontinuity");
        Assert.False(For(game, held, "{2}{U}{U}{U}"));
        Assert.True(For(game, held, "{3}{U}{U}{U}"));
    }

    [Fact]
    public void Furnace_Reins_lend_a_creature_that_finds_treasure()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 3);
        Tire(game, foe);
        Play(game, "Furnace Reins", "{2}{R}");
        Assert.Equal((P0, false, true), (Whose(game, foe), Tapped(game, foe), Has(game, foe, "Haste")));
        Hit(game, foe, P1, 1, false);
        Assert.Equal(0, On(game, "Treasure"));
        Fight(game, [foe]);
        Assert.Equal((16, 1), (Life(game, P1), On(game, "Treasure")));
        Turn(game, P1);
        Assert.Equal((P1, false), (Whose(game, foe), Has(game, foe, "Haste")));
        Hit(game, foe, P0, 1);
        Assert.Equal(0, On(game, "Treasure", P1));
    }

    [Theory]
    [InlineData(2, 0, "B", "Exile", "A,C")]
    [InlineData(4, 2, "B", "Exile", "A,C")]
    [InlineData(5, 0, "B", "Library", "")]
    [InlineData(2, 0, "", "Library", "A,B,C")]
    public void Nahiris_Warcrafting_digs_as_deep_as_the_damage_is_too_much(int toughness, int marked, string pick, string zone, string bottom)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 1, toughness);
        if (marked > 0) Hit(game, Mine(game), foe, marked);
        var cards = Deck(game, "A:1 B:1 C:1 D:1");
        Say(game, "exile", pick == "" ? "no" : pick);
        Play(game, "Nahiri's Warcrafting", "{1}{R}{R}");
        Assert.Equal((Zone.Graveyard, zone), (In(game, foe), In(game, cards[1]).ToString()));
        Assert.Equal((bottom == "" ? "A" : "D", bottom), (Topmost(game), bottom == "" ? "" : Bottoms(game, bottom.Split(',').Length)));
        if (zone != "Exile") return;
        As(game, cards[1], "{1}");
        Assert.Equal(Zone.Battlefield, In(game, cards[1]));
    }

    [Fact]
    public void Nahiris_Warcrafting_counts_loyalty_and_lends_the_card_for_the_turn()
    {
        var game = Start(new Do("Jace Beleren"));
        var jace = Put(game, "Jace Beleren", P1);
        var cards = Deck(game, "A:1 B:1 C:1");
        Say(game, "exile", "A");
        Play(game, "Nahiri's Warcrafting", "{1}{R}{R}");
        Assert.Equal((Zone.Graveyard, Zone.Exile, "C", "B"), (In(game, jace), In(game, cards[0]), Topmost(game), Bottoms(game, 1)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, cards[0], "{1}"));
    }

    [Fact]
    public void Welcome_the_Dead_makes_a_Zombie_for_each_card_binned_from_hand_or_library()
    {
        var game = Start(new Do("Junk"));
        Junk(game);
        Dies(game, Mine(game));
        game.Discard(P1, Junk(game, P1));
        game.MoveToZone(Top(game, "Forest"), Zone.Graveyard);
        var it = Play(game, "Welcome the Dead", "{3}{B}");
        Assert.Equal(("2/2 Black Creature Druid Zombie, 2/2 Black Creature Druid Zombie", "TT", "2-1", "18:20"), (Made(game), Turned(game, [.. Tokens(game).Select(x => x.Id)]), Flow(game), Lives(game)));
        Turn(game, P0);
        Junk(game);
        As(game, it, "{5}{B}", "with flashback");
        Assert.Equal((3, Zone.Exile, 16), (Tokens(game).Count, In(game, it), Life(game)));
    }

    [Fact]
    public void Acolytes_Reward_turns_damage_aside_as_far_as_devotion_goes()
    {
        var game = Start(new Do("Mine|P1"));
        var mine = Mine(game, 2, 9, cost: "{1}{W}{W}");
        Charm(game, cost: "{2}{W}");
        Charm(game, P1, cost: "{W}{W}");
        Say(game, "target", "Mine;P1");
        Play(game, "Acolyte's Reward", "{1}{W}");
        var foe = Foe(game);
        Hit(game, foe, mine, 2);
        Assert.Equal((0, 18), (Damage(game, mine), Life(game, P1)));
        Hit(game, foe, mine, 3);
        Assert.Equal((2, 17, 20), (Damage(game, mine), Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(3, "yes")]
    [InlineData(3, "no")]
    [InlineData(7, "yes")]
    public void Wheel_of_Potential_exiles_hands_for_as_many_cards_as_energy_was_paid(int paid, string theirs)
    {
        var game = Start();
        game.Emit(new EnergyChanged(P0, 4));
        var (junk, other) = (Held(game, Trick()), Held(game, Trick(name: "Theirs"), P1));
        Say(game, "how much", $"{paid}");
        Say(game, "pay", $"{paid}");
        Say(game, "exile", "yes");
        Say(game, "exile", theirs, P1);
        Play(game, "Wheel of Potential", "{2}{R}");
        Assert.Equal((7 - paid, Zone.Exile, paid), (game.P0().Energy, In(game, junk), Hand(game)));
        Assert.Equal(theirs == "yes" ? (Zone.Exile, paid) : (Zone.Hand, 1), (In(game, other), Hand(game, P1)));
        Assert.Equal((paid == 7, false), (For(game, junk, "{1}"), For(game, other, "{1}")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(paid == 7, For(game, junk, "{1}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, junk, "{1}"));
    }

    [Theory]
    [InlineData("yes", "no")]
    [InlineData("no", "yes")]
    public void Step_Between_Worlds_gives_new_hands_to_those_who_want_them(string mine, string theirs)
    {
        var game = Start();
        foreach (var who in new[] { P0, P1 })
        {
            Junk(game, who, "Held" + who.Value);
            Grave(game, Trick(name: "Old" + who.Value), who);
        }
        Say(game, "shuffle", mine);
        Say(game, "shuffle", theirs, P1);
        var it = Play(game, "Step Between Worlds", "{3}{U}{U}");
        Assert.Equal((mine == "yes" ? 7 : 1, theirs == "yes" ? 7 : 1, Zone.Exile), (Hand(game), Hand(game, P1), In(game, it)));
        Assert.Equal((mine == "yes" ? "" : "Old0", theirs == "yes" ? "" : "Old1"), (GraveOf(game), GraveOf(game, P1)));
        var plotted = Way(game, "Step Between Worlds", "{4}{U}{U}", "plot");
        Turn(game, P0);
        As(game, plotted, "");
        Assert.Equal(Zone.Exile, In(game, plotted));
    }

    [Theory]
    [InlineData("Ox", "Ox")]
    [InlineData("Elk", "Elk")]
    [InlineData("no", "")]
    public void Under_the_Skin_manifests_dread_and_digs_up_a_permanent_card(string wants, string hand)
    {
        var game = Start(new Do("Yak|" + wants));
        var (ox, trick) = (Grave(game, Card("Ox")), Grave(game, Trick()));
        Deck(game, "Elk:2 Yak:3");
        Say(game, "hand", wants);
        Play(game, "Under the Skin", "{2}{G}");
        Assert.Equal((hand, "2/2 Colorless Creature", "Yak"), (HandOf(game), Looks(game, Faceless(game)), game.State.Object(Faceless(game)).Card.Name));
        Assert.Equal(Zone.Graveyard, In(game, trick));
    }

    [Fact]
    public void Overblaze_doubles_the_damage_of_one_permanent_for_a_turn_and_splices()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game, 2, 20));
        Play(game, "Overblaze", "{3}{R}");
        Hit(game, mine, P1, 2, false);
        Hit(game, mine, foe, 3);
        Hit(game, other, P1, 1, false);
        Assert.Equal((15, 6), (Life(game, P1), Damage(game, foe)));
        Turn(game, P0);
        Hit(game, mine, P1, 1, false);
        Assert.Equal(14, Life(game, P1));
        var held = Held(game, "Overblaze");
        Say(game, "target", "P1;Mine");
        As(game, "Lava Spike", "{R}{2}{R}{R}");
        Assert.Equal((11, Zone.Hand), (Life(game, P1), In(game, held)));
        Hit(game, mine, P1, 2, false);
        Assert.Equal(7, Life(game, P1));
    }

    [Theory]
    [InlineData("Held")]
    [InlineData("Topped")]
    public void Psychotic_Episode_buries_a_card_of_the_hand_or_the_top(string pick)
    {
        var game = Start(new Do("P1|" + pick + "|Other"));
        var (held, other) = (Junk(game, P1, "Held"), Junk(game, P1, "Other"));
        Top(game, Card("Second"), P1);
        var top = Top(game, Card("Topped"), P1);
        Play(game, "Psychotic Episode", "{1}{B}{B}");
        Assert.Equal((pick, "Held,Other,Topped"), (Bottoms(game, 1, P1), Offer(game)));
        Assert.Equal(pick == "Held" ? ("Other", "Topped") : ("Held,Other", "Second"), (HandOf(game, P1), Topmost(game, P1)));
        var mad = Held(game, "Psychotic Episode");
        Pool(game, "{1}{B}");
        game.Discard(P0, mad);
        Settle(game);
        Assert.Equal((Zone.Graveyard, 0, pick == "Held" ? "" : "Held", "Other"), (In(game, mad), game.P0().Pool.Total, HandOf(game, P1), Bottoms(game, 1, P1)));
    }

    [Theory]
    [InlineData(12, 2, Zone.Hand)]
    [InlineData(13, 2, Zone.Battlefield)]
    [InlineData(14, 0, Zone.Graveyard)]
    public void Revivify_rolls_higher_for_the_creatures_that_died(int roll, int dead, Zone zone)
    {
        var game = Start();
        var (one, two) = (Mine(game), Mine(game, name: "Two"));
        var (old, foe, stone) = (Grave(game, Card("Old")), Foe(game), Stone(game));
        if (dead == 2) foreach (var id in new[] { one, two }) Dies(game, id);
        else Turn(game, P0);
        foreach (var id in new[] { foe, stone }) Dies(game, id);
        var it = Held(game, "Revivify");
        Load(game, roll);
        As(game, it, "{2}{W}");
        Assert.Equal((dead == 2 ? $"{zone},{zone}" : "Battlefield,Battlefield", "Graveyard,Graveyard,Graveyard"), (Zones(game, one, two), Zones(game, old, foe, stone)));
    }

    [Fact]
    public void Afterlife_from_the_Loam_takes_up_to_one_from_each_graveyard()
    {
        var game = Start(new Do("Ox|Yak"));
        var (ox, yak, elk) = (Grave(game, Card("Ox", type: "Ox")), Grave(game, Body("Yak", type: "Yak"), P1), Grave(game, Card("Elk"), P1));
        for (var i = 0; i < 5; i++) Grave(game, Trick());
        Say(game, "target", "Ox|Yak");
        Say(game, "delve", "Trick");
        Say(game, "exile", "Trick");
        As(game, "Afterlife from the Loam", "{B}{B}{B}");
        Assert.Equal(("Battlefield,Battlefield,Graveyard", P0, P0, 5), (Zones(game, ox, yak, elk), Whose(game, ox), Whose(game, yak), game.P0().Exile.Count));
        Assert.Equal(("2/2 Colorless Creature Ox Zombie", "2/2 Green Creature Yak Zombie"), (Looks(game, ox), Looks(game, yak)));
    }

    [Theory]
    [InlineData("yes;no", "yes;no", "4", "3", "16:20", true)]
    [InlineData("no", "no", "4", "3", "20:20", true)]
    [InlineData("no", "yes", "4", "3", "20:17", false)]
    public void Illicit_Auction_sells_a_creature_for_life(string again, string tops, string mine, string theirs, string lives, bool won)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Say(game, "top", again);
        Say(game, "bid", mine);
        Say(game, "top", tops, P1);
        Say(game, "bid", theirs, P1);
        Play(game, "Illicit Auction", "{3}{R}{R}");
        Assert.Equal((lives, won ? P0 : P1), (Lives(game), Whose(game, foe)));
        Turn(game, P1);
        Assert.Equal(won ? P0 : P1, Whose(game, foe));
    }

    [Theory]
    [InlineData("Second")]
    [InlineData("no")]
    public void False_Orders_takes_a_blocker_out_and_may_send_it_elsewhere(string where)
    {
        var game = Start(new Do("Wall"));
        var (first, second, wall) = (Mine(game, name: "First"), Mine(game, name: "Second"), Foe(game, 0, 9, "Wall"));
        var it = Held(game, "False Orders");
        Assert.False(For(game, it, "{R}"));
        Declare(game, first, second);
        Assert.False(For(game, it, "{R}"));
        Blocks(game, (wall, first));
        Say(game, "target", "Wall");
        Say(game, "", where);
        As(game, it, "{R}");
        Assert.Equal(where == "no" ? null : second, game.State.Object(wall).Blocking);
        Strike(game);
        Assert.Equal((where == "no" ? 16 : 18, where == "no" ? 0 : 2), (Life(game, P1), Damage(game, wall)));
    }

    [Fact]
    public void False_Orders_leaves_an_attacker_with_another_blocker_blocked()
    {
        var game = Start(new Do("Wall"));
        var (first, wall, guard, mine) = (Mine(game, name: "First"), Foe(game, 0, 9, "Wall"), Foe(game, 0, 9, "Guard"), Mine(game, name: "Home"));
        Declare(game, first);
        Blocks(game, (wall, first), (guard, first));
        Say(game, "target", "Wall");
        Say(game, "for Wall to block", "");
        As(game, "False Orders", "{R}");
        Assert.Equal("Guard,Wall", Offer(game, "target"));
        Strike(game);
        Assert.Equal((20, 2, 0), (Life(game, P1), Damage(game, guard), Damage(game, wall)));
    }

    [Fact]
    public void Memories_Returning_shares_five_cards_out()
    {
        var game = Start(new Do("A|C|E|D|B"), new Do("B|D|C|E|A"));
        var cards = Deck(game, "A:1 B:1 C:1 D:1 E:1 F:1");
        var it = Play(game, "Memories Returning", "{2}{U}{U}");
        Assert.Equal(("A,C,E", "B,D", "F"), (HandOf(game), Bottoms(game, 2), Topmost(game)));
        As(game, it, "{7}{U}{U}", "with flashback");
        Assert.Equal((6, Zone.Exile), (Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData(true, "Ox", "Battlefield,Hand")]
    [InlineData(true, "no", "Hand,Hand")]
    [InlineData(false, "Ox", "Hand,Hand")]
    public void Back_for_Seconds_puts_one_of_two_cards_down_for_a_bargain(bool bargain, string wants, string zones)
    {
        var game = Start(new Do("Ox|Elk"));
        var (ox, elk) = (Grave(game, Card("Ox", 4)), Grave(game, Card("Elk", 5)));
        var stone = Stone(game);
        Say(game, "bargain", bargain ? "yes" : "no");
        Say(game, "sacrifice", "Stone");
        Say(game, "onto the battlefield", wants);
        Play(game, "Back for Seconds", "{2}{B}");
        Assert.Equal((zones, bargain ? Zone.Graveyard : Zone.Battlefield), (Zones(game, ox, elk), In(game, stone)));
        Assert.DoesNotContain(Of(game).Asked.OfType<ChooseTargets>(), x => x.Prompt.Contains("onto the battlefield") && x.Candidates.Any(y => Name(game.State, y) == "Elk"));
    }

    [Fact]
    public void Blex_Vexing_Pest_leads_vermin_and_leaves_life()
    {
        var game = Start();
        var it = Play(game, "Blex, Vexing Pest // Search for Blex", "{2}{G}");
        var all = new[] { "Pest", "Bat", "Insect", "Snake", "Spider", "Bear" }.Select(x => Mine(game, 1, 1, x, x)).Append(it).Append(Foe(game, 1, 1, type: "Bat")).Append(Mine(game, 1, 1, "Both", "Bat Snake")).ToArray();
        Assert.Equal("2/2; 2/2; 2/2; 2/2; 2/2; 1/1; 3/2; 1/1; 2/2", Is(game, all));
        Dies(game, it);
        Assert.Equal(("24:20", "1/1"), (Lives(game), PT(game, all[0])));
    }

    [Theory]
    [InlineData("A|C", "A,C", 14)]
    [InlineData("", "", 20)]
    [InlineData("A|B|C|D|E", "A,B,C,D,E", 5)]
    public void Search_for_Blex_sells_cards_for_three_life_each(string wants, string hand, int life)
    {
        var game = Start(new Do(wants, few: true));
        Deck(game, "A:1 B:1 C:1 D:1 E:1 F:1");
        Say(game, "hand", wants == "" ? "no" : wants);
        Back(game, "Blex, Vexing Pest // Search for Blex", "{2}{B}{B}");
        Assert.Equal((hand, life, "F", 6 - Hand(game)), (HandOf(game), Life(game), Topmost(game), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("Golem", "Gem", "Forest,Ox2")]
    [InlineData("Jace Beleren", "Chandra Nalaar", "Forest,Gem,Ox2,Rune")]
    public void Wild_Magic_Surge_trades_a_permanent_for_the_next_of_its_kind(string wants, string found, string bottom)
    {
        var game = Start(new Do(wants));
        var target = wants == "Golem" ? Put(game, Golem() with { Types = ["Artifact"] }, P1) : Put(game, wants, P1);
        Mine(game);
        Top(game, "Chandra Nalaar", P1);
        Deck(game, "Forest Ox2:2 Gem:1:Artifact Rune:1:Artifact+Instant", P1);
        As(game, "Wild Magic Surge", "{R}{R}");
        Assert.Equal((Zone.Graveyard, found, bottom, 0), (In(game, target), Board(game, P1), Bottoms(game, bottom.Split(',').Length, P1), Hand(game, P1)));
        Assert.Equal(wants, Offer(game, "target"));
    }

    [Theory]
    [InlineData("Grisly Salvage", "{B}{G}", 5, true)]
    [InlineData("Commune with the Gods", "{1}{G}", 5, true)]
    [InlineData("Satyr Wayfinder", "{1}{G}", 4, true)]
    [InlineData("Malevolent Rumble", "{1}{G}", 4, true)]
    [InlineData("Feral Encounter", "{G}{G}", 5, false)]
    [InlineData("Summoning Trap", "{4}{G}{G}", 7, false)]
    public void Taking_none_of_the_cards_leaves_them_all_to_be_the_rest(string card, string mana, int seen, bool binned)
    {
        var game = Start(new Do("none", yes: false));
        ObjectId[] cards = [.. Deck(game, "A:1 Forest Rune:1:Instant B:1 Forest C:1 Forest Deep:1 Deep:1").Take(seen)];
        Play(game, card, mana);
        Assert.All(cards, x => Assert.Equal(binned ? Zone.Graveyard : Zone.Library, In(game, x)));
        if (!binned) Assert.Equal(cards.OrderBy(x => x.Value), game.P0().Library.TakeLast(seen).OrderBy(x => x.Value));
    }

    [Fact]
    public void Feral_Encounter_has_its_targets_chosen_as_the_combat_begins()
    {
        var game = Start(new Do("A|Foe"));
        var cards = Deck(game, "A:1 Forest Forest Forest Forest Deep:1");
        Play(game, "Feral Encounter", "{G}{G}");
        As(game, cards[0], "{1}");
        var foe = Foe(game, 1, 9);
        Go(game, Step.BeginCombat);
        Assert.Equal((2, 0), (Damage(game, foe), Damage(game, cards[0])));
    }

    [Fact]
    public void Ride_the_Avalanche_has_its_target_chosen_with_the_next_spell()
    {
        var game = Start(new Do("Mine"));
        Play(game, "Ride the Avalanche", "{G}{U}");
        var mine = Mine(game);
        As(game, Held(game, Thing("Gem", "{3}", "Artifact")), "{3}");
        Assert.Equal(3, Counters(game, mine));
    }
}
