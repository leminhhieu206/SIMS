namespace SIMS.Infrastructure.Csv;

// Strategy: the caller selects an ordering without implementing its algorithm.
public interface ICsvSortStrategy
{
    void Sort(List<CsvStudent> results);
}

public sealed class OriginalOrderSortStrategy : ICsvSortStrategy
{
    public void Sort(List<CsvStudent> results) { } // Preserve source order.
}

public sealed class MergeSortStrategy(bool byName, bool descending) : ICsvSortStrategy
{
    public void Sort(List<CsvStudent> results)
    {
        if (results.Count < 2) return;
        var buffer = new CsvStudent[results.Count];
        MergeSort(0, results.Count);

        void MergeSort(int start, int end)
        {
            if (end - start < 2) return;
            int mid = start + (end - start) / 2;
            MergeSort(start, mid);
            MergeSort(mid, end);
            int left = start, right = mid;
            for (int dest = start; dest < end; dest++)
            {
                bool takeLeft = right == end || (left < mid && ComesFirst(results[left], results[right]));
                buffer[dest] = takeLeft ? results[left++] : results[right++];
            }
            for (int i = start; i < end; i++) results[i] = buffer[i];
        }

        bool ComesFirst(CsvStudent left, CsvStudent right)
        {
            int cmp = StringComparer.OrdinalIgnoreCase.Compare(
                byName ? left.FullName : left.StudentId, byName ? right.FullName : right.StudentId);
            return descending ? cmp >= 0 : cmp <= 0;
        }
    }
}

// Small result sets benefit from a simple, stable, in-place insertion sort.
public sealed class InsertionSortStrategy(bool byName, bool descending) : ICsvSortStrategy
{
    public void Sort(List<CsvStudent> results)
    {
        for (int i = 1; i < results.Count; i++)
        {
            var item = results[i];
            int j = i - 1;
            while (j >= 0 && ComesAfter(results[j], item))
            {
                results[j + 1] = results[j];
                j--;
            }
            results[j + 1] = item;
        }
    }

    private bool ComesAfter(CsvStudent left, CsvStudent right)
    {
        int cmp = StringComparer.OrdinalIgnoreCase.Compare(
            byName ? left.FullName : left.StudentId, byName ? right.FullName : right.StudentId);
        return descending ? cmp < 0 : cmp > 0;
    }
}

public static class CsvSortStrategies
{
    public const int SmallResultThreshold = 32;

    public static ICsvSortStrategy ForOrder(string? order, int count)
    {
        if (order is not ("id" or "id-desc" or "name" or "name-desc"))
            return new OriginalOrderSortStrategy();
        bool byName = order.StartsWith("name", StringComparison.Ordinal);
        bool descending = order.EndsWith("-desc", StringComparison.Ordinal);
        return count <= SmallResultThreshold
            ? new InsertionSortStrategy(byName, descending)
            : new MergeSortStrategy(byName, descending);
    }
}
