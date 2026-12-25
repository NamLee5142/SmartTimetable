using SmartTimetable.Infrastructure.Storage;

namespace SmartTimetable.UnitTests;

public class DataPathsTests
{
    private static readonly string BasePath = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "app"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Empty_setting_uses_the_shared_application_data_folder(string? configured)
    {
        var shared = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);

        var paths = DataPaths.Resolve(configured, BasePath);

        Assert.Equal(Path.Combine(shared, "SmartTimetable"), paths.Root);
        Assert.Equal(Path.Combine(paths.Root, "logs"), paths.Logs);
    }

    [Fact]
    public void Relative_setting_starts_at_the_base_path() =>
        Assert.Equal(Path.Combine(BasePath, "data"), DataPaths.Resolve("data", BasePath).Root);

    [Fact]
    public void Absolute_setting_is_used_as_is()
    {
        var absolute = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "elsewhere"));

        Assert.Equal(absolute, DataPaths.Resolve(absolute, BasePath).Root);
    }
}
