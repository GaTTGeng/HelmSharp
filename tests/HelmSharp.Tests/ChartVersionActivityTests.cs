using System.Diagnostics;
using HelmSharp.Repo;

namespace HelmSharp.Tests;

// ActivityListener subscriptions are process-wide. Isolate these probes from other lookups.
[CollectionDefinition(nameof(ChartVersionActivityCollection), DisableParallelization = true)]
public sealed class ChartVersionActivityCollection;

[Collection(nameof(ChartVersionActivityCollection))]
public sealed class ChartVersionActivityTests
{
    private const string Chart = "fixture-chart";

    [Theory]
    [InlineData(null, false, 1)]
    [InlineData("1.x", false, 1)]
    [InlineData(" 1.0.0 ", true, 0)]
    public void Resolve_ProducesOneInternalSpanAndReturnsTheSameEntry(
        string? constraint, bool exact, int expected)
    {
        var index = CreateIndex();
        using var parent = new Activity("test.parent").SetIdFormat(ActivityIdFormat.W3C).Start();
        var baseline = HelmChartRepository.ResolveChartVersion(index, Chart, constraint, exact);
        using var probe = new Probe();

        var result = HelmChartRepository.ResolveChartVersion(index, Chart, constraint, exact);

        Assert.Same(index.Entries[Chart][expected], result);
        Assert.Same(baseline, result);
        probe.AssertSpan(parent, ActivityStatusCode.Ok);
    }

    [Theory]
    [InlineData("missing-chart", null, false, "not found in repository")]
    [InlineData(Chart, "2.x", false, "version constraint '2.x'")]
    [InlineData(Chart, "1.x", true, "exact version '1.x'")]
    public void Resolve_KeepsLookupDetailsInTheExceptionOnly(
        string chart, string? constraint, bool exact, string expected)
    {
        var index = CreateIndex();
        var baseline = Assert.Throws<InvalidOperationException>(
            () => HelmChartRepository.ResolveChartVersion(index, chart, constraint, exact));
        using var parent = new Activity("test.parent").SetIdFormat(ActivityIdFormat.W3C).Start();
        using var probe = new Probe();

        var error = Assert.Throws<InvalidOperationException>(
            () => HelmChartRepository.ResolveChartVersion(index, chart, constraint, exact));

        Assert.Contains(chart, error.Message);
        Assert.Contains(expected, error.Message);
        Assert.Equal(baseline.Message, error.Message);
        probe.AssertSpan(parent, ActivityStatusCode.Error);
    }

    [Fact]
    public void Resolve_HonorsSamplingAndDoesNotTraceSearchCandidates()
    {
        var index = CreateIndex();
        using var parent = new Activity("test.parent").SetIdFormat(ActivityIdFormat.W3C).Start();
        using (var declined = new Probe(ActivitySamplingResult.None))
        {
            HelmChartRepository.ResolveChartVersion(index, Chart, null);
            Assert.Empty(declined.Started);
            Assert.Empty(declined.Stopped);
            Assert.Same(parent, Activity.Current);
        }

        var propagation = new Probe(ActivitySamplingResult.PropagationData);
        using (propagation)
        {
            Assert.Single(HelmChartRepository.SearchIndex(index, Chart, repositoryName: null));
            Assert.Empty(propagation.Started);
            HelmChartRepository.ResolveChartVersion(index, Chart, null);
            propagation.AssertSpan(parent, ActivityStatusCode.Unset);
        }

        HelmChartRepository.ResolveChartVersion(index, Chart, null);
        Assert.Single(propagation.Stopped);
        Assert.Same(parent, Activity.Current);
    }

    private static HelmRepoIndex CreateIndex() => new()
    {
        Entries =
        {
            [Chart] =
            [
                new() { Name = Chart, Version = "1.0.0" },
                new() { Name = Chart, Version = "1.1.0", Urls = ["fixture/archive.tgz"] },
                new() { Name = Chart, Version = "2.0.0-beta" }
            ]
        }
    };

    private sealed class Probe : IDisposable
    {
        private readonly ActivityListener _listener;
        public List<Activity> Started { get; } = [];
        public List<Activity> Stopped { get; } = [];

        public Probe(ActivitySamplingResult sampling = ActivitySamplingResult.AllDataAndRecorded)
        {
            _listener = new ActivityListener
            {
                ShouldListenTo = source => source.Name == "HelmSharp.Repo",
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => sampling,
                SampleUsingParentId = (ref ActivityCreationOptions<string> _) => sampling,
                ActivityStarted = Started.Add,
                ActivityStopped = Stopped.Add
            };
            ActivitySource.AddActivityListener(_listener);
        }

        public void AssertSpan(Activity parent, ActivityStatusCode status)
        {
            Assert.Same(parent, Activity.Current);
            var span = Assert.Single(Stopped);
            Assert.Same(Assert.Single(Started), span);
            Assert.Equal(parent.TraceId, span.TraceId);
            Assert.Equal(parent.SpanId, span.ParentSpanId);
            Assert.Equal("HelmSharp.Repo", span.Source.Name);
            Assert.Equal("helmsharp.chart.version.resolve", span.OperationName);
            Assert.Equal(span.OperationName, span.DisplayName);
            Assert.Equal(ActivityKind.Internal, span.Kind);
            Assert.Equal(status, span.Status);
            Assert.Null(span.StatusDescription);
            Assert.Empty(span.TagObjects);
            Assert.Empty(span.Events);
            Assert.Empty(span.Links);
            Assert.Empty(span.Baggage);
        }

        public void Dispose() => _listener.Dispose();
    }
}
