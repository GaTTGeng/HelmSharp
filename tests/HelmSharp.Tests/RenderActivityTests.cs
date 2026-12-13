using System.Diagnostics;
using HelmSharp.Chart;
using HelmSharp.Engine;

namespace HelmSharp.Tests;

// ActivityListener subscriptions are process-wide. Do not observe another test's renders.
[CollectionDefinition(nameof(RenderActivityCollection), DisableParallelization = true)]
public sealed class RenderActivityCollection;

[Collection(nameof(RenderActivityCollection))]
public sealed class RenderActivityTests
{
    private const string Template = "data: {{ .Release.Name }}/{{ .Release.Namespace }}/{{ .Values.fixtureKey }}";

    [Fact]
    public void Render_CreatesOneInternalSpanForAllManifestsAndRestoresTheParent()
    {
        var baseline = CreateRenderer(Template).Render();
        using var parent = new Activity("test.parent").SetIdFormat(ActivityIdFormat.W3C).Start();
        using var probe = new Probe();
        var renderer = CreateRenderer(Template);

        Assert.Equal("fixture-notes", renderer.RenderNotes());
        Assert.Empty(probe.Started);
        var output = renderer.Render();

        Assert.Equal(baseline, output);
        Assert.Contains("fixture-release/fixture-namespace/fixture-value", output);
        Assert.Contains("second-manifest", output);
        probe.AssertSpan(parent, ActivityStatusCode.Ok);
    }

    [Theory]
    [InlineData("{{ fail .Values.fixtureKey }}", "fixture-value")]
    [InlineData("{{ missingFixtureFunction . }}", "private-entry.yaml")]
    public void Render_MarksImmediateAndCollectedFailuresWithoutRecordingExceptions(string template, string marker)
    {
        var baseline = Assert.Throws<InvalidOperationException>(() => CreateRenderer(template).Render());
        using var parent = new Activity("test.parent").SetIdFormat(ActivityIdFormat.W3C).Start();
        using var probe = new Probe();

        var error = Assert.Throws<InvalidOperationException>(() => CreateRenderer(template).Render());

        Assert.Contains(marker, error.Message);
        Assert.Equal(baseline.Message, error.Message);
        Assert.Equal(baseline.InnerException?.GetType(), error.InnerException?.GetType());
        probe.AssertSpan(parent, ActivityStatusCode.Error);
    }

    [Fact]
    public void Render_RespectsSamplingAndListenerLifetime()
    {
        using var parent = new Activity("test.parent").SetIdFormat(ActivityIdFormat.W3C).Start();
        var renderer = CreateRenderer(Template);
        var baseline = renderer.Render();
        using (var declined = new Probe(ActivitySamplingResult.None))
        {
            Assert.Equal(baseline, renderer.Render());
            Assert.Empty(declined.Started);
            Assert.Empty(declined.Stopped);
            Assert.Same(parent, Activity.Current);
        }

        var propagation = new Probe(ActivitySamplingResult.PropagationData);
        using (propagation)
        {
            Assert.Equal(baseline, renderer.Render());
            propagation.AssertSpan(parent, ActivityStatusCode.Unset);
        }
        Assert.Equal(baseline, renderer.Render());
        Assert.Single(propagation.Stopped);
    }

    private static HelmTemplateRenderer CreateRenderer(string template)
    {
        var chart = new HelmChart
        {
            Name = "fixture-chart", Version = "1.0.0",
            Templates =
            {
                ["templates/private-entry.yaml"] = template,
                ["templates/another.yaml"] = "name: second-manifest",
                ["templates/NOTES.txt"] = "fixture-notes"
            }
        };
        return new HelmTemplateRenderer(chart, "fixture-release", "fixture-namespace",
            new Dictionary<string, object?> { ["fixtureKey"] = "fixture-value" });
    }

    private sealed class Probe : IDisposable
    {
        private readonly ActivityListener _listener;
        public List<Activity> Started { get; } = [];
        public List<Activity> Stopped { get; } = [];

        public Probe(ActivitySamplingResult sampling = ActivitySamplingResult.AllDataAndRecorded)
        {
            _listener = new ActivityListener
            {
                ShouldListenTo = source => source.Name == "HelmSharp.Engine",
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
            var activity = Assert.Single(Stopped);
            Assert.Same(Assert.Single(Started), activity);
            Assert.Equal(parent.TraceId, activity.TraceId);
            Assert.Equal(parent.SpanId, activity.ParentSpanId);
            Assert.Equal("HelmSharp.Engine", activity.Source.Name);
            Assert.Equal("helmsharp.template.render", activity.OperationName);
            Assert.Equal(activity.OperationName, activity.DisplayName);
            Assert.Equal(ActivityKind.Internal, activity.Kind);
            Assert.Equal(status, activity.Status);
            Assert.Null(activity.StatusDescription);
            Assert.Empty(activity.TagObjects);
            Assert.Empty(activity.Events);
            Assert.Empty(activity.Links);
            Assert.Empty(activity.Baggage);
        }

        public void Dispose() => _listener.Dispose();
    }
}
