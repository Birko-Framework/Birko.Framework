using Birko.Data.Models;

namespace Birko.Configuration
{
    #region Settings Interface

    /// <summary>
    /// Interface for store settings.
    /// </summary>
    public interface ISettings : ILoadable<ISettings>
    {
        /// <summary>
        /// Gets the unique identifier for this settings configuration.
        /// </summary>
        /// <returns>The unique identifier string.</returns>
        string GetId();
    }

    #endregion

    #region Base Settings Class

    /// <summary>
    /// Base settings class for file-based data stores.
    /// </summary>
    public class Settings
        : ISettings
        , ILoadable<Settings>
    {
        #region Properties

        /// <summary>
        /// Gets or sets the directory location for the data files.
        /// </summary>
        /// <remarks>TASK-183, SH-L257: empty by default, never null behind a non-nullable type (as Password since CR-L094).</remarks>
        public string Location { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the file name pattern for the data files.
        /// </summary>
        /// <remarks>TASK-183, SH-L257: empty by default, never null.</remarks>
        public string Name { get; set; } = string.Empty;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the Settings class.
        /// </summary>
        public Settings() { }

        /// <summary>
        /// Initializes a new instance with specified location and name.
        /// </summary>
        /// <param name="location">The directory location.</param>
        /// <param name="name">The file name pattern.</param>
        public Settings(string location, string name) : this()
        {
            Location = location;
            Name = name;
        }

        #endregion

        #region ISettings Implementation

        /// <inheritdoc />
        public virtual string GetId()
        {
            return string.Format("{0}:{1}", Location, Name);
        }

        #endregion

        #region ILoadable Implementation

        /// <summary>
        /// Loads settings from another Settings instance.
        /// </summary>
        /// <param name="data">The settings to load from.</param>
        /// <remarks>
        /// A copy, not a merge: the target takes the source's values, null and empty included, so loading from a settings
        /// object whose Location or Name were never set clears them. That is the contract every override relies on, and how
        /// a caller clears a value (SH-M283, refuted at TASK-164 by the user's decision).
        /// </remarks>
        public virtual void LoadFrom(Settings data)
        {
            if (data != null)
            {
                Location = data.Location;
                Name = data.Name;
            }
        }

        /// <summary>
        /// Loads settings from an ISettings instance.
        /// </summary>
        /// <param name="data">The settings to load from.</param>
        /// <exception cref="ArgumentException">TASK-183, SH-L256: <paramref name="data"/> is not a <see cref="Settings"/>, so
        /// there is nothing this class can copy from it. It returned without copying and without saying so.</exception>
        public void LoadFrom(ISettings data)
        {
            if (data is null) return;
            if (data is Settings settings)
            {
                LoadFrom(settings);
                return;
            }
            throw new ArgumentException(
                $"{data.GetType().Name} is not a Birko.Configuration.Settings, so {GetType().Name} cannot copy from it.", nameof(data));
        }

        #endregion
    }

    #endregion

    #region Password Settings Class

    /// <summary>
    /// Settings class for data stores that require authentication.
    /// </summary>
    public class PasswordSettings : Settings, ILoadable<PasswordSettings>
    {
        #region Properties

        /// <summary>
        /// Gets or sets the password for authentication.
        /// </summary>
        public string Password { get; set; } = string.Empty;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the PasswordSettings class.
        /// </summary>
        public PasswordSettings() : base() { }

        /// <summary>
        /// Initializes a new instance with all parameters.
        /// </summary>
        /// <param name="location">The directory location.</param>
        /// <param name="name">The file name pattern.</param>
        /// <param name="password">The authentication password.</param>
        public PasswordSettings(string location, string name, string? password = null) : base(location, name)
        {
            // Default to empty rather than laundering null through null! into a non-nullable property
            // (a null Password the type system claims is non-null is a latent NRE) — CR-L094.
            Password = password ?? string.Empty;
        }

        #endregion

        #region ILoadable Implementation

        /// <summary>
        /// Loads settings from another PasswordSettings instance.
        /// </summary>
        /// <param name="data">The settings to load from.</param>
        public void LoadFrom(PasswordSettings data)
        {
            base.LoadFrom(data);
            if (data != null)
            {
                Password = data.Password;
            }
        }

        public override void LoadFrom(Settings data)
        {
            // Always copy the base Location/Name; only copy Password when the source actually has one
            // (CR-H037: the old type-guard dropped Location/Name for a plain Settings argument).
            base.LoadFrom(data);
            if (data is PasswordSettings passwordData)
            {
                Password = passwordData.Password;
            }
        }

        #endregion
    }

    #endregion

    #region Remote Settings Class

    /// <summary>
    /// Settings class for remote data stores that require connection details.
    /// </summary>
    public class RemoteSettings : PasswordSettings, ILoadable<RemoteSettings>
    {
        #region Properties

        /// <summary>
        /// Gets or sets the username for authentication.
        /// </summary>
        /// <remarks>TASK-183, SH-L257: empty by default, never null.</remarks>
        public string UserName { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the port number for the connection.
        /// </summary>
        public int Port { get; set; }

        /// <summary>
        /// Gets or sets whether to use a secure (SSL/TLS) connection.
        /// </summary>
        public bool UseSecure { get; set; }

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the RemoteSettings class.
        /// </summary>
        public RemoteSettings() : base() { }

        /// <summary>
        /// Initializes a new instance with all connection parameters.
        /// </summary>
        /// <param name="location">The server location or host.</param>
        /// <param name="name">The database or service name.</param>
        /// <param name="username">The authentication username.</param>
        /// <param name="password">The authentication password.</param>
        /// <param name="port">The connection port.</param>
        /// <param name="useSecure">Whether to use a secure (SSL/TLS) connection.</param>
        public RemoteSettings(string location, string name, string username, string password, int port, bool useSecure = false) : base(location, name, password)
        {
            UserName = username ?? string.Empty; // TASK-183, SH-L261: as every provider constructor does
            Port = port;
            UseSecure = useSecure;
        }

        #endregion

        #region ISettings Implementation

        /// <inheritdoc />
        public override string GetId()
        {
            return string.Format("{0}:{1}:{2}", base.GetId(), UserName, Port);
        }

        #endregion

        #region ILoadable Implementation

        /// <summary>
        /// Loads settings from another RemoteSettings instance.
        /// </summary>
        /// <param name="data">The settings to load from.</param>
        public void LoadFrom(RemoteSettings data)
        {
            base.LoadFrom(data);
            if (data != null)
            {
                UserName = data.UserName;
                Port = data.Port;
                UseSecure = data.UseSecure;
            }
        }

        public override void LoadFrom(Settings data)
        {
            // base resolves to PasswordSettings.LoadFrom(Settings), copying Location/Name (+Password
            // when present); only add the remote fields when the source is a RemoteSettings
            // (CR-H038: the old type-guard dropped all base fields for a non-RemoteSettings argument).
            base.LoadFrom(data);
            if (data is RemoteSettings remoteData)
            {
                UserName = remoteData.UserName;
                Port = remoteData.Port;
                UseSecure = remoteData.UseSecure;
            }
        }

        #endregion
    }

    #endregion
}
