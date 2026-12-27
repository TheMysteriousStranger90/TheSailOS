namespace TheSailOS.Core.Settings;

/// <summary>A numeric setting with its default and the range it may have.</summary>
public sealed record SettingDefinition(string Name, int Default, int Minimum, int Maximum, string Description);
