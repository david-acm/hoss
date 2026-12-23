namespace Hoss.Keys;

/// <summary>One ASP.NET Core Data Protection key as stored (a Polecat document): its name (<c>key-{guid}</c>) and its XML.</summary>
public sealed record ProtectionKey(string Id, string Xml);
