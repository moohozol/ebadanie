#nullable enable

namespace Ebadanie.Features.Eval360.Infrastructure;

public sealed class Eval360StorageOptions
{
    public const string SectionName = "Eval360";
    public const string SessionInMemoryMode = "SessionInMemory";
    public const string SqlServerMode = "SqlServer";

    public string StorageMode { get; set; } = SessionInMemoryMode;
    public string? ConnectionString { get; set; }
    public string SeedDataPath { get; set; } = string.Empty;
}
