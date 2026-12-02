using System.Diagnostics;
using Prism.Metadata.Builders;
using Prism.Metadata.Serialization;
using Prism.Utils;
using Riok.Mapperly.Abstractions;
using Riok.Mapperly.Abstractions.ReferenceHandling;

namespace Prism.Metadata.Symbols;

public sealed partial class LocalVariableDefinition
{
    private readonly MetadataReader? _reader;
    private readonly TypeHandle _typeHandle;

    internal LocalVariableDefinition(
        LocalVariableHandle handle,
        string name,
        TypeHandle type,
        FunctionHandle function,
        MetadataReader reader
    )
    {
        Handle = handle;
        Name = name;
        _typeHandle = type;
        FunctionHandle = function;
        _reader = reader;
    }

    [MapperConstructor]
    private LocalVariableDefinition(LocalVariableHandle handle, string name)
    {
        Handle = handle;
        Name = name;
    }

    public LocalVariableHandle Handle { get; }

    public string Name { get; }

    public TypeDescriptor Type
    {
        get { return LazyComputation.LazyComputeUnion(ref field, this, static @this =>
            {
                Debug.Assert(@this._reader is not null);
                return @this._reader.GetTypeDescriptor(@this._typeHandle);
            }); }
        private set;
    }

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
    [UseStaticMapper(typeof(DescriptorMapper))]
    [UseStaticMapper(typeof(FunctionDefinition.Mapper))]
    internal static partial class Mapper
    {
        public static partial LocalVariableDefinition Map(
            LocalVariableDefinitionBuilder builder,
            [ReferenceHandler] IReferenceHandler handler
        );
    }
}
