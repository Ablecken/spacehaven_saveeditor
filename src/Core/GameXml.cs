using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace SpaceHavenEditor.Core;

/// <summary>
/// The game's own flavour of XML. It never escapes anything: a shuttle called "Nuts &amp; Bolts" is saved with a bare ampersand,
/// and an escaped one would show up in the game as typed. So values are escaped before parsing and unescaped after writing.
/// </summary>
internal static partial class GameXml
{
    /// <summary>XML can't hold control characters at all, so they are parked in a private Unicode range.</summary>
    private const char ControlBase = '\uE000';

    public static XDocument Parse(string text) => XDocument.Parse(Escape(text), LoadOptions.PreserveWhitespace);

    /// <summary>Throws when the file isn't a complete document.</summary>
    public static void Check(string path) => Parse(File.ReadAllText(path));

    public static string ToText(XDocument document, string newLine, bool spacedTags)
    {
        var text = new StringBuilder();
        var settings = new XmlWriterSettings
        {
            OmitXmlDeclaration = document.Declaration is null,
            NewLineChars = newLine,
            NewLineHandling = NewLineHandling.Replace,
        };
        using (var writer = XmlWriter.Create(text, settings)) document.Save(writer);

        // The writer always puts a space before "/>" but the game doesn't. It escapes ">" everywhere else, so this only hits tags.
        if (!spacedTags) text.Replace(" />", "/>");
        return Escaped().Replace(text.ToString(), Unescape);
    }

    private static string Escape(string text)
    {
        var result = new StringBuilder(text.Length + 64);
        var (inTag, inValue) = (false, false);
        foreach (var c in text)
        {
            if (inValue) inValue = c != '"';
            else if (inTag) (inTag, inValue) = (c != '>', c == '"');
            else inTag = c == '<';

            if (c == '&') result.Append("&amp;");
            else if (c == '<' && inValue) result.Append("&lt;");
            else if (c is '\t' or '\n' or '\r') _ = inValue ? result.Append($"&#{(int)c};") : result.Append(c);
            else if (c < ' ') result.Append((char)(ControlBase + c));
            else result.Append(c);
        }
        return result.ToString();
    }

    private static string Unescape(Match match) => match.Value switch
    {
        "&amp;" => "&",
        "&lt;" => "<",
        "&gt;" => ">",
        "&quot;" => "'", // Only a name typed in the editor can have one, and it would end the value early in the game.
        "&#x9;" => "\t",
        "&#xA;" => "\n",
        "&#xD;" => "\r",
        var control => ((char)(control[0] - ControlBase)).ToString(),
    };

    [GeneratedRegex("&(amp|lt|gt|quot|#x9|#xA|#xD);|[\uE000-\uE01F]")]
    private static partial Regex Escaped();
}
