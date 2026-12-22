using System.Text.Json.Serialization;

namespace MyLauncher2.Models;

/// <summary>
/// 大分類定義を表します。
/// </summary>
public sealed class CommandMajorCategory
{
    /// <summary>
    /// 大分類ID。
    /// </summary>
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// 大分類表示名。
    /// </summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}

/// <summary>
/// 小分類定義を表します。
/// </summary>
public sealed class CommandMinorCategory
{
    /// <summary>
    /// 小分類ID。
    /// </summary>
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// 親の大分類ID。
    /// </summary>
    [JsonPropertyName("majorCategoryId")]
    public string MajorCategoryId { get; set; } = string.Empty;

    /// <summary>
    /// 小分類表示名。
    /// </summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}
