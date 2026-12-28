using MagicArchive;

namespace Prism.Metadata;

[Archivable]
public readonly partial record struct TypeParameterAttributes
{
    [ArchiveInclude]
    private readonly uint _value;

    private TypeParameterAttributes(uint value)
    {
        _value = value;
    }
}
