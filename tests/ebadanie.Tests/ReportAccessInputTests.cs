using Ebadanie.Features.MindColors;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Ebadanie.Tests;

public sealed class ReportAccessInputTests
{
    private const string Code = "abcdefghijklmnopqrstuvwxyz0123456789ABCDEFG";
    private static readonly Uri Current = new("https://temporary.example.test/app/");
    private const string Public = "https://example.test/app/";
    private static readonly IHostEnvironment Production = new TestEnvironment("Production");

    [Theory]
    [InlineData(Code)]
    [InlineData("  " + Code + "  ")]
    [InlineData("https://example.test/app/mindcolors/report#report=" + Code)]
    [InlineData("https://temporary.example.test/app/mindcolors/report#report=" + Code)]
    public void AcceptsCodeAndLinksFromCurrentOrConfiguredSite(string input)
    {
        Assert.True(ReportAccessInput.TryGetCode(input, Current, Public, Production, out var code));
        Assert.Equal(Code, code);
    }

    [Theory]
    [InlineData("")]
    [InlineData("https://evil.example.test/app/mindcolors/report#report=" + Code)]
    [InlineData("https://example.test.evil.test/app/mindcolors/report#report=" + Code)]
    [InlineData("https://user@example.test/app/mindcolors/report#report=" + Code)]
    [InlineData("https://example.test:444/app/mindcolors/report#report=" + Code)]
    [InlineData("http://example.test/app/mindcolors/report#report=" + Code)]
    [InlineData("https://example.test/app/mindcolors/report/open#report=" + Code)]
    [InlineData("https://example.test/app/mindcolors/report?x=1#report=" + Code)]
    [InlineData("https://example.test/app/mindcolors/report#other=" + Code)]
    [InlineData("https://example.test/app/mindcolors/report#report=" + Code + "&extra=1")]
    [InlineData("https://example.test/app/mindcolors/report#report=short")]
    [InlineData("https://example.test/app/mindcolors/report#report=" + Code + "%20")]
    public void RejectsForeignOrMalformedInput(string input)
    {
        Assert.False(ReportAccessInput.TryGetCode(input, Current, Public, Production, out var code));
        Assert.Empty(code);
    }

    [Fact]
    public void DevelopmentAcceptsLocalHttpLinkAndRejectsOversizedInput()
    {
        var development = new TestEnvironment("Development");
        var local = new Uri("http://localhost:5000/");
        Assert.True(ReportAccessInput.TryGetCode(
            $"http://localhost:5000/mindcolors/report#report={Code}", local, null, development, out var code));
        Assert.Equal(Code, code);
        Assert.False(ReportAccessInput.TryGetCode(new string('x', 2049), local, null, development, out _));
    }

    [Fact]
    public void CanonicalSiteAcceptsLegacyWwwReportLinksOnly()
    {
        var canonical = new Uri("https://ebadanie.com/");
        var www = $"https://www.ebadanie.com/mindcolors/report#report={Code}";
        Assert.True(ReportAccessInput.TryGetCode(www, canonical, null, Production, out var code));
        Assert.Equal(Code, code);
        Assert.False(ReportAccessInput.TryGetCode(www, Current, Public, Production, out _));
        Assert.False(ReportAccessInput.TryGetCode(
            $"https://www.ebadanie.com.evil.test/mindcolors/report#report={Code}", canonical, null, Production, out _));
        Assert.False(ReportAccessInput.TryGetCode(
            $"http://www.ebadanie.com/mindcolors/report#report={Code}", canonical, null, Production, out _));
    }

    private sealed class TestEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "ebadanie.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
