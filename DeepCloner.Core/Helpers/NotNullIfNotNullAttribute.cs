#if NETFRAMEWORK
using System;
// ReSharper disable CheckNamespace - we need this for .NET Framework

namespace System.Diagnostics.CodeAnalysis;

/// <summary>
/// Polyfill for frameworks predating <c>System.Diagnostics.CodeAnalysis.NotNullIfNotNullAttribute</c>
/// (net462). The compiler recognizes this attribute by full name for nullable flow analysis.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter | AttributeTargets.ReturnValue, AllowMultiple = true, Inherited = true)]
internal sealed class NotNullIfNotNullAttribute(string parameterName) : Attribute
{
    [SuppressMessage("ReSharper", "UnusedMember.Global", Justification = "We don't use it, but Roslyn does.")]
    public string ParameterName { get; } = parameterName;
}
#endif
