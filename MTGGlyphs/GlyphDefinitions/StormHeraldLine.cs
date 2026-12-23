namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Storm Herald, held whole with what it means.</summary>
/// <exampledoc>Storm Herald</exampledoc>
[WholeLine]
public class StormHeraldLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, return any number of aura cards from your graveyard to the battlefield attached to creatures you control. exile those auras at the beginning of your next end step. if those auras would leave the battlefield, exile them instead of putting them anywhere else"];

    // Any-number Aura choice from graveyard attached to creatures you control (Game.ChooseHost per Aura); ReplacementRiders folds the leave-the-battlefield exile replacement onto those returned Auras.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
                Steps(
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [new("Aura", Vocabulary: "EnchantmentType")], Zone: new("Graveyard", You)),
                            new Ir.Special("AnyNumber")),
                        new("Battlefield"),
                        With: [
                            new Ir.Attach(
                                null,
                                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl)))]),
                    new Ir.Delayed(
                        new Ir.PhaseEvent(new("EndStep", "Beginning", You, true)),
                        new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Those, new()))))),
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.ObjectEvent(new Ir.Reference(null, "those auras"), ["LeaveTheBattlefield"]),
                    new Ir.Exile(new Ir.Reference(null, "those auras"), Manner: "InsteadOfAnywhereElse")))]);
}
