using System.Threading.Tasks;

namespace Birko.Data.Migrations.InfluxDB.Context
{
    /// <summary>
    /// TASK-1176 (CR-M108): the one place a synchronous migration member blocks on the InfluxDB SDK. InfluxDB.Client 5 has a
    /// synchronous query API (<c>GetQueryApiSync</c>, used wherever a sync member queries) and no synchronous write, delete or
    /// bucket API, while <c>IDataMigrator</c>, <c>ISchemaBuilder</c> and the sync half of <c>IMigrationStore</c> are synchronous
    /// on every backend. So those calls wait here, and every <c>*Async</c> member awaits the SDK itself instead.
    /// </summary>
    internal static class InfluxSync
    {
        public static T Wait<T>(Task<T> task) => task.GetAwaiter().GetResult();

        public static void Wait(Task task) => task.GetAwaiter().GetResult();
    }
}
