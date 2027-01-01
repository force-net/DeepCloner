using System.Reflection;
using DeepCloner.Core.SourceGenerator;

namespace DeepCloner.Core.Generator.Tests;

/// <summary>
/// Unit tests for the equatable candidate struct carried through the shallow
/// generator's incremental pipeline. The struct is a private implementation detail,
/// so it is exercised through reflection; this covers the equality and hash-code
/// branches (including the defensive null handling) that normal generator runs
/// never reach.
/// </summary>
[TestFixture]
public class ShallowCandidateEqualityTests
{
    private static readonly Type CandidateStructType =
        typeof(ShallowCloneableGenerator).GetNestedType("ShallowCloneCandidate", BindingFlags.NonPublic)!;

    private static object CreateCandidate(
        string? hintName = "T.Foo.ShallowClone.g.cs",
        string? typeName = "global::T.Foo",
        string? returnTypeName = "global::T.Foo",
        string? methodModifiers = "public",
        string? openingDeclarations = "namespace T\n{\npublic partial class Foo\n{\n",
        int closingBraceCount = 2)
    {
        var constructor = CandidateStructType.GetConstructors().Single();
        return constructor.Invoke(new object?[]
        {
            hintName,
            typeName,
            returnTypeName,
            methodModifiers,
            openingDeclarations,
            closingBraceCount,
        });
    }

    private static bool EqualsObject(object instance, object? other)
        => (bool)instance.GetType().GetMethod("Equals", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(object) }, null)!.Invoke(instance, new[] { other })!;

    private static bool EqualsTyped(object instance, object other)
        => (bool)instance.GetType().GetMethod("Equals", BindingFlags.Public | BindingFlags.Instance, null, new[] { CandidateStructType }, null)!.Invoke(instance, new[] { other })!;

    private static int HashCode(object instance)
        => (int)instance.GetType().GetMethod("GetHashCode", Type.EmptyTypes)!.Invoke(instance, null)!;

    [Test]
    public void EqualInstances_AreEqualWithSameHashCode()
    {
        var first = CreateCandidate();
        var second = CreateCandidate();

        Assert.That(EqualsObject(first, second), Is.True);
        Assert.That(EqualsTyped(first, second), Is.True);
        Assert.That(HashCode(first), Is.EqualTo(HashCode(second)));
    }

    [Test]
    public void Equals_NullAndOtherTypes_ReturnFalse()
    {
        var candidate = CreateCandidate();

        Assert.That(EqualsObject(candidate, null), Is.False);
        Assert.That(EqualsObject(candidate, "not a candidate"), Is.False);
        Assert.That(EqualsObject(candidate, 42), Is.False);
    }

    [Test]
    public void DifferingInAnyMember_AreNotEqual()
    {
        var baseline = CreateCandidate();

        Assert.That(EqualsObject(baseline, CreateCandidate(hintName: "T.Bar.ShallowClone.g.cs")), Is.False);
        Assert.That(EqualsObject(baseline, CreateCandidate(typeName: "global::T.Bar")), Is.False);
        Assert.That(EqualsObject(baseline, CreateCandidate(returnTypeName: "global::T.Bar")), Is.False);
        Assert.That(EqualsObject(baseline, CreateCandidate(methodModifiers: "public virtual")), Is.False);
        Assert.That(EqualsObject(baseline, CreateCandidate(openingDeclarations: "public partial class Foo\n{\n")), Is.False);
        Assert.That(EqualsObject(baseline, CreateCandidate(closingBraceCount: 1)), Is.False);
    }

    [Test]
    public void AllNullStrings_EqualAndHashable()
    {
        var first = CreateCandidate(hintName: null, typeName: null, returnTypeName: null, methodModifiers: null, openingDeclarations: null);
        var second = CreateCandidate(hintName: null, typeName: null, returnTypeName: null, methodModifiers: null, openingDeclarations: null);

        Assert.That(EqualsObject(first, second), Is.True);
        Assert.That(EqualsTyped(first, second), Is.True);
        Assert.That(HashCode(first), Is.EqualTo(HashCode(second)));
    }
}
