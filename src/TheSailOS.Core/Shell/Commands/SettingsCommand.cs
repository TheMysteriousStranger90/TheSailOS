using System.Globalization;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Settings;

namespace TheSailOS.Core.Shell.Commands;

public sealed class SettingsCommand(SailSystem system) : IShellCommand
{
    public string Name => "settings";

    public string Summary => "Shows or changes the system settings";

    public string Usage => "settings [name] [number]";

    public bool RequiresAdministrator => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        switch (context.Arguments)
        {
            case []:
                foreach (SettingDefinition definition in SystemSettings.Definitions)
                {
                    context.Output.WriteLine($"{definition.Name,-24} {system.Settings[definition.Name],6}  {definition.Description}");
                }

                return ExitCode.Success;

            case [var name]:
                context.Output.WriteLine(system.Settings[name]);
                return ExitCode.Success;

            case [var name, var text] when int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int value):
                system.Settings.Set(name, value, context.Session.UserName);
                system.Log.Write(EventLevel.Info, context.Session.UserName, $"Setting {name} = {value}");
                return ExitCode.Success;

            default:
                return ExitCode.InvalidUsage;
        }
    }
}
