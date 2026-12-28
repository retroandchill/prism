namespace Prism.Symbols;

[Flags]
public enum TypeCompareKind : uint
{
    ConsiderEverything = 0,
    IgnoreMutability = 1 << 0,
}
