using TheSailOS.Core.Logging;
using TheSailOS.Core.Services;

namespace TheSailOS.Core.Shell.Commands.System;

public sealed class ServiceCommand(ServiceManager services, EventLog log) : IShellCommand
{
    public string Name => "service";

    public string Summary => "Shows, starts and stops the services of the system";

    public string Usage => "service [list], or service start|stop|restart|enable|disable <name>";

    public bool RequiresAdministrator => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        switch (context.Arguments)
        {
            case [] or ["list"]:
                foreach (SystemService service in services.Services)
                {
                    string state = services.IsRunning(service.Name) ? "running" : "stopped";
                    string start = services.IsEnabled(service.Name) ? "starts by itself" : "started by hand";
                    context.Output.WriteLine($"{service.Name,-12} {state,-8} {start,-17} {service.Description}");
                }

                return ExitCode.Success;

            case ["start", var name]:
                services.Start(name);
                break;
            case ["stop", var name]:
                services.Stop(name);
                break;
            case ["restart", var name]:
                if (services.IsRunning(name))
                {
                    services.Stop(name);
                }

                services.Start(name);
                break;
            case ["enable", var name]:
                services.SetEnabled(name, isEnabled: true);
                break;
            case ["disable", var name]:
                services.SetEnabled(name, isEnabled: false);
                break;
            default:
                return ExitCode.InvalidUsage;
        }

        log.Write(EventLevel.Info, context.Session.UserName, $"Service {string.Join(' ', context.Arguments)}");
        return ExitCode.Success;
    }
}
