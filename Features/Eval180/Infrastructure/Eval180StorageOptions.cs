#nullable enable

namespace Ebadanie.Features.Eval180.Infrastructure;

public sealed class Eval180StorageOptions
{
    public const string SectionName = "Eval180";
    public const string SessionInMemoryMode = "SessionInMemory";
    public const string SqlServerMode = "SqlServer";

    public string StorageMode { get; set; } = SessionInMemoryMode;
    public string? ConnectionString { get; set; }
    public string SeedDataPath { get; set; } = string.Empty;
}
