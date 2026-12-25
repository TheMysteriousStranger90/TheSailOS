using System.Text;

namespace TheSailOS.Core.Shell.Commands.Network;

/// <summary>Text from another machine. Control characters could move the cursor or imitate other output, so they are left out.</summary>
internal static class RemoteText
{
    public static string Decode(ReadOnlySpan<byte> bytes)
    {
        var text = new StringBuilder(Encoding.UTF8.GetString(bytes));
        for (int i = text.Length - 1; i >= 0; i--)
        {
            if (char.IsControl(text[i]) && text[i] is not ('\n' or '\t'))
            {
                text.Remove(i, 1);
            }
        }

        return text.ToString();
    }
}
