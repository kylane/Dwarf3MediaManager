namespace Dwarf3MediaManager.App.ViewModels;

public enum SortOption
{
    DateNewest,
    DateOldest,
    RatingHighToLow,
    TargetAToZ,
}

public record SortOptionItem(SortOption Value, string Label)
{
    public static readonly SortOptionItem[] WithRating =
    [
        new(SortOption.DateNewest, "Date (newest)"),
        new(SortOption.DateOldest, "Date (oldest)"),
        new(SortOption.RatingHighToLow, "Rating (high to low)"),
        new(SortOption.TargetAToZ, "Target (A–Z)"),
    ];

    public static readonly SortOptionItem[] WithoutRating =
    [
        new(SortOption.DateNewest, "Date (newest)"),
        new(SortOption.DateOldest, "Date (oldest)"),
        new(SortOption.TargetAToZ, "Target (A–Z)"),
    ];
}
