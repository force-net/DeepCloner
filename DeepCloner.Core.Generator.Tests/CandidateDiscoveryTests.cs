namespace DeepCloner.Core.Generator.Tests;

/// <summary>
/// Tests for which declarations the generator considers candidates: the syntax predicate
/// <c>IsPartialDeepCloneDeclarationWithoutBody</c> and the semantic checks in
/// <c>GetCandidate</c>. Every source below is a stub fed to the generator in memory.
/// </summary>
[TestFixture]
public class CandidateDiscoveryTests
{
    private const string BasicCandidate = """
        using DeepCloner.Core;
        namespace T;
        public partial class Foo : IDeepCloneable<Foo>
        {
            public partial Foo DeepClone();
            public int X;
        }
        """;

    [Test]
    public void BasicPartialClass_GeneratesImplementationAndState()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource(BasicCandidate));

        GeneratorTestHelpers.AssertHints(result, "T.Foo.DeepClone.g.cs", GeneratorTestHelpers.StateHintName);
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
    }

    [Test]
    public void WithoutDeepClonerCoreReference_InterfaceCannotBeResolved_NothingGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(includeCore: false, "NoCoreAssembly", new StubSource(BasicCandidate));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void NonPartialClass_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public class Foo : IDeepCloneable<Foo>
            {
                public partial Foo DeepClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void Struct_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial struct Foo : IDeepCloneable<Foo>
            {
                public partial Foo DeepClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void RecordClass_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial record Foo : IDeepCloneable<Foo>
            {
                public partial Foo DeepClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void InterfaceDeclaration_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial interface IFoo : IDeepCloneable<IFoo>
            {
                partial IFoo DeepClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void BlockBodyImplementation_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IDeepCloneable<Foo>
            {
                public partial Foo DeepClone() { return this; }
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void ExpressionBodyImplementation_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IDeepCloneable<Foo>
            {
                public partial Foo DeepClone() => this;
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void NonPartialImplementation_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IDeepCloneable<Foo>
            {
                public Foo DeepClone() => this;
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void MethodWithParameters_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IDeepCloneable<Foo>
            {
                public Foo DeepClone() => this;
                public partial void DeepClone(int x);
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void GenericMethod_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IDeepCloneable<Foo>
            {
                public Foo DeepClone() => this;
                public partial void DeepClone<T>();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void ExplicitInterfaceImplementation_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IDeepCloneable<Foo>
            {
                partial Foo IDeepCloneable<Foo>.DeepClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void SimilarlyNamedMethod_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo
            {
                public partial Foo DeepCloneMany();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void StaticPartialMethod_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IDeepCloneable<Foo>
            {
                public static partial Foo DeepClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void AbstractPartialMethod_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public abstract partial class Foo : IDeepCloneable<Foo>
            {
                public abstract partial Foo DeepClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void MethodOutsideAnyType_ProducesNoCandidatesAndNoException()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            namespace T;
            public partial void DeepClone();
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void InternalMethod_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IDeepCloneable<Foo>
            {
                internal partial Foo DeepClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void ReturnTypeDifferentFromImplementedTypeArgument_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IDeepCloneable<Foo>
            {
                public partial Bar DeepClone();
            }
            public class Bar { }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void NoInterface_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            namespace T;
            public partial class Foo
            {
                public partial Foo DeepClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void IncompatibleReturnType_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public class Unrelated { }
            public partial class Foo : IDeepCloneable<Unrelated>
            {
                public partial Unrelated DeepClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void ReturnTypeIsBaseType_IsGeneratedAndCompiles()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public class Base { public int B; }
            public partial class Derived : Base, IDeepCloneable<Base>
            {
                public partial Base DeepClone();
                public int D;
            }
            """));

        GeneratorTestHelpers.AssertHints(result, "T.Derived.DeepClone.g.cs", GeneratorTestHelpers.StateHintName);
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
    }

    [Test]
    public void ReturnTypeIsImplementedInterface_IsGeneratedAndCompiles()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public interface INode { }
            public partial class Impl : INode, IDeepCloneable<INode>
            {
                public partial INode DeepClone();
                public int X;
            }
            """));

        GeneratorTestHelpers.AssertHints(result, "T.Impl.DeepClone.g.cs", GeneratorTestHelpers.StateHintName);
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
    }

    [Test]
    public void MultipleImplementedTypeArguments_MatchingInstantiationIsSelected()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Base : IDeepCloneable<Base>
            {
                public partial Base DeepClone();
                public int B;
            }
            public partial class Derived : Base, IDeepCloneable<Derived>
            {
                public new partial Derived DeepClone();
                public string? D;
            }
            """));

        GeneratorTestHelpers.AssertHints(result, "T.Base.DeepClone.g.cs", "T.Derived.DeepClone.g.cs", GeneratorTestHelpers.StateHintName);
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
    }

    [Test]
    public void UserImplementationInAnotherPartialTree_BlockBody_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(
            new StubSource(BasicCandidate),
            new StubSource("""
                namespace T;
                public partial class Foo
                {
                    public partial Foo DeepClone() { return this; }
                }
                """, "Other.cs"));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void UserImplementationInAnotherPartialTree_ExpressionBody_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(
            new StubSource(BasicCandidate),
            new StubSource("""
                namespace T;
                public partial class Foo
                {
                    public partial Foo DeepClone() => this;
                }
                """, "Other.cs"));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void GenericCandidate_HintNameIsSanitized()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo<T> : IDeepCloneable<Foo<T>>
            {
                public partial Foo<T> DeepClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result, "T.Foo_T_.DeepClone.g.cs", GeneratorTestHelpers.StateHintName);
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
    }

    [Test]
    public void NestedCandidate_IsGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Outer
            {
                public partial class Inner : IDeepCloneable<Inner>
                {
                    public partial Inner DeepClone();
                }
            }
            """));

        GeneratorTestHelpers.AssertHints(result, "T.Outer.Inner.DeepClone.g.cs", GeneratorTestHelpers.StateHintName);
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
    }

    [Test]
    public void GlobalNamespaceCandidate_IsGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            public partial class Foo : IDeepCloneable<Foo>
            {
                public partial Foo DeepClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result, "Foo.DeepClone.g.cs", GeneratorTestHelpers.StateHintName);
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
    }

    [Test]
    public void TwoCandidates_StateFileEmittedExactlyOnce()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class A : IDeepCloneable<A> { public partial A DeepClone(); }
            public partial class B : IDeepCloneable<B> { public partial B DeepClone(); }
            """));

        GeneratorTestHelpers.AssertHints(result, "T.A.DeepClone.g.cs", "T.B.DeepClone.g.cs", GeneratorTestHelpers.StateHintName);
        Assert.That(result.Hints.Count(hint => hint == GeneratorTestHelpers.StateHintName), Is.EqualTo(1));
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
    }

    [Test]
    public void DuplicateDeclarationOnlyParts_GenerateOnceWithoutException()
    {
        // Two identical declaration-only partial parts: a user error, but the generator
        // must de-duplicate its output instead of throwing on a duplicate hint name.
        var result = GeneratorTestHelpers.RunGenerator(
            new StubSource(BasicCandidate),
            new StubSource(BasicCandidate, "Other.cs"));

        GeneratorTestHelpers.AssertHints(result, "T.Foo.DeepClone.g.cs", GeneratorTestHelpers.StateHintName);
    }

    [Test]
    public void DeclarationInDriverGeneratedTree_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource(
            BasicCandidate,
            "DeepCloner.Core.SourceGenerator/DeepCloner.Core.SourceGenerator.DeepCloneableGenerator/T.Foo.DeepClone.g.cs"));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void DeclarationInHintSuffixedTree_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource(BasicCandidate, "T.Foo.DeepClone.g.cs"));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void DeclarationWithGeneratedHeaderMarker_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource(
            "// " + GeneratorTestHelpers.GeneratedHeaderMarker + ". Do not edit manually.\n" + BasicCandidate,
            "Other.cs"));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void NoCandidates_NoStateFile()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            namespace T;
            public class Plain { public int X; }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void CandidateWithOverloads_StillGenerated()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IDeepCloneable<Foo>
            {
                public partial Foo DeepClone();
                public void DeepClone(int x) { }
                public void DeepClone<T>() { }
                public int X;
            }
            """));

        GeneratorTestHelpers.AssertHints(result, "T.Foo.DeepClone.g.cs", GeneratorTestHelpers.StateHintName);
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
    }

    [Test]
    public void StaticAndConstFields_AreSkippedAndCompilationSucceeds()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IDeepCloneable<Foo>
            {
                public partial Foo DeepClone();
                public static int StaticField;
                public const int ConstField = 3;
                public int InstanceField;
            }
            """));

        GeneratorTestHelpers.AssertHints(result, "T.Foo.DeepClone.g.cs", GeneratorTestHelpers.StateHintName);
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
        var generated = GeneratorTestHelpers.GeneratedText(result, "T.Foo.DeepClone.g.cs");
        Assert.That(generated.Contains("StaticField"), Is.False);
        Assert.That(generated.Contains("ConstField"), Is.False);
    }

    [Test]
    public void VirtualMethod_ModifiersArePreserved()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IDeepCloneable<Foo>
            {
                public virtual partial Foo DeepClone();
            }
            """));

        var generated = GeneratorTestHelpers.GeneratedText(result, "T.Foo.DeepClone.g.cs");
        Assert.That(generated.Contains("public virtual partial"), Is.True, generated);
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
    }

    [Test]
    public void NewMethod_ModifiersArePreserved()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Base : IDeepCloneable<Base> { public partial Base DeepClone(); }
            public partial class Derived : Base, IDeepCloneable<Derived> { public new partial Derived DeepClone(); }
            """));

        var generated = GeneratorTestHelpers.GeneratedText(result, "T.Derived.DeepClone.g.cs");
        Assert.That(generated.Contains("public new partial"), Is.True, generated);
    }

    [Test]
    public void ExternModifier_IsNotRepeatedOnImplementation()
    {
        var result = GeneratorTestHelpers.RunGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IDeepCloneable<Foo>
            {
                public extern partial Foo DeepClone();
            }
            """));

        GeneratorTestHelpers.AssertNoGeneratorException(result);
        var generated = GeneratorTestHelpers.GeneratedText(result, "T.Foo.DeepClone.g.cs");
        Assert.That(generated.Contains("extern"), Is.False, generated);
    }
}
