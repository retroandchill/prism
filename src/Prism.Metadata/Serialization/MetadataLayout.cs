// @file MetadataDescriptor.cs
//
// @copyright Copyright (c) 2026 Retro & Chill. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

using System.Buffers;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Runtime.InteropServices;
using MagicArchive;
using MagicArchive.Utilities;
using ZLinq;

namespace Prism.Metadata.Serialization;

internal readonly struct MetadataHeap(ReadOnlyMemory<byte> data, int count)
{
    public ReadOnlySpan<byte> Span => Memory.Span;

    public ReadOnlyMemory<byte> Memory { get; } = data;

    public int Count { get; } = count;
}

[Archivable(GenerateType.Custom)]
internal partial struct MetadataLayout
{
    public MetadataHeader Header { get; private set; }

    public MetadataHeap StringHeap { get; private set; }

    public MetadataHeap BlobHeap { get; private set; }

    public ImmutableArray<AssemblyReferenceRow> AssemblyReferences { get; private set; }

    public ImmutableArray<NamespaceDefRow> NamespaceDefinitions { get; private set; }

    public ImmutableArray<NamespaceRefRow> NamespaceReferences { get; private set; }

    public ImmutableArray<TypeDefinitionRow> TypeDefinitions { get; private set; }

    public ImmutableArray<TypeReferenceRow> TypeReferences { get; private set; }

    public MetadataHeap TypeSpecHeap { get; private set; }

    public ImmutableArray<TypeAliasRow> TypeAliases { get; private set; }

    public ImmutableArray<TypeParameterRow> TypeParameters { get; private set; }

    public ImmutableArray<ConstantParameterRow> ConstantParameters { get; private set; }

    public ImmutableArray<VariableRow> Variables { get; private set; }

    public ImmutableArray<FunctionRow> Functions { get; private set; }

    public ImmutableArray<ParameterRow> Parameters { get; private set; }

    public ImmutableArray<PropertyRow> Properties { get; private set; }

    public ImmutableArray<EnumOrdinalRow> EnumOrdinals { get; private set; }

    public ImmutableArray<CustomAttributeRow> CustomAttributes { get; private set; }

    public ImmutableArray<LabelRow> Labels { get; private set; }

    public ImmutableArray<LocalVariableRow> LocalVariables { get; private set; }

    public ImmutableArray<PropertyAssociationRow> PropertyAssociations { get; private set; }

    public ImmutableArray<ConceptSatisfactionRow> ConceptSatisfactions { get; private set; }

    public ImmutableArray<MethodImplementationRow> MethodImplementations { get; private set; }

    public ImmutableArray<PropertyImplementationRow> PropertyImplementations { get; private set; }

    public ImmutableArray<TypeParameterConstraintRow> TypeParameterConstraints { get; private set; }

    public ImmutableArray<VariableReferenceRow> VariableReferences { get; private set; }

    public ImmutableArray<FunctionReferenceRow> FunctionReferences { get; private set; }

    public ImmutableArray<PropertyReferenceRow> PropertyReferences { get; private set; }

    public ImmutableArray<VariableInitializerRow> VariableInitializerLookup { get; private set; }

    public ImmutableArray<FunctionBodyRow> FunctionBodyLookup { get; private set; }

    public MetadataHeap LooseExpressionHeap { get; private set; }

    public MetadataHeap StatementBodyHeap { get; private set; }

    public static MetadataLayout Create(AssemblyDefinition assembly)
    {
        using var strings = new StringHeapBuilder();
        using var blobs = new BlobHeapBuilder();
        using var typeSpecs = new TypeSpecHeapBuilder();
        using var looseExpressions = new LooseExpressionHeapBuilder();
        using var statementBodies = new StatementBodyHeapBuilder();

        var mapper = new MetadataRowMapper(strings, blobs, typeSpecs, looseExpressions);

        var target = new MetadataLayout
        {
            Header = new MetadataHeader(mapper.Map(assembly.Identity), assembly.TargetInfo),
            AssemblyReferences = mapper.Map(assembly.ReferencedAssemblies),
            NamespaceDefinitions = mapper.Map(assembly.DefinedNamespaces),
            NamespaceReferences = mapper.Map(assembly.ReferencedNamespaces),
            TypeDefinitions = mapper.Map(assembly.DefinedTypes),
            TypeReferences = mapper.Map(assembly.ReferencedTypes),
            TypeAliases = mapper.Map(assembly.TypeAliases),
            TypeParameters = mapper.Map(assembly.TypeParameters),
            ConstantParameters = mapper.Map(assembly.ConstantParameters),
            Variables = mapper.Map(assembly.Variables),
            Functions = mapper.Map(assembly.Functions),
            Parameters = mapper.Map(assembly.Parameters),
            Properties = mapper.Map(assembly.Properties),
            EnumOrdinals = mapper.Map(assembly.EnumOrdinals),
            CustomAttributes = mapper.Map(assembly.CustomAttributes),
            Labels = mapper.Map(assembly.Labels),
            LocalVariables = mapper.Map(assembly.LocalVariables),
            PropertyAssociations = CreatePropertyAssociationRows(),
        };

        var conceptSatisfactions = ImmutableArray.CreateBuilder<ConceptSatisfactionRow>();
        var methodImplementations = ImmutableArray.CreateBuilder<MethodImplementationRow>();
        var propertyImplementations = ImmutableArray.CreateBuilder<PropertyImplementationRow>();

        foreach (var type in assembly.DefinedTypes)
        {
            foreach (var concept in type.Concepts)
            {
                conceptSatisfactions.Add(new ConceptSatisfactionRow(type.Handle, mapper.MapType(concept)));
            }

            foreach (var (original, implementation) in type.MethodImplementations.AsValueEnumerable())
            {
                methodImplementations.Add(
                    new MethodImplementationRow(type.Handle, original.Handle, implementation.Handle)
                );
            }

            foreach (var (original, implementation) in type.PropertyImplementations.AsValueEnumerable())
            {
                propertyImplementations.Add(
                    new PropertyImplementationRow(type.Handle, original.Handle, implementation.Handle)
                );
            }
        }

        target.ConceptSatisfactions = conceptSatisfactions.DrainToImmutable();
        target.MethodImplementations = methodImplementations.DrainToImmutable();
        target.PropertyImplementations = propertyImplementations.DrainToImmutable();
        target.TypeParameterConstraints = assembly
            .TypeParameters.AsValueEnumerable()
            .SelectMany(
                x => x.ConstraintTypes.AsValueEnumerable(),
                (x, y) => new TypeParameterConstraintRow(x.Handle, mapper.MapType(y))
            )
            .ToImmutableArray();

        target.VariableReferences = mapper.Map(assembly.ReferencedVariables);
        target.FunctionReferences = mapper.Map(assembly.ReferencedFunctions);
        target.PropertyReferences = mapper.Map(assembly.ReferencedProperties);
        target.VariableInitializerLookup =
        [
            .. assembly.VariableInitializers.Select(x => new VariableInitializerRow(
                x.Key,
                // ReSharper disable once AccessToDisposedClosure
                looseExpressions.Add(mapper.Map(x.Value))
            )),
        ];
        target.FunctionBodyLookup =
        [
            .. assembly.FunctionBodies.Select(x => new FunctionBodyRow(
                x.Key,
                // ReSharper disable once AccessToDisposedClosure
                statementBodies.Add(mapper.Map(x.Value))
            )),
        ];

        // We have to do the heaps last to ensure everything in them gets written correctly
        target.StringHeap = FinalizeHeap(strings);
        target.BlobHeap = FinalizeHeap(blobs);
        target.TypeSpecHeap = FinalizeHeap(typeSpecs);
        target.LooseExpressionHeap = FinalizeHeap(looseExpressions);
        target.StatementBodyHeap = FinalizeHeap(statementBodies);

        return target;

        ImmutableArray<PropertyAssociationRow> CreatePropertyAssociationRows()
        {
            var builder = ImmutableArray.CreateBuilder<PropertyAssociationRow>();
            foreach (var property in assembly.Properties)
            {
                foreach (var method in property.GetMethods)
                {
                    builder.Add(new PropertyAssociationRow(property.Handle, method.Handle));
                }

                if (property.SetMethod is not null)
                {
                    builder.Add(new PropertyAssociationRow(property.Handle, property.SetMethod.Handle));
                }

                if (property.BackingField is not null)
                {
                    builder.Add(new PropertyAssociationRow(property.Handle, property.BackingField.Handle));
                }
            }

            return builder.DrainToImmutable();
        }
    }

    private static MetadataHeap FinalizeHeap(IHeapBuilder builder)
    {
        return new MetadataHeap(builder.Data, builder.Count);
    }

    static void IArchivable<MetadataLayout>.Serialize<TBufferWriter>(
        ref ArchiveWriter<TBufferWriter> writer,
        scoped in MetadataLayout value
    )
    {
        writer.WriteArchivable(value.Header);

        Span<SectionHeader> sectionHeaders = stackalloc SectionHeader[Sections.Length];
        for (var i = 0; i < Sections.Length; i++)
        {
            sectionHeaders[i] = new SectionHeader(0, 0, 0, 0);
        }

        var tempBuffer = ReusableLinkedArrayBufferWriterPool.Rent();
        try
        {
            var currentSection = 0;
            var currentOffset = 0;

            var tempWriter = ArchiveWriter.Create(ref tempBuffer, writer.State);

            WriteHeap(
                ref tempWriter,
                value.StringHeap,
                sectionHeaders,
                Section.StringTable,
                ref currentSection,
                ref currentOffset
            );
            WriteHeap(
                ref tempWriter,
                value.BlobHeap,
                sectionHeaders,
                Section.Blobs,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.AssemblyReferences,
                sectionHeaders,
                Section.AssemblyReferences,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.NamespaceDefinitions,
                sectionHeaders,
                Section.NamespaceDefs,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.NamespaceReferences,
                sectionHeaders,
                Section.NamespaceRefs,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.TypeDefinitions,
                sectionHeaders,
                Section.TypeDefs,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.TypeReferences,
                sectionHeaders,
                Section.TypeRefs,
                ref currentSection,
                ref currentOffset
            );
            WriteHeap(
                ref tempWriter,
                value.TypeSpecHeap,
                sectionHeaders,
                Section.TypeSpecs,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.TypeAliases,
                sectionHeaders,
                Section.TypeAliases,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.TypeParameters,
                sectionHeaders,
                Section.TypeParameters,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.ConstantParameters,
                sectionHeaders,
                Section.ConstantParameters,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.Variables,
                sectionHeaders,
                Section.Variables,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.Functions,
                sectionHeaders,
                Section.Functions,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.Parameters,
                sectionHeaders,
                Section.Parameters,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.EnumOrdinals,
                sectionHeaders,
                Section.EnumOrdinals,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.Properties,
                sectionHeaders,
                Section.Properties,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.CustomAttributes,
                sectionHeaders,
                Section.CustomAttributes,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.Labels,
                sectionHeaders,
                Section.Labels,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.LocalVariables,
                sectionHeaders,
                Section.LocalVariables,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.PropertyAssociations,
                sectionHeaders,
                Section.PropertyAssociations,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.ConceptSatisfactions,
                sectionHeaders,
                Section.ConceptSatisfactions,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.MethodImplementations,
                sectionHeaders,
                Section.MethodImplementations,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.PropertyImplementations,
                sectionHeaders,
                Section.PropertyImplementations,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.TypeParameterConstraints,
                sectionHeaders,
                Section.TypeParameterConstraints,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.VariableReferences,
                sectionHeaders,
                Section.VariableRefs,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.FunctionReferences,
                sectionHeaders,
                Section.FunctionRefs,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.PropertyReferences,
                sectionHeaders,
                Section.PropertyRefs,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.VariableInitializerLookup,
                sectionHeaders,
                Section.VariableInitializers,
                ref currentSection,
                ref currentOffset
            );
            WriteRows(
                ref tempWriter,
                value.FunctionBodyLookup,
                sectionHeaders,
                Section.FunctionBodies,
                ref currentSection,
                ref currentOffset
            );
            WriteHeap(
                ref tempWriter,
                value.LooseExpressionHeap,
                sectionHeaders,
                Section.LooseExpressions,
                ref currentSection,
                ref currentOffset
            );
            WriteHeap(
                ref tempWriter,
                value.StatementBodyHeap,
                sectionHeaders,
                Section.StatementBodies,
                ref currentSection,
                ref currentOffset
            );

            tempWriter.Flush();

            writer.WriteSpan(sectionHeaders);
            tempBuffer.WriteToAndReset(ref writer);
        }
        finally
        {
            ReusableLinkedArrayBufferWriterPool.Return(tempBuffer);
        }
    }

    private static void WriteHeap<TBufferWriter>(
        ref ArchiveWriter<TBufferWriter> writer,
        MetadataHeap heap,
        scoped Span<SectionHeader> sectionHeaders,
        Section section,
        ref int sectionIndex,
        ref int currentOffset
    )
        where TBufferWriter : IBufferWriter<byte>
    {
        sectionHeaders[sectionIndex++] = new SectionHeader(section, currentOffset, heap.Memory.Length, heap.Count);
        writer.WriteMetadataBytes(heap.Span);
        currentOffset += heap.Memory.Length;
        writer.Flush();
    }

    private static void WriteRows<T, TBufferWriter>(
        ref ArchiveWriter<TBufferWriter> writer,
        ImmutableArray<T> rows,
        scoped Span<SectionHeader> sectionHeaders,
        Section section,
        ref int sectionIndex,
        ref int currentOffset
    )
        where T : struct, IArchivable<T>, IFixedSizeArchivable
        where TBufferWriter : IBufferWriter<byte>
    {
        var totalSize = T.Size * rows.Length;
        sectionHeaders[sectionIndex++] = new SectionHeader(section, currentOffset, totalSize, rows.Length);
        writer.WriteMetadataRows(rows.AsSpan());
        currentOffset += totalSize;
        writer.Flush();
    }

    static void IArchivable<MetadataLayout>.Deserialize(ref ArchiveReader reader, scoped ref MetadataLayout value)
    {
        value.Header = reader.ReadArchivable<MetadataHeader>();

        SectionHeader[]? rentedHeaders = null;
        try
        {
            Span<SectionHeader> sectionHeaders = stackalloc SectionHeader[Sections.Length];
            if (!reader.TryReadInto(sectionHeaders, out var length))
            {
                rentedHeaders = ArrayPool<SectionHeader>.Shared.Rent(length);
                sectionHeaders = rentedHeaders.AsSpan(0, length);
                var read = reader.TryReadInto(sectionHeaders, out _);
                Debug.Assert(read);
            }

            sectionHeaders.Sort();

            var start = reader.ConsumedBytes;
            foreach (var header in sectionHeaders)
            {
                Debug.Assert(header.Offset == reader.ConsumedBytes - start);
                ReadSection(ref reader, header, ref value);
            }
        }
        finally
        {
            if (rentedHeaders is not null)
                ArrayPool<SectionHeader>.Shared.Return(rentedHeaders);
        }
    }

    private static void ReadSection(ref ArchiveReader reader, SectionHeader header, scoped ref MetadataLayout value)
    {
        switch (header.Kind)
        {
            case Section.StringTable:
                value.StringHeap = ReadMetadataHeap(ref reader, header.Size, header.Count);
                break;
            case Section.Blobs:
                value.BlobHeap = ReadMetadataHeap(ref reader, header.Size, header.Count);
                break;
            case Section.AssemblyReferences:
                value.AssemblyReferences = ReadMetadataRows<AssemblyReferenceRow>(ref reader, header.Count);
                break;
            case Section.NamespaceDefs:
                value.NamespaceDefinitions = ReadMetadataRows<NamespaceDefRow>(ref reader, header.Count);
                break;
            case Section.NamespaceRefs:
                value.NamespaceReferences = ReadMetadataRows<NamespaceRefRow>(ref reader, header.Count);
                break;
            case Section.TypeDefs:
                value.TypeDefinitions = ReadMetadataRows<TypeDefinitionRow>(ref reader, header.Count);
                break;
            case Section.TypeRefs:
                value.TypeReferences = ReadMetadataRows<TypeReferenceRow>(ref reader, header.Count);
                break;
            case Section.TypeSpecs:
                value.TypeSpecHeap = ReadMetadataHeap(ref reader, header.Size, header.Count);
                break;
            case Section.TypeAliases:
                value.TypeAliases = ReadMetadataRows<TypeAliasRow>(ref reader, header.Count);
                break;
            case Section.TypeParameters:
                value.TypeParameters = ReadMetadataRows<TypeParameterRow>(ref reader, header.Count);
                break;
            case Section.ConstantParameters:
                value.ConstantParameters = ReadMetadataRows<ConstantParameterRow>(ref reader, header.Count);
                break;
            case Section.Variables:
                value.Variables = ReadMetadataRows<VariableRow>(ref reader, header.Count);
                break;
            case Section.Functions:
                value.Functions = ReadMetadataRows<FunctionRow>(ref reader, header.Count);
                break;
            case Section.Parameters:
                value.Parameters = ReadMetadataRows<ParameterRow>(ref reader, header.Count);
                break;
            case Section.EnumOrdinals:
                value.EnumOrdinals = ReadMetadataRows<EnumOrdinalRow>(ref reader, header.Count);
                break;
            case Section.Properties:
                value.Properties = ReadMetadataRows<PropertyRow>(ref reader, header.Count);
                break;
            case Section.CustomAttributes:
                value.CustomAttributes = ReadMetadataRows<CustomAttributeRow>(ref reader, header.Count);
                break;
            case Section.Labels:
                value.Labels = ReadMetadataRows<LabelRow>(ref reader, header.Count);
                break;
            case Section.LocalVariables:
                value.LocalVariables = ReadMetadataRows<LocalVariableRow>(ref reader, header.Count);
                break;
            case Section.PropertyAssociations:
                value.PropertyAssociations = ReadMetadataRows<PropertyAssociationRow>(ref reader, header.Count);
                break;
            case Section.ConceptSatisfactions:
                value.ConceptSatisfactions = ReadMetadataRows<ConceptSatisfactionRow>(ref reader, header.Count);
                break;
            case Section.MethodImplementations:
                value.MethodImplementations = ReadMetadataRows<MethodImplementationRow>(ref reader, header.Count);
                break;
            case Section.PropertyImplementations:
                value.PropertyImplementations = ReadMetadataRows<PropertyImplementationRow>(ref reader, header.Count);
                break;
            case Section.TypeParameterConstraints:
                value.TypeParameterConstraints = ReadMetadataRows<TypeParameterConstraintRow>(ref reader, header.Count);
                break;
            case Section.VariableRefs:
                value.VariableReferences = ReadMetadataRows<VariableReferenceRow>(ref reader, header.Count);
                break;
            case Section.FunctionRefs:
                value.FunctionReferences = ReadMetadataRows<FunctionReferenceRow>(ref reader, header.Count);
                break;
            case Section.PropertyRefs:
                value.PropertyReferences = ReadMetadataRows<PropertyReferenceRow>(ref reader, header.Count);
                break;
            case Section.VariableInitializers:
                value.VariableInitializerLookup = ReadMetadataRows<VariableInitializerRow>(ref reader, header.Count);
                break;
            case Section.FunctionBodies:
                value.FunctionBodyLookup = ReadMetadataRows<FunctionBodyRow>(ref reader, header.Count);
                break;
            case Section.LooseExpressions:
                value.LooseExpressionHeap = ReadMetadataHeap(ref reader, header.Size, header.Count);
                break;
            case Section.StatementBodies:
                value.StatementBodyHeap = ReadMetadataHeap(ref reader, header.Size, header.Count);
                break;
            default:
                throw new ArchiveSerializationException($"Unexpected section kind: {header.Kind}");
        }
    }

    private static MetadataHeap ReadMetadataHeap(ref ArchiveReader reader, int length, int count)
    {
        ref var start = ref reader.GetSpanReference(length);
        var span = MemoryMarshal.CreateReadOnlySpan(ref start, length);
        var result = new MetadataHeap(span.ToArray(), count);
        reader.Advance(length);
        return result;
    }

    private static ImmutableArray<T> ReadMetadataRows<T>(ref ArchiveReader reader, int count)
        where T : IFixedSizeArchivable
    {
        var rows = reader.ReadMetadataRows<T>(count);
        return ImmutableCollectionsMarshal.AsImmutableArray(rows);
    }
}
