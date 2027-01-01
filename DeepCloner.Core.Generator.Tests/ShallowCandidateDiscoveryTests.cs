namespace DeepCloner.Core.Generator.Tests;

/// <summary>
/// Tests for which declarations the shallow generator considers candidates: the syntax
/// predicate and the semantic checks in <c>GetCandidate</c>. Every source below is a stub
/// fed to the generator in memory.
/// </summary>
[TestFixture]
public class ShallowCandidateDiscoveryTests
{
    private const string BasicCandidate = """
        using DeepCloner.Core;
        namespace T;
        public partial class Foo : IShallowCloneable<Foo>
        {
            public partial Foo ShallowClone();
            public int X;
        }
        """;

    [Test]
    public void BasicPartialClass_GeneratesImplementation()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource(BasicCandidate));

        GeneratorTestHelpers.AssertHints(result, "T.Foo.ShallowClone.g.cs");
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
    }

    [Test]
    public void WithoutDeepClonerCoreReference_InterfaceCannotBeResolved_NothingGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(includeCore: false, "NoCoreAssembly", new StubSource(BasicCandidate));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void NonPartialClass_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public class Foo : IShallowCloneable<Foo>
            {
                public partial Foo ShallowClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void Struct_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial struct Foo : IShallowCloneable<Foo>
            {
                public partial Foo ShallowClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void RecordClass_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial record Foo : IShallowCloneable<Foo>
            {
                public partial Foo ShallowClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void InterfaceDeclaration_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial interface IFoo : IShallowCloneable<IFoo>
            {
                partial IFoo ShallowClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void BlockBodyImplementation_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IShallowCloneable<Foo>
            {
                public partial Foo ShallowClone() { return this; }
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void ExpressionBodyImplementation_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IShallowCloneable<Foo>
            {
                public partial Foo ShallowClone() => this;
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void NonPartialImplementation_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IShallowCloneable<Foo>
            {
                public Foo ShallowClone() => this;
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void MethodWithParameters_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IShallowCloneable<Foo>
            {
                public Foo ShallowClone() => this;
                public partial void ShallowClone(int x);
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void GenericMethod_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IShallowCloneable<Foo>
            {
                public Foo ShallowClone() => this;
                public partial void ShallowClone<T>();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void ExplicitInterfaceImplementation_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IShallowCloneable<Foo>
            {
                partial Foo IShallowCloneable<Foo>.ShallowClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void SimilarlyNamedMethod_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo
            {
                public partial Foo ShallowCloneMany();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void StaticPartialMethod_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IShallowCloneable<Foo>
            {
                public static partial Foo ShallowClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void AbstractPartialMethod_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public abstract partial class Foo : IShallowCloneable<Foo>
            {
                public abstract partial Foo ShallowClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void MethodOutsideAnyType_ProducesNoCandidatesAndNoException()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            namespace T;
            public partial void ShallowClone();
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void InternalMethod_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IShallowCloneable<Foo>
            {
                internal partial Foo ShallowClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void ReturnTypeDifferentFromImplementedTypeArgument_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IShallowCloneable<Foo>
            {
                public partial Bar ShallowClone();
            }
            public class Bar { }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void NoInterface_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            namespace T;
            public partial class Foo
            {
                public partial Foo ShallowClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void DeepCloneableOnly_IsNotGeneratedByShallowGenerator()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IDeepCloneable<Foo>
            {
                public Foo DeepClone() => this;
                public partial Foo ShallowClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void IncompatibleReturnType_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public class Unrelated { }
            public partial class Foo : IShallowCloneable<Unrelated>
            {
                public partial Unrelated ShallowClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void ReturnTypeIsBaseType_IsGeneratedAndCompiles()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public class Base { public int B; }
            public partial class Derived : Base, IShallowCloneable<Base>
            {
                public partial Base ShallowClone();
                public int D;
            }
            """));

        GeneratorTestHelpers.AssertHints(result, "T.Derived.ShallowClone.g.cs");
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
    }

    [Test]
    public void ReturnTypeIsImplementedInterface_IsGeneratedAndCompiles()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public interface INode { }
            public partial class Impl : INode, IShallowCloneable<INode>
            {
                public partial INode ShallowClone();
                public int X;
            }
            """));

        GeneratorTestHelpers.AssertHints(result, "T.Impl.ShallowClone.g.cs");
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
    }

    [Test]
    public void MultipleImplementedTypeArguments_MatchingInstantiationIsSelected()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Base : IShallowCloneable<Base>
            {
                public partial Base ShallowClone();
                public int B;
            }
            public partial class Derived : Base, IShallowCloneable<Derived>
            {
                public new partial Derived ShallowClone();
                public string? D;
            }
            """));

        GeneratorTestHelpers.AssertHints(result, "T.Base.ShallowClone.g.cs", "T.Derived.ShallowClone.g.cs");
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
    }

    [Test]
    public void UserImplementationInAnotherPartialTree_BlockBody_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(
            new StubSource(BasicCandidate),
            new StubSource("""
                namespace T;
                public partial class Foo
                {
                    public partial Foo ShallowClone() { return this; }
                }
                """, "Other.cs"));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void UserImplementationInAnotherPartialTree_ExpressionBody_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(
            new StubSource(BasicCandidate),
            new StubSource("""
                namespace T;
                public partial class Foo
                {
                    public partial Foo ShallowClone() => this;
                }
                """, "Other.cs"));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void GenericCandidate_HintNameIsSanitized()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo<T> : IShallowCloneable<Foo<T>>
            {
                public partial Foo<T> ShallowClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result, "T.Foo_T_.ShallowClone.g.cs");
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
    }

    [Test]
    public void NestedCandidate_IsGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Outer
            {
                public partial class Inner : IShallowCloneable<Inner>
                {
                    public partial Inner ShallowClone();
                }
            }
            """));

        GeneratorTestHelpers.AssertHints(result, "T.Outer.Inner.ShallowClone.g.cs");
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
    }

    [Test]
    public void GlobalNamespaceCandidate_IsGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            public partial class Foo : IShallowCloneable<Foo>
            {
                public partial Foo ShallowClone();
            }
            """));

        GeneratorTestHelpers.AssertHints(result, "Foo.ShallowClone.g.cs");
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
    }

    [Test]
    public void TwoCandidates_BothGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class A : IShallowCloneable<A> { public partial A ShallowClone(); }
            public partial class B : IShallowCloneable<B> { public partial B ShallowClone(); }
            """));

        GeneratorTestHelpers.AssertHints(result, "T.A.ShallowClone.g.cs", "T.B.ShallowClone.g.cs");
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
    }

    [Test]
    public void DuplicateDeclarationOnlyParts_GenerateOnceWithoutException()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(
            new StubSource(BasicCandidate),
            new StubSource(BasicCandidate, "Other.cs"));

        GeneratorTestHelpers.AssertHints(result, "T.Foo.ShallowClone.g.cs");
    }

    [Test]
    public void DeclarationInDriverGeneratedTree_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource(
            BasicCandidate,
            "DeepCloner.Core.SourceGenerator/DeepCloner.Core.SourceGenerator.ShallowCloneableGenerator/T.Foo.ShallowClone.g.cs"));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void DeclarationInHintSuffixedTree_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource(BasicCandidate, "T.Foo.ShallowClone.g.cs"));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void DeclarationWithGeneratedHeaderMarker_IsNotGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource(
            "// " + GeneratorTestHelpers.ShallowGeneratedHeaderMarker + ". Do not edit manually.\n" + BasicCandidate,
            "Other.cs"));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void DeepGeneratedTreeDeclaration_IsNotExcludedByPath()
    {
        // A declaration living in a tree at the *deep* generator's driver path is not
        // shallow-generator output, so the shallow generator still treats it as a user
        // declaration (its path segment and hint suffix differ from the shallow ones).
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource(
            BasicCandidate,
            "DeepCloner.Core.SourceGenerator/DeepCloner.Core.SourceGenerator.DeepCloneableGenerator/T.Foo.DeepClone.g.cs"));

        // The deep path contains neither the shallow segment nor the shallow suffix, and
        // the source has no shallow header marker, so this is a candidate.
        GeneratorTestHelpers.AssertHints(result, "T.Foo.ShallowClone.g.cs");
    }

    [Test]
    public void NoCandidates_NothingGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            namespace T;
            public class Plain { public int X; }
            """));

        GeneratorTestHelpers.AssertHints(result);
    }

    [Test]
    public void CandidateWithOverloads_StillGenerated()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IShallowCloneable<Foo>
            {
                public partial Foo ShallowClone();
                public void ShallowClone(int x) { }
                public void ShallowClone<T>() { }
                public int X;
            }
            """));

        GeneratorTestHelpers.AssertHints(result, "T.Foo.ShallowClone.g.cs");
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
    }

    [Test]
    public void StaticAndConstFields_DoNotAffectGeneration()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IShallowCloneable<Foo>
            {
                public partial Foo ShallowClone();
                public static int StaticField;
                public const int ConstField = 3;
                public int InstanceField;
            }
            """));

        GeneratorTestHelpers.AssertHints(result, "T.Foo.ShallowClone.g.cs");
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
    }

    [Test]
    public void VirtualMethod_ModifiersArePreserved()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IShallowCloneable<Foo>
            {
                public virtual partial Foo ShallowClone();
            }
            """));

        var generated = GeneratorTestHelpers.GeneratedText(result, "T.Foo.ShallowClone.g.cs");
        Assert.That(generated.Contains("public virtual partial"), Is.True, generated);
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);
    }

    [Test]
    public void NewMethod_ModifiersArePreserved()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Base : IShallowCloneable<Base> { public partial Base ShallowClone(); }
            public partial class Derived : Base, IShallowCloneable<Derived> { public new partial Derived ShallowClone(); }
            """));

        var generated = GeneratorTestHelpers.GeneratedText(result, "T.Derived.ShallowClone.g.cs");
        Assert.That(generated.Contains("public new partial"), Is.True, generated);
    }

    [Test]
    public void ExternModifier_IsNotRepeatedOnImplementation()
    {
        var result = GeneratorTestHelpers.RunShallowGenerator(new StubSource("""
            using DeepCloner.Core;
            namespace T;
            public partial class Foo : IShallowCloneable<Foo>
            {
                public extern partial Foo ShallowClone();
            }
            """));

        GeneratorTestHelpers.AssertNoGeneratorException(result);
        var generated = GeneratorTestHelpers.GeneratedText(result, "T.Foo.ShallowClone.g.cs");
        Assert.That(generated.Contains("extern"), Is.False, generated);
    }
}
