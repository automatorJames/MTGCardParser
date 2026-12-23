namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Shilgengar, Sire of Famine, held whole with what it means.</summary>
/// <exampledoc>Shilgengar, Sire of Famine</exampledoc>
[WholeLine]
public class ShilgengarSireOfFamineLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["sacrifice another creature: create a blood token. if you sacrificed an angel this way, create a number of blood tokens equal to its toughness instead"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [
            new Ir.ActionCost(
                new Ir.Sacrifice(
                    You,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Other: true, Binding: "#1")))],
        new Ir.Conditional(
            new Ir.IsKind(new Ir.Reference("#1", "it"), [CreatureType.Angel]),
            new Ir.CreateTokens(
                new Ir.TokenSpec(Predefined: "Blood"),
                new Ir.CharacteristicOf(new Ir.Reference("#1", "its"), "Toughness")),
            new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Blood"), 1)));
}
