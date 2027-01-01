using System.Reflection;

namespace DeepCloner.Core.Generator.Tests;

/// <summary>
/// Behaviour tests: stub source is run through the generator, the resulting
/// compilation is emitted and loaded, and the generated <c>DeepClone()</c>
/// implementations are executed and checked against the cloning rules.
/// </summary>
[TestFixture]
public class GeneratedCodeBehaviorTests
{
    private const string StubSourceText = """
        using System;
        using DeepCloner.Core;
        namespace Behavior;

        public partial class Node : IDeepCloneable<Node>
        {
            public static int CtorCalls;
            public Node() => CtorCalls++;
            public partial Node DeepClone();
            public int Value;
            public Node? Other;
        }

        public abstract class BaseHolder
        {
            private readonly Node? _basePrivate;
            protected Node? BaseProtected;
            protected BaseHolder(Node basePrivate, Node baseProtected)
            {
                _basePrivate = basePrivate;
                BaseProtected = baseProtected;
            }
        }

        public partial class Holder : BaseHolder, IDeepCloneable<Holder>
        {
            public static int CtorCalls;
            public partial Holder DeepClone();
            public Holder(Node basePrivate)
                : base(basePrivate, new Node { Value = 101 })
            {
                CtorCalls++;
                _readonlyNode = new Node { Value = 55 };
                AutoGetOnly = new Node { Value = 66 };
            }

            public int Value = 10;
            public Node? A;
            public Node? B;
            public int[]? Numbers;
            public Node[]? Nodes;
            public string? Name;
            public ManualCloneable? Manual;
            public Point Point;
            public PlainStruct Plain;
            public StringComparer? Comparer;
            public DateTime When;
            public Guid Id;
            public object? Anything;
            private readonly Node _readonlyNode;
            public Node AutoGetOnly { get; }
            public Node? AutoSet { get; set; }
        }

        public class ManualCloneable : IDeepCloneable<ManualCloneable>
        {
            public static int DeepCloneCalls;
            public int X;
            public bool ManualFlag;
            public ManualCloneable DeepClone()
            {
                DeepCloneCalls++;
                return new ManualCloneable { X = X, ManualFlag = true };
            }
        }

        public struct Point : IDeepCloneable<Point>
        {
            public Node? Node;
            public int X;
            public Point DeepClone() => new Point { Node = Node?.DeepClone(), X = X };
        }

        public struct PlainStruct
        {
            public Node? Node;
            public int Y;
        }
        """;

    private static (Assembly Assembly, Type Node, Type Holder, Type ManualCloneable) LoadStubAssembly()
    {
        var assemblyName = "BehaviorAsm" + Guid.NewGuid().ToString("N");
        var compilation = GeneratorTestHelpers.CreateCompilation(assemblyName, includeCore: true, new StubSource(StubSourceText));
        var result = GeneratorTestHelpers.RunGenerator(GeneratorTestHelpers.CreateDriver(), compilation, out _);
        GeneratorTestHelpers.AssertNoGeneratorException(result);
        GeneratorTestHelpers.AssertCompiles(result.OutputCompilation);

        var assembly = GeneratorTestHelpers.EmitAndLoad(result.OutputCompilation);
        return (
            assembly,
            GeneratorTestHelpers.GetStubType(assembly, "Behavior.Node"),
            GeneratorTestHelpers.GetStubType(assembly, "Behavior.Holder"),
            GeneratorTestHelpers.GetStubType(assembly, "Behavior.ManualCloneable"));
    }

    private static object NewNode(Type nodeType, int value)
    {
        var node = Activator.CreateInstance(nodeType)!;
        GeneratorTestHelpers.SetFieldValue(node, "Value", value);
        return node;
    }

    private static object NewHolder(Type holderType, Type nodeType, object basePrivateNode)
    {
        var constructor = holderType.GetConstructor([nodeType])
            ?? throw new InvalidOperationException("Holder(Node) constructor not found");
        return constructor.Invoke([basePrivateNode]);
    }

    [Test]
    public void Clone_PreservesCyclesAndSharedReferences_WithoutCallingConstructors()
    {
        var (_, nodeType, _, _) = LoadStubAssembly();

        var nodeA = NewNode(nodeType, 1);
        var nodeB = NewNode(nodeType, 2);
        GeneratorTestHelpers.SetFieldValue(nodeA, "Other", nodeB);
        GeneratorTestHelpers.SetFieldValue(nodeB, "Other", nodeA);

        GeneratorTestHelpers.SetStaticInt(nodeType, "CtorCalls", 0);
        var cloneA = GeneratorTestHelpers.InvokeDeepClone(nodeA)!;

        Assert.That(GeneratorTestHelpers.GetStaticInt(nodeType, "CtorCalls"), Is.EqualTo(0), "no constructor may run while cloning");
        Assert.That(cloneA, Is.Not.SameAs(nodeA));
        Assert.That(GeneratorTestHelpers.GetFieldValue(cloneA, "Value"), Is.EqualTo(1));

        var cloneB = GeneratorTestHelpers.GetFieldValue(cloneA, "Other");
        Assert.That(cloneB, Is.Not.Null.And.Not.SameAs(nodeB));
        Assert.That(GeneratorTestHelpers.GetFieldValue(cloneB!, "Value"), Is.EqualTo(2));
        Assert.That(GeneratorTestHelpers.GetFieldValue(cloneB!, "Other"), Is.SameAs(cloneA), "cycle must be preserved");
    }

    [Test]
    public void Clone_NullFields_RemainNull()
    {
        var (_, nodeType, holderType, _) = LoadStubAssembly();

        var lonely = NewNode(nodeType, 7);
        var lonelyClone = GeneratorTestHelpers.InvokeDeepClone(lonely)!;
        Assert.That(GeneratorTestHelpers.GetFieldValue(lonelyClone, "Other"), Is.Null);
        Assert.That(GeneratorTestHelpers.GetFieldValue(lonelyClone, "Value"), Is.EqualTo(7));

        var holder = NewHolder(holderType, nodeType, NewNode(nodeType, 1));
        var holderClone = GeneratorTestHelpers.InvokeDeepClone(holder)!;
        Assert.That(GeneratorTestHelpers.GetFieldValue(holderClone, "A"), Is.Null);
        Assert.That(GeneratorTestHelpers.GetFieldValue(holderClone, "Numbers"), Is.Null);
        Assert.That(GeneratorTestHelpers.GetFieldValue(holderClone, "Manual"), Is.Null);
        Assert.That(GeneratorTestHelpers.GetFieldValue(holderClone, "Anything"), Is.Null);
    }

    [Test]
    public void Clone_DeepClonesAssortedFieldKinds()
    {
        var (assembly, nodeType, holderType, manualType) = LoadStubAssembly();
        var pointType = GeneratorTestHelpers.GetStubType(assembly, "Behavior.Point");
        var plainStructType = GeneratorTestHelpers.GetStubType(assembly, "Behavior.PlainStruct");

        var shared = NewNode(nodeType, 9);
        var basePrivate = NewNode(nodeType, 100);
        var holder = NewHolder(holderType, nodeType, basePrivate);

        var manual = Activator.CreateInstance(manualType)!;
        GeneratorTestHelpers.SetFieldValue(manual, "X", 42);

        var arrayNode = NewNode(nodeType, 5);
        var nodesArray = Array.CreateInstance(nodeType, 1);
        nodesArray.SetValue(arrayNode, 0);

        var point = Activator.CreateInstance(pointType)!;
        var pointNode = NewNode(nodeType, 77);
        GeneratorTestHelpers.SetFieldValue(point, "Node", pointNode);
        GeneratorTestHelpers.SetFieldValue(point, "X", 3);

        var plain = Activator.CreateInstance(plainStructType)!;
        GeneratorTestHelpers.SetFieldValue(plain, "Node", arrayNode);
        GeneratorTestHelpers.SetFieldValue(plain, "Y", 4);

        var anything = NewNode(nodeType, 33);

        GeneratorTestHelpers.SetFieldValue(holder, "A", shared);
        GeneratorTestHelpers.SetFieldValue(holder, "B", shared);
        GeneratorTestHelpers.SetFieldValue(holder, "Numbers", new[] { 1, 2, 3 });
        GeneratorTestHelpers.SetFieldValue(holder, "Nodes", nodesArray);
        GeneratorTestHelpers.SetFieldValue(holder, "Name", "hello");
        GeneratorTestHelpers.SetFieldValue(holder, "Manual", manual);
        GeneratorTestHelpers.SetFieldValue(holder, "Point", point);
        GeneratorTestHelpers.SetFieldValue(holder, "Plain", plain);
        GeneratorTestHelpers.SetFieldValue(holder, "Comparer", StringComparer.Ordinal);
        GeneratorTestHelpers.SetFieldValue(holder, "When", new DateTime(2024, 1, 2, 3, 4, 5));
        GeneratorTestHelpers.SetFieldValue(holder, "Id", Guid.Parse("11111111-1111-1111-1111-111111111111"));
        GeneratorTestHelpers.SetFieldValue(holder, "<AutoSet>k__BackingField", NewNode(nodeType, 8));
        GeneratorTestHelpers.SetFieldValue(holder, "Anything", anything);

        GeneratorTestHelpers.SetStaticInt(holderType, "CtorCalls", 0);
        GeneratorTestHelpers.SetStaticInt(nodeType, "CtorCalls", 0);
        GeneratorTestHelpers.SetStaticInt(manualType, "DeepCloneCalls", 0);

        var clone = GeneratorTestHelpers.InvokeDeepClone(holder)!;

        Assert.That(GeneratorTestHelpers.GetStaticInt(holderType, "CtorCalls"), Is.EqualTo(0));
        Assert.That(GeneratorTestHelpers.GetStaticInt(nodeType, "CtorCalls"), Is.EqualTo(0));
        Assert.That(clone, Is.Not.SameAs(holder));
        Assert.That(GeneratorTestHelpers.GetFieldValue(clone, "Value"), Is.EqualTo(10));

        // generated child + shared reference preservation
        var cloneA = GeneratorTestHelpers.GetFieldValue(clone, "A");
        Assert.That(cloneA, Is.Not.Null.And.Not.SameAs(shared));
        Assert.That(GeneratorTestHelpers.GetFieldValue(clone, "B"), Is.SameAs(cloneA));

        // safe / value fields
        Assert.That(GeneratorTestHelpers.GetFieldValue(clone, "Name"), Is.SameAs(GeneratorTestHelpers.GetFieldValue(holder, "Name")));
        Assert.That(GeneratorTestHelpers.GetFieldValue(clone, "When"), Is.EqualTo(GeneratorTestHelpers.GetFieldValue(holder, "When")));
        Assert.That(GeneratorTestHelpers.GetFieldValue(clone, "Id"), Is.EqualTo(GeneratorTestHelpers.GetFieldValue(holder, "Id")));
        Assert.That(GeneratorTestHelpers.GetFieldValue(clone, "Comparer"), Is.SameAs(StringComparer.Ordinal));

        // extension-cloned fields
        var numbers = (int[])GeneratorTestHelpers.GetFieldValue(clone, "Numbers")!;
        Assert.That(numbers, Is.Not.SameAs(GeneratorTestHelpers.GetFieldValue(holder, "Numbers")));
        Assert.That(numbers, Is.EqualTo([1, 2, 3]));

        var clonedNodes = (Array)GeneratorTestHelpers.GetFieldValue(clone, "Nodes")!;
        Assert.That(clonedNodes, Is.Not.SameAs(nodesArray));
        Assert.That(clonedNodes.GetValue(0), Is.Not.SameAs(arrayNode));
        Assert.That(GeneratorTestHelpers.GetFieldValue(clonedNodes.GetValue(0)!, "Value"), Is.EqualTo(5));

        var anythingClone = GeneratorTestHelpers.GetFieldValue(clone, "Anything");
        Assert.That(anythingClone, Is.Not.Null.And.Not.SameAs(anything));
        Assert.That(GeneratorTestHelpers.GetFieldValue(anythingClone!, "Value"), Is.EqualTo(33));

        // manual interface field: its own DeepClone ran exactly once
        Assert.That(GeneratorTestHelpers.GetStaticInt(manualType, "DeepCloneCalls"), Is.EqualTo(1));
        var manualClone = GeneratorTestHelpers.GetFieldValue(clone, "Manual")!;
        Assert.That(manualClone, Is.Not.SameAs(manual));
        Assert.That(GeneratorTestHelpers.GetFieldValue(manualClone, "X"), Is.EqualTo(42));
        Assert.That(GeneratorTestHelpers.GetFieldValue(manualClone, "ManualFlag"), Is.True);

        // struct implementing the interface: cloned through the interface
        var clonedPoint = GeneratorTestHelpers.GetFieldValue(clone, "Point")!;
        Assert.That(GeneratorTestHelpers.GetFieldValue(clonedPoint, "X"), Is.EqualTo(3));
        var clonedPointNode = GeneratorTestHelpers.GetFieldValue(clonedPoint, "Node");
        Assert.That(clonedPointNode, Is.Not.Null.And.Not.SameAs(pointNode));
        Assert.That(GeneratorTestHelpers.GetFieldValue(clonedPointNode!, "Value"), Is.EqualTo(77));

        // plain struct: copied as-is (rule 3) — inner reference is shared
        var clonedPlain = GeneratorTestHelpers.GetFieldValue(clone, "Plain")!;
        Assert.That(GeneratorTestHelpers.GetFieldValue(clonedPlain, "Y"), Is.EqualTo(4));
        Assert.That(GeneratorTestHelpers.GetFieldValue(clonedPlain, "Node"), Is.SameAs(arrayNode));

        // tricky fields: readonly, backing fields, private/protected base fields
        var readonlyClone = GeneratorTestHelpers.GetFieldValue(clone, "_readonlyNode");
        Assert.That(readonlyClone, Is.Not.Null.And.Not.SameAs(GeneratorTestHelpers.GetFieldValue(holder, "_readonlyNode")));
        Assert.That(GeneratorTestHelpers.GetFieldValue(readonlyClone!, "Value"), Is.EqualTo(55));

        var autoGetOnlyClone = GeneratorTestHelpers.GetFieldValue(clone, "<AutoGetOnly>k__BackingField");
        Assert.That(autoGetOnlyClone, Is.Not.Null.And.Not.SameAs(GeneratorTestHelpers.GetFieldValue(holder, "<AutoGetOnly>k__BackingField")));
        Assert.That(GeneratorTestHelpers.GetFieldValue(autoGetOnlyClone!, "Value"), Is.EqualTo(66));

        var autoSetClone = GeneratorTestHelpers.GetFieldValue(clone, "<AutoSet>k__BackingField");
        Assert.That(autoSetClone, Is.Not.Null.And.Not.SameAs(GeneratorTestHelpers.GetFieldValue(holder, "<AutoSet>k__BackingField")));
        Assert.That(GeneratorTestHelpers.GetFieldValue(autoSetClone!, "Value"), Is.EqualTo(8));

        var basePrivateClone = GeneratorTestHelpers.GetFieldValue(clone, "_basePrivate");
        Assert.That(basePrivateClone, Is.Not.Null.And.Not.SameAs(basePrivate));
        Assert.That(GeneratorTestHelpers.GetFieldValue(basePrivateClone!, "Value"), Is.EqualTo(100));

        var baseProtectedClone = GeneratorTestHelpers.GetFieldValue(clone, "BaseProtected");
        Assert.That(baseProtectedClone, Is.Not.Null.And.Not.SameAs(GeneratorTestHelpers.GetFieldValue(holder, "BaseProtected")));
        Assert.That(GeneratorTestHelpers.GetFieldValue(baseProtectedClone!, "Value"), Is.EqualTo(101));
    }
}
