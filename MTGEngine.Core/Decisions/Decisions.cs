namespace MTGEngine.Core;

/// <summary>
/// A choice the game needs a player to make. Decisions are data: the engine builds one with its legal options, the
/// player's <see cref="IDecisionMaker"/> answers with a <see cref="DecisionResponse"/>, and nothing else about the
/// agent matters to the rules. Every decision lists what's legal, so an agent that picks any listed option is legal.
/// </summary>
public abstract record Decision(PlayerId Player, string Prompt);

/// <summary>What to do with priority: one of the listed actions (passing is always among them).</summary>
public sealed record ChooseAction(PlayerId Player, ImmutableList<LegalAction> Options) : Decision(Player, "Choose an action")
{
    /// <summary>
    /// Set when this isn't priority but a payment during resolution that automatic payment can't make (605.3a): the cost,
    /// the options being the player's mana abilities and pass (not paying).
    /// </summary>
    public string Paying { get; init; }
}

/// <summary>
/// Pick between <paramref name="Min"/> and <paramref name="Max"/> of the candidates (targets, cards to discard, creatures to
/// sacrifice, …). For a spell's or ability's targets, <paramref name="Source"/> is the object whose spell or ability it is
/// and <paramref name="Slot"/> the target's selector in its rules, so an agent can find the effect the target is for (is
/// it dealt damage, or given +1/+1?). <paramref name="Cancelable"/>: the targets of a spell the player is casting or an
/// ability they're activating, which they may still back out of (answer with <see cref="DecisionResponse.Cancel"/>): the
/// spell or ability isn't cast or activated, and nothing about the game has changed.
/// </summary>
public sealed record ChooseTargets(PlayerId Player, string Prompt, ImmutableList<TargetRef> Candidates, int Min, int Max, ObjectId? Source = null, IrNode Slot = null, bool Cancelable = false) : Decision(Player, Prompt)
{
    public int TriggerAmount { get; init; }

    /// <summary>For what is given up as a cost: what is done to it, and what the spell or ability being paid for is and aims at (chosen by then). Null otherwise.</summary>
    public CostPayment Paying { get; init; }

    /// <summary>
    /// The filter whose "with different powers" ("different mana values") holds for what's picked together: every candidate is
    /// offered, and of two alike only the one picked first counts (Game.Decide). Null: any may go together.
    /// </summary>
    public ObjectFilter Unlike { get; init; }

    /// <summary>The targets chosen before for the other "target"s of the same spell or ability; they may be chosen again unless it says "another". Null for none.</summary>
    public ImmutableList<TargetRef> Already { get; init; }

    /// <summary>What an agent with no opinion answers, where the picks have to fit together: the members of a band (Game.FormBands). Null for anything else.</summary>
    public ImmutableList<TargetRef> Suggested { get; init; }
}

/// <summary>A cost being paid by choosing objects: what happens to them, the spell or the ability's source, and its targets.</summary>
public sealed record CostPayment(Effect Action, ObjectId Source, ImmutableList<TargetRef> Targets);

/// <summary>
/// Which creatures attack (any subset of the candidates), and what each attacks (508.1b): the defending player, a
/// planeswalker they control or a battle they protect, among <paramref name="Defenders"/>. <paramref name="LegalAttacks"/>
/// lists each creature with each thing it may attack ("creatures can't attack you" leaves it the planeswalkers). Answer
/// with <see cref="DecisionResponse.Attacks"/>, or with <see cref="DecisionResponse.Objects"/> for creatures that attack
/// the defending player (or, where they can't, the first thing they may attack); a pairing not listed is refused, and
/// that creature doesn't attack.
/// </summary>
public sealed record ChooseAttackers(PlayerId Player, ImmutableList<ObjectId> Candidates, ImmutableList<TargetRef> Defenders, ImmutableList<(ObjectId Attacker, TargetRef Defender)> LegalAttacks = null) : Decision(Player, "Declare attackers");

/// <summary>Which creatures block which attackers: each legal pairing is listed; answer with a subset giving each blocker at most once.</summary>
public sealed record ChooseBlockers(PlayerId Player, ImmutableList<(ObjectId Blocker, ObjectId Attacker)> LegalBlocks) : Decision(Player, "Declare blockers");

/// <summary>A yes-or-no choice: "you may draw a card".</summary>
public sealed record YesNo(PlayerId Player, string Prompt) : Decision(Player, Prompt)
{
    /// <summary>The object whose ability asks ("you may …" of a trigger or spell), when one does.</summary>
    public ObjectId? Source { get; init; }

    /// <summary>Whether this asks the player to pay a ward cost for their own spell or ability (an interface may pay it for them).</summary>
    public bool Ward { get; init; }

    /// <summary>The question in fewer words, for an interface to show in place of <see cref="Decision.Prompt"/>, where the engine has them.</summary>
    public string Shown { get; init; }

    /// <summary>The life a yes costs ("pay 4 life to keep …", "have it deal 5 damage to you"), when it costs life.</summary>
    public int LifeCost { get; init; }

    /// <summary>Whether a yes only keeps the player's own effect from doing what it does ("this creature gets +1/+1 unless any player pays {2}", asked of its controller): allowed, and seldom wise.</summary>
    public bool Spoils { get; init; }
}

/// <summary>A choice among named options: modes, "choose a color".</summary>
public sealed record ChooseOne(PlayerId Player, string Prompt, ImmutableList<string> Options) : Decision(Player, Prompt)
{
    /// <summary>
    /// "Name a nonland card": the kind of card name any of which may be given as <see cref="DecisionResponse.Text"/>, the
    /// <see cref="ChooseOne.Options"/> being only those the player has seen. Null for a choice among the options alone.
    /// </summary>
    public string AnyName { get; init; }

    /// <summary>The abilities offered in a trigger ordering choice, in option order.</summary>
    public ImmutableList<MTGRulesIR.Model.Effect> TriggerEffects { get; init; }

    /// <summary>The source of each ability offered in a trigger ordering choice, in option order (for a screen to show the cards).</summary>
    public ImmutableList<ObjectId> TriggerSources { get; init; }

    /// <summary>"Choose a mode": what each option does, in order (none for "no mode"), and the spell or ability's source.</summary>
    public ImmutableList<MTGRulesIR.Model.Effect> Modes { get; init; }

    public ObjectId? ModeSource { get; init; }

    /// <summary>The object the choice is about ("tap or untap target creature": the creature), where there's one.</summary>
    public ObjectId? Subject { get; init; }

    /// <summary>"Choose a card name": the permanent or spell the name is chosen for (Phyrexian Revoker), where there's one.</summary>
    public ObjectId? NamingFor { get; init; }
}

/// <summary>A number: X, or how much to pay.</summary>
public sealed record ChooseNumber(PlayerId Player, string Prompt, int Min, int Max, ObjectId? Source = null) : Decision(Player, Prompt)
{
    /// <summary>What an agent with no opinion answers, where that isn't the most: an even share of what is divided.</summary>
    public int? Suggested { get; init; }

    /// <summary>X of a spell being cast or an ability being activated: nothing is paid yet, and the player may still back out, as of its targets (<see cref="ChooseTargets"/>).</summary>
    public bool Cancelable { get; init; }
}

/// <summary>
/// How a creature's combat damage is divided among the creatures it fights, where it isn't enough to be lethal to each
/// (510.1c-d): <paramref name="Total"/> damage of <paramref name="From"/>, as the player likes. Answered with
/// <see cref="DecisionResponse.Amounts"/>, one for each of <paramref name="Among"/> in that order.
/// </summary>
public sealed record DivideDamage(PlayerId Player, string Prompt, ObjectId From, int Total, ImmutableList<DamageShare> Among) : Decision(Player, Prompt)
{
    /// <summary>What an agent with no opinion answers: what kills the most.</summary>
    public ImmutableList<int> Suggested => Among.Select(x => x.Suggested).ToImmutableList();

    /// <summary>Whether the amounts divide the damage: one for each creature, none negative, all of it and no more.</summary>
    public bool Fits(IReadOnlyList<int> amounts) =>
        amounts is not null && amounts.Count == Among.Count && amounts.All(x => x >= 0) && amounts.Sum(x => (long)x) == Total;

    /// <summary>The division answered, or the suggested one where the answer isn't a division of the damage.</summary>
    public ImmutableList<int> Divided(DecisionResponse response) => Fits(response?.Amounts) ? response.Amounts : Suggested;
}

/// <summary>A creature that may be dealt some of the damage of a <see cref="DivideDamage"/>, the least that is lethal to it, and what is suggested for it.</summary>
public sealed record DamageShare(ObjectId Creature, int Lethal, int Suggested);

/// <remarks><see cref="Amounts"/>: a <see cref="DivideDamage"/>'s division. <see cref="Cancel"/>: back out of a <see cref="ChooseTargets"/> or <see cref="ChooseNumber"/> that is cancelable (ignored for any other).</remarks>
public sealed record DecisionResponse(int Index = 0, ImmutableList<TargetRef> Targets = null, ImmutableList<ObjectId> Objects = null, ImmutableList<(ObjectId Blocker, ObjectId Attacker)> Blocks = null, bool Yes = false, int Number = 0,
    ImmutableList<(ObjectId Attacker, TargetRef Defender)> Attacks = null, bool Cancel = false, string Text = null, ImmutableList<int> Amounts = null)
{
    public static readonly DecisionResponse Pass = new(0);
    public static DecisionResponse Choose(int index) => new(index);
    public static DecisionResponse Of(IEnumerable<TargetRef> targets) => new(Targets: targets.ToImmutableList());
    public static DecisionResponse Of(IEnumerable<ObjectId> objects) => new(Objects: objects.ToImmutableList());

    /// <summary>
    /// The first target answered that was among those <paramref name="offered"/>, else <paramref name="fallback"/>: an
    /// answer naming only something not offered (or nothing) takes the fallback, not an empty target.
    /// </summary>
    public TargetRef FirstOffered(IEnumerable<TargetRef> offered, TargetRef fallback) => FirstOffered(offered) ?? fallback;

    /// <summary>The first target answered that was among those <paramref name="offered"/>; null where there is none.</summary>
    public TargetRef? FirstOffered(IEnumerable<TargetRef> offered) =>
        Targets?.Where(offered.Contains).Select(x => (TargetRef?)x).FirstOrDefault();
}

public interface IDecisionMaker
{
    DecisionResponse Decide(GameState state, Decision decision);
}

/// <summary>Something a player with priority may do.</summary>
public abstract record LegalAction;
public sealed record PassPriority : LegalAction { public override string ToString() => "pass"; }
public sealed record PlayLand(ObjectId Card, bool Back = false) : LegalAction { public override string ToString() => Back ? $"play land {Card} (back face)" : $"play land {Card}"; }
public sealed record CastSpell(ObjectId Card, int MaxX = 0, bool Free = false, int Alternative = -1) : LegalAction { public override string ToString() => Free ? $"cast {Card} free" : Alternative >= 0 ? $"cast {Card} (alternative {Alternative})" : $"cast {Card}"; }
public sealed record ActivateAbility(ObjectId Source, int Index, string Text) : LegalAction { public override string ToString() => $"activate {Source}[{Index}]"; }
/// <summary>Tap a mana source for one kind of mana it makes (null: colorless), into the pool; offered only to players set in <c>Game.TapsForManaByHand</c>.</summary>
public sealed record TapForMana(ObjectId Source, Color? Color) : LegalAction { public override string ToString() => $"tap {Source} for {(Color is { } c ? ManaCost.Symbol(c) : "C")}"; }
