using Core;
using Core.Abstractions;
using Core.Storage;

namespace Cli;

public static class StoreFactory
{
    public static IOrderStore Create(string[] args, string dataFilePath)
    {
        bool useMemory = args.Contains("--memory");
        bool useCache = args.Contains("--cache");

        IOrderStore store = useMemory
            ? new InMemoryOrderStore(SampleData.Orders())
            : new FileOrderStore(dataFilePath);

        if (useCache)
        {
            store = new CachingOrderStore(store);
        }

        return store;
    }
}
