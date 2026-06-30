namespace ROMerator.Core.Collection;

public sealed class CollectionCompareOptions
{
    public bool HideContainerMatches { get; init; }

    public bool HideInnerMatches { get; init; }

    public bool HideNameAndSizeMatches { get; init; }

    public bool HideMatchesOnRightOnly { get; init; }

    public bool IncludeMissing { get; init; }

    public string? SearchText { get; init; }
}
