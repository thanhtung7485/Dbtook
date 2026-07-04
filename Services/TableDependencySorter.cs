using SqlTableCleaner.Models;

namespace SqlTableCleaner.Services;

public sealed class TableDependencySorter
{
    public IReadOnlyList<TableInfo> SortForDelete(IReadOnlyList<TableInfo> selectedTables, IReadOnlyList<ForeignKeyRelation> relations)
    {
        var selectedByName = selectedTables.ToDictionary(table => table.FullName, StringComparer.OrdinalIgnoreCase);
        var outgoing = selectedTables.ToDictionary(table => table.FullName, _ => new HashSet<string>(StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase);
        var incomingCount = selectedTables.ToDictionary(table => table.FullName, _ => 0, StringComparer.OrdinalIgnoreCase);

        foreach (var relation in relations)
        {
            if (!selectedByName.ContainsKey(relation.ChildFullName) || !selectedByName.ContainsKey(relation.ParentFullName))
            {
                continue;
            }

            if (outgoing[relation.ChildFullName].Add(relation.ParentFullName))
            {
                incomingCount[relation.ParentFullName]++;
            }
        }

        var queue = new Queue<string>(incomingCount.Where(item => item.Value == 0).Select(item => item.Key).OrderBy(name => name));
        var orderedNames = new List<string>();

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            orderedNames.Add(current);

            foreach (var parent in outgoing[current].OrderBy(name => name))
            {
                incomingCount[parent]--;
                if (incomingCount[parent] == 0)
                {
                    queue.Enqueue(parent);
                }
            }
        }

        if (orderedNames.Count != selectedTables.Count)
        {
            var remaining = selectedTables
                .Select(table => table.FullName)
                .Except(orderedNames, StringComparer.OrdinalIgnoreCase)
                .OrderBy(name => name);
            orderedNames.AddRange(remaining);
        }

        return orderedNames.Select(name => selectedByName[name]).ToList();
    }
}
