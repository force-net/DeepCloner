using System.Reflection;

namespace DeepCloner.Core.Generator.Tests;

/// <summary>
/// Behaviour tests: stub source is run through the shallow generator, the resulting
/// compilation is emitted and loaded, and the generated <c>ShallowClone()</c>
/// implementations are executed and checked against shallow-clone semantics — a new
/// object whose fields reference/share exactly what the original referenced.
/// </summary>
[TestFixture]
public class ShallowGeneratedCodeBehaviorTests
{
    private const string StubSourceText = """
        using System;
        using DeepCloner.Core;
        namespace Behavior;

        public class Child
        {
            public static int CtorCalls;
            public Child() => CtorCalls++;
            public int V;
        }

        public partial class Node : IShallowCloneable<Node>
        {
            public static int CtorCalls;
            public Node() => CtorCalls++;
            public partial Node ShallowClone();
            public int Value;
            public Node? Other;
        }

        public abstract class BaseHolder
        {
            private readonly Child _basePrivate = new Child { V = 100 };
            protected Child? BaseProtected = new Child { V = 101 };
            public Child ExposeBasePrivate => _basePrivate;
            public Child? ExposeBaseProtected => BaseProtected;
        }

        public partial class Holder : BaseHolder, IShallowCloneable<Holder>
        {
            public static int CtorCalls;
            public partial Holder ShallowClone();
            public Holder()
            {
                CtorCalls++;
                _readonly = new Child { V = 55 };
                AutoGetOnly = new Child { V = 66 };
            }

            public int Value;
            public Child? Child;
            public string? Name;
            public int[]? Numbers;
            public object? Anything;
            private readonly Child _readonly;
            public Child ReadonlyChild => _readonly;
            public Child AutoGetOnly { get; }
            public Child? AutoSet { get; set; }
            public event EventHandler? Changed;
            public void Raise() => Changed?.Invoke(this, EventArgs.Empty);
        }
        """;

    private static (Assembly Assembly, Type Node, Type Holder, Type Child) LoadStubAssembly()
    {
        var assemblyName = "ShallowBehaviorAsm" + Guid.NewGuid().ToString("N");
        var compilation = GeneratorTestHelpers.CreateCompilation(assemblyName, includeCore: true, new StubSource(StubSourceText));
        var result = GeneratorTestHelpers.RunGenerator(GeneratorTestHelpers.CreateShallowDriver(), compilation, out _);
        GeneratorTestHelpers.AssertNoGeneratorException(result);
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);

        var assembly = GeneratorTestHelpers.EmitAndLoad(result.OutputCompilation);
        return (
            assembly,
            GeneratorTestHelpers.GetStubType(assembly, "Behavior.Node"),
            GeneratorTestHelpers.GetStubType(assembly, "Behavior.Holder"),
            GeneratorTestHelpers.GetStubType(assembly, "Behavior.Child"));
    }

    private static object NewChild(Type childType, int value)
    {
        var child = Activator.CreateInstance(childType)!;
        GeneratorTestHelpers.SetFieldValue(child, "V", value);
        return child;
    }

    [Test]
    public void Clone_CyclicGraph_StaysShallowAndFinite()
    {
        var (_, nodeType, _, _) = LoadStubAssembly();

        var nodeA = Activator.CreateInstance(nodeType)!;
        var nodeB = Activator.CreateInstance(nodeType)!;
        GeneratorTestHelpers.SetFieldValue(nodeA, "Value", 1);
        GeneratorTestHelpers.SetFieldValue(nodeB, "Value", 2);
        GeneratorTestHelpers.SetFieldValue(nodeA, "Other", nodeB);
        GeneratorTestHelpers.SetFieldValue(nodeB, "Other", nodeA);

        GeneratorTestHelpers.SetStaticInt(nodeType, "CtorCalls", 0);
        var cloneA = GeneratorTestHelpers.InvokeShallowClone(nodeA)!;

        Assert.That(GeneratorTestHelpers.GetStaticInt(nodeType, "CtorCalls"), Is.EqualTo(0), "no constructor may run while cloning");
        Assert.That(cloneA, Is.Not.SameAs(nodeA));
        Assert.That(GeneratorTestHelpers.GetFieldValue(cloneA, "Value"), Is.EqualTo(1));

        // Shallow: the clone's Other is the original B, whose Other is the original A.
        var cloneOther = GeneratorTestHelpers.GetFieldValue(cloneA, "Other");
        Assert.That(cloneOther, Is.SameAs(nodeB));
        Assert.That(GeneratorTestHelpers.GetFieldValue(cloneOther!, "Other"), Is.SameAs(nodeA));
    }

    [Test]
    public void Clone_NullFields_RemainNull()
    {
        var (_, nodeType, holderType, _) = LoadStubAssembly();

        var lonely = Activator.CreateInstance(nodeType)!;
        GeneratorTestHelpers.SetFieldValue(lonely, "Value", 7);
        var lonelyClone = GeneratorTestHelpers.InvokeShallowClone(lonely)!;
        Assert.That(GeneratorTestHelpers.GetFieldValue(lonelyClone, "Other"), Is.Null);
        Assert.That(GeneratorTestHelpers.GetFieldValue(lonelyClone, "Value"), Is.EqualTo(7));

        var holder = Activator.CreateInstance(holderType)!;
        var holderClone = GeneratorTestHelpers.InvokeShallowClone(holder)!;
        Assert.That(GeneratorTestHelpers.GetFieldValue(holderClone, "Child"), Is.Null);
        Assert.That(GeneratorTestHelpers.GetFieldValue(holderClone, "Numbers"), Is.Null);
        Assert.That(GeneratorTestHelpers.GetFieldValue(holderClone, "Anything"), Is.Null);
        Assert.That(GeneratorTestHelpers.GetFieldValue(holderClone, "<AutoSet>k__BackingField"), Is.Null);
    }

    [Test]
    public void Clone_AllFieldsCarriedShallowly_WithoutConstructors()
    {
        var (_, _, holderType, childType) = LoadStubAssembly();

        var holder = Activator.CreateInstance(holderType)!;
        var child = NewChild(childType, 5);
        var numbers = new[] { 1, 2, 3 };
        var autoSetChild = NewChild(childType, 8);

        GeneratorTestHelpers.SetFieldValue(holder, "Value", 42);
        GeneratorTestHelpers.SetFieldValue(holder, "Child", child);
        GeneratorTestHelpers.SetFieldValue(holder, "Name", "hello");
        GeneratorTestHelpers.SetFieldValue(holder, "Numbers", numbers);
        GeneratorTestHelpers.SetFieldValue(holder, "Anything", child);
        GeneratorTestHelpers.SetFieldValue(holder, "<AutoSet>k__BackingField", autoSetChild);

        GeneratorTestHelpers.SetStaticInt(holderType, "CtorCalls", 0);
        GeneratorTestHelpers.SetStaticInt(childType, "CtorCalls", 0);

        var clone = GeneratorTestHelpers.InvokeShallowClone(holder)!;

        Assert.That(GeneratorTestHelpers.GetStaticInt(holderType, "CtorCalls"), Is.EqualTo(0));
        Assert.That(GeneratorTestHelpers.GetStaticInt(childType, "CtorCalls"), Is.EqualTo(0));
        Assert.That(clone, Is.Not.SameAs(holder));
        Assert.That(GeneratorTestHelpers.GetFieldValue(clone, "Value"), Is.EqualTo(42));

        // Every reference field still points at the original object.
        Assert.That(GeneratorTestHelpers.GetFieldValue(clone, "Child"), Is.SameAs(child));
        Assert.That(GeneratorTestHelpers.GetFieldValue(clone, "Anything"), Is.SameAs(child));
        Assert.That(GeneratorTestHelpers.GetFieldValue(clone, "Numbers"), Is.SameAs(numbers));
        Assert.That(GeneratorTestHelpers.GetFieldValue(clone, "Name"), Is.SameAs(GeneratorTestHelpers.GetFieldValue(holder, "Name")));

        Assert.That(
            GeneratorTestHelpers.GetFieldValue(clone, "_readonly"),
            Is.SameAs(GeneratorTestHelpers.GetFieldValue(holder, "_readonly")));
        Assert.That(
            GeneratorTestHelpers.GetFieldValue(clone, "<AutoGetOnly>k__BackingField"),
            Is.SameAs(GeneratorTestHelpers.GetFieldValue(holder, "<AutoGetOnly>k__BackingField")));
        Assert.That(
            GeneratorTestHelpers.GetFieldValue(clone, "<AutoSet>k__BackingField"),
            Is.SameAs(autoSetChild));
        Assert.That(
            GeneratorTestHelpers.GetFieldValue(clone, "_basePrivate"),
            Is.SameAs(GeneratorTestHelpers.GetFieldValue(holder, "_basePrivate")));
        Assert.That(
            GeneratorTestHelpers.GetFieldValue(clone, "BaseProtected"),
            Is.SameAs(GeneratorTestHelpers.GetFieldValue(holder, "BaseProtected")));

        // Mutating through the clone's shared reference is visible in the original (shallowness).
        GeneratorTestHelpers.SetFieldValue(GeneratorTestHelpers.GetFieldValue(clone, "Child")!, "V", 99);
        Assert.That(GeneratorTestHelpers.GetFieldValue(child, "V"), Is.EqualTo(99));
    }

    [Test]
    public void Clone_EventSubscriptionsAreCarriedOver()
    {
        var (_, _, holderType, _) = LoadStubAssembly();

        var holder = Activator.CreateInstance(holderType)!;
        var calls = 0;

        Assert.That(GeneratorTestHelpers.GetFieldValue(holder, "Changed"), Is.Null);

        // Subscribe through the generated event accessors via reflection on the event itself.
        var eventInfo = holderType.GetEvent("Changed")!;
        EventHandler subscriber = (_, _) => calls++;
        eventInfo.AddEventHandler(holder, subscriber);

        var clone = GeneratorTestHelpers.InvokeShallowClone(holder)!;

        // The clone carries the very same delegate instance (shallow copy), so invoking
        // the clone's handler reaches the original subscriber. (Field-like events have
        // no raise method; the backing delegate field is invoked directly.)
        var cloneHandler = (EventHandler)GeneratorTestHelpers.GetFieldValue(clone, "Changed")!;
        Assert.That(cloneHandler, Is.SameAs(GeneratorTestHelpers.GetFieldValue(holder, "Changed")));
        cloneHandler(clone, EventArgs.Empty);
        Assert.That(calls, Is.EqualTo(1), "the clone shares the original's event backing delegate");
    }
}
