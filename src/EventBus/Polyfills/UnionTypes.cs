#if !NET11_0_OR_GREATER
// C# 15 union types are a compiler feature, but the compiler emits references to two
// runtime types that first ship in the .NET 11 BCL. Declaring them here (internal, so
// they never leak into a consumer's compilation) lets the net10.0 build use the same
// union declarations as the net11.0 build, which binds to the real BCL types instead.

namespace System.Runtime.CompilerServices;

/// <summary>Polyfill of the .NET 11 interface implemented by every C# union type.</summary>
internal interface IUnion
{
    /// <summary>The value of the case the union currently holds.</summary>
    object? Value { get; }
}

/// <summary>Polyfill of the .NET 11 attribute that marks a type as a C# union.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
internal sealed class UnionAttribute : Attribute;
#endif
