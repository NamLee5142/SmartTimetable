using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using SmartTimetable.Infrastructure.Import;

namespace SmartTimetable.IntegrationTests;

public sealed class ImportTests : SchoolDataTestBase
{
    [Fact]
    public async Task The_template_can_be_downloaded()
    {
        using var response = await Manager.GetAsync("/api/imports/template");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("SmartTimetable-nhap-du-lieu.xlsx", response.Content.Headers.ContentDisposition!.FileName);
        using var file = new MemoryStream(await response.Content.ReadAsByteArrayAsync());
        Assert.Empty(new ImportFileReader(NullLogger<ImportFileReader>.Instance).Read(file).Errors);
    }
}
