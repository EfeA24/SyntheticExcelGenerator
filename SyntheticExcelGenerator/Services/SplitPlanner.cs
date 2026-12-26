using SyntheticExcelGenerator.Models;

namespace SyntheticExcelGenerator.Services;

public sealed class SplitPlanner
{
    private static readonly string[] Names = ["train", "validation", "test"];

    // Largest remainders keep both the total and small, non-divisible batches exact.
    private static int[] Allocate(int count, int[] weights, bool reserve = false)
    {
        var total = weights.Sum();
        var result = weights.Select(w => count * w / total).ToArray();
        foreach (int i in Enumerable.Range(0, weights.Length)
                     .OrderByDescending(i => count * weights[i] % total).Take(count - result.Sum()))
            result[i]++;
        if (reserve)
        {
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i] == 0 || result[i] > 0) continue;
                int donor = Array.IndexOf(result, result.Max());
                if (result[donor] < 2) throw new InvalidOperationException("Bölümler için yeterli aile veya müşteri yok.");
                result[donor]--;
                result[i]++;
            }
        }
        return result;
    }

    public string[] CustomerSplits(GeneratorSettings settings)
    {
        if (settings.Preview) return Enumerable.Repeat("preview", settings.CustomerCount).ToArray();
        var counts = Allocate(settings.CustomerCount, settings.Ratios, true);
        var splits = Names.SelectMany((name, i) => Enumerable.Repeat(name, counts[i])).ToArray();
        new Random(settings.Seed).Shuffle(splits);
        return splits;
    }

    public DocumentPlan[] Plan(GeneratorSettings settings)
    {
        if (settings.Preview)
        {
            var layout = settings.Layout == LayoutKind.Mixed ? LayoutKind.Standard : settings.Layout;
            return [new(1, "preview", layout, 1, settings.Seed)];
        }
        LayoutKind[] layouts = settings.Layout == LayoutKind.Mixed
            ? [LayoutKind.Standard, LayoutKind.Vertical, LayoutKind.Irregular, LayoutKind.MultiTable]
            : [settings.Layout];
        int[] sizes = layouts.Length == 1 ? [settings.Count] : Allocate(settings.Count, [4, 2, 2, 2]);
        var remaining = Allocate(settings.Count, settings.Ratios);
        var families = Allocate(10, settings.Ratios, true);
        var documents = new List<DocumentPlan>(settings.Count);
        for (int l = 0; l < layouts.Length; l++)
        {
            if (sizes[l] == 0) continue;
            var quotas = Allocate(sizes[l], remaining);
            int start = 1;
            for (int s = 0; s < Names.Length; s++)
            {
                for (int j = 0; j < quotas[s]; j++)
                {
                    int n = documents.Count + 1;
                    int seed = unchecked(settings.Seed * 1000003 + s * 100003 + n * 7919);
                    documents.Add(new(n, Names[s], layouts[l], start + j % families[s], seed));
                }
                remaining[s] -= quotas[s];
                start += families[s];
            }
        }
        return documents.ToArray();
    }
}
