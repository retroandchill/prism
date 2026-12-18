namespace Prism.Syntax;

public static class SyntaxExtensions
{
    extension(BaseTypeDeclarationSyntax syntax)
    {
        public GenericParameterListSyntax? GenericParameters
        {
            get
            {
                return syntax switch
                {
                    ClassDeclarationSyntax cls => cls.GenericParameters,
                    ConceptDeclarationSyntax cpt => cpt.GenericParameters,
                    EnumDeclarationSyntax or AttributeDeclarationSyntax => null,
                };
            }
        }

        public ConstraintListSyntax? Constraints
        {
            get
            {
                return syntax switch
                {
                    ClassDeclarationSyntax cls => cls.Constraints,
                    ConceptDeclarationSyntax cpt => cpt.Constraints,
                    EnumDeclarationSyntax or AttributeDeclarationSyntax => null,
                };
            }
        }
    }
}
