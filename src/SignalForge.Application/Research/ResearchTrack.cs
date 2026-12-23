namespace SignalForge.Application.Research;

public sealed record ResearchTrack(
    string Name,
    string Purpose,
    string Evidence,
    string Limitations,
    Uri SourceUrl);
