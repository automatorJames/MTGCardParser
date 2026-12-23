namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Share the Spoils, held whole with what it means.</summary>
/// <exampledoc>Share the Spoils</exampledoc>
[WholeLine]
public class ShareTheSpoilsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["during each player's turn, that player may play a land or cast a spell from among cards exiled with this enchantment, and they may spend mana as though it were mana of any color to cast that spell. when they do, exile the top card of their library"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.MayPlayFrom(
                    Player(Ir.PlayerKind.EachPlayer),
                    [
                        new("Play", new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land]))),
                        new("Cast", new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell])))],
                    null,
                    Duration: new Ir.DuringPhase(new("Turn", Whose: Player(Ir.PlayerKind.ThatPlayer))),
                    Among: new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])))),
            new Ir.ActivationLimits([new("OnceEachTurn")], true),
            new Ir.StaticAbility(
                new Ir.SpendManaAsThough(
                    Player(Ir.PlayerKind.EachPlayer),
                    AsThough: "Color",
                    For: [
                        new(
                            "Cast",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])))])),
            new Ir.TriggeredAbility(
                new Ir.ObjectEvent(ThisCard, ["PlayPermissionUsed"]),
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", Player(Ir.PlayerKind.ActivePlayer))),
                        1)))]);
}
