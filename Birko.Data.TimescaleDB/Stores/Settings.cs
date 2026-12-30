using Birko.Data.Stores;
using Birko.Data.SQL.Stores;

namespace Birko.Data.SQL.TimescaleDB.Stores
{
    /// <summary>
    /// Settings for TimescaleDB connections.
    /// Extends SqlSettings with TimescaleDB-specific hypertable configuration.
    /// </summary>
    public class TimescaleDBSettings : SqlSettings, Models.ILoadable<TimescaleDBSettings>
    {
        #region Properties

        /// <summary>
        /// Gets or sets the name of the time column used for hypertable partitioning.
        /// Defaults to "timestamp".
        /// </summary>
        public string TimeColumn { get; set; } = "timestamp";

        /// <summary>
        /// Gets or sets the chunk time interval for hypertable partitioning.
        /// Defaults to "7 days".
        /// </summary>
        public string ChunkTimeInterval { get; set; } = "7 days";

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the TimescaleDBSettings class.
        /// </summary>
        /// <summary>TASK-183, SH-L255: the default port is set here too, so a configuration-bound instance has 5432, not 0.</summary>
        public TimescaleDBSettings() : base() { Port = 5432; }

        /// <summary>
        /// Initializes a new instance with all connection parameters.
        /// </summary>
        /// <param name="location">The server location or host.</param>
        /// <param name="name">The database or service name.</param>
        /// <param name="username">The authentication username.</param>
        /// <param name="password">The authentication password.</param>
        /// <param name="port">The connection port.</param>
        /// <param name="timeColumn">The time column name for hypertable partitioning.</param>
        /// <param name="chunkTimeInterval">The chunk time interval for hypertable partitioning.</param>
        /// <param name="useSecure">Whether to require TLS (<c>SSL Mode=Require</c>); TASK-183, SH-L253: the constructor had no way to set it.</param>
        public TimescaleDBSettings(string location, string name, string username, string password, int port, string timeColumn = "timestamp", string chunkTimeInterval = "7 days", bool useSecure = false)
            : base(location, name, username, password, port, useSecure)
        {
            TimeColumn = timeColumn;
            ChunkTimeInterval = chunkTimeInterval;
        }

        /// <remarks>
        /// TASK-653 (SH-M279): composed by PostgreSQL's one producer (the same driver), which quotes a credential instead
        /// of interpolating it.
        /// </remarks>
        public override string GetConnectionString()
            => Birko.Data.SQL.PostgreSQL.Stores.PostgreSqlSettings.ComposeConnectionString(
                Location, Port, UserName, Password, Name, ConnectionTimeout, CommandTimeout, UseSecure);

        #endregion

        /// <summary>
        /// TASK-1155: the time column and chunk interval are part of the identity, because they decide what the connector
        /// cached under it creates (a hypertable on that column, the Guid key left out, TASK-567). Without them two settings for
        /// one database shared the connector made first: measured, a store with a <c>Ts</c> column on a connector configured
        /// for <c>At</c> kept the Guid key and made a plain table, which refused a duplicate Create (CI's TASK-1155 failure,
        /// whenever a test class with another time column ran first). As TASK-164 did for the other settings classes.
        /// </summary>
        public override string GetId() => $"{base.GetId()}:{TimeColumn}:{ChunkTimeInterval}";

        #region ILoadable Implementation

        /// <summary>
        /// Loads values from another TimescaleDBSettings instance.
        /// </summary>
        /// <param name="data">The settings to load from.</param>
        public void LoadFrom(TimescaleDBSettings data)
        {
            if (data != null)
            {
                base.LoadFrom((SqlSettings)data);
                TimeColumn = data.TimeColumn;
                ChunkTimeInterval = data.ChunkTimeInterval;
            }
        }

        /// <remarks>SH-M276 (TASK-164): the override a base-typed copy reaches. Without it the copy went to
        /// SqlSettings and dropped TimeColumn and ChunkTimeInterval, which the hypertable is created from.</remarks>
        public override void LoadFrom(Birko.Configuration.Settings data)
        {
            if (data is TimescaleDBSettings timescaleData)
            {
                LoadFrom(timescaleData);
            }
            else
            {
                base.LoadFrom(data);
            }
        }

        #endregion
    }
}
