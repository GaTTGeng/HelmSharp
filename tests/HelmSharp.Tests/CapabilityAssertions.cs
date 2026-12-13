using System.Reflection;
using HelmSharp.Action;

namespace HelmSharp.Tests;

internal static class CapabilityAssertions
{
    internal static void AssertContract<T>(params string[] names)
    {
        var contract = typeof(T);
        Assert.True(contract.IsPublic && contract.IsInterface);
        Assert.Empty(contract.GetInterfaces());
        Assert.False(contract.IsAssignableFrom(typeof(IHelmClient)));

        var legacy = typeof(HelmClient).GetInterfaceMap(typeof(IHelmClient));
        var current = typeof(HelmClient).GetInterfaceMap(contract);
        Assert.Equal(names.Order(), current.InterfaceMethods.Select(method => method.Name).Order());
        var nullability = new NullabilityInfoContext();

        foreach (var (method, target) in current.InterfaceMethods.Zip(current.TargetMethods))
        {
            Assert.True(method.IsAbstract);
            var parameters = method.GetParameters();
            var original = typeof(IHelmClient).GetMethod(method.Name, parameters.Select(p => p.ParameterType).ToArray());
            Assert.NotNull(original);
            Assert.Equal(original.ReturnType, method.ReturnType);
            Assert.Equal(legacy.TargetMethods[Array.IndexOf(legacy.InterfaceMethods, original)], target);
            foreach (var (before, after) in original.GetParameters().Zip(parameters))
            {
                Assert.Equal(before.Name, after.Name);
                Assert.Equal(before.IsOptional, after.IsOptional);
                Assert.Equal(before.DefaultValue, after.DefaultValue);
                Assert.Equal(nullability.Create(before).ReadState, nullability.Create(after).ReadState);
            }
        }
    }

    internal static void AssertForwarding<T>(Func<IHelmClient, T> bind) where T : class
    {
        Assert.Throws<ArgumentNullException>("client", () => bind(null!));
        var legacy = DispatchProxy.Create<IHelmClient, RecordingClient>();
        var recorder = (RecordingClient)legacy;
        var adapter = bind(legacy);
        Assert.IsNotAssignableFrom<T>(legacy);
        Assert.Equal(typeof(T), Assert.Single(adapter.GetType().GetInterfaces()));
        Assert.Equal(0, recorder.CallCount);

        using var source = new CancellationTokenSource();
        foreach (var method in typeof(T).GetMethods())
        {
            var parameters = method.GetParameters();
            var original = typeof(IHelmClient).GetMethod(method.Name, parameters.Select(p => p.ParameterType).ToArray());
            // Distinct strings detect swaps between e.g. version and destination.
            var arguments = parameters.Select(p =>
                p.ParameterType == typeof(string) ? p.Name :
                p.ParameterType == typeof(CancellationToken) ? source.Token :
                Activator.CreateInstance(p.ParameterType)).ToArray();
            var previous = recorder.CallCount;

            Assert.Same(recorder.Result, method.Invoke(adapter, arguments));
            Assert.Equal(previous + 1, recorder.CallCount);
            Assert.Equal(original, recorder.Method);
            Assert.Equal(arguments, recorder.Arguments);
        }
    }

    public class RecordingClient : DispatchProxy
    {
        public int CallCount { get; private set; }
        public MethodInfo? Method { get; private set; }
        public object?[]? Arguments { get; private set; }
        public Task<CommandResult> Result { get; } =
            Task.FromResult(new CommandResult { ExitCode = 1, StandardError = "operation failed" });

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            CallCount++;
            Method = targetMethod;
            Arguments = args;
            return Result;
        }
    }
}
