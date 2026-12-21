namespace Cmdb.Application.Search;

/// <summary>One search term and the upper-case strings a VM may contain to match it.</summary>
/// <param name="Term">The term as typed, upper-cased.</param>
/// <param name="Alternatives">The term itself when it matches exactly, otherwise the close words found; never empty.</param>
/// <param name="IsCorrected">True when <paramref name="Alternatives"/> are look-alikes rather than the term itself.</param>
public sealed record ResolvedTerm(string Term, IReadOnlyList<string> Alternatives, bool IsCorrected);

/// <summary>
/// Typo tolerance for search. A term that appears in any searchable value is used as it is. A term
/// that doesn't is replaced by the words within a small edit distance: none for 1 to 3 characters,
/// 1 for 4 to 7 and 2 for 8 or more. A term with no close word is kept, so it simply matches nothing.
/// </summary>
public static class FuzzyTermResolver
{
    /// <summary>At most this many look-alikes per term, closest first, so one vague term can't blow up the query.</summary>
    public const int MaxAlternatives = 20;

    private static readonly char[] WordSeparators = [' ', '\t', '-', '_', '.', '/', '\\', ':', ',', ';', '(', ')', '[', ']', '@', '+', '='];

    /// <param name="term">A single search term.</param>
    /// <param name="values">Every searchable value in the CMDB (names, products, versions...), in any case.</param>
    public static ResolvedTerm Resolve(string term, IReadOnlyCollection<string> values)
    {
        ArgumentNullException.ThrowIfNull(term);
        ArgumentNullException.ThrowIfNull(values);

        var upper = term.ToUpperInvariant();
        var upperValues = values.Select(v => v.ToUpperInvariant()).ToList();
        if (upperValues.Any(v => v.Contains(upper, StringComparison.Ordinal)))
        {
            return new ResolvedTerm(upper, [upper], IsCorrected: false);
        }

        var maxDistance = MaxDistanceFor(upper.Length);
        if (maxDistance == 0)
        {
            return new ResolvedTerm(upper, [upper], IsCorrected: false);
        }

        var candidates = upperValues
            .SelectMany(v => v.Split(WordSeparators, StringSplitOptions.RemoveEmptyEntries).Append(v))
            .Distinct(StringComparer.Ordinal);

        var matches = candidates
            .Where(c => Math.Abs(c.Length - upper.Length) <= maxDistance)
            .Select(c => (Word: c, Distance: Distance(upper, c, maxDistance)))
            .Where(c => c.Distance <= maxDistance)
            .OrderBy(c => c.Distance)
            .ThenBy(c => c.Word, StringComparer.Ordinal)
            .Take(MaxAlternatives)
            .Select(c => c.Word)
            .ToList();

        return matches.Count == 0
            ? new ResolvedTerm(upper, [upper], IsCorrected: false)
            : new ResolvedTerm(upper, matches, IsCorrected: true);
    }

    /// <summary>How many edits a term of this length may be off by.</summary>
    public static int MaxDistanceFor(int length) => length switch
    {
        < 4 => 0,
        < 8 => 1,
        _ => 2,
    };

    /// <summary>
    /// Optimal string alignment distance (Levenshtein plus adjacent transpositions), stopping early once
    /// every path exceeds <paramref name="limit"/>; then any value above the limit is returned.
    /// </summary>
    public static int Distance(string a, string b, int limit)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);

        var previousPrevious = new int[b.Length + 1];
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
        {
            previous[j] = j;
        }

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            var rowMin = current[0];
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                var value = Math.Min(Math.Min(previous[j] + 1, current[j - 1] + 1), previous[j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                {
                    value = Math.Min(value, previousPrevious[j - 2] + 1);
                }

                current[j] = value;
                rowMin = Math.Min(rowMin, value);
            }

            if (rowMin > limit)
            {
                return limit + 1;
            }

            (previousPrevious, previous, current) = (previous, current, previousPrevious);
        }

        return previous[b.Length];
    }
}
