namespace Prism;

public enum FunctionKind
{
    Ordinary,
    Constructor,
    GlobalConstructor,
    PropertyGet,
    PropertyGetRef,
    PropertyGetMut,
    PropertyTake,
    PropertySet,
    ExplicitImplementation,
    Destructor,
}
