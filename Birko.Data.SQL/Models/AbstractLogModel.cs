using System;
using System.Collections.Generic;
using System.Text;
using Birko.Data.SQL.Attributes;
using Birko.Data.ViewModels;

namespace Birko.Data.Models
{
    public abstract class AbstractDatabaseLogModel : AbstractLogModel
    {
        //overide from AbstractModel
        [UniqueField]
        [PrimaryField]
        public override Guid? Guid { get; set; } = null;

        // Instants, stamped from DateTime.UtcNow, so [UtcField]: stored timezone-aware and read back as DateTimeKind.Utc on
        // every SQL provider (TASK-1027). Mapped as wall clocks before, they read back Unspecified, and a consumer calling
        // ToUniversalTime() on one shifted it by the machine's offset (DraCode's stats). A table created before this keeps
        // its wall-clock column until the consumer runs PlanRepair's type change; it reads correctly meanwhile.
        [UtcField]
        public override DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        [UtcField]
        public override DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        [UtcField]
        public override DateTime? PrevUpdatedAt { get; set; } = null;
    }
}
