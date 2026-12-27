namespace TheSailOS.Core.Network.Remote;

/// <summary>The words of the status page. The browser says which language its user wants.</summary>
internal sealed record StatusTexts
{
    private static readonly StatusTexts s_english = new()
    {
        Language = "en",
        LogIn = "Log in",
        LogOut = "Log out",
        Name = "User name",
        Password = "Password",
        Refused = "This was refused. After three wrong passwords nobody gets in from this address for a while.",
        Processor = "Processor",
        Memory = "Memory",
        Disk = "Disk",
        Of = "{0} of {1}",
        Uptime = "Running for",
        UptimeFormat = "{0} d {1} h {2} min",
        Time = "Time",
        Address = "Address",
        Processes = "Processes",
        Version = "Version",
        Services = "Services",
        Running = "running",
        Stopped = "stopped",
        Connections = "Logged in from other machines",
        Events = "Last warnings",
        Lost = "The system does not answer.",
    };

    private static readonly StatusTexts s_russian = new()
    {
        Language = "ru",
        LogIn = "Войти",
        LogOut = "Выйти",
        Name = "Имя пользователя",
        Password = "Пароль",
        Refused = "Вход отклонён. После трёх неверных паролей с этого адреса некоторое время войти нельзя.",
        Processor = "Процессор",
        Memory = "Память",
        Disk = "Диск",
        Of = "{0} из {1}",
        Uptime = "Работает",
        UptimeFormat = "{0} д {1} ч {2} мин",
        Time = "Время",
        Address = "Адрес",
        Processes = "Процессы",
        Version = "Версия",
        Services = "Службы",
        Running = "работает",
        Stopped = "остановлена",
        Connections = "Вошли с других машин",
        Events = "Последние предупреждения",
        Lost = "Система не отвечает.",
    };

    private static readonly StatusTexts s_italian = new()
    {
        Language = "it",
        LogIn = "Accedi",
        LogOut = "Esci",
        Name = "Nome utente",
        Password = "Password",
        Refused = "Accesso rifiutato. Dopo tre password sbagliate da questo indirizzo non si entra per un po’.",
        Processor = "Processore",
        Memory = "Memoria",
        Disk = "Disco",
        Of = "{0} di {1}",
        Uptime = "Attivo da",
        UptimeFormat = "{0} g {1} h {2} min",
        Time = "Ora",
        Address = "Indirizzo",
        Processes = "Processi",
        Version = "Versione",
        Services = "Servizi",
        Running = "attivo",
        Stopped = "fermo",
        Connections = "Connessi da altri computer",
        Events = "Ultimi avvisi",
        Lost = "Il sistema non risponde.",
    };

    public required string Language { get; init; }

    public required string LogIn { get; init; }

    public required string LogOut { get; init; }

    public required string Name { get; init; }

    public required string Password { get; init; }

    public required string Refused { get; init; }

    public required string Processor { get; init; }

    public required string Memory { get; init; }

    public required string Disk { get; init; }

    public required string Of { get; init; }

    public required string Uptime { get; init; }

    public required string UptimeFormat { get; init; }

    public required string Time { get; init; }

    public required string Address { get; init; }

    public required string Processes { get; init; }

    public required string Version { get; init; }

    public required string Services { get; init; }

    public required string Running { get; init; }

    public required string Stopped { get; init; }

    public required string Connections { get; init; }

    public required string Events { get; init; }

    public required string Lost { get; init; }

    /// <param name="accepted">The languages of the browser, the most wanted first.</param>
    public static StatusTexts For(string accepted)
    {
        foreach (string part in accepted.Split(',', StringSplitOptions.TrimEntries))
        {
            StatusTexts? found = part.Length < 2 ? null : part[..2].ToUpperInvariant() switch
            {
                "EN" => s_english,
                "RU" => s_russian,
                "IT" => s_italian,
                _ => null,
            };
            if (found is not null)
            {
                return found;
            }
        }

        return s_english;
    }
}
