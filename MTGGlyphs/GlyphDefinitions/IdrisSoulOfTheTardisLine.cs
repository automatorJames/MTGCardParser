namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Idris, Soul of the TARDIS, held whole with what it means.</summary>
/// <exampledoc>Idris, Soul of the TARDIS</exampledoc>
[WholeLine]
public class IdrisSoulOfTheTardisLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["idris has all activated and triggered abilities of the exiled card and gets +x/+x, where x is the exiled card's mana value"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.GainAbilitiesOf(
                    ThisCard,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Those,
                        new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])),
                    "Activated")),
            new Ir.StaticAbility(
                new Ir.GainAbilitiesOf(
                    ThisCard,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Those,
                        new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])),
                    "Triggered")),
            new Ir.StaticAbility(
                new Ir.LetVariable(
                    new Ir.Pump(ThisCard, new Ir.Variable("X"), new Ir.Variable("X")),
                    "X",
                    new Ir.CharacteristicOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Those,
                            new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])),
                        "ManaValue")))]);
}
