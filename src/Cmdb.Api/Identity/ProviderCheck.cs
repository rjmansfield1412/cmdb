using Microsoft.AspNetCore.Authentication.OpenIdConnect;

namespace Cmdb.Api.Identity;

/// <summary>
/// Asks whether the identity provider is there before a browser is sent to it. Its addresses are remembered for hours,
/// so in an outage the browser would otherwise get a page that never loads, with nothing to explain why. Everyone
/// shares one answer for a few seconds, because anyone can start a sign-in and must not be able to flood the provider.
/// </summary>
internal sealed class ProviderCheck(TimeProvider clock)
{
    private static readonly TimeSpan Fresh = TimeSpan.FromSeconds(5);

    private readonly Lock _lock = new();
    private Task? _last;
    private long _askedAt;

    /// <summary>Returns when the provider has answered, or throws why it didn't.</summary>
    public Task EnsureAvailableAsync(OpenIdConnectOptions options)
    {
        lock (_lock)
        {
            if (_last is null || (_last.IsCompleted && clock.GetElapsedTime(_askedAt) >= Fresh))
            {
                _askedAt = clock.GetTimestamp();
                _last = AskAsync(options);
            }

            return _last;
        }
    }

    /// <summary>Not tied to one person's request, because others may be waiting for the same answer.</summary>
    private static async Task AskAsync(OpenIdConnectOptions options)
    {
        using var answer = await options.Backchannel.GetAsync(new Uri(options.MetadataAddress!), HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
        answer.EnsureSuccessStatusCode();
    }
}
