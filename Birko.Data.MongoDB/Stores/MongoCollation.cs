using MongoDB.Driver;

namespace Birko.Data.MongoDB.Stores
{
    /// <summary>
    /// TASK-912: the options every store read, count and filtered write runs with: <see cref="Collation.Simple"/>, the binary
    /// comparison Birko's filter translations are written for and C# compares by. On a collection created with a default
    /// collation the server applies that collation otherwise (measured: <c>== "zebra"</c> read <c>Zebra</c> too, and an update
    /// filtered on it changed both), as aggregates did until TASK-909.
    /// </summary>
    internal static class MongoCollation
    {
        public static readonly FindOptions Find = new() { Collation = Collation.Simple };
        public static readonly CountOptions Count = new() { Collation = Collation.Simple };
        public static readonly DeleteOptions Delete = new() { Collation = Collation.Simple };
        public static readonly UpdateOptions Update = new() { Collation = Collation.Simple };
    }
}
