using System.Xml.Linq;

namespace SpaceHavenEditor.Core;

internal static class StockWriter
{
    /// <summary>Safe to repeat, so a save that failed on a locked or full disk can be tried again.</summary>
    public static void Apply(Container container, Stock stock)
    {
        if (stock.Element is { } element)
        {
            // The game drops an entry once it is empty and nobody is heading to it.
            if (stock.Count == 0 && stock is { OnTheWayIn: 0, Reserved: 0 })
            {
                element.RemoveWithIndent();
                stock.Element = null;
            }
            else element.SetAttributeValue("inStorage", stock.Count);
        }
        else if (stock.Count > 0)
        {
            stock.Element = new XElement("s",
                new XAttribute("elementaryId", stock.ItemId),
                new XAttribute("inStorage", stock.Count),
                new XAttribute("onTheWayIn", 0),
                new XAttribute("onTheWayOut", 0));
            container.Inventory.AddWithIndent(stock.Element);
        }

        for (var list = 0; list < Stock.RecordLists.Length; list++)
            WriteRecords(container.Holder, Stock.RecordLists[list], stock.ItemId, stock.RecordsIn(list));
    }

    private static void WriteRecords(XElement holder, string listName, int itemId, IReadOnlyList<XElement> wanted)
    {
        var records = Stock.FindRecords(holder, listName, itemId);
        if ((records?.Elements("i") ?? []).SequenceEqual(wanted)) return;

        if (records is null)
        {
            if (holder.Element(listName) is not { } list) holder.AddWithIndent(list = new XElement(listName));
            list.AddWithIndent(records = new XElement("arr", new XAttribute("key", itemId)));
        }
        foreach (var extra in records.Elements("i").Except(wanted).ToList()) extra.RemoveWithIndent();
        foreach (var record in wanted.Where(r => r.Parent != records).ToList()) records.AddWithIndent(record);

        if (records.HasElements) return;
        var emptied = records.Parent!;
        records.RemoveWithIndent();
        if (!emptied.HasElements) emptied.RemoveWithIndent();
    }
}
