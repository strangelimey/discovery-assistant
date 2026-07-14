namespace Discovery.Core;

/// <summary>
/// The unit of legal work everything else hangs off - "the Enron
/// litigation", "the Raptor investigation". A matter owns its corpus, and
/// NOTHING crosses matter boundaries: not retrieval, not agent memory, not
/// citations. That isolation is a tested invariant from M5 onward.
/// </summary>
public sealed record Matter
{
	public required Guid Id { get; init; }
	public required string Name { get; init; }
	public DateTimeOffset CreatedAt { get; init; }
}
