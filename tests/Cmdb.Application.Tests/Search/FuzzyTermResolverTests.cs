using Cmdb.Application.Search;

namespace Cmdb.Application.Tests.Search;

public class FuzzyTermResolverTests
{
    private static readonly string[] Values =
    [
        "web-01", "redis-cache-01", "Elasticsearch", "Redis", "Apache Tomcat", "Red Hat Enterprise Linux", "Platform team", "2019 CU12",
    ];

    [Fact]
    public void A_term_that_matches_exactly_is_not_widened()
    {
        var result = FuzzyTermResolver.Resolve("redis", Values);

        Assert.False(result.IsCorrected);
        Assert.Equal(["REDIS"], result.Alternatives);
    }

    [Fact]
    public void A_partial_term_counts_as_an_exact_match()
    {
        var result = FuzzyTermResolver.Resolve("elastic", Values);

        Assert.False(result.IsCorrected);
        Assert.Equal(["ELASTIC"], result.Alternatives);
    }

    [Fact]
    public void A_misspelt_long_term_finds_words_within_two_edits()
    {
        var result = FuzzyTermResolver.Resolve("elastcsearh", Values);

        Assert.True(result.IsCorrected);
        Assert.Equal(["ELASTICSEARCH"], result.Alternatives);
    }

    [Fact]
    public void A_medium_term_allows_one_edit_only()
    {
        Assert.Equal(["TOMCAT"], FuzzyTermResolver.Resolve("tomact", Values).Alternatives);
        Assert.False(FuzzyTermResolver.Resolve("tmact", Values).IsCorrected);
    }

    [Fact]
    public void A_transposition_counts_as_one_edit()
    {
        Assert.Equal(1, FuzzyTermResolver.Distance("REIDS", "REDIS", 2));
        Assert.Equal(["REDIS"], FuzzyTermResolver.Resolve("reids", Values).Alternatives);
    }

    [Fact]
    public void Short_terms_must_match_exactly()
    {
        var result = FuzzyTermResolver.Resolve("rdx", Values);

        Assert.False(result.IsCorrected);
        Assert.Equal(["RDX"], result.Alternatives);
    }

    [Fact]
    public void Values_are_split_into_words_on_separators()
    {
        Assert.Equal(["CACHE"], FuzzyTermResolver.Resolve("cahce", Values).Alternatives);
    }

    [Fact]
    public void A_term_with_no_close_word_is_kept_as_it_is()
    {
        var result = FuzzyTermResolver.Resolve("kubernetes", Values);

        Assert.False(result.IsCorrected);
        Assert.Equal(["KUBERNETES"], result.Alternatives);
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(4, 1)]
    [InlineData(7, 1)]
    [InlineData(8, 2)]
    public void Allowed_distance_depends_on_term_length(int length, int expected) =>
        Assert.Equal(expected, FuzzyTermResolver.MaxDistanceFor(length));

    [Fact]
    public void Distance_stops_early_above_the_limit() =>
        Assert.True(FuzzyTermResolver.Distance("ABCDEFGH", "ZYXWVUTS", 2) > 2);

    [Fact]
    public void Look_alikes_are_capped()
    {
        var values = Enumerable.Range('A', 26).Where(c => c != 'Q').Select(c => $"word{(char)c}").ToList();

        var result = FuzzyTermResolver.Resolve("wordq", values);

        Assert.True(result.IsCorrected);
        Assert.Equal(FuzzyTermResolver.MaxAlternatives, result.Alternatives.Count);
    }
}
