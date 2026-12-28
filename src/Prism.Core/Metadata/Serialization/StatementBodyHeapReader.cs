using MagicArchive;
using Prism.Metadata.BoundTree;
using Prism.Metadata.BoundTree.Serialized;
using Prism.Utils;

namespace Prism.Metadata.Serialization;

internal sealed class StatementBodyHeapReader(
    ReadOnlyMemory<byte> buffer,
    int totalItems,
    MetadataReader metadataReader
)
    : HeapReader<MetadataStatement>(buffer, totalItems, StatementBodyHeapMetadata.HandleShift),
        IHeapReader<LooseExpressionHeapReader>
{
    private readonly MetadataBoundTreeReader _mapper = new(metadataReader);

    protected override MetadataStatement Read(ref ArchiveReader reader)
    {
        var expressionEntry = reader.ReadValue<MetadataStatementEntry>().RequireNonNull();
        return _mapper.Map(expressionEntry);
    }

    public static LooseExpressionHeapReader Create(ReadOnlyMemory<byte> buffer, int totalItems, MetadataReader reader)
    {
        return new LooseExpressionHeapReader(buffer, totalItems, reader);
    }
}
