namespace TheSailOS.Core.Input;

/// <summary>What the keys type in one language.</summary>
/// <param name="Code">The short name, such as <c>it</c>.</param>
/// <param name="Name">The name for people.</param>
/// <param name="Keys">The keys that type something. All others are the same everywhere.</param>
public sealed record KeyboardLayoutDefinition(string Code, string Name, IReadOnlyList<KeyDefinition> Keys);
