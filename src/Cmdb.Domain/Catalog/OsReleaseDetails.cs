namespace Cmdb.Domain.Catalog;

/// <summary>The attributes of an operating system release, as supplied when creating or revising a catalogue entry.</summary>
public sealed record OsReleaseDetails(
    OsFamily Family,
    string Vendor,
    string Name,
    string? Edition,
    string MajorVersion,
    string? MinorVersion,
    DateOnly? EolDate);
