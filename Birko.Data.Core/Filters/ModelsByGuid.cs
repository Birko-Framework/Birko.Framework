using Birko.Data.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Text;

namespace Birko.Data.Filters
{
    public class ModelsByGuid<TModel> : IFilter<TModel>
         where TModel : AbstractModel
    {
        private IEnumerable<Guid> _guids = Array.Empty<Guid>();

        /// <summary>
        /// The identifiers to match. SH-L134: null is refused. It used to make <see cref="Filter"/> answer no filter, which a
        /// store reads as every row, while an empty list matches none.
        /// </summary>
        public IEnumerable<Guid> Guids
        {
            get => _guids;
            set => _guids = value ?? throw new ArgumentNullException(nameof(value), "ModelsByGuid needs identifiers: null would mean every row.");
        }

        public ModelsByGuid(IEnumerable<Guid> guids)
        {
            Guids = guids ?? throw new ArgumentNullException(nameof(guids), "ModelsByGuid needs identifiers: null would mean every row.");
        }

        public virtual Expression<Func<TModel, bool>>? Filter()
        {
            return (x) => x.Guid != null && Guids.Contains(x.Guid.Value);
        }
    }
}
