namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Fourth Doctor, held whole with what it means.</summary>
/// <exampledoc>The Fourth Doctor</exampledoc>
[WholeLine]
public class TheFourthDoctorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["would you like a...? — once each turn, you may play a historic land or cast a historic spell from the top of your library. when you do, create a food token. (artifacts, legendaries, and sagas are historic"];

    public override Joiner Joiner => Joiner.None;

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.MayPlayFrom(
                    You,
                    [
                        new("Play", new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land], [CardGroup.Historic]))),
                        new("Cast", new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [CardGroup.Historic])))],
                    new("Library", You, "Top"))),
            new Ir.ActivationLimits([new("OnceEachTurn")], true),
            new Ir.TriggeredAbility(
                new Ir.ObjectEvent(ThisCard, ["PlayPermissionUsed"]),
                new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Food"), 1))]);
}
