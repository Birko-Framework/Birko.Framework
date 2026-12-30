using System;
using System.Text;
using Birko.Data.Stores;
using Birko.Configuration;
using StackExchange.Redis;

namespace Birko.Redis
{
    /// <summary>
    /// Redis connection settings extending the framework's RemoteSettings hierarchy.
    /// Maps inherited fields to Redis concepts: Location=Host, Port=Port, Password=AUTH,
    /// UserName=ACL username, UseSecure=TLS, Name=client name.
    /// </summary>
    public class RedisSettings : RemoteSettings, Birko.Data.Models.ILoadable<RedisSettings>
    {
        #region Properties

        /// <summary>
        /// Gets or sets the Redis database index. Default: 0. A default server has 16 (0-15); its <c>databases</c> setting
        /// decides how many, so only a negative index is refused here (TASK-183, SH-L267).
        /// </summary>
        public int Database
        {
            get => _database;
            set => _database = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(Database), value, "A Redis database index is 0 or more.");
        }
        private int _database;

        /// <summary>
        /// Gets or sets the key prefix for namespace isolation.
        /// All keys created by consumers should be prefixed with this value.
        /// </summary>
        public string? KeyPrefix { get; set; }

        /// <summary>
        /// Gets or sets a raw StackExchange.Redis connection string.
        /// If set, GetConnectionString() returns this verbatim, ignoring other properties.
        /// </summary>
        public string? RawConnectionString { get; set; }

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance with default values (localhost:6379).
        /// </summary>
        public RedisSettings() : base()
        {
            Location = "localhost";
            Port = 6379;
        }

        /// <summary>
        /// Initializes a new instance with host and port.
        /// </summary>
        /// <param name="host">The Redis server host.</param>
        /// <param name="port">The Redis server port.</param>
        /// <param name="password">The AUTH password.</param>
        /// <param name="database">The database index (0-15).</param>
        /// <param name="useSsl">Whether to use TLS.</param>
        public RedisSettings(string host, int port = 6379, string? password = null, int database = 0, bool useSsl = false)
            // CR-L332: pass string.Empty (not null!) for Name/UserName/Password — GetId/GetConnectionString
            // treat empty as "unset", so this keeps the non-null contract honest instead of a load-bearing !.
            : base(host, string.Empty, string.Empty, password ?? string.Empty, port, useSsl)
        {
            Database = database;
        }

        #endregion

        #region Connection String

        /// <summary>
        /// Builds the StackExchange.Redis options from the settings; this is what <see cref="RedisConnectionManager"/>
        /// connects with. If RawConnectionString is set, it is parsed instead. Each value is set as a property, so a
        /// password, user or client name containing a comma reaches the server whole (TASK-707).
        /// </summary>
        public ConfigurationOptions GetConfigurationOptions()
        {
            if (!string.IsNullOrEmpty(RawConnectionString))
            {
                return ConfigurationOptions.Parse(RawConnectionString);
            }

            var host = string.IsNullOrWhiteSpace(Location) ? "localhost" : Location; // TASK-183, SH-L263: an empty host as unset
            var options = new ConfigurationOptions();
            options.EndPoints.Add(host, Port > 0 ? Port : 6379);
            if (!string.IsNullOrEmpty(Password)) options.Password = Password;
            if (!string.IsNullOrEmpty(UserName)) options.User = UserName;
            if (UseSecure)
            {
                options.Ssl = true;
                options.SslHost = host;
            }
            if (Database != 0) options.DefaultDatabase = Database;
            if (!string.IsNullOrEmpty(Name)) options.ClientName = Name;
            return options;
        }

        /// <summary>
        /// Builds a StackExchange.Redis connection string from the settings.
        /// If RawConnectionString is set, returns it verbatim.
        /// </summary>
        /// <exception cref="ArgumentException">
        /// The password, user or client name contains a comma: the connection string has no escape for it, and the
        /// comma would start another option (TASK-707). Use <see cref="GetConfigurationOptions"/>.
        /// </exception>
        public virtual string GetConnectionString() // TASK-183, SH-L262: virtual, as every sibling's
        {
            // CR-L331: only an actually-set raw string overrides; an explicit "" falls through to
            // property-based building (was returned verbatim, yielding an invalid connection string).
            if (!string.IsNullOrEmpty(RawConnectionString))
            {
                return RawConnectionString;
            }

            RefuseComma(Password, nameof(Password));
            RefuseComma(UserName, nameof(UserName));
            RefuseComma(Name, nameof(Name));

            var sb = new StringBuilder();
            sb.Append(string.IsNullOrWhiteSpace(Location) ? "localhost" : Location);
            sb.Append(':');
            sb.Append(Port > 0 ? Port : 6379);

            if (!string.IsNullOrEmpty(Password))
            {
                sb.Append(",password=");
                sb.Append(Password);
            }

            if (!string.IsNullOrEmpty(UserName))
            {
                sb.Append(",user=");
                sb.Append(UserName);
            }

            if (UseSecure)
            {
                sb.Append(",ssl=True,sslHost=");
                sb.Append(string.IsNullOrWhiteSpace(Location) ? "localhost" : Location);
            }

            if (Database != 0)
            {
                sb.Append(",defaultDatabase=");
                sb.Append(Database);
            }

            if (!string.IsNullOrEmpty(Name))
            {
                sb.Append(",name=");
                sb.Append(Name);
            }

            return sb.ToString();
        }

        private static void RefuseComma(string? value, string property)
        {
            if (value != null && value.Contains(','))
                throw new ArgumentException(
                    $"RedisSettings.{property} contains ',', which a StackExchange.Redis connection string cannot carry: it "
                    + "would start another option. Use GetConfigurationOptions(), which RedisConnectionManager connects with.",
                    property);
        }

        #endregion

        #region ISettings Implementation

        /// <inheritdoc />

        /// <summary>
        /// The key the raw connection string is hashed under in <see cref="GetId"/>: random per process, so an id that reaches
        /// a log cannot be tested offline against guessed passwords. Ids are compared only within a process (cache and
        /// ambient keys), so they need not agree across processes (TASK-164's follow-up, found at TASK-172's merge gate).
        /// </summary>
        private static readonly byte[] RawConnectionStringIdKey = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);

        /// <remarks>
        /// SH-M288 (TASK-164): the key prefix and a raw connection string redefine the target, so they are part of the
        /// identity. The raw string is included as a keyed hash: it carries the password, and an id is not a secret.
        /// </remarks>
        public override string GetId()
        {
            var raw = string.IsNullOrEmpty(RawConnectionString)
                ? string.Empty
                : Convert.ToHexString(System.Security.Cryptography.HMACSHA256.HashData(
                    RawConnectionStringIdKey, System.Text.Encoding.UTF8.GetBytes(RawConnectionString)), 0, 8);
            return string.Format("{0}:{1}:{2}:{3}", base.GetId(), Database, KeyPrefix, raw);
        }

        #endregion

        #region ILoadable Implementation

        /// <summary>
        /// Loads settings from another RedisSettings instance.
        /// </summary>
        /// <param name="data">The settings to load from.</param>
        public void LoadFrom(RedisSettings data)
        {
            base.LoadFrom(data);
            if (data != null)
            {
                Database = data.Database;
                KeyPrefix = data.KeyPrefix;
                RawConnectionString = data.RawConnectionString;
            }
        }

        /// <remarks>SH-M275 (TASK-164): a source that is not a RedisSettings still gives its base fields, as every other
        /// settings override does; it used to give nothing, leaving the target at localhost:6379.</remarks>
        public override void LoadFrom(Settings data)
        {
            if (data is RedisSettings redisData)
            {
                LoadFrom(redisData);
            }
            else
            {
                base.LoadFrom(data);
            }
        }

        #endregion
    }
}
