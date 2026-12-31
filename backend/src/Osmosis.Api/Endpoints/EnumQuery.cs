namespace Osmosis.Api.Endpoints;

/// <summary>Reads an enum from the query string in the same camelCase the JSON uses; built-in binding is case-sensitive.</summary>
public readonly record struct EnumQuery<T>(T Value) where T : struct, Enum
{
    public static bool TryParse(string? text, out EnumQuery<T> result)
    {
        var valid = Enum.TryParse<T>(text, ignoreCase: true, out var value) && Enum.IsDefined(value);
        result = new EnumQuery<T>(value);
        return valid;
    }
}
