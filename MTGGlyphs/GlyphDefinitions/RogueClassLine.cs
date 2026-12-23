namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rogue Class, held whole with what it means.</summary>
/// <exampledoc>Rogue Class</exampledoc>
[WholeLine]
public class RogueClassLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may play cards exiled with this class, and you may spend mana as though it were mana of any color to cast those spells"];

    // Theater of Horrors' standing permission, with the mana of any color for those spells as a standing rule.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.MayPlayFrom(
                    You,
                    [
                        new("Play", new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land]))),
                        new("Cast", new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell])))],
                    null,
                    Among: new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])))),
            new Ir.StaticAbility(
                new Ir.SpendManaAsThough(
                    You,
                    AsThough: "Color",
                    For: [
                        new(
                            "Cast",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])))]))]);
}
