namespace Prism.Utils;

public static class CollectionExtensions
{
    public static void AddIfNotNull<T>(this ICollection<T> collection, T? item)
        where T : class
    {
        if (item is not null)
        {
            collection.Add(item);
        }
    }
}
