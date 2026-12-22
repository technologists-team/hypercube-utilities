using System.Runtime.InteropServices;
using Hypercube.Utilities.Unions.Extensions;
using JetBrains.Annotations;

namespace Hypercube.Utilities.Unions;

[StructLayout(LayoutKind.Explicit, Size = 9)]
[PublicAPI]
public struct Union8(UnionTypeCode type) : IUnion
{
    [FieldOffset(0)] private byte _byte;
    [FieldOffset(0)] private sbyte _sbyte;
    [FieldOffset(0)] private short _int16;
    [FieldOffset(0)] private ushort _uint16;
    [FieldOffset(0)] private char _char;
    [FieldOffset(0)] private bool _boolean;
    [FieldOffset(0)] private int _int32;
    [FieldOffset(0)] private uint _uint32;
    [FieldOffset(0)] private float _single;
    [FieldOffset(0)] private long _int64;
    [FieldOffset(0)] private ulong _uint64;
    [FieldOffset(0)] private double _double;
    [FieldOffset(0)] private DateTime _dateTime;
    
    [field: FieldOffset(8)]
    public UnionTypeCode Type { get; private set; } = type;

    public byte Byte
    {
        get => Type == UnionTypeCode.Byte ? _byte : throw new InvalidCastException();
        set
        {
            Type = UnionTypeCode.Byte;
            _byte = value;
        }
    }

    public sbyte SByte
    {
        get => Type == UnionTypeCode.SByte ? _sbyte : throw new InvalidCastException();
        set
        {
            Type = UnionTypeCode.SByte;
            _sbyte = value;
        }
    }

    public short Short
    {
        get => Type == UnionTypeCode.Int16 ? _int16 : throw new InvalidCastException();
        set
        {
            Type = UnionTypeCode.Int16;
            _int16 = value;
        }
    }
    
    public ushort UShort
    {
        get => Type == UnionTypeCode.UInt16 ? _uint16 : throw new InvalidCastException();
        set
        {
            Type = UnionTypeCode.UInt16;
            _uint16 = value;
        }
    }

    public char Char
    {
        get => Type == UnionTypeCode.Char ? _char : throw new InvalidCastException();
        set
        {
            Type = UnionTypeCode.Char;
            _char = value;
        }
    }
    
    public bool Bool
    {
        get => Type == UnionTypeCode.Boolean ? _boolean : throw new InvalidCastException();
        set
        {
            Type = UnionTypeCode.Boolean;
            _boolean = value;
        }
    }

    public int Int
    {
        get => Type == UnionTypeCode.Int32 ? _int32 : throw new InvalidCastException();
        set
        {
            Type = UnionTypeCode.Int32;
            _int32 = value;
        }
    }
    
    public uint UInt
    {
        get => Type == UnionTypeCode.UInt32 ? _uint32 : throw new InvalidCastException();
        set
        {
            Type = UnionTypeCode.UInt32;
            _uint32 = value;
        }
    }
    
    public float Float
    {
        get => Type == UnionTypeCode.Single ? _single : throw new InvalidCastException();
        set
        {
            Type = UnionTypeCode.Single;
            _single = value;
        }
    }
    
    public long Long
    {
        get => Type == UnionTypeCode.Int64 ? _int64 : throw new InvalidCastException();
        set
        {
            Type = UnionTypeCode.Int64;
            _int64 = value;
        }
    }
    
    public ulong ULong
    {
        get => Type == UnionTypeCode.UInt64 ? _uint64 : throw new InvalidCastException();
        set
        {
            Type = UnionTypeCode.UInt64;
            _uint64 = value;
        }
    }
    
    public double Double
    {
        get => Type == UnionTypeCode.Double ? _double : throw new InvalidCastException();
        set
        {
            Type = UnionTypeCode.Double;
            _double = value;
        }
    }
    
    public DateTime DateTime
    {
        get => Type == UnionTypeCode.DateTime ? _dateTime : throw new InvalidCastException();
        set
        {
            Type = UnionTypeCode.DateTime;
            _dateTime = value;
        }
    }

    public Union8(byte value) : this(UnionTypeCode.Byte) =>
        _byte = value;

    public Union8(sbyte value) : this(UnionTypeCode.SByte) =>
        _sbyte = value;

    public Union8(short value) : this(UnionTypeCode.Int16) =>
        _int16 = value;

    public Union8(ushort value) : this(UnionTypeCode.UInt16) =>
        _uint16 = value;

    public Union8(char value) : this(UnionTypeCode.Char) =>
        _char = value;

    public Union8(bool value) : this(UnionTypeCode.Boolean) =>
        _boolean = value;

    public Union8(int value) : this(UnionTypeCode.Int32) =>
        _int32 = value;

    public Union8(uint value) : this(UnionTypeCode.UInt32) => 
        _uint32 = value;

    public Union8(float value) : this(UnionTypeCode.Single) =>
        _single = value;

    public Union8(long value) : this(UnionTypeCode.Int64) =>
        _int64 = value;

    public Union8(ulong value) : this(UnionTypeCode.UInt64) =>
        _uint64 = value;

    public Union8(double value) : this(UnionTypeCode.Double) =>
        _double = value;

    public Union8(DateTime value) : this(UnionTypeCode.DateTime) =>
        _dateTime = value;

    public T Get<T>() where T : unmanaged
    {
        var code = typeof(T).UnionTypeCode;
        return code switch
        {
            UnionTypeCode.Boolean => HyperUnsafe.AsUnmanaged<bool, T>(Bool),
            UnionTypeCode.Char => HyperUnsafe.AsUnmanaged<char, T>(Char),
            UnionTypeCode.SByte => HyperUnsafe.AsUnmanaged<sbyte, T>(SByte),
            UnionTypeCode.Byte => HyperUnsafe.AsUnmanaged<byte, T>(Byte),
            UnionTypeCode.Int16 => HyperUnsafe.AsUnmanaged<short, T>(Short),
            UnionTypeCode.UInt16 => HyperUnsafe.AsUnmanaged<ushort, T>(UShort),
            UnionTypeCode.Int32 => HyperUnsafe.AsUnmanaged<int, T>(Int),
            UnionTypeCode.UInt32 => HyperUnsafe.AsUnmanaged<uint, T>(UInt),
            UnionTypeCode.Single => HyperUnsafe.AsUnmanaged<float, T>(Float),
            UnionTypeCode.Int64 => HyperUnsafe.AsUnmanaged<long, T>(Long),
            UnionTypeCode.UInt64 => HyperUnsafe.AsUnmanaged<ulong, T>(ULong),
            UnionTypeCode.Double => HyperUnsafe.AsUnmanaged<double, T>(Double),
            UnionTypeCode.DateTime => HyperUnsafe.AsUnmanaged<DateTime, T>(DateTime),
            _ => throw new UnionUnsupportedCastException(this, code)
        };
    }

    public void Set<T>(T value) where T : unmanaged
    {
        var code = typeof(T).UnionTypeCode;
        switch (code)
        {
            case UnionTypeCode.Boolean:
                Bool = HyperUnsafe.AsUnmanaged<T, bool>(value);
                break;

            case UnionTypeCode.Char:
                Char = HyperUnsafe.AsUnmanaged<T, char>(value);
                break;
                
            case UnionTypeCode.SByte:
                SByte = HyperUnsafe.AsUnmanaged<T, sbyte>(value);
                break;
                
            case UnionTypeCode.Byte:
                Byte = HyperUnsafe.AsUnmanaged<T, byte>(value);
                break;
                      
            case UnionTypeCode.Int16:
                Short = HyperUnsafe.AsUnmanaged<T, short>(value);
                break;          
            
            case UnionTypeCode.UInt16:
                UShort = HyperUnsafe.AsUnmanaged<T, ushort>(value);
                break;          
           
            case UnionTypeCode.Int32:
                Int = HyperUnsafe.AsUnmanaged<T, int>(value);
                break;    
      
            case UnionTypeCode.UInt32:
                UInt = HyperUnsafe.AsUnmanaged<T, uint>(value);
                break;    
            
            case UnionTypeCode.Single:
                Float = HyperUnsafe.AsUnmanaged<T, float>(value);
                break;    
            
            case UnionTypeCode.Int64:
                Long = HyperUnsafe.AsUnmanaged<T, long>(value);
                break; 
                
            case UnionTypeCode.UInt64:
                ULong = HyperUnsafe.AsUnmanaged<T, ulong>(value);
                break;
            
            case UnionTypeCode.Double:
                Double = HyperUnsafe.AsUnmanaged<T, double>(value); 
                break;
                
            case UnionTypeCode.DateTime:
                DateTime = HyperUnsafe.AsUnmanaged<T, DateTime>(value); 
                break;
            
            default:
                throw new UnionUnsupportedCastException(this, code);
        }
    }
}
