namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Ian Malcolm, Chaotician, held whole with what it means.</summary>
/// <exampledoc>Ian Malcolm, Chaotician</exampledoc>
[Fallback]
public class IanMalcolmChaoticianRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["during each player's turn, that player may cast a spell from among the cards they don't own exiled with ian malcolm, and mana of any type can be spent to cast it"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.MayPlayFrom(
                    Player(Ir.PlayerKind.EachPlayer),
                    [new("Cast", new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell])))],
                    null,
                    Duration: new Ir.DuringPhase(new("Turn", Whose: Player(Ir.PlayerKind.ThatPlayer))),
                    Among: new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            [new("OwnedByOthers", Vocabulary: "CardOwnership")],
                            With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])))),
            new Ir.ActivationLimits([new("OnceEachTurn")], true),
            new Ir.StaticAbility(
                new Ir.SpendManaAsThough(
                    Player(Ir.PlayerKind.EachPlayer),
                    AsThough: "Type",
                    For: [
                        new(
                            "Cast",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])))]))]);
}
