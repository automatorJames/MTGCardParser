namespace Glyphotype.Attributes;

/// <summary>
/// Marks a property whose capture only narrows what's talked about: what's named in it is a referent for what follows only where
/// nothing else on the line agrees - in "the dog chases every animal but the cat. it runs away", it's the dog that runs away. A
/// <see cref="BackReference"/> inside it is resolved as anywhere else.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public class InPassingAttribute : Attribute;
