using System.Diagnostics;
using Prism.Metadata.Builders;
using Prism.Metadata.Serialization;
using Prism.Utils;
using Riok.Mapperly.Abstractions;
using Riok.Mapperly.Abstractions.ReferenceHandling;

namespace Prism.Metadata.Symbols;

public sealed partial class LabelDefinition
{
    private readonly MetadataReader? _reader;

    internal LabelDefinition(LabelHandle handle, string name, FunctionHandle function, MetadataReader reader)
    {
        Handle = handle;
        Name = name;
        FunctionHandle = function;
        _reader = reader;
    }

    [MapperConstructor]
    private LabelDefinition(LabelHandle handle, string name)
    {
        Handle = handle;
        Name = name;
    }

    public LabelHandle Handle { get; }

    public string Name { get; }

    public FunctionHandle FunctionHandle { get; private set; }

    public FunctionDefinition Function
    {
        get { return LazyComputation.LazyCompute(ref field, this, static @this =>
            {
                Debug.Assert(@this._reader is not null);
                return @this._reader.GetFunction(@this.FunctionHandle);
            }); }
        private set
        {
            field = value;
            FunctionHandle = value.Handle;
        }
    }

    [Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target, UseReferenceHandling = true)]
    [UseStaticMapper(typeof(FunctionDefinition.Mapper))]
    internal static partial class Mapper
    {
        public static partial LabelDefinition Map(
            LabelDefinitionBuilder builder,
            [ReferenceHandler] IReferenceHandler handler
        );
    }
}
