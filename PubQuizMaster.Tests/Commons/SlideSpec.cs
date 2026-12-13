namespace PubQuizMaster.Tests.Commons;

/// <summary>A slide of a test deck: its name and the names of its text shapes.</summary>
public sealed record SlideSpec(
    string Name,
    string[] Shapes,
    string? Section = null);
