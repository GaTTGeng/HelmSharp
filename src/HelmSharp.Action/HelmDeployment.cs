namespace HelmSharp.Action;

/// <summary>Identity of a completed deployment or preview. No manifests, values or progress text.</summary>
public sealed class HelmDeployment
{
    internal HelmDeployment(string name, string ns, int revision, bool isUpgrade, bool preview)
    {
        Name = name;
        Namespace = ns;
        Revision = revision;
        IsUpgrade = isUpgrade;
        IsDryRun = preview;
    }

    /// <summary>Release name used for rendering.</summary>
    public string Name { get; }
    /// <summary>Effective release namespace.</summary>
    public string Namespace { get; }
    /// <summary>Deployed revision, or the requested preview revision for a dry run.</summary>
    public int Revision { get; }
    /// <summary>True when rendering as an upgrade rather than a fresh install.</summary>
    public bool IsUpgrade { get; }
    /// <summary>A preview does not read history or write a release.</summary>
    public bool IsDryRun { get; }
}
