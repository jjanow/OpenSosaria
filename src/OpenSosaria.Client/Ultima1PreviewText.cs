using System.Globalization;
using System.Resources;

namespace OpenSosaria.Client;

internal static class Ultima1PreviewText
{
    private static readonly ResourceManager Strings = new("OpenSosaria.Client.Ultima1PreviewText",
        typeof(Ultima1PreviewText).Assembly);

    internal static string Ui(string key, params object[] values)
    {
        var text = Strings.GetString(key) ?? throw new MissingManifestResourceException(key);
        return values.Length == 0 ? text : string.Format(CultureInfo.CurrentCulture, text, values);
    }
}
