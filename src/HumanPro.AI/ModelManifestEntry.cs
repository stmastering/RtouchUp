namespace HumanPro.AI;
/// <summary>Metadata required before a model may be installed or executed.</summary>
public sealed record ModelManifestEntry(string Id,string Version,Uri DownloadUri,long SizeBytes,string Sha256,string License,string Purpose);
