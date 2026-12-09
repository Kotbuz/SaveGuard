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
        var parsed = BackupArchiveNaming.TryParseArchiveFileName(name, out var created, out var reason);

        var local = new DateTimeOffset(time).ToLocalTime();
        var offset = local.Offset;
        var sign = offset < TimeSpan.Zero ? '-' : '+';
        var absoluteOffset = offset.Duration();
        name.Should().Be(
            $"{local:yyyy-MM-dd_HH-mm-ss}_{sign}{(int)absoluteOffset.TotalHours:00}{absoluteOffset.Minutes:00}_auto.zip");
        parsed.Should().BeTrue();
        created.Should().Be(time);
        reason.Should().Be(BackupReason.Auto);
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

    [Fact]
    public void TryParseArchiveFileName_LegacyNameTreatsTimestampAsUtc()
    {
        var ok = BackupArchiveNaming.TryParseArchiveFileName(
            "2026-12-08_18-30-00_auto.zip", out var created, out _);

        ok.Should().BeTrue();
        created.Should().Be(new DateTime(2026, 12, 8, 18, 30, 0, DateTimeKind.Utc));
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
