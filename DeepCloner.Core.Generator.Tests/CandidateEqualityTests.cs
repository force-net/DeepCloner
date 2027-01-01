using System.Collections.Immutable;
using System.Reflection;
using DeepCloner.Core.SourceGenerator;

namespace DeepCloner.Core.Generator.Tests;

/// <summary>
/// Unit tests for the equatable candidate/field structs carried through the incremental
/// pipeline. The structs are private implementation details of the generator, so they
/// are exercised through reflection; this covers the equality and hash-code branches
/// (including the defensive null handling) that normal generator runs never reach.
/// </summary>
[TestFixture]
public class CandidateEqualityTests
{
    private static readonly Type FieldStructType =
        typeof(DeepCloneableGenerator).GetNestedType("DeepCloneField", BindingFlags.NonPublic)!;

    private static readonly Type CandidateStructType =
        typeof(DeepCloneableGenerator).GetNestedType("DeepCloneCandidate", BindingFlags.NonPublic)!;

    private static readonly Type FieldKindType =
        typeof(DeepCloneableGenerator).GetNestedType("DeepCloneFieldKind", BindingFlags.NonPublic)!;

    private static object CreateField(
        string? name = "F",
        string? typeName = "global::T.F",
        string? declaringTypeName = "global::T.Holder",
        bool isReadOnly = false,
        bool isBackingField = false,
        bool directAccessible = true,
        bool isReferenceType = true,
        string kind = "Extension")
    {
        var constructor = FieldStructType.GetConstructors().Single();
        return constructor.Invoke(
        [
            name,
            typeName,
            declaringTypeName,
            isReadOnly,
            isBackingField,
            directAccessible,
            isReferenceType,
            Enum.Parse(FieldKindType, kind)
        ]);
    }

    private static object CreateFields(params object[] fields)
    {
        var array = Array.CreateInstance(FieldStructType, fields.Length);
        for (var i = 0; i < fields.Length; i++)
            array.SetValue(fields[i], i);

        var create = typeof(ImmutableArray)
            .GetMethods()
            .Single(method => method.Name == "Create"
                && method.IsGenericMethodDefinition
                && method.GetParameters().Length == 1
                && method.GetParameters()[0].ParameterType.IsArray);

        return create.MakeGenericMethod(FieldStructType).Invoke(null,
            [array])!;
    }

    private static object CreateCandidate(
        string? hintName = "T.Foo.DeepClone.g.cs",
        string? typeName = "global::T.Foo",
        string? returnTypeName = "global::T.Foo",
        string? methodModifiers = "public",
        string? openingDeclarations = "namespace T\n{\npublic partial class Foo\n{\n",
        int closingBraceCount = 2,
        bool hidesBaseHelper = false,
        object[]? fields = null)
    {
        var constructor = CandidateStructType.GetConstructors().Single();
        return constructor.Invoke(
        [
            hintName,
            typeName,
            returnTypeName,
            methodModifiers,
            openingDeclarations,
            closingBraceCount,
            hidesBaseHelper,
            CreateFields(fields ?? [])
        ]);
    }

    private static bool EqualsObject(object instance, object? other)
        => (bool)instance.GetType().GetMethod("Equals", BindingFlags.Public | BindingFlags.Instance, null,
            [typeof(object)], null)!.Invoke(instance,
            [other])!;

    private static bool EqualsTyped(object instance, object other, Type parameterType)
        => (bool)instance.GetType().GetMethod("Equals", BindingFlags.Public | BindingFlags.Instance, null,
            [parameterType], null)!.Invoke(instance,
            [other])!;

    private static int HashCode(object instance)
        => (int)instance.GetType().GetMethod("GetHashCode", Type.EmptyTypes)!.Invoke(instance, null)!;

    // ---------------- DeepCloneField ----------------

    [Test]
    public void Field_EqualInstances_AreEqualWithSameHashCode()
    {
        var first = CreateField();
        var second = CreateField();

        Assert.That(EqualsObject(first, second), Is.True);
        Assert.That(EqualsTyped(first, second, FieldStructType), Is.True);
        Assert.That(HashCode(first), Is.EqualTo(HashCode(second)));
    }

    [Test]
    public void Field_Equals_NullAndOtherTypes_ReturnFalse()
    {
        var field = CreateField();

        Assert.That(EqualsObject(field, null), Is.False);
        Assert.That(EqualsObject(field, "not a field"), Is.False);
        Assert.That(EqualsObject(field, 42), Is.False);
    }

    [Test]
    public void Field_DifferingInAnyMember_AreNotEqual()
    {
        var baseline = CreateField();

        Assert.That(EqualsObject(baseline, CreateField(name: "G")), Is.False);
        Assert.That(EqualsObject(baseline, CreateField(typeName: "global::T.G")), Is.False);
        Assert.That(EqualsObject(baseline, CreateField(declaringTypeName: "global::T.Other")), Is.False);
        Assert.That(EqualsObject(baseline, CreateField(isReadOnly: true)), Is.False);
        Assert.That(EqualsObject(baseline, CreateField(isBackingField: true)), Is.False);
        Assert.That(EqualsObject(baseline, CreateField(directAccessible: false)), Is.False);
        Assert.That(EqualsObject(baseline, CreateField(isReferenceType: false)), Is.False);
        Assert.That(EqualsObject(baseline, CreateField(kind: "CopyAsIs")), Is.False);
        Assert.That(EqualsObject(baseline, CreateField(kind: "StatefulHelper")), Is.False);
        Assert.That(EqualsObject(baseline, CreateField(kind: "Interface")), Is.False);
    }

    [Test]
    public void Field_AllNullStrings_EqualAndHashable()
    {
        var first = CreateField(name: null, typeName: null, declaringTypeName: null);
        var second = CreateField(name: null, typeName: null, declaringTypeName: null);

        Assert.That(EqualsObject(first, second), Is.True);
        Assert.That(HashCode(first), Is.EqualTo(HashCode(second)));
        Assert.That(HashCode(first), Is.Not.EqualTo(0).Or.EqualTo(0)); // must simply not throw
    }

    // ---------------- DeepCloneCandidate ----------------

    [Test]
    public void Candidate_EqualInstances_AreEqualWithSameHashCode()
    {
        var first = CreateCandidate(fields: [CreateField()]);
        var second = CreateCandidate(fields: [CreateField()]);

        Assert.That(EqualsObject(first, second), Is.True);
        Assert.That(EqualsTyped(first, second, CandidateStructType), Is.True);
        Assert.That(HashCode(first), Is.EqualTo(HashCode(second)));
    }

    [Test]
    public void Candidate_Equals_NullAndOtherTypes_ReturnFalse()
    {
        var candidate = CreateCandidate();

        Assert.That(EqualsObject(candidate, null), Is.False);
        Assert.That(EqualsObject(candidate, "not a candidate"), Is.False);
        Assert.That(EqualsObject(candidate, 42), Is.False);
    }

    [Test]
    public void Candidate_DifferingInAnyMember_AreNotEqual()
    {
        var baseline = CreateCandidate(fields: [CreateField()]);

        Assert.That(EqualsObject(baseline, CreateCandidate(hintName: "T.Bar.DeepClone.g.cs", fields: [CreateField()])), Is.False);
        Assert.That(EqualsObject(baseline, CreateCandidate(typeName: "global::T.Bar", fields: [CreateField()])), Is.False);
        Assert.That(EqualsObject(baseline, CreateCandidate(returnTypeName: "global::T.Bar", fields: [CreateField()])), Is.False);
        Assert.That(EqualsObject(baseline, CreateCandidate(methodModifiers: "public virtual", fields: [CreateField()])), Is.False);
        Assert.That(EqualsObject(baseline, CreateCandidate(openingDeclarations: "public partial class Foo\n{\n", fields:
            [CreateField()])), Is.False);
        Assert.That(EqualsObject(baseline, CreateCandidate(closingBraceCount: 1, fields: [CreateField()])), Is.False);
        Assert.That(EqualsObject(baseline, CreateCandidate(hidesBaseHelper: true, fields: [CreateField()])), Is.False);
        Assert.That(EqualsObject(baseline, CreateCandidate()), Is.False, "different field count");
        Assert.That(EqualsObject(baseline, CreateCandidate(fields: [CreateField(name: "G")])), Is.False, "different field");
    }

    [Test]
    public void Candidate_AllNullStrings_EqualAndHashable()
    {
        var first = CreateCandidate(hintName: null, typeName: null, returnTypeName: null, methodModifiers: null, openingDeclarations: null);
        var second = CreateCandidate(hintName: null, typeName: null, returnTypeName: null, methodModifiers: null, openingDeclarations: null);

        Assert.That(EqualsObject(first, second), Is.True);
        Assert.That(HashCode(first), Is.EqualTo(HashCode(second)));
    }
}
