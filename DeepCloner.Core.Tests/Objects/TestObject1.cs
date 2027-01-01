namespace DeepCloner.Core.Tests.Objects;

public class TestObject1
{
    public byte Byte { get; set; }

    public short Short { get; set; }

    public ushort UShort { get; set; }

    public int Int { get; set; }

    public uint UInt { get; set; }

    public long Long { get; set; }

    public ulong ULong { get; set; }

    public float Float { get; set; }

    public double Double { get; set; }

    public decimal Decimal { get; set; }

    public char Char { get; set; }

    public string String { get; set; } = null!;

    public DateTime DateTime { get; set; }

    public bool Bool { get; set; }

    public IntPtr IntPtr { get; set; }

    public UIntPtr UIntPtr { get; set; }

    public AttributeTargets Enum { get; set; }
}