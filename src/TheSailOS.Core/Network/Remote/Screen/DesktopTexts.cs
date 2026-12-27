namespace TheSailOS.Core.Network.Remote.Screen;

/// <summary>The words of the page with the desktop.</summary>
internal sealed record DesktopTexts
{
    private static readonly DesktopTexts s_english = new()
    {
        Menu = "Menu",
        Keyboard = "Keyboard",
        ViewOnly = "View only",
        ViewOnlyForced = "Only viewing is allowed",
        FullScreen = "Full screen",
        Disconnect = "Disconnect",
        Screen = "The desktop of TheSailOS",
        Connecting = "Connecting…",
        Lost = "The connection was lost. Trying again…",
        ConnectAgain = "Connect again",
        Ends =
        [
            "The desktop is not running. Somebody has to start it at the machine.",
            "Another user is working at the machine.",
            "The desktop was opened in another browser.",
            "The connection was ended.",
            "Nothing happened for a long time, so the connection was ended.",
        ],
    };

    private static readonly DesktopTexts s_russian = new()
    {
        Menu = "Меню",
        Keyboard = "Клавиатура",
        ViewOnly = "Только просмотр",
        ViewOnlyForced = "Разрешён только просмотр",
        FullScreen = "Во весь экран",
        Disconnect = "Отключиться",
        Screen = "Рабочий стол TheSailOS",
        Connecting = "Подключение…",
        Lost = "Связь прервалась. Подключаюсь снова…",
        ConnectAgain = "Подключиться снова",
        Ends =
        [
            "Рабочий стол не запущен. Его нужно запустить на самой машине.",
            "За машиной работает другой пользователь.",
            "Рабочий стол открыт в другом браузере.",
            "Подключение завершено.",
            "Долго ничего не происходило, поэтому подключение завершено.",
        ],
    };

    private static readonly DesktopTexts s_italian = new()
    {
        Menu = "Menu",
        Keyboard = "Tastiera",
        ViewOnly = "Sola visione",
        ViewOnlyForced = "È permesso solo guardare",
        FullScreen = "Schermo intero",
        Disconnect = "Disconnetti",
        Screen = "Il desktop di TheSailOS",
        Connecting = "Connessione…",
        Lost = "La connessione si è interrotta. Nuovo tentativo…",
        ConnectAgain = "Riconnetti",
        Ends =
        [
            "Il desktop non è avviato. Qualcuno deve avviarlo sulla macchina.",
            "Un altro utente sta lavorando sulla macchina.",
            "Il desktop è stato aperto in un altro browser.",
            "La connessione è stata chiusa.",
            "Per molto tempo non è successo nulla, quindi la connessione è stata chiusa.",
        ],
    };

    public required string Menu { get; init; }

    public required string Keyboard { get; init; }

    public required string ViewOnly { get; init; }

    public required string ViewOnlyForced { get; init; }

    public required string FullScreen { get; init; }

    public required string Disconnect { get; init; }

    public required string Screen { get; init; }

    public required string Connecting { get; init; }

    public required string Lost { get; init; }

    public required string ConnectAgain { get; init; }

    /// <summary>One for each <see cref="ScreenEnd"/>, beginning with 1.</summary>
    public required IReadOnlyList<string> Ends { get; init; }

    public static DesktopTexts For(StatusTexts texts) => texts.Language switch
    {
        "ru" => s_russian,
        "it" => s_italian,
        _ => s_english,
    };
}
