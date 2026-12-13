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
}
