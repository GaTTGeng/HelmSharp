using HelmSharp.Kube;
using k8s.Autorest;
using k8s;

namespace HelmSharp.Action;

/// <summary>Allowlisted transport facts shared by typed lifecycle operations.</summary>
internal static class KubernetesFailure
{
    internal static bool Rejected(int? status) => status is 400 or 401 or 403 or 404 or 409 or 422;

    internal static Exception Cause(Exception error)
        => error is KubernetesResourceOperationException { InnerException: { } cause } ? Cause(cause) : error;

    internal static int? Status(Exception error)
    {
        var status = Cause(error) switch
        {
            HttpOperationException http => (int?)http.Response?.StatusCode,
            KubernetesException kube => kube.Status?.Code,
            HttpRequestException request => (int?)request.StatusCode,
            _ => null
        };
        return status is >= 100 and <= 599 ? status : null;
    }
}
