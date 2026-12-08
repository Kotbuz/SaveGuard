using FluentAssertions;
using SaveGuard.Core.Models;
using SaveGuard.Infrastructure.Archiving;
using Xunit;

namespace SaveGuard.Tests.Archiving;

public sealed class BackupArchiveNamingTests
{
    [Fact]
    public void BuildArchiveFileName_FormatsTimestampAndReason()
    {
        var time = new DateTime(2026, 12, 8, 18, 30, 0, DateTimeKind.Utc);

        var name = BackupArchiveNaming.BuildArchiveFileName(time, BackupReason.Auto);

        name.Should().Be("2026-12-08_18-30-00_auto.zip");
    }

    [Theory]
    [InlineData("2026-12-08_18-30-00_auto.zip", BackupReason.Auto)]
    [InlineData("2026-01-02_03-04-05_manual.zip", BackupReason.Manual)]
    [InlineData("2026-06-07_08-09-10_prerestore.zip", BackupReason.PreRestore)]
    public void TryParseArchiveFileName_RoundTrips(string fileName, BackupReason expectedReason)
    {
        var ok = BackupArchiveNaming.TryParseArchiveFileName(fileName, out var created, out var reason);

        ok.Should().BeTrue();
        reason.Should().Be(expectedReason);
        created.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Theory]
    [InlineData("quick.zip")]
    [InlineData("not-a-backup.zip")]
    [InlineData("random.txt")]
    [InlineData("2026-12-08_18-30-00.zip")]
    public void TryParseArchiveFileName_RejectsInvalidNames(string fileName)
    {
        var ok = BackupArchiveNaming.TryParseArchiveFileName(fileName, out _, out _);

        ok.Should().BeFalse();
    }

    [Fact]
    public void IsQuickArchive_DetectsQuickFile()
    {
        BackupArchiveNaming.IsQuickArchive("quick.zip").Should().BeTrue();
        BackupArchiveNaming.IsQuickArchive("QUICK.ZIP").Should().BeTrue();
        BackupArchiveNaming.IsQuickArchive("2026-12-08_18-30-00_auto.zip").Should().BeFalse();
    }
}
