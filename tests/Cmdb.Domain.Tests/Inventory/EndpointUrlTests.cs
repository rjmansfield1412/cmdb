using Cmdb.Domain.Common;
using Cmdb.Domain.Inventory;

namespace Cmdb.Domain.Tests.Inventory;

public class EndpointUrlTests
{
    [Theory]
    [InlineData("https://DTA.EU.example.com", "https://dta.eu.example.com")]
    [InlineData("HTTPS://dta.eu.example.com/", "https://dta.eu.example.com")]
    [InlineData("https://dta.eu.example.com:443/orders/", "https://dta.eu.example.com/orders")]
    [InlineData("http://orders:80", "http://orders")]
    [InlineData("  http://orders:8080/api  ", "http://orders:8080/api")]
    [InlineData("https://dta.eu.example.com./orders", "https://dta.eu.example.com/orders")]
    [InlineData("https://[::1]:8443/x", "https://[::1]:8443/x")]
    [InlineData("https://api.internal/José", "https://api.internal/Jos%C3%A9")]
    [InlineData("https://api.internal/x%2fy", "https://api.internal/x%2Fy")]
    public void Equivalent_urls_have_one_form(string typed, string expected) =>
        Assert.Equal(expected, EndpointUrl.Create(typed).Value);

    [Theory]
    [InlineData("https://api.internal/orders", "https://api.internal/billing")]
    [InlineData("https://api.internal/orders", "https://api.internal/Orders")]
    [InlineData("https://api.internal", "http://api.internal")]
    [InlineData("https://api.internal", "https://api.internal:8443")]
    public void Scheme_port_and_path_tell_urls_apart(string first, string second) =>
        Assert.NotEqual(EndpointUrl.Create(first), EndpointUrl.Create(second));

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("dta.eu.example.com")]
    [InlineData("/orders")]
    [InlineData("ftp://files.example.com")]
    [InlineData("https://")]
    [InlineData("https://user:secret@dta.example.com")]
    [InlineData("https://user@dta.example.com")]
    [InlineData("https://dta.example.com/?token=1")]
    [InlineData("https://dta.example.com/?")]
    [InlineData("https://dta.example.com/#top")]
    [InlineData("https://dta.example.com/a\tb")]
    [InlineData("https://\u200d.com/x")]
    public void Anything_else_is_refused(string? value) =>
        Assert.Throws<DomainException>(() => EndpointUrl.Create(value));

    [Fact]
    public void Length_is_limited_after_encoding()
    {
        Assert.Throws<DomainException>(() => EndpointUrl.Create("https://a.example/" + new string('x', EndpointUrl.MaxLength)));
        Assert.Throws<DomainException>(() => EndpointUrl.Create("https://a.example/" + new string('é', EndpointUrl.MaxLength / 3)));
    }
}

public class ExternalDomainTests
{
    [Theory]
    [InlineData("EU.Example.com", "eu.example.com")]
    [InlineData(" eu.example.com. ", "eu.example.com")]
    public void Ignores_case_and_a_trailing_dot(string typed, string expected) =>
        Assert.Equal(expected, ExternalDomain.Create(typed).Value);

    [Theory]
    [InlineData("")]
    [InlineData("com")]
    [InlineData("https://eu.example.com")]
    [InlineData("eu.example.com/path")]
    [InlineData("eu.example.com:443")]
    [InlineData("10.0.0.1")]
    [InlineData("eu example.com")]
    [InlineData("\u200d.com")]
    public void Only_a_host_name_with_a_dot_is_accepted(string value) =>
        Assert.Throws<DomainException>(() => ExternalDomain.Create(value));

    [Theory]
    [InlineData("https://eu.example.com", true)]
    [InlineData("https://DTA.eu.example.com/login", true)]
    [InlineData("https://noteu.example.com", false)]
    [InlineData("https://example.com", false)]
    [InlineData("https://eu.example.com.evil.test", false)]
    public void Covers_itself_and_the_names_below_it(string url, bool expected) =>
        Assert.Equal(expected, ExternalDomain.Create("eu.example.com").Covers(EndpointUrl.Create(url)));
}
