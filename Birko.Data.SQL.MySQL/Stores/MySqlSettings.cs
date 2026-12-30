using System;
using Birko.Configuration;
using Birko.Data.Models;
using Birko.Data.SQL.Stores;

namespace Birko.Data.SQL.MySQL.Stores
{
    /// <summary>
    /// MySQL-specific settings.
    /// Adds BulkInsertBatchSize configuration.
    /// </summary>
    public class MySqlSettings : SqlSettings, ILoadable<MySqlSettings>
    {
        /// <summary>
        /// Gets or sets the batch size for bulk insert operations. Default is 1000.
        /// Limited by MySQL's 65535 total parameter limit.
        /// </summary>
        public int BulkInsertBatchSize { get; set; } = 1000;

        /// <summary>TASK-183, SH-L255: the default port is set here too, so a configuration-bound instance has 3306, not 0.</summary>
        public MySqlSettings() : base() { Port = 3306; }

        public MySqlSettings(string location, string name, string? username = null, string? password = null, int port = 3306, bool useSecure = false)
            : base(location, name, username, password, port, useSecure) { }

        public override string GetConnectionString()
            => ComposeConnectionString(Location, Port, UserName, Password, Name, ConnectionTimeout, UseSecure, CommandTimeout);

        /// <summary>
        /// The one producer of a MySQL connection string (TASK-653, SH-M280): <see cref="GetConnectionString"/> and the
        /// connector's plain-<see cref="RemoteSettings"/> path compose through it.
        /// </summary>
        /// <remarks>
        /// Composed with <see cref="MySqlConnector.MySqlConnectionStringBuilder"/>, which quotes a value containing
        /// <c>;</c>, <c>=</c> or a quote. Interpolated, a password ending <c>;Server=evil</c> moved the connection to
        /// another host and <c>;SslMode=None</c> dropped TLS (measured). A null timeout leaves the key out.
        /// </remarks>
        public static string ComposeConnectionString(string? server, int port, string? userName, string? password, string? database,
            int? connectionTimeout, bool useSecure, int? commandTimeout = null)
        {
            var builder = new MySqlConnector.MySqlConnectionStringBuilder
            {
                Port = (uint)port,
            };
            // TASK-183, SH-L264: an empty value is left out, as unset; it was written as "User ID=;Password=;".
            if (!string.IsNullOrEmpty(server)) builder.Server = server;
            if (!string.IsNullOrEmpty(userName)) builder.UserID = userName;
            if (!string.IsNullOrEmpty(password)) builder.Password = password;
            if (!string.IsNullOrEmpty(database)) builder.Database = database;
            // TASK-183, SH-L251: the command timeout was carried and never emitted.
            if (commandTimeout.HasValue) builder.DefaultCommandTimeout = (uint)commandTimeout.Value;
            if (connectionTimeout.HasValue)
            {
                builder.ConnectionTimeout = (uint)connectionTimeout.Value;
            }
            if (useSecure)
            {
                builder.SslMode = MySqlConnector.MySqlSslMode.Required;
            }
            return builder.ConnectionString;
        }

        public void LoadFrom(MySqlSettings data)
        {
            if (data != null)
            {
                base.LoadFrom((SqlSettings)data);
                BulkInsertBatchSize = data.BulkInsertBatchSize;
            }
        }

        public override void LoadFrom(Birko.Configuration.Settings data)
        {
            if (data is MySqlSettings myData)
            {
                LoadFrom(myData);
            }
            else
            {
                base.LoadFrom(data);
            }
        }
    }
}
