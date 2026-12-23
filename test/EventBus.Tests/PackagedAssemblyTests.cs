using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace EventBus.Tests;

/// <summary>Checks on the library assembly itself: what a NuGet consumer's runtime is asked to load.</summary>
public sealed class PackagedAssemblyTests
{
    /// <remarks>
    /// The package ships one <c>net11.0</c> assembly to every .NET 11 runtime, including Mono, which runs
    /// Blazor WebAssembly. Mono cannot execute methods compiled with <c>runtime-async=on</c>: 1.2.0 and
    /// 1.2.1 shipped <c>PublishAsync</c> that way, and in the browser it threw
    /// <see cref="InvalidProgramException"/>. These tests run on CoreCLR, where such a method works fine,
    /// so the flag is checked rather than the behaviour.
    /// </remarks>
    [Fact]
    public void Library_HasNoRuntimeAsyncMethods_SoItRunsOnMono()
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic
            | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        string[] runtimeAsync =
        [
            .. typeof(IEventBus).Assembly.GetTypes()
                .SelectMany(type => type.GetMethods(all))
                .Where(method => method.MethodImplementationFlags.HasFlag(MethodImplAttributes.Async))
                .Select(method => $"{method.DeclaringType}.{method.Name}")
        ];

        Assert.Empty(runtimeAsync);
    }

    /// <remarks>
    /// The <c>net10.0</c> build promises not to pull a .NET 10 application onto the 11.x abstractions, so
    /// that build has to be tested against the 10.0 line. Dependabot raised it to 11.0.1 once, despite
    /// the ignore rule for major versions: the package is referenced once per framework, and it brought
    /// both references to the newer version. Nothing failed, because 11.x also runs on .NET 10.
    /// </remarks>
    [Fact]
    public void DependencyInjection_IsTheLineOfTheRuntimeUnderTest()
    {
        Assert.Equal(Environment.Version.Major, typeof(IServiceCollection).Assembly.GetName().Version!.Major);
        Assert.Equal(Environment.Version.Major, typeof(ServiceProvider).Assembly.GetName().Version!.Major);
    }
}
