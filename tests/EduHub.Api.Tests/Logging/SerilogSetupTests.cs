using EduHub.Api.Tests.Support;
using Serilog;

namespace EduHub.Api.Tests.Logging;

// ch3c-T1: Serilog is wired into the host, enrichers run, every HTTP request produces one summary event.
public class SerilogSetupTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    public SerilogSetupTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public void Serilog_IsRegisteredInTheHost()
    {
        // UseSerilog registers IDiagnosticContext; the default logger does not.
        Assert.NotNull(_factory.Services.GetService(typeof(IDiagnosticContext)));
    }

    [Fact]
    public async Task EachRequest_WritesOneSummaryEvent_WithEnrichedProperties()
    {
        var client = _factory.CreateClient();
        await client.GetAsync("/api/courses");

        var summary = await _factory.Logs.WaitForAsync(e => CapturingSink.Prop(e, "RequestPath") == "/api/courses"
                                                            && e.MessageTemplate.Text.StartsWith("HTTP"));
        Assert.NotNull(summary);
        Assert.Equal("200", CapturingSink.Prop(summary, "StatusCode"));
        Assert.Equal("EduHub.Api", CapturingSink.Prop(summary, "Application"));   // Enrich.WithProperty
        Assert.False(string.IsNullOrEmpty(CapturingSink.Prop(summary, "MachineName")));   // Enrich.WithMachineName
    }
}
