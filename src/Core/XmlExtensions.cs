using System.Globalization;
using System.Xml.Linq;

namespace SpaceHavenEditor.Core;

internal static class XmlExtensions
{
    public static int Int(this XElement element, string attribute) =>
        int.TryParse((string?)element.Attribute(attribute), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;

    public static double Number(this XElement element, string attribute) =>
        double.TryParse((string?)element.Attribute(attribute), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0;

    public static void RemoveWithIndent(this XElement element)
    {
        if (element.PreviousNode is XText indent && string.IsNullOrWhiteSpace(indent.Value)) indent.Remove();
        element.Remove();
    }

    public static void AddWithIndent(this XElement parent, XElement child)
    {
        if (parent.Elements().LastOrDefault() is { } last)
        {
            last.AddAfterSelf(last.PreviousNode is XText indent ? new XText(indent.Value) : null, child);
            return;
        }
        parent.RemoveNodes();
        parent.Add(child);
    }
}
