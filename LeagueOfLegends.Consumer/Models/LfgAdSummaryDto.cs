namespace LeagueOfLegends.Consumer.Models;

public sealed class LfgAdSummaryDto
{
    public Guid PublicId { get; init; }
    public string Kind { get; init; } = "";
    public string Body { get; init; } = "";
    public DateTime CreationDate { get; init; }
    public DateTime ExpiresAt { get; init; }

    /// <summary>
    /// Taken off by a moderator: the chats keep its place, without its text or its author.
    /// </summary>
    public bool IsDeleted { get; init; }
    public Guid PlayerPublicId { get; init; }
    public Guid PlatformUserPublicId { get; init; }
    public string SenderNickname { get; init; } = "";
    public string SenderDiscriminator { get; init; } = "";
    public string SenderAvatarUrl { get; init; } = "";
    public string? RegionCode { get; init; }
    public string? LaneCode { get; init; }
    public Guid? TeamPublicId { get; init; }
    public string? TeamName { get; init; }
    public string? TeamDiscriminator { get; init; }
    public string? TeamTag { get; init; }
}
