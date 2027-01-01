# DeepCloner.Core.SourceGenerator

[![NuGet](https://img.shields.io/nuget/v/DeepCloner.Core.SourceGenerator)](https://www.nuget.org/packages/DeepCloner.Core.SourceGenerator)
[![NuGet downloads](https://img.shields.io/nuget/dt/DeepCloner.Core.SourceGenerator)](https://www.nuget.org/packages/DeepCloner.Core.SourceGenerator)

Roslyn incremental source generators that write `DeepClone()` and `ShallowClone()`
implementations for your partial classes at compile time — no runtime reflection for
the types they generate code for, and no hand-written cloning boilerplate.

The generators work with the interfaces from
[DeepCloner.Core](https://github.com/adimosh/DeepCloner/blob/develop/DeepCloner.Core/README.md).
This package depends on `DeepCloner.Core` (the runtime extension methods are also
used by generated deep-clone code for some fields, see below), so installing it
brings the runtime package in automatically; you may of course also install
`DeepCloner.Core` explicitly.

## Installation

```powershell
Install-Package DeepCloner.Core.SourceGenerator
```

```bash
dotnet add package DeepCloner.Core.SourceGenerator
```

The generator package ships the analyzers only (`analyzers/dotnet/cs`); the
`PackageReference` is enough — no additional MSBuild items are required. It targets
`netstandard2.0` (as all Roslyn generators must) and requires a
.NET SDK whose compiler is **Roslyn 5.13 or newer**.

If you reference the generator *project* from your own solution instead of the
package, use the usual analyzer project-reference form:

```xml
<ProjectReference Include="..\DeepCloner.Core.SourceGenerator\DeepCloner.Core.SourceGenerator.csproj"
                  OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
<ProjectReference Include="..\DeepCloner.Core\DeepCloner.Core.csproj" />
```

## Usage

Declare the method as `partial` with no body, make the class `partial`, and implement
the interface. The generator supplies the missing implementation:

```csharp
using DeepCloner.Core;

public partial class Person : IDeepCloneable<Person>
{
    public partial Person DeepClone();

    public required string Name;
    public int Age;
    public Address? HomeAddress;
}

public partial class Address : IDeepCloneable<Address>
{
    public partial Address DeepClone();

    public required string Street;
}

var person = new Person
{
    Name = "Ada",
    Age = 36,
    HomeAddress = new Address { Street = "Main Street" },
};

var clone = person.DeepClone(); // generated: a new Person with a new Address
```

Shallow cloning works the same way with `IShallowCloneable<T>`:

```csharp
public partial class Person : IShallowCloneable<Person>
{
    public partial Person ShallowClone();

    public required string Name;
    public Address? HomeAddress;
}

var shallowCopy = person.ShallowClone(); // generated via MemberwiseClone:
// a new Person, but HomeAddress is the same Address object
```

A single type may implement both interfaces, in which case both generators produce
their respective implementations side by side.

### How the generated deep clone works

1. The clone object is created with `MemberwiseClone()` — no user constructor,
   getter, setter or other method runs, and every field starts as a shallow copy.
2. The fields of the whole type hierarchy are then handled per field:
   - A field whose type implements `IDeepCloneable<T>` for its own type `T` is cloned
     by calling `DeepClone()`. If that type is itself generated here, a stateful
     internal helper is called instead, so cyclic references and references shared
     between fields are preserved in the clone graph.
   - Any other value-type field (including enums) is copied as-is by the baseline.
   - A reference-type field with a known-safe .NET representation (for example
     `string`, `Type`, reflection objects, built-in comparers) is likewise shared
     as-is.
   - Every remaining reference-type field — plain classes, arrays, `object` — is
     cloned through the `DeepCloner.Core` extension method
     (`DeepClonerExtensions.DeepClone(...)`), which deep-clones the actual runtime
     type (including array elements) at runtime.
3. Fields that cannot be assigned directly — `readonly` fields, auto-property
   backing fields, and private or hidden base-class fields — are read and written
   through cached `FieldInfo`s (reflection), still without invoking user code.

### How the generated shallow clone works

A shallow clone needs none of that: the generated method is a single
casted `MemberwiseClone()`, which copies every field — inherited, `readonly`,
backing fields included — by value/reference exactly as-is.

### Manual implementations take precedence

If you write your own implementation of `DeepClone()`/`ShallowClone()` (in the same
declaration or in another partial part), the generators detect it and generate
nothing for that method. Their own generated implementations are likewise recognized
(by generated-file path and header) and regenerated on every build instead of being
mistaken for manual ones — do not edit the generated files under
`obj/…/generated/…`, and do not copy their headers or `.DeepClone.g.cs` /
`.ShallowClone.g.cs` file names into your own sources.

## Requirements and limitations

- The containing type must be a `partial` **class** (structs, records and interfaces
  are not supported), the method must be an implicit (non-explicit-interface),
  `public`, parameterless, non-generic, non-abstract `partial` declaration.
- The declared return type must be the containing type itself, one of its base
  types, or an interface it implements — the generated code clones the containing
  type and returns it as `T`. Other shapes (unrelated `T`, a derived `T`, a bare
  type parameter) cannot be produced structurally and are not generated.
- Cycle/shared-reference tracking works while cloning stays within types generated
  by this package in the same assembly. Crossing into a hand-written
  `DeepClone()` or into the runtime extension starts a fresh clone graph, so
  identity across that boundary is not preserved.
- For deep cloning, fields that Roslyn does not expose as symbols are only carried
  by the shallow baseline copy: synthesized backing fields of field-like events,
  and `private`/`internal` fields of base types in other assemblies. (Shallow
  cloning is unaffected — `MemberwiseClone` copies them regardless.)
- The generated deep-clone code for a field whose type is generated only in a
  *referenced* assembly calls that type's `DeepClone()` through the interface
  (fresh graph), because the stateful helper is assembly-internal.

## Author

Created and maintained by **Adrian Mos** ([@adimosh](https://github.com/adimosh/)) —
Mos A Adrian PFA / IX Libraries.

## License

[MIT](https://github.com/adimosh/DeepCloner/blob/develop/LICENSE), as is the original
fork's license ([MIT](https://github.com/force-net/DeepCloner/blob/develop/LICENSE)).
