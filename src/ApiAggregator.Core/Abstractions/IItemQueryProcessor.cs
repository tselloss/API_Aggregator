using ApiAggregator.Core.Models;

namespace ApiAggregator.Core.Abstractions;

public interface IItemQueryProcessor
{
    ItemPage Apply(IEnumerable<AggregatedItem> items, AggregationQuery query);
}
