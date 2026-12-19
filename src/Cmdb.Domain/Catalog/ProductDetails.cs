namespace Cmdb.Domain.Catalog;

/// <summary>The attributes of a software product, as supplied when creating or revising a catalogue entry.</summary>
public sealed record ProductDetails(string? Vendor, string Name, ProductType Type);
