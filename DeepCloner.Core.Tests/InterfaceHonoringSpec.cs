namespace DeepCloner.Core.Tests;

/// <summary>
/// Tests that the runtime cloning extensions honor user implementations of
/// <see cref="IDeepCloneable{T}"/> / <see cref="IShallowCloneable{T}"/>:
/// the custom <c>DeepClone()</c>/<c>ShallowClone()</c> is used for the root object
/// and for nested field/array-element values whose runtime type implements the
/// interface for the declared type (with a reentrancy guard so implementations
/// delegating back to the extensions fall back to structural cloning).
/// </summary>
[TestFixture]
public class InterfaceHonoringSpec
{
    // ---------- test types ----------

    public class PlainChild
    {
        public int V;
    }

    public class CustomCloneable : IDeepCloneable<CustomCloneable>
    {
        public static int Calls;

        public int X;
        public string? Marker;
        public PlainChild? Child;

        public CustomCloneable DeepClone()
        {
            Calls++;
            return new CustomCloneable { X = X + 1000, Marker = "custom", Child = Child?.DeepClone() };
        }
    }

    public class DelegatingCloneable : IDeepCloneable<DelegatingCloneable>
    {
        public static int Calls;

        public int X;
        public PlainChild? Child;
        public DelegatingCloneable? Self;

        public DelegatingCloneable DeepClone()
        {
            Calls++;
            return DeepClonerExtensions.DeepClone(this);
        }
    }

    public struct CustomStruct : IDeepCloneable<CustomStruct>
    {
        public static int Calls;

        public int X;
        public PlainChild? Child;

        public CustomStruct DeepClone()
        {
            Calls++;
            return new CustomStruct { X = X + 1000, Child = Child?.DeepClone() };
        }
    }

    public struct SafeCustomStruct : IDeepCloneable<SafeCustomStruct>
    {
        public static int Calls;

        public int X;

        public SafeCustomStruct DeepClone()
        {
            Calls++;
            return new SafeCustomStruct { X = X + 1000 };
        }
    }

    public class AnimalBase : IDeepCloneable<AnimalBase>
    {
        public static int Calls;

        public int A;

        public virtual AnimalBase DeepClone()
        {
            Calls++;
            return new AnimalBase { A = A + 1000 };
        }
    }

    public class Dog : AnimalBase
    {
        public int B;

        public override AnimalBase DeepClone()
        {
            Calls++;
            return new Dog { A = A + 1000, B = B + 1000 };
        }
    }

    public interface INode : IDeepCloneable<INode>
    {
    }

    public class NodeImpl : INode
    {
        public static int Calls;

        public int X;

        public INode DeepClone()
        {
            Calls++;
            return new NodeImpl { X = X + 1000 };
        }
    }

    public class Unrelated
    {
        public int X;
    }

    public class UnrelatedCloneable : IDeepCloneable<Unrelated>
    {
        public static int Calls;

        public int X;
        public string? Marker;

        public Unrelated DeepClone()
        {
            Calls++;
            return new Unrelated { X = 999 };
        }
    }

    public class NullReturningCloneable : IDeepCloneable<NullReturningCloneable>
    {
        public NullReturningCloneable DeepClone() => null!;
    }

    public class ThisReturningCloneable : IDeepCloneable<ThisReturningCloneable>
    {
        public int X;

        public ThisReturningCloneable DeepClone() => this;
    }

    public class ShallowCustom : IShallowCloneable<ShallowCustom>
    {
        public static int Calls;

        public int X;
        public PlainChild? Child;

        public ShallowCustom ShallowClone()
        {
            Calls++;
            return new ShallowCustom { X = X + 1000, Child = Child };
        }
    }

    public class ShallowDelegating : IShallowCloneable<ShallowDelegating>
    {
        public static int Calls;

        public int X;
        public PlainChild? Child;

        public ShallowDelegating ShallowClone()
        {
            Calls++;
            return DeepClonerExtensions.ShallowClone(this);
        }
    }

    public struct ShallowStruct : IShallowCloneable<ShallowStruct>
    {
        public static int Calls;

        public int X;

        public ShallowStruct ShallowClone()
        {
            Calls++;
            return new ShallowStruct { X = X + 1000 };
        }
    }

    public class GenericBox<T> : IDeepCloneable<GenericBox<T>>
    {
        public static int Calls;

        public T? Content;
        public int Stamp;

        public GenericBox<T> DeepClone()
        {
            Calls++;
            return new GenericBox<T> { Content = Content, Stamp = 77 };
        }
    }

    public class Holder
    {
        public int X;
        public CustomCloneable? Custom;
        public CustomCloneable? CustomAgain;
        public PlainChild? Plain;
        public CustomStruct Struct;
        public SafeCustomStruct SafeStruct;
        public AnimalBase? Animal;
        public INode? Node;
        public object? Anything;
        public UnrelatedCloneable? UnrelatedField;
        public NullReturningCloneable? NullCustom;
        public ThisReturningCloneable? ThisCustom;
        public DelegatingCloneable? Delegating;
        public ShallowCustom? Shallow;
        public GenericBox<int>? Box;
        public CustomCloneable?[]? Customs;
        public CustomCloneable?[,]? Customs2D;
        public Array? AbstractArray;
        public CustomStruct[]? Structs;
        public SafeCustomStruct[]? SafeStructs;
        public SafeCustomStruct[,]? SafeStructs2D;
    }

    public class ReadonlyHolder
    {
        private readonly CustomCloneable _custom;

        public ReadonlyHolder()
        {
            _custom = new CustomCloneable { X = 1 };
        }

        public ReadonlyHolder(CustomCloneable custom)
        {
            _custom = custom;
        }

        public CustomCloneable Custom => _custom;
    }

    public class StructArrayHolder
    {
        public CustomStruct[]? Structs;
        public SafeCustomStruct[]? SafeStructs;
    }

    public class AbstractArrayHolder
    {
        public Array? Items;
    }

    public class DelegatingWithAbstractArray : IDeepCloneable<DelegatingWithAbstractArray>
    {
        public static int Calls;

        public Array? Items;

        public DelegatingWithAbstractArray DeepClone()
        {
            Calls++;
            return DeepClonerExtensions.DeepClone(this);
        }
    }

    public class ShallowHolder : IShallowCloneable<ShallowHolder>
    {
        public CustomCloneable? Custom;
        public int X;

        public ShallowHolder ShallowClone() => (ShallowHolder)MemberwiseClone();
    }

    // ---------- root honoring ----------

    [Test]
    public void RootDeepClone_HonorsInterfaceImplementation()
    {
        CustomCloneable.Calls = 0;
        var original = new CustomCloneable { X = 1, Child = new PlainChild { V = 5 } };

        var clone = DeepClonerExtensions.DeepClone(original);

        Assert.That(CustomCloneable.Calls, Is.EqualTo(1));
        Assert.That(clone, Is.Not.SameAs(original));
        Assert.That(clone.X, Is.EqualTo(1001), "custom DeepClone transformation applied");
        Assert.That(clone.Marker, Is.EqualTo("custom"));
        Assert.That(clone.Child, Is.Not.SameAs(original.Child));
        Assert.That(clone.Child!.V, Is.EqualTo(5));
    }

    [Test]
    public void RootDeepClone_ViaObjectReference_HonorsRuntimeSelfInterface()
    {
        CustomCloneable.Calls = 0;
        object original = new CustomCloneable { X = 2 };

        var clone = original.DeepClone();

        Assert.That(CustomCloneable.Calls, Is.EqualTo(1));
        Assert.That(clone, Is.Not.SameAs(original));
        Assert.That(((CustomCloneable)clone).X, Is.EqualTo(1002));
    }

    [Test]
    public void RootDeepClone_DelegatingImplementation_FallsBackToStructuralClone()
    {
        DelegatingCloneable.Calls = 0;
        var original = new DelegatingCloneable { X = 3, Child = new PlainChild { V = 9 } };
        original.Self = original;

        var clone = DeepClonerExtensions.DeepClone(original);

        Assert.That(DelegatingCloneable.Calls, Is.EqualTo(1), "reentrant call must not invoke DeepClone again");
        Assert.That(clone, Is.Not.SameAs(original));
        Assert.That(clone.X, Is.EqualTo(3), "structural values, no infinite recursion");
        Assert.That(clone.Child, Is.Not.SameAs(original.Child));
        Assert.That(clone.Self, Is.SameAs(clone), "self-cycle preserved by structural fallback");
    }

    [Test]
    public void RootDeepClone_DelegatingImplementationViaObject_FallsBackToStructuralClone()
    {
        DelegatingCloneable.Calls = 0;
        object original = new DelegatingCloneable { X = 4 };

        var clone = (DelegatingCloneable)original.DeepClone();

        Assert.That(DelegatingCloneable.Calls, Is.EqualTo(1));
        Assert.That(clone, Is.Not.SameAs(original));
        Assert.That(clone.X, Is.EqualTo(4));
    }

    [Test]
    public void RootStructDeepClone_Honored()
    {
        CustomStruct.Calls = 0;
        SafeCustomStruct.Calls = 0;
        var original = new CustomStruct { X = 1, Child = new PlainChild { V = 2 } };
        var safeOriginal = new SafeCustomStruct { X = 5 };

        var clone = DeepClonerExtensions.DeepClone(original);
        var safeClone = DeepClonerExtensions.DeepClone(safeOriginal);

        Assert.That(CustomStruct.Calls, Is.EqualTo(1));
        Assert.That(clone.X, Is.EqualTo(1001));
        Assert.That(clone.Child, Is.Not.SameAs(original.Child));
        Assert.That(SafeCustomStruct.Calls, Is.EqualTo(1), "honored even though the struct is otherwise safe");
        Assert.That(safeClone.X, Is.EqualTo(1005));
    }

    [Test]
    public void RootDeepClone_DelegatingWithAbstractArraySelfReference_GuardFallsBackInsideArray()
    {
        DelegatingWithAbstractArray.Calls = 0;
        var original = new DelegatingWithAbstractArray();
        var items = Array.CreateInstance(typeof(DelegatingWithAbstractArray), new[] { 1 }, new[] { 1 });
        items.SetValue(original, 1);
        original.Items = items;

        var clone = DeepClonerExtensions.DeepClone(original);

        Assert.That(DelegatingWithAbstractArray.Calls, Is.EqualTo(1), "abstract-array element honoring must decline while the outer honored call is in progress");
        Assert.That(clone, Is.Not.SameAs(original));
        Assert.That(clone.Items, Is.Not.SameAs(items));
        Assert.That(clone.Items!.GetValue(1), Is.SameAs(clone), "self-reference through the abstract array preserved by the structural fallback");
    }

    [Test]
    public void RootDeepClone_NullCustomCloneable_RemainsNull()
    {
        CustomCloneable.Calls = 0;
        CustomCloneable? original = null;

        Assert.That(DeepClonerExtensions.DeepClone(original), Is.Null);
        Assert.That(CustomCloneable.Calls, Is.EqualTo(0));
    }

    // ---------- field honoring ----------

    [Test]
    public void FieldClone_CustomFieldHonored_PlainFieldStructural()
    {
        CustomCloneable.Calls = 0;
        var holder = new Holder
        {
            X = 10,
            Custom = new CustomCloneable { X = 1 },
            Plain = new PlainChild { V = 6 },
        };

        var clone = holder.DeepClone();

        Assert.That(CustomCloneable.Calls, Is.EqualTo(1));
        Assert.That(clone.Custom, Is.Not.SameAs(holder.Custom));
        Assert.That(clone.Custom!.X, Is.EqualTo(1001));
        Assert.That(clone.Custom.Marker, Is.EqualTo("custom"));
        Assert.That(clone.Plain, Is.Not.SameAs(holder.Plain));
        Assert.That(clone.Plain!.V, Is.EqualTo(6));
    }

    [Test]
    public void FieldClone_SharedHonoredReference_DeepCloneCalledOnce()
    {
        CustomCloneable.Calls = 0;
        var shared = new CustomCloneable { X = 1 };
        var holder = new Holder { Custom = shared, CustomAgain = shared };

        var clone = holder.DeepClone();

        Assert.That(CustomCloneable.Calls, Is.EqualTo(1));
        Assert.That(clone.Custom, Is.SameAs(clone.CustomAgain), "shared reference preserved, honored result reused");
    }

    [Test]
    public void FieldClone_NullHonoredField_RemainsNull()
    {
        CustomCloneable.Calls = 0;
        var holder = new Holder { Custom = null };

        var clone = holder.DeepClone();

        Assert.That(clone.Custom, Is.Null);
        Assert.That(CustomCloneable.Calls, Is.EqualTo(0));
    }

    [Test]
    public void FieldClone_DeclaredBaseType_PolymorphicImplementationHonored()
    {
        AnimalBase.Calls = 0;
        var holder = new Holder { Animal = new Dog { A = 1, B = 2 } };

        var clone = holder.DeepClone();

        Assert.That(AnimalBase.Calls, Is.EqualTo(1));
        Assert.That(clone.Animal, Is.TypeOf<Dog>());
        Assert.That(clone.Animal!.A, Is.EqualTo(1001));
        Assert.That(((Dog)clone.Animal).B, Is.EqualTo(1002));
    }

    [Test]
    public void FieldClone_DeclaredInterfaceType_Honored()
    {
        NodeImpl.Calls = 0;
        var holder = new Holder { Node = new NodeImpl { X = 3 } };

        var clone = holder.DeepClone();

        Assert.That(NodeImpl.Calls, Is.EqualTo(1));
        Assert.That(clone.Node, Is.Not.SameAs(holder.Node));
        Assert.That(((NodeImpl)clone.Node!).X, Is.EqualTo(1003));
    }

    [Test]
    public void FieldClone_ObjectDeclared_RuntimeSelfInterfaceHonored()
    {
        CustomCloneable.Calls = 0;
        var holder = new Holder { Anything = new CustomCloneable { X = 4 } };

        var clone = holder.DeepClone();

        Assert.That(CustomCloneable.Calls, Is.EqualTo(1));
        Assert.That(((CustomCloneable)clone.Anything!).X, Is.EqualTo(1004));
    }

    [Test]
    public void FieldClone_UnrelatedInterfaceValue_NotHonored()
    {
        UnrelatedCloneable.Calls = 0;
        var holder = new Holder { UnrelatedField = new UnrelatedCloneable { X = 8, Marker = "orig" } };

        var clone = holder.DeepClone();

        Assert.That(UnrelatedCloneable.Calls, Is.EqualTo(0), "IDeepCloneable<Unrelated> is neither the declared nor the self type");
        Assert.That(clone.UnrelatedField, Is.Not.SameAs(holder.UnrelatedField));
        Assert.That(clone.UnrelatedField!.X, Is.EqualTo(8));
        Assert.That(clone.UnrelatedField.Marker, Is.EqualTo("orig"));
    }

    [Test]
    public void FieldClone_NullReturningImplementation_ProducesNullField()
    {
        var holder = new Holder { NullCustom = new NullReturningCloneable() };

        var clone = holder.DeepClone();

        Assert.That(clone.NullCustom, Is.Null);
    }

    [Test]
    public void FieldClone_ThisReturningImplementation_SharesInstance()
    {
        var thisHolder = new ThisReturningCloneable { X = 1 };
        var holder = new Holder { ThisCustom = thisHolder };

        var clone = holder.DeepClone();

        Assert.That(clone.ThisCustom, Is.SameAs(thisHolder), "honored result is used as-is, even when it is the source itself");
    }

    [Test]
    public void FieldClone_DelegatingImplementation_FallsBackAndPreservesSelfCycle()
    {
        DelegatingCloneable.Calls = 0;
        var delegating = new DelegatingCloneable { X = 5, Child = new PlainChild { V = 1 } };
        delegating.Self = delegating;
        var holder = new Holder { Delegating = delegating };

        var clone = holder.DeepClone();

        Assert.That(DelegatingCloneable.Calls, Is.EqualTo(1));
        Assert.That(clone.Delegating, Is.Not.SameAs(delegating));
        Assert.That(clone.Delegating!.X, Is.EqualTo(5));
        Assert.That(clone.Delegating.Self, Is.SameAs(clone.Delegating));
        Assert.That(clone.Delegating.Child, Is.Not.SameAs(delegating.Child));
    }

    [Test]
    public void StructFields_Honored()
    {
        CustomStruct.Calls = 0;
        SafeCustomStruct.Calls = 0;
        var holder = new Holder
        {
            Struct = new CustomStruct { X = 1, Child = new PlainChild { V = 3 } },
            SafeStruct = new SafeCustomStruct { X = 2 },
        };

        var clone = holder.DeepClone();

        Assert.That(CustomStruct.Calls, Is.EqualTo(1));
        Assert.That(clone.Struct.X, Is.EqualTo(1001));
        Assert.That(clone.Struct.Child, Is.Not.SameAs(holder.Struct.Child));
        Assert.That(SafeCustomStruct.Calls, Is.EqualTo(1));
        Assert.That(clone.SafeStruct.X, Is.EqualTo(1002));
    }

    [Test]
    public void StructArrayElements_Honored()
    {
        CustomStruct.Calls = 0;
        SafeCustomStruct.Calls = 0;
        var holder = new Holder
        {
            Structs = [new CustomStruct { X = 1 }, new CustomStruct { X = 2 }],
            SafeStructs = [new SafeCustomStruct { X = 3 }],
            SafeStructs2D = new SafeCustomStruct[,] { { new SafeCustomStruct { X = 4 } } },
        };

        var clone = holder.DeepClone();

        // +1 each: the scalar Struct/SafeStruct fields on Holder are honored as well.
        Assert.That(CustomStruct.Calls, Is.EqualTo(3));
        Assert.That(clone.Struct.X, Is.EqualTo(1000));
        Assert.That(clone.Structs![0].X, Is.EqualTo(1001));
        Assert.That(clone.Structs[1].X, Is.EqualTo(1002));
        Assert.That(SafeCustomStruct.Calls, Is.EqualTo(3), "1-D and 2-D safe struct elements are honored, not copied as-is");
        Assert.That(clone.SafeStruct.X, Is.EqualTo(1000));
        Assert.That(clone.SafeStructs![0].X, Is.EqualTo(1003));
        Assert.That(clone.SafeStructs2D![0, 0].X, Is.EqualTo(1004));
    }

    [Test]
    public void GenericField_Honored()
    {
        GenericBox<int>.Calls = 0;
        var holder = new Holder { Box = new GenericBox<int> { Content = 12, Stamp = 1 } };

        var clone = holder.DeepClone();

        Assert.That(GenericBox<int>.Calls, Is.EqualTo(1));
        Assert.That(clone.Box, Is.Not.SameAs(holder.Box));
        Assert.That(clone.Box!.Stamp, Is.EqualTo(77));
        Assert.That(clone.Box.Content, Is.EqualTo(12));
    }

    [Test]
    public void ArrayElements_Honored()
    {
        CustomCloneable.Calls = 0;
        var holder = new Holder
        {
            Customs = [new CustomCloneable { X = 1 }, null, new CustomCloneable { X = 2 }],
            Customs2D = new CustomCloneable?[,] { { new CustomCloneable { X = 3 } } },
        };

        var clone = holder.DeepClone();

        Assert.That(CustomCloneable.Calls, Is.EqualTo(3));
        Assert.That(clone.Customs, Is.Not.SameAs(holder.Customs));
        Assert.That(clone.Customs![0]!.X, Is.EqualTo(1001));
        Assert.That(clone.Customs[1], Is.Null);
        Assert.That(clone.Customs[2]!.X, Is.EqualTo(1002));
        Assert.That(clone.Customs2D![0, 0]!.X, Is.EqualTo(1003));
    }

    [Test]
    public void AbstractArrayElements_HonoredByDeclaredElementType()
    {
        CustomCloneable.Calls = 0;
        var abstractArray = Array.CreateInstance(typeof(CustomCloneable), new[] { 3 }, new[] { 1 });
        abstractArray.SetValue(new CustomCloneable { X = 1 }, 1);
        abstractArray.SetValue(null, 2);
        abstractArray.SetValue(new CustomCloneable { X = 2 }, 3);
        var holder = new Holder { AbstractArray = abstractArray };

        var clone = holder.DeepClone();

        Assert.That(CustomCloneable.Calls, Is.EqualTo(2));
        Assert.That(clone.AbstractArray, Is.Not.SameAs(abstractArray));
        Assert.That(clone.AbstractArray!.GetLowerBound(0), Is.EqualTo(1));
        Assert.That(((CustomCloneable)clone.AbstractArray.GetValue(1)!).X, Is.EqualTo(1001));
        Assert.That(clone.AbstractArray.GetValue(2), Is.Null);
        Assert.That(((CustomCloneable)clone.AbstractArray.GetValue(3)!).X, Is.EqualTo(1002));
    }

    // ---------- clone-to ----------

    [Test]
    public void DeepCloneTo_HonorsDeepFields()
    {
        CustomCloneable.Calls = 0;
        var source = new Holder { X = 20, Custom = new CustomCloneable { X = 1 }, Plain = new PlainChild { V = 4 } };
        var target = new Holder();

        var returned = source.DeepCloneTo(target);

        Assert.That(returned, Is.SameAs(target));
        Assert.That(CustomCloneable.Calls, Is.EqualTo(1));
        Assert.That(target.Custom, Is.Not.SameAs(source.Custom));
        Assert.That(target.Custom!.X, Is.EqualTo(1001));
        Assert.That(target.Plain, Is.Not.SameAs(source.Plain));
        Assert.That(target.X, Is.EqualTo(20));
    }

    [Test]
    public void DeepCloneTo_ReadonlyHonoredField_UsesForceSetFieldPath()
    {
        CustomCloneable.Calls = 0;
        var source = new ReadonlyHolder(new CustomCloneable { X = 2 });
        var target = new ReadonlyHolder();

        source.DeepCloneTo(target);

        Assert.That(CustomCloneable.Calls, Is.EqualTo(1));
        Assert.That(target.Custom, Is.Not.SameAs(source.Custom));
        Assert.That(target.Custom.X, Is.EqualTo(1002), "readonly field on target overwritten with honored clone");
    }

    [Test]
    public void DeepCloneTo_StructArrayFields_Honored()
    {
        CustomStruct.Calls = 0;
        SafeCustomStruct.Calls = 0;
        var source = new StructArrayHolder
        {
            Structs = [new CustomStruct { X = 1 }, new CustomStruct { X = 2 }],
            SafeStructs = [new SafeCustomStruct { X = 3 }],
        };
        var target = new StructArrayHolder
        {
            Structs = new CustomStruct[2],
            SafeStructs = new SafeCustomStruct[1],
        };

        source.DeepCloneTo(target);

        Assert.That(CustomStruct.Calls, Is.EqualTo(2));
        Assert.That(target.Structs![0].X, Is.EqualTo(1001));
        Assert.That(target.Structs[1].X, Is.EqualTo(1002));
        Assert.That(SafeCustomStruct.Calls, Is.EqualTo(1), "safe struct elements are honored in clone-to arrays too");
        Assert.That(target.SafeStructs![0].X, Is.EqualTo(1003));
    }

    [Test]
    public void DeepCloneTo_AbstractArrayField_HonoredByRuntimeSelfInterface()
    {
        CustomCloneable.Calls = 0;
        var sourceArray = Array.CreateInstance(typeof(CustomCloneable), new[] { 2 }, new[] { 1 });
        sourceArray.SetValue(new CustomCloneable { X = 1 }, 1);
        sourceArray.SetValue(new CustomCloneable { X = 2 }, 2);
        var source = new AbstractArrayHolder { Items = sourceArray };
        var targetArray = Array.CreateInstance(typeof(CustomCloneable), new[] { 2 }, new[] { 1 });
        var target = new AbstractArrayHolder { Items = targetArray };

        source.DeepCloneTo(target);

        Assert.That(CustomCloneable.Calls, Is.EqualTo(2));
        Assert.That(target.Items, Is.Not.SameAs(targetArray), "clone-to of an array field replaces it with the cloned array (only top-level array clone-to copies in place)");
        Assert.That(((CustomCloneable)target.Items!.GetValue(1)!).X, Is.EqualTo(1001));
        Assert.That(((CustomCloneable)target.Items.GetValue(2)!).X, Is.EqualTo(1002));
    }

    [Test]
    public void DeepCloneTo_AbstractArrayRankMismatch_Throws()
    {
        var source = Array.CreateInstance(typeof(int), new[] { 2 }, new[] { 1 });
        var target = Array.CreateInstance(typeof(int), new[] { 2, 2 }, new[] { 0, 0 });

        Assert.Throws<InvalidOperationException>(() => DeepClonerExtensions.DeepCloneTo(source, target));
    }

    [Test]
    public void DeepCloneTo_AbstractArrayItself_HonorsElementsByRuntimeType()
    {
        CustomCloneable.Calls = 0;
        var source = Array.CreateInstance(typeof(CustomCloneable), new[] { 2 }, new[] { 1 });
        source.SetValue(new CustomCloneable { X = 1 }, 1);
        source.SetValue(new CustomCloneable { X = 2 }, 2);
        var target = Array.CreateInstance(typeof(CustomCloneable), new[] { 2 }, new[] { 1 });

        DeepClonerExtensions.DeepCloneTo(source, target);

        Assert.That(CustomCloneable.Calls, Is.EqualTo(2));
        Assert.That(((CustomCloneable)target.GetValue(1)!).X, Is.EqualTo(1001));
        Assert.That(((CustomCloneable)target.GetValue(2)!).X, Is.EqualTo(1002));
    }

    [Test]
    public void DeepCloneTo_StructArrayItself_Honored()
    {
        CustomStruct.Calls = 0;
        SafeCustomStruct.Calls = 0;
        var source = new[] { new CustomStruct { X = 1 }, new CustomStruct { X = 2 } };
        var safeSource = new[] { new SafeCustomStruct { X = 3 } };
        var target = new CustomStruct[2];
        var safeTarget = new SafeCustomStruct[1];

        DeepClonerExtensions.DeepCloneTo(source, target);
        DeepClonerExtensions.DeepCloneTo(safeSource, safeTarget);

        Assert.That(CustomStruct.Calls, Is.EqualTo(2));
        Assert.That(target[0].X, Is.EqualTo(1001));
        Assert.That(target[1].X, Is.EqualTo(1002));
        Assert.That(SafeCustomStruct.Calls, Is.EqualTo(1));
        Assert.That(safeTarget[0].X, Is.EqualTo(1003));
    }

    [Test]
    public void DeepClone_Abstract2DArray_HonoredWithBoundsPreserved()
    {
        CustomCloneable.Calls = 0;
        var source = Array.CreateInstance(typeof(CustomCloneable), new[] { 2, 2 }, new[] { 1, 1 });
        source.SetValue(new CustomCloneable { X = 1 }, 1, 1);
        source.SetValue(new CustomCloneable { X = 2 }, 1, 2);
        source.SetValue(new CustomCloneable { X = 3 }, 2, 1);
        source.SetValue(new CustomCloneable { X = 4 }, 2, 2);

        var clone = source.DeepClone();

        Assert.That(CustomCloneable.Calls, Is.EqualTo(4));
        Assert.That(clone.GetLowerBound(0), Is.EqualTo(1));
        Assert.That(clone.GetLowerBound(1), Is.EqualTo(1));
        Assert.That(((CustomCloneable)clone.GetValue(1, 1)!).X, Is.EqualTo(1001));
        Assert.That(((CustomCloneable)clone.GetValue(1, 2)!).X, Is.EqualTo(1002));
        Assert.That(((CustomCloneable)clone.GetValue(2, 1)!).X, Is.EqualTo(1003));
        Assert.That(((CustomCloneable)clone.GetValue(2, 2)!).X, Is.EqualTo(1004));
    }

    [Test]
    public void AbstractArray_NullReturningElement_ProducesNullElement()
    {
        var sourceArray = Array.CreateInstance(typeof(NullReturningCloneable), new[] { 2 }, new[] { 1 });
        sourceArray.SetValue(new NullReturningCloneable(), 1);
        sourceArray.SetValue(new NullReturningCloneable(), 2);
        var holder = new AbstractArrayHolder { Items = sourceArray };

        var clone = holder.DeepClone();

        Assert.That(clone.Items!.GetValue(1), Is.Null);
        Assert.That(clone.Items.GetValue(2), Is.Null);
    }

    [Test]
    public void DeepClone_NullArrays_RemainNull()
    {
        Assert.That(DeepClonerExtensions.DeepClone((CustomStruct[]?)null), Is.Null);
        Assert.That(DeepClonerExtensions.DeepClone((CustomCloneable?[]?)null), Is.Null);
        Assert.That(DeepClonerExtensions.DeepClone((CustomCloneable?[,]?)null), Is.Null);
        Assert.That(DeepClonerExtensions.DeepClone((SafeCustomStruct[]?)null), Is.Null);
    }

    // ---------- shallow parity ----------

    [Test]
    public void RootShallowClone_HonorsShallowInterface()
    {
        ShallowCustom.Calls = 0;
        var child = new PlainChild { V = 1 };
        var original = new ShallowCustom { X = 7, Child = child };

        var clone = DeepClonerExtensions.ShallowClone(original);

        Assert.That(ShallowCustom.Calls, Is.EqualTo(1));
        Assert.That(clone, Is.Not.SameAs(original));
        Assert.That(clone.X, Is.EqualTo(1007));
        Assert.That(clone.Child, Is.SameAs(child), "the custom implementation's own sharing choices are respected");
    }

    [Test]
    public void RootShallowClone_ViaObjectReference_HonorsRuntimeSelfInterface()
    {
        ShallowCustom.Calls = 0;
        object original = new ShallowCustom { X = 7 };

        var clone = (ShallowCustom)original.ShallowClone();

        Assert.That(ShallowCustom.Calls, Is.EqualTo(1));
        Assert.That(clone.X, Is.EqualTo(1007));
    }

    [Test]
    public void RootShallowClone_DelegatingImplementation_FallsBackToMemberwiseClone()
    {
        ShallowDelegating.Calls = 0;
        var child = new PlainChild { V = 2 };
        var original = new ShallowDelegating { X = 9, Child = child };

        var clone = DeepClonerExtensions.ShallowClone(original);

        Assert.That(ShallowDelegating.Calls, Is.EqualTo(1));
        Assert.That(clone, Is.Not.SameAs(original));
        Assert.That(clone.X, Is.EqualTo(9));
        Assert.That(clone.Child, Is.SameAs(child));
    }

    [Test]
    public void RootShallowStructClone_Honored()
    {
        ShallowStruct.Calls = 0;
        var original = new ShallowStruct { X = 3 };

        var clone = DeepClonerExtensions.ShallowClone(original);

        Assert.That(ShallowStruct.Calls, Is.EqualTo(1));
        Assert.That(clone.X, Is.EqualTo(1003));
    }

    [Test]
    public void ShallowOnlyField_InsideDeepClone_IsStructurallyDeepCloned()
    {
        ShallowCustom.Calls = 0;
        var holder = new Holder { Shallow = new ShallowCustom { X = 5, Child = new PlainChild { V = 8 } } };

        var clone = holder.DeepClone();

        Assert.That(ShallowCustom.Calls, Is.EqualTo(0), "deep cloning does not honor IShallowCloneable");
        Assert.That(clone.Shallow, Is.Not.SameAs(holder.Shallow));
        Assert.That(clone.Shallow!.X, Is.EqualTo(5));
        Assert.That(clone.Shallow.Child, Is.Not.SameAs(holder.Shallow.Child), "structural deep clone still clones its fields");
    }

    [Test]
    public void DeepCustomField_InsideShallowClone_RemainsShared()
    {
        CustomCloneable.Calls = 0;
        var custom = new CustomCloneable { X = 1 };
        var holder = new ShallowHolder { Custom = custom, X = 2 };

        var clone = holder.ShallowClone();

        Assert.That(CustomCloneable.Calls, Is.EqualTo(0), "shallow cloning does not honor IDeepCloneable");
        Assert.That(clone, Is.Not.SameAs(holder));
        Assert.That(clone.Custom, Is.SameAs(custom));
        Assert.That(clone.X, Is.EqualTo(2));
    }
}
