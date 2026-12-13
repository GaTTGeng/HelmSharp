using HelmSharp.Chart;
using HelmSharp.DocsSnippets;

namespace HelmSharp.Tests;

/// <summary>Exercise the same source regions included by both values guides.</summary>
public class HelmValuesExamplesTests
{
    [Fact]
    public async Task Preview_RendersTheReplicaCountAndLiteralTagOffline()
    {
        var manifest = await ValuesExamples.RenderPreviewAsync(TestFixtures.ChartPath("kind-lifecycle"));

        Assert.Contains("replicas: 2", manifest);
        Assert.Contains("image: nginx:001", manifest);
    }

    [Fact]
    public async Task LayeredValues_KeepFileContentsAndJsonStructure()
    {
        var chart = await HelmChartLoader.LoadAsync(TestFixtures.ChartPath("minimal"), CancellationToken.None);
        var files = Directory.CreateTempSubdirectory();
        try
        {
            var basePath = Path.Combine(files.FullName, "base.yaml");
            var environmentPath = Path.Combine(files.FullName, "environment.yaml");
            var bannerPath = Path.Combine(files.FullName, "banner.txt");
            await File.WriteAllTextAsync(basePath, "replicaCount: 2\nregion: west\nowner: demo");
            await File.WriteAllTextAsync(environmentPath, "replicaCount: 3\nregion: east");
            await File.WriteAllTextAsync(bannerPath, "Welcome!\n");

            var values = await ValuesExamples.BuildLayeredValuesAsync(chart, basePath, environmentPath, bannerPath);

            Assert.Equal("tea", values["favoriteDrink"]);
            Assert.Equal("demo", values["owner"]);
            Assert.Equal("east", values["region"]);
            Assert.Equal(5L, values["replicaCount"]);
            Assert.Equal("Welcome!\n", Assert.IsType<Dictionary<string, object?>>(values["banner"])["text"]);
            Assert.Equal("001", Assert.IsType<Dictionary<string, object?>>(values["image"])["tag"]);
            var service = Assert.IsType<Dictionary<string, object?>>(values["service"]);
            var port = Assert.Single(Assert.IsType<List<object?>>(service["ports"]));
            Assert.Equal("http", Assert.IsType<Dictionary<string, object?>>(port)["name"]);
        }
        finally
        {
            files.Delete(recursive: true);
        }
    }
}
