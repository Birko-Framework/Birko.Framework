using System;
using System.Collections.Generic;

namespace Birko.Data.MongoDB.Stores
{
    /// <summary>
    /// MongoDB-specific settings for database connection.
    /// Extends RemoteSettings — inherits Location (host), Port, UserName, Password, UseSecure from the framework hierarchy.
    /// </summary>
    public class Settings : Birko.Configuration.RemoteSettings, Data.Models.ILoadable<Settings>
    {
        /// <summary>
        /// Gets or sets the authentication database name (default: admin).
        /// </summary>
        public string AuthDatabase { get; set; } = "admin";

        /// <summary>
        /// Gets or sets the replica set name for replica set connections.
        /// Optional — null/empty means no replica set is included in the connection string.
        /// </summary>
        public string? ReplicaSet { get; set; }

        /// <summary>
        /// Gets or sets a raw MongoDB connection string.
        /// If set, <see cref="GetConnectionString"/> returns this verbatim, ignoring other properties.
        /// </summary>
        /// <remarks>
        /// <para>
        /// The composed form below emits a <b>fixed</b> set of query parameters — <c>authSource</c>,
        /// <c>replicaSet</c>, <c>tls</c>, <c>retryWrites</c>, <c>retryReads</c> — and nothing else can be
        /// added. Everything a real deployment eventually needs is therefore unreachable:
        /// <c>maxPoolSize</c>, <c>appName</c>, <c>connectTimeoutMS</c>, <c>serverSelectionTimeoutMS</c>,
        /// <c>readPreference</c>, write concern, <c>directConnection</c>, and the SOCKS
        /// <c>proxyHost</c>/<c>proxyPort</c> pair — MongoDB's nearest equivalent to the CosmosDB Gateway
        /// mode added in TASK-223. The only workaround was to subclass this type and override
        /// <see cref="GetConnectionString"/>, which the framework's own live probes had to do three times
        /// in one session (TASK-214, TASK-219) merely to set a timeout.
        /// </para>
        /// <para>
        /// Deliberately identical in shape to <c>Birko.Redis.RedisSettings.RawConnectionString</c> — one
        /// answer for the family rather than two — including that only a <b>non-empty</b> value overrides.
        /// An explicit <c>""</c> falls through to the composed form; returning it verbatim would yield an
        /// invalid connection string (the same correction Redis needed in CR-L331).
        /// </para>
        /// </remarks>
        public string? RawConnectionString { get; set; }

        /// <summary>
        /// Initializes a new instance of the Settings class.
        /// </summary>
        public Settings() : base()
        {
            Port = 27017;
        }

        /// <summary>
        /// Initializes a new instance of the Settings class.
        /// </summary>
        /// <param name="location">The server location/hostname.</param>
        /// <param name="name">The database name.</param>
        /// <param name="username">The username for authentication.</param>
        /// <param name="password">The password for authentication.</param>
        /// <param name="port">The port; TASK-183, SH-L254: it was fixed at 27017.</param>
        /// <param name="useSecure">Whether to connect with TLS (<c>tls=true</c>); the constructor had no way to set it.</param>
        public Settings(string location, string name, string? username = null, string? password = null, int port = 27017, bool useSecure = false)
            : base(location, name, username ?? string.Empty, password ?? string.Empty, port, useSecure)
        {
        }

        /// <summary>
        /// Gets the MongoDB connection string based on the current settings.
        /// </summary>
        /// <returns>A MongoDB connection string.</returns>
        public virtual string GetConnectionString()
        {
            // Only an actually-set raw string overrides; an explicit "" falls through to the composed
            // form. Mirrors RedisSettings, including that correction (CR-L331).
            if (!string.IsNullOrEmpty(RawConnectionString))
            {
                return RawConnectionString;
            }

            var connectionString = "mongodb://";

            // TASK-707: every value is percent-encoded, as the URI format requires; written as is, a password
            // "p@ss/w?rd" made the server "ss" and the database "w", and an auth database could add options.
            // Location stays as written: it may be a host list.
            // Credentials only as a pair. A user name alone would be sent as a password credential with no password, which
            // breaks a server with auth off that connected anonymously; a mechanism that needs no password (X.509) is not
            // something this URI can name, so it goes in RawConnectionString (SH-M281's second half, refuted at TASK-164).
            if (!string.IsNullOrEmpty(UserName) && !string.IsNullOrEmpty(Password))
            {
                connectionString += $"{Uri.EscapeDataString(UserName)}:{Uri.EscapeDataString(Password)}@";
            }

            // Add server and port
            connectionString += $"{Location}:{Port}";

            // Add database name
            if (!string.IsNullOrEmpty(Name))
            {
                connectionString += $"/{Uri.EscapeDataString(Name)}";
            }

            // Add query parameters
            var queryParams = new List<string>();

            if (!string.IsNullOrEmpty(AuthDatabase))
            {
                queryParams.Add($"authSource={Uri.EscapeDataString(AuthDatabase)}");
            }

            if (!string.IsNullOrEmpty(ReplicaSet))
            {
                queryParams.Add($"replicaSet={Uri.EscapeDataString(ReplicaSet)}");
            }

            if (UseSecure)
            {
                queryParams.Add("tls=true");
            }

            // Enable retry for transient failures (MongoDB 3.6+)
            queryParams.Add("retryWrites=true");
            queryParams.Add("retryReads=true");

            if (queryParams.Count > 0)
            {
                connectionString += "?" + string.Join("&", queryParams);
            }

            return connectionString;
        }


        /// <summary>
        /// The key the raw connection string is hashed under in <see cref="GetId"/>: random per process, so an id that reaches
        /// a log cannot be tested offline against guessed passwords. Ids are compared only within a process (cache and
        /// ambient keys), so they need not agree across processes (TASK-164's follow-up, found at TASK-172's merge gate).
        /// </summary>
        private static readonly byte[] RawConnectionStringIdKey = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);

        /// <inheritdoc />
        public override string GetId()
        {
            // SH-M287 (TASK-164): the auth database, replica set and TLS change what the connection reaches, and a raw
            // connection string replaces them all — included as a keyed hash, since it carries the password.
            var raw = string.IsNullOrEmpty(RawConnectionString)
                ? string.Empty
                : Convert.ToHexString(System.Security.Cryptography.HMACSHA256.HashData(
                    RawConnectionStringIdKey, System.Text.Encoding.UTF8.GetBytes(RawConnectionString)), 0, 8);
            return $"{Location}:{Port}:{Name}:{UserName}:{AuthDatabase}:{ReplicaSet}:{UseSecure}:{raw}";
        }

        /// <summary>
        /// Loads settings from another Settings instance.
        /// </summary>
        /// <param name="data">The settings to load from.</param>
        public void LoadFrom(Settings data)
        {
            if (data != null)
            {
                base.LoadFrom((Birko.Configuration.RemoteSettings)data);
                AuthDatabase = data.AuthDatabase;
                ReplicaSet = data.ReplicaSet;
                RawConnectionString = data.RawConnectionString;
            }
        }

        public override void LoadFrom(Birko.Configuration.Settings data)
        {
            if (data is Settings mongoData)
            {
                LoadFrom(mongoData);
            }
            else
            {
                base.LoadFrom(data);
            }
        }
    }
}
