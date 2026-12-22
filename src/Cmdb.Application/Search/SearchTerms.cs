using Cmdb.Domain.Common;
using Cmdb.Domain.Inventory;

namespace Cmdb.Application.Search;

/// <summary>The words of a free-text search, resolved for the search port, and any misspellings that were corrected.</summary>
internal sealed record SearchTerms(IReadOnlyList<IReadOnlyList<string>> Alternatives, IReadOnlyList<SearchCorrection> Corrections)
{
    private static readonly SearchTerms None = new([], []);

    /// <param name="q">What the person typed.</param>
    /// <param name="getValues">Loads every searchable value, for typo tolerance. Called only when there is something to search for.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    public static async Task<SearchTerms> ResolveAsync(
        string? q, Func<CancellationToken, Task<IReadOnlyCollection<string>>> getValues, CancellationToken cancellationToken)
    {
        var terms = (q ?? string.Empty)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (terms.Count > VirtualMachineSearchService.MaxTerms)
        {
            throw new RequestValidationException($"Search for at most {VirtualMachineSearchService.MaxTerms} words at a time.");
        }

        if (terms.Count == 0)
        {
            return None;
        }

        var values = await getValues(cancellationToken).ConfigureAwait(false);
        var resolved = terms.Select(t => Resolve(t, values)).ToList();
        return new SearchTerms(
            resolved.Select(r => r.Alternatives).ToList(),
            terms.Zip(resolved)
                .Where(pair => pair.Second.IsCorrected)
                .Select(pair => new SearchCorrection(pair.First, pair.Second.Alternatives))
                .ToList());
    }

    /// <summary>A URL is searched both as typed (it may be written in a description) and as an endpoint stores it, whichever exist.</summary>
    private static ResolvedTerm Resolve(string term, IReadOnlyCollection<string> values)
    {
        var stored = AsStoredUrl(term);
        var found = new[] { term, stored }
            .Select(t => t.ToUpperInvariant())
            .Distinct(StringComparer.Ordinal)
            .Where(t => values.Any(v => v.ToUpperInvariant().Contains(t, StringComparison.Ordinal)))
            .ToList();
        return found.Count > 0 ? new ResolvedTerm(found[0], found, IsCorrected: false) : FuzzyTermResolver.Resolve(stored, values);
    }

    /// <summary>A URL pasted from a browser may have a trailing slash or query string; endpoints are stored without them.</summary>
    private static string AsStoredUrl(string term)
    {
        if (!term.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !term.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return term;
        }

        try
        {
            return EndpointUrl.Create(term.Split('?', '#')[0]).Value;
        }
        catch (DomainException)
        {
            return term;
        }
    }
}

/// <summary>Limits shared by every paged search.</summary>
internal static class Paging
{
    public static void Validate(int page, int pageSize)
    {
        if (page is < 1 or > VirtualMachineSearchService.MaxPage)
        {
            throw new RequestValidationException($"Page must be between 1 and {VirtualMachineSearchService.MaxPage}.");
        }

        if (pageSize is < 1 or > VirtualMachineSearchService.MaxPageSize)
        {
            throw new RequestValidationException($"Page size must be between 1 and {VirtualMachineSearchService.MaxPageSize}.");
        }
    }
}
