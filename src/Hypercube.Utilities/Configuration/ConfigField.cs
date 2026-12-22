using JetBrains.Annotations;

namespace Hypercube.Utilities.Configuration;

[PublicAPI]
public class ConfigField<T>(string name, T @default)
{
    public event Action<T>? OnValueChanged;

    public readonly string Name = name;
    
    private T _value = @default;

    public T Value
    {
        get => _value;
        set
        {
            _value = value;
            OnValueChanged?.Invoke(value);
        }
    }

    public void SetValue(object obj)
    {
        _value = (T) obj;
        OnValueChanged?.Invoke(_value);
    }

    public static implicit operator T(ConfigField<T> field) => field.Value;
}